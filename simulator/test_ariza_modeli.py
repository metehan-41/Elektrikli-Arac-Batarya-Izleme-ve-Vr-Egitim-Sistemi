"""MQTT sunucusu gerektirmeyen simülatör regresyon testleri."""
import contextlib
import io
import random
import unittest
from unittest.mock import patch

if __package__:
    from . import publish_telemetry as sim
    from .ariza_modeli import tahmin
else:
    import publish_telemetry as sim
    from ariza_modeli import tahmin


class ArizaTesti(unittest.TestCase):
    def setUp(self):
        self.eski = random.getstate()
        random.seed(4101)
        self.oturum = "a" * 32

    def tearDown(self):
        random.setstate(self.eski)

    def test_her_yuva_ve_senaryo(self):
        for i in range(12):
            for tip in sim.FAULT_LABELS:
                for onay in (False, True):
                    veri = sim.create_payload(0, self.oturum, i, onay, tip)
                    self.assertNotIn("faultCellId", veri)
                    self.assertEqual(veri["diagnosticModel"], "batarya-rf-v1")
                    self.assertEqual(len(veri["cells"]), 12)
                    for h in veri["cells"]:
                        beklenen = tip if (h["id"] == i and not onay) else "normal"
                        self.assertEqual(h["prediction"], beklenen, (h, i, tip, onay))

    def test_senaryo_etiketi_tahmini_belirlemiyor(self):
        # Modele yalnızca iki ölçüm gider. Deneme modelinin yanıtı telemetride aynen kalır.
        with patch.object(sim, "tahmin", return_value="normal") as tahminci:
            paket = sim.create_payload(0, self.oturum, 7, False, "birlesik")
        self.assertEqual(tahminci.call_count, 12)
        for c, h in zip(tahminci.call_args_list, paket["cells"]):
            self.assertEqual(c.args, (h["voltageV"], h["temperatureC"]))
            self.assertEqual(h["prediction"], "normal")

    def test_yanlis_onarim_onaylanmaz(self):
        egitim = sim.Training(7, "isinma")
        istek = {"packId": sim.PACK_ID, "trainingId": self.oturum}
        with contextlib.redirect_stdout(io.StringIO()):
            egitim.process(sim.START_TOPIC, istek)
            egitim.process(sim.REPAIR_TOPIC, dict(istek, cellId=6))
            egitim.process(sim.REPAIR_TOPIC, dict(istek, cellId=7, trainingId="b" * 32))
            self.assertFalse(egitim.confirmed)
            egitim.process(sim.REPAIR_TOPIC, dict(istek, cellId=7))
            self.assertTrue(egitim.confirmed)

    def test_serbest_gosterim(self):
        for sira, adet in [(0, 0), (10, 1), (20, 0)]:
            p = sim.create_payload(sira)
            self.assertNotIn("trainingId", p)
            self.assertEqual(sum(c["prediction"] != "normal" for c in p["cells"]), adet)

    def test_gecersiz_olcum(self):
        with self.assertRaises(ValueError):
            tahmin(float("nan"), 30)


if __name__ == "__main__":
    unittest.main(verbosity=2)
