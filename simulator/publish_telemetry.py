import argparse
import json
import random
import time
from collections import deque
from datetime import datetime, timezone
from queue import Empty, SimpleQueue

import paho.mqtt.client as mqtt

if __package__:
    from .ariza_modeli import SURUM, ormani_oku, tahmin
else:
    from ariza_modeli import SURUM, ormani_oku, tahmin


BROKER_HOST = "127.0.0.1"
BROKER_PORT = 1883
PACK_ID = "pack-01"
TOPIC = f"ev/battery/{PACK_ID}/telemetry"
REPAIR_TOPIC = f"ev/battery/{PACK_ID}/repair"
START_TOPIC = f"ev/battery/{PACK_ID}/training/start"

CELL_COUNT = 12
MESSAGE_INTERVAL = 1.0
FAULT_LABELS = {
    "gerilim": "Düşük gerilim",
    "isinma": "Aşırı ısınma",
    "birlesik": "Düşük gerilim ve aşırı ısınma",
}


def create_payload(sequence, training_id=None, cell_id_to_replace=None, confirmed=False,
                   fault_type="birlesik"):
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

        if cell_id == fault_index and not training_id:
            # Serbest gösterimin önceki periyodik davranışını koru.
            temperature = random.uniform(58.0, 68.0)
            voltage = random.uniform(3.15, 3.35)
        elif cell_id == fault_index:
            # Senaryo yalnızca ölçüm üretimini belirler.
            if fault_type in ("gerilim", "birlesik"):
                voltage = random.uniform(3.15, 3.35)
            if fault_type in ("isinma", "birlesik"):
                temperature = random.uniform(63.0, 68.0)

        cells.append({
            "id": cell_id,
            "voltageV": round(voltage, 3),
            "temperatureC": round(temperature, 1)
        })

    # Tahmine kimlik, eğitim senaryosu, arıza etiketi veya onarım durumu verilmez.
    for cell in cells:
        cell["prediction"] = tahmin(cell["voltageV"], cell["temperatureC"])

    payload = {
        "diagnosticModel": SURUM,
        "packId": PACK_ID,
        "timestampUtc": datetime.now(timezone.utc).isoformat(),
        "cells": cells
    }
    if training_id:
        payload.update(trainingId=training_id, replacementConfirmed=confirmed)
    return payload


class Training:
    """Oturum yalnızca ana döngüde değişir. Aynı istek tekrar gelirse hedef korunur."""

    def __init__(self, fixed_cell=None, fixed_fault=None):
        self.fixed_cell = fixed_cell
        self.fixed_fault = fixed_fault
        self.fault_type = None
        self.remaining_faults = []
        self.training_id = None
        self.cell = None
        self.confirmed = False
        self.recent_ids = deque(maxlen=64)

    def next_fault(self):
        if self.fixed_fault is not None:
            return self.fixed_fault
        # Her üç eğitimde üç senaryo. Yeni tur da önceki türle başlamaz.
        if not self.remaining_faults:
            self.remaining_faults = list(FAULT_LABELS)
        chosen = random.choice([f for f in self.remaining_faults if f != self.fault_type])
        self.remaining_faults.remove(chosen)
        return chosen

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
            self.fault_type = self.next_fault()
            print(f"Yeni eğitim {session_id[:8]} başladı.", flush=True)
        elif (topic == REPAIR_TOPIC and session_id == self.training_id
              and not self.confirmed and type(request.get("cellId")) is int
              and request["cellId"] == self.cell):
            self.confirmed = True
            print(f"Hücre {self.cell} değiştirildi. Yeni ölçümler yayımlanıyor.", flush=True)


def parse_args(argv=None):
    parser = argparse.ArgumentParser(description="EVBatteryVR telemetri simülatörü")
    parser.add_argument("--egitim", nargs="?", const="rastgele", metavar="HUCRE",
                        help="Her Unity oturumunda yeni arıza seç. Sabit test için --egitim 7 kullan.")
    parser.add_argument("--ariza", choices=tuple(FAULT_LABELS),
                        help="Eğitim için arıza türünü sabitle. Örnek: --egitim --ariza isinma")
    args = parser.parse_args(argv)
    if args.ariza is not None and args.egitim is None:
        parser.error("--ariza seçeneği için --egitim gereklidir.")
    if args.egitim is not None and args.egitim != "rastgele":
        try:
            args.egitim = int(args.egitim)
        except ValueError:
            parser.error("Hücre numarası 0 ile 11 arasında olmalıdır.")
        if args.egitim not in range(CELL_COUNT):
            parser.error("Hücre numarası 0 ile 11 arasında olmalıdır.")
    return args


def main():
    args = parse_args()
    try:
        agaclar = ormani_oku()
    except (OSError, ValueError, KeyError, TypeError) as hata:
        raise SystemExit(f"batarya_rf.json yüklenemedi. Model dosyasını kontrol et. {hata}")
    print(f"Random Forest hazır. {len(agaclar)} ağaç, 4 sınıf.", flush=True)
    son_teshis = None
    mode = args.egitim
    training = None
    if mode is not None:
        training = Training(None if mode == "rastgele" else mode, args.ariza)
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
                                         training.cell, training.confirmed, training.fault_type)
                teshis = tuple((h["id"], h["prediction"]) for h in payload["cells"]
                               if h["prediction"] != "normal")
                if (training.training_id, teshis) != son_teshis:
                    son_teshis = (training.training_id, teshis)
                    metin = ", ".join(f"Hücre {i:02} - {FAULT_LABELS[tip]}" for i, tip in teshis)
                    print("Random Forest:", metin or "NORMAL", flush=True)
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
