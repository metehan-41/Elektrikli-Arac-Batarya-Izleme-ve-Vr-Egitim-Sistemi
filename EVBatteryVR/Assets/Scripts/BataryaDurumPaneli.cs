using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class BataryaDurumPaneli : MonoBehaviour
{
    [SerializeField] private TMP_Text durumMetni;
    public bool SonOlcumNormal { get; private set; }

    [Header("Teşhis eşikleri - simülasyon değerleri")]
    [SerializeField, Min(0f)] private float sicaklikUyari = 45f;
    [SerializeField, Min(0f)] private float sicaklikKritik = 60f;

    [SerializeField, Min(0f)] private float dusukGerilimUyari = 3.5f;
    [SerializeField, Min(0f)] private float dusukGerilimKritik = 3.4f;

    [SerializeField, Min(0f)] private float yuksekGerilimUyari = 4.1f;
    [SerializeField, Min(0f)] private float yuksekGerilimKritik = 4.2f;

    [SerializeField, Min(0f)] private float gerilimDengesizligiUyari = 0.20f;
    [SerializeField, Min(0f)] private float gerilimDengesizligiKritik = 0.25f;

    public void TelemetriyiGoster(BataryaTelemetri veri)
    {
        SonOlcumNormal = false;
        if (durumMetni == null || veri == null ||
            veri.cells == null || veri.cells.Length == 0)
        {
            Debug.LogWarning("Panel veya batarya verisi eksik.");
            return;
        }

        float toplamSicaklik = 0f;
        float enDusukGerilim = float.MaxValue;
        float enYuksekGerilim = float.MinValue;
        int gecerliHucreSayisi = 0;

        bool uyariVar = false;
        bool kritikVar = false;

        List<string> sorunlar = new List<string>();
        List<string> oneriler = new List<string>();

        foreach (HucreTelemetri hucre in veri.cells)
        {
            if (hucre == null)
                continue;

            gecerliHucreSayisi++;
            toplamSicaklik += hucre.temperatureC;

            if (hucre.voltageV < enDusukGerilim)
                enDusukGerilim = hucre.voltageV;

            if (hucre.voltageV > enYuksekGerilim)
                enYuksekGerilim = hucre.voltageV;

            List<string> hucreSorunlari = new List<string>();
            bool hucreUyarili = false;
            bool hucreKritik = false;

            if (hucre.temperatureC >= sicaklikKritik)
            {
                hucreSorunlari.Add("kritik sıcaklık");
                hucreKritik = true;
                OneriEkle(oneriler, "Sıcaklık yüksek olan hücreyi incele.");
            }
            else if (hucre.temperatureC >= sicaklikUyari)
            {
                hucreSorunlari.Add("yüksek sıcaklık");
                hucreUyarili = true;
                OneriEkle(oneriler, "Hücre sıcaklığını yakından izle.");
            }

            if (hucre.voltageV <= dusukGerilimKritik)
            {
                hucreSorunlari.Add("kritik düşük gerilim");
                hucreKritik = true;
                OneriEkle(oneriler, "Düşük gerilimli hücreyi ve ölçümünü kontrol et.");
            }
            else if (hucre.voltageV < dusukGerilimUyari)
            {
                hucreSorunlari.Add("düşük gerilim");
                hucreUyarili = true;
                OneriEkle(oneriler, "Düşük gerilimli hücreyi izle.");
            }

            if (hucre.voltageV >= yuksekGerilimKritik)
            {
                hucreSorunlari.Add("kritik yüksek gerilim");
                hucreKritik = true;
                OneriEkle(oneriler, "Yüksek gerilimli hücreyi ve ölçümünü kontrol et.");
            }
            else if (hucre.voltageV > yuksekGerilimUyari)
            {
                hucreSorunlari.Add("yüksek gerilim");
                hucreUyarili = true;
                OneriEkle(oneriler, "Hücre gerilimini yakından izle.");
            }

            if (hucreKritik)
                kritikVar = true;
            else if (hucreUyarili)
                uyariVar = true;

            if (hucreSorunlari.Count > 0)
            {
                sorunlar.Add(
                    $"Hücre {hucre.id}: {string.Join(", ", hucreSorunlari)}"
                );
            }
        }

        if (gecerliHucreSayisi == 0)
        {
            Debug.LogWarning("Telemetride geçerli hücre bulunamadı.");
            return;
        }

        float ortalamaSicaklik = toplamSicaklik / gecerliHucreSayisi;
        float gerilimFarki = enYuksekGerilim - enDusukGerilim;

        if (gerilimFarki >= gerilimDengesizligiKritik)
        {
            kritikVar = true;
            sorunlar.Add($"Hücreler arası gerilim farkı kritik: {gerilimFarki:F2} V");
            OneriEkle(oneriler, "Hücre gerilim dengesini incele.");
        }
        else if (gerilimFarki >= gerilimDengesizligiUyari)
        {
            uyariVar = true;
            sorunlar.Add($"Hücreler arası gerilim farkı yüksek: {gerilimFarki:F2} V");
            OneriEkle(oneriler, "Hücre gerilim dengesini izle.");
        }

        SonOlcumNormal = gecerliHucreSayisi == 12 && !kritikVar && !uyariVar;
        string genelDurum = kritikVar
            ? "KRİTİK"
            : uyariVar
                ? "UYARI"
                : "NORMAL";

        string sorunMetni = sorunlar.Count == 0
            ? "Anomali saptanmadı."
            : string.Join("\n", sorunlar);

        string onerilerMetni = oneriler.Count == 0
            ? "Mevcut veriler normal aralıkta."
            : string.Join("\n", oneriler);

        durumMetni.text =
            $"BATARYA DURUMU\n" +
            $"Paket: {veri.packId}\n" +
            $"Hücre sayısı: {gecerliHucreSayisi}\n" +
            $"Ortalama sıcaklık: {ortalamaSicaklik:F1} °C\n" +
            $"En düşük gerilim: {enDusukGerilim:F2} V\n" +
            $"En yüksek gerilim: {enYuksekGerilim:F2} V\n" +
            $"Gerilim farkı: {gerilimFarki:F2} V\n" +
            $"Akıllı teşhis: {genelDurum}\n" +
            $"Bulgular: {sorunMetni}\n" +
            $"Öneri: {onerilerMetni}";
    }

    private void OneriEkle(List<string> oneriler, string yeniOneri)
    {
        if (!oneriler.Contains(yeniOneri))
            oneriler.Add(yeniOneri);
    }
}
