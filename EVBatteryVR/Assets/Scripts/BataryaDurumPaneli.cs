using TMPro;
using UnityEngine;

public class BataryaDurumPaneli : MonoBehaviour
{
    [SerializeField] private TMP_Text durumMetni;

    public void TelemetriyiGoster(BataryaTelemetri veri)
    {
        if (durumMetni == null || veri == null ||
            veri.cells == null || veri.cells.Length == 0)
        {
            Debug.LogWarning("Panel veya batarya verisi eksik.");
            return;
        }

        float toplamSicaklik = 0f;
        float enDusukGerilim = float.MaxValue;
        int uyariliHucreSayisi = 0;
        string uyariliHucreler = "";

        foreach (HucreTelemetri hucre in veri.cells)
        {
            if (hucre == null)
                continue;

            toplamSicaklik += hucre.temperatureC;

            if (hucre.voltageV < enDusukGerilim)
                enDusukGerilim = hucre.voltageV;

            // Örnek uyarı eşikleri: sıcaklık >= 60 °C veya gerilim < 3.0 V
            if (hucre.temperatureC >= 60f || hucre.voltageV < 3.0f)
            {
                uyariliHucreSayisi++;

                string neden = "";

                if (hucre.temperatureC >= 60f)
                    neden = "yüksek sıcaklık";

                if (hucre.voltageV < 3.0f)
                {
                    if (neden.Length > 0)
                        neden += " ve ";

                    neden += "düşük gerilim";
                }

                if (uyariliHucreler.Length > 0)
                    uyariliHucreler += ", ";

                uyariliHucreler += $"Hücre {hucre.id}: {neden}";
            }
        }

        float ortalamaSicaklik =
            toplamSicaklik / veri.cells.Length;

        if (uyariliHucreSayisi == 0)
            uyariliHucreler = "Yok";

        string genelDurum = uyariliHucreSayisi > 0
            ? "ARIZA ALGILANDI"
            : "NORMAL";

        durumMetni.text =
            $"BATARYA DURUMU\n" +
            $"Paket: {veri.packId}\n" +
            $"Hücre sayısı: {veri.cells.Length}\n" +
            $"Ortalama sıcaklık: {ortalamaSicaklik:F1} °C\n" +
            $"En düşük gerilim: {enDusukGerilim:F2} V\n" +
            $"Uyarılı hücre sayısı: {uyariliHucreSayisi}\n" +
            $"Uyarılı hücreler: {uyariliHucreler}\n" +
            $"Genel durum: {genelDurum}";
    }
}