import argparse
import json
import random
import time
from datetime import datetime, timezone
from queue import Empty, SimpleQueue
from uuid import uuid4

import paho.mqtt.client as mqtt


BROKER_HOST = "127.0.0.1"
BROKER_PORT = 1883
PACK_ID = "pack-01"
TOPIC = f"ev/battery/{PACK_ID}/telemetry"
REPAIR_TOPIC = f"ev/battery/{PACK_ID}/repair"

CELL_COUNT = 12
MESSAGE_INTERVAL = 1.0


def create_payload(sequence, training_id=None, cell_id_to_replace=None, confirmed=False):
    cells = []

    # Her 20 mesajda 10 saniye boyunca bir hücrede arıza göster.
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


def main():
    parser = argparse.ArgumentParser(description="EVBatteryVR telemetri simülatörü")
    parser.add_argument("--egitim", type=int, choices=range(CELL_COUNT), nargs="?",
                        const=2, metavar="HUCRE",
                        help="Değişim yapılana kadar bir hücreyi arızalı tut (0-11, varsayılan 2).")
    args = parser.parse_args()
    training_id = uuid4().hex if args.egitim is not None else None
    replacements = SimpleQueue()
    confirmed = False

    def on_connect(mqtt_client, userdata, flags, reason_code, properties):
        if training_id and not reason_code.is_failure:
            mqtt_client.subscribe(REPAIR_TOPIC, qos=1)

    def on_message(mqtt_client, userdata, message):
        if not training_id or message.topic != REPAIR_TOPIC or message.retain:
            return
        try:
            request = json.loads(message.payload)
        except (UnicodeError, ValueError):
            return
        if (isinstance(request, dict) and request.get("packId") == PACK_ID
                and request.get("trainingId") == training_id
                and type(request.get("cellId")) is int
                and request["cellId"] == args.egitim):
            replacements.put(request["cellId"])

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
        if training_id:
            print(f"Eğitim başladı. Hücre {args.egitim} değişim bekliyor.")
        print("Durdurmak için Ctrl+C kullan.")

        sequence = 0

        while True:
            # Yalnızca bu oturumun hedef hücresine ait ilk bildirim durumu değiştirir.
            try:
                while True:
                    cell_id = replacements.get_nowait()
                    if not confirmed:
                        confirmed = True
                        print(f"Hücre {cell_id} değiştirildi. Yeni ölçümler yayımlanıyor.")
            except Empty:
                pass
            payload = create_payload(sequence, training_id, args.egitim, confirmed)
            message = json.dumps(payload)

            client.publish(TOPIC, message, qos=0)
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
