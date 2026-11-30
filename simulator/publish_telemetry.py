import json
import random
import time
from datetime import datetime, timezone

import paho.mqtt.client as mqtt


BROKER_HOST = "127.0.0.1"
BROKER_PORT = 1883
TOPIC = "ev/battery/pack-01/telemetry"

CELL_COUNT = 12
MESSAGE_INTERVAL = 1.0


def create_payload(sequence):
    cells = []

    # Her 20 mesajda 10 saniye boyunca bir hücrede arıza göster.
    fault_index = None
    if sequence % 20 >= 10:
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

    return {
        "packId": "pack-01",
        "timestampUtc": datetime.now(timezone.utc).isoformat(),
        "cells": cells
    }


def main():
    client = mqtt.Client(
        mqtt.CallbackAPIVersion.VERSION2,
        client_id="ev-battery-vr-simulator"
    )

    try:
        client.connect(BROKER_HOST, BROKER_PORT, keepalive=30)
        client.loop_start()

        print(f"MQTT gönderimi başladı: {TOPIC}")
        print("Durdurmak için Ctrl+C kullan.")

        sequence = 0

        while True:
            payload = create_payload(sequence)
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
        client.loop_stop()
        client.disconnect()


if __name__ == "__main__":
    main()