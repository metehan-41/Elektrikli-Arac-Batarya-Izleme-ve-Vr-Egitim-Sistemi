"""Kaydedilmiş Random Forest ağaçlarını yalnızca Python standart kütüphanesiyle çalıştırır."""
import json
import math
import struct
from functools import lru_cache
from pathlib import Path

MODEL_YOLU = Path(__file__).with_name("batarya_rf.json")
SURUM = "batarya-rf-v1"
SINIFLAR = ("normal", "gerilim", "isinma", "birlesik")
OZELLIKLER = ("voltageV", "temperatureC")


@lru_cache(maxsize=1)
def ormani_oku():
    veri = json.loads(MODEL_YOLU.read_text(encoding="utf-8"))
    if (veri["model"] != SURUM or veri["siniflar"] != list(SINIFLAR)
            or veri["ozellikler"] != list(OZELLIKLER) or not veri["agaclar"]):
        raise ValueError("Model dosyasının sürümü veya sınıfları uyumsuz.")
    return veri["agaclar"]


def olasiliklar(gerilim, sicaklik, agaclar):
    # scikit-learn tahmin sırasında girişleri float32'ye çevirir.
    x = struct.unpack("ff", struct.pack("ff", gerilim, sicaklik))
    if not all(map(math.isfinite, x)):
        raise ValueError("Geçersiz sensör ölçümü.")
    toplam = [0.0] * len(SINIFLAR)
    for dugum in agaclar:
        # İç düğüm = [özellik sıra no, öğrenilen eşik, sol dal, sağ dal].
        while isinstance(dugum, list):
            ozellik, esik, sol, sag = dugum
            dugum = sol if x[ozellik] <= esik else sag
        for i, pay in enumerate(dugum["pay"]):
            toplam[i] += pay
    return [v / len(agaclar) for v in toplam]


def tahmin(gerilim, sicaklik):
    paylar = olasiliklar(gerilim, sicaklik, ormani_oku())
    return SINIFLAR[max(range(len(paylar)), key=paylar.__getitem__)]
