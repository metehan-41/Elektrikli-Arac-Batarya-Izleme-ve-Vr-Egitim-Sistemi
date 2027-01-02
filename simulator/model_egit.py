"""Eğitim ve ölçüm. Canlı gösterimde bu betiği çalıştırmak gerekmez."""
import json
import numpy as np
from sklearn.ensemble import RandomForestClassifier
from sklearn.metrics import accuracy_score, confusion_matrix, f1_score

if __package__:
    from .ariza_modeli import MODEL_YOLU, SINIFLAR, OZELLIKLER, SURUM, olasiliklar
else:
    from ariza_modeli import MODEL_YOLU, SINIFLAR, OZELLIKLER, SURUM, olasiliklar


def ornekler(adet, tohum):
    """Önce senaryoyu seç, sonra sensörleri üret. Her sınıf eşit sayıda."""
    rng = np.random.default_rng(tohum)
    y = np.repeat(np.arange(4), adet)
    dusuk = (y == 1) | (y == 3)
    sicak = (y == 2) | (y == 3)
    v = np.where(dusuk, rng.uniform(3.05, 3.40, len(y)), rng.uniform(3.55, 3.90, len(y)))
    t = np.where(sicak, rng.uniform(57, 76, len(y)), rng.uniform(17, 42, len(y)))
    # Sınırda örtüşen sentetik ölçümler. Bunlar fiziksel batarya verileri değildir.
    x = np.column_stack((v, t)) + rng.normal([0, 0], [0.05, 4.0], (len(y), 2))
    return x, y


def dugumu_kaydet(agac, i=0):
    if agac.children_left[i] == -1:
        dagilim = agac.value[i, 0]
        return {"pay": (dagilim / dagilim.sum()).tolist()}
    return [int(agac.feature[i]), float(agac.threshold[i]),
            dugumu_kaydet(agac, agac.children_left[i]),
            dugumu_kaydet(agac, agac.children_right[i])]


def main():
    x, y = ornekler(2000, 41)
    test_x, test_y = ornekler(500, 2027)
    orman = RandomForestClassifier(n_estimators=48, max_depth=6, min_samples_leaf=5,
                                   max_features="sqrt", random_state=41, n_jobs=1)
    orman.fit(x, y)
    assert orman.classes_.tolist() == list(range(len(SINIFLAR)))
    belge = dict(model=SURUM, siniflar=SINIFLAR, ozellikler=OZELLIKLER,
                 agaclar=[dugumu_kaydet(a.tree_) for a in orman.estimators_])
    metin = json.dumps(belge, separators=(",", ":"), allow_nan=False)
    agaclar = json.loads(metin)["agaclar"]
    tahminler = np.array([olasiliklar(v, t, agaclar) for v, t in test_x])
    np.testing.assert_allclose(tahminler, orman.predict_proba(test_x), atol=1e-12, rtol=0)
    sonuc = tahminler.argmax(axis=1)
    print("Sentetik eğitim:", len(x), "  Bağımsız sentetik test:", len(test_x))
    print("Doğruluk: %.4f   Makro F1: %.4f" %
          (accuracy_score(test_y, sonuc), f1_score(test_y, sonuc, average="macro")))
    print("Satır gerçek, sütun tahmin.", *SINIFLAR)
    print(confusion_matrix(test_y, sonuc))
    gecici = MODEL_YOLU.with_suffix(".json.tmp")
    gecici.write_text(metin + "\n", encoding="utf-8")
    gecici.replace(MODEL_YOLU)
    print("JSON ile scikit-learn tahminleri eşleşti.", MODEL_YOLU.name)


if __name__ == "__main__":
    main()
