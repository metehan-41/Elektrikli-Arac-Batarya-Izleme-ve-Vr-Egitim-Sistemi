import argparse
import json
import random
import time
from collections import deque
from datetime import datetime, timezone
from queue import Empty, SimpleQueue

import paho.mqtt.client as mqtt


BROKER_HOST = "127.0.0.1"
BROKER_PORT = 1883
PACK_ID = "pack-01"
TOPIC = f"ev/battery/{PACK_ID}/telemetry"
REPAIR_TOPIC = f"ev/battery/{PACK_ID}/repair"
START_TOPIC = f"ev/battery/{PACK_ID}/training/start"

CELL_COUNT = 12
MESSAGE_INTERVAL = 1.0


def create_payload(sequence, training_id=None, cell_id_to_replace=None, confirmed=False):
    cells = []

    # Serbest gösterimde periyodik arıza, eğitimde tek bir sabit hedef kullanılır.
    fault_index = None
    if training_id:
        if not confirmed:
            fault_index = cell_id_to_replace
    elif sequence % 20 >= 10:
        fault_index = (sequence // 20) % CELL_COUNT

    for cell_id in range(CELL_COUNT):
        temperature = random.uniform(23.0, 31.0)
        voltage = random.uniform(3.62, 3.78)

        if cell_id == fault_index:
            temperature = random.uniform(58.0, 68.0)
            voltage = random.uniform(3.15, 3.35)

        cells.append({
            "id": cell_id,
            "voltageV": round(voltage, 3),
            "temperatureC": round(temperature, 1)
        })

    payload = {
        "packId": PACK_ID,
        "timestampUtc": datetime.now(timezone.utc).isoformat(),
        "cells": cells
    }
    if training_id:
        payload.update(trainingId=training_id, faultCellId=cell_id_to_replace,
                       replacementConfirmed=confirmed)
    return payload


class Training:
    """Oturum yalnızca ana döngüde değişir. Aynı istek tekrar gelirse hedef korunur."""

    def __init__(self, fixed_cell=None):
        self.fixed_cell = fixed_cell
        self.training_id = None
        self.cell = None
        self.confirmed = False
        self.recent_ids = deque(maxlen=64)

    def process(self, topic, request):
        if not isinstance(request, dict) or request.get("packId") != PACK_ID:
            return
        session_id = request.get("trainingId")
        if (not isinstance(session_id, str) or len(session_id) != 32
                or any(c not in "0123456789abcdef" for c in session_id)):
            return

        if topic == START_TOPIC:
            if session_id in self.recent_ids:
                return
            self.recent_ids.append(session_id)
            self.training_id = session_id
            self.confirmed = False
            # İlk oyunda 12 seçenek, sonrakilerde önceki hücre hariç 11 seçenek.
            if self.fixed_cell is None:
                self.cell = random.choice([i for i in range(CELL_COUNT) if i != self.cell])
            else:
                self.cell = self.fixed_cell
            print(f"Yeni eğitim {session_id[:8]} başladı. Arızalı hücre {self.cell}.", flush=True)
        elif (topic == REPAIR_TOPIC and session_id == self.training_id
              and not self.confirmed and type(request.get("cellId")) is int
              and request["cellId"] == self.cell):
            self.confirmed = True
            print(f"Hücre {self.cell} değiştirildi. Yeni ölçümler yayımlanıyor.", flush=True)


def parse_args(argv=None):
    parser = argparse.ArgumentParser(description="EVBatteryVR telemetri simülatörü")
    parser.add_argument("--egitim", nargs="?", const="rastgele", metavar="HUCRE",
                        help="Her Unity oturumunda yeni arıza seç. Sabit test için --egitim 7 kullan.")
    args = parser.parse_args(argv)
    if args.egitim is not None and args.egitim != "rastgele":
        try:
            args.egitim = int(args.egitim)
        except ValueError:
            parser.error("Hücre numarası 0 ile 11 arasında olmalıdır.")
        if args.egitim not in range(CELL_COUNT):
            parser.error("Hücre numarası 0 ile 11 arasında olmalıdır.")
    return args


def main():
    mode = parse_args().egitim
    training = None
    if mode is not None:
        training = Training(None if mode == "rastgele" else mode)
    commands = SimpleQueue()

    def on_connect(mqtt_client, userdata, flags, reason_code, properties):
        if training is not None and not reason_code.is_failure:
            mqtt_client.subscribe([(START_TOPIC, 1), (REPAIR_TOPIC, 1)])

    def on_message(mqtt_client, userdata, message):
        if message.retain or message.topic not in (START_TOPIC, REPAIR_TOPIC):
            return
        try:
            request = json.loads(message.payload)
        except (UnicodeError, ValueError):
            return
        commands.put((message.topic, request))

    client = mqtt.Client(
        mqtt.CallbackAPIVersion.VERSION2,
        client_id="ev-battery-vr-simulator"
    )
    client.on_connect = on_connect
    client.on_message = on_message

    try:
        client.connect(BROKER_HOST, BROKER_PORT, keepalive=30)
        client.loop_start()

        print(f"MQTT gönderimi başladı: {TOPIC}")
        if training is not None:
            print("Unity eğitim oturumu bekleniyor. GarajEgitimi sahnesinde Play tuşuna bas.", flush=True)
        print("Durdurmak için Ctrl+C kullan.")

        sequence = 0
        while True:
            if training is None:
                payload = create_payload(sequence)
            else:
                # İlk Play gelmeden eski veya geçici bir arıza yayımlama.
                if training.training_id is None:
                    try:
                        training.process(*commands.get(timeout=0.5))
                    except Empty:
                        continue
                    if training.training_id is None:
                        continue
                try:
                    while True:
                        training.process(*commands.get_nowait())
                except Empty:
                    pass
                payload = create_payload(sequence, training.training_id,
                                         training.cell, training.confirmed)
            message = json.dumps(payload)
            client.publish(TOPIC, message, qos=0)
            if training is None:
                print(message)
            sequence += 1
            time.sleep(MESSAGE_INTERVAL)

    except KeyboardInterrupt:
        print("\nSimülatör durduruldu.")

    except OSError as error:
        print("MQTT broker'a bağlanılamadı:", error)

    finally:
        client.disconnect()
        client.loop_stop()


if __name__ == "__main__":
    main()
