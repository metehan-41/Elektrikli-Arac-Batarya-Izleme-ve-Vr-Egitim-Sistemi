using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class BataryaDurumPaneli : MonoBehaviour
{
    [SerializeField] private TMP_Text durumMetni;
    public bool SonOlcumNormal { get; private set; }

    // Onarım kilidi için mevcut simülasyon sınırlarını koru.
    // Arıza türünü ve hedef hücreyi bu sınırlar belirlemez.
    [Header("Onarım onayı için ölçüm kontrolü")]
    [SerializeField, Min(0f)] private float sicaklikUyari = 45f;
    [SerializeField, Min(0f)] private float dusukGerilimUyari = 3.5f;
    [SerializeField, Min(0f)] private float yuksekGerilimUyari = 4.1f;
    [SerializeField, Min(0f)] private float gerilimDengesizligiUyari = 0.20f;

    public void TelemetriyiGoster(BataryaTelemetri veri)
    {
        SonOlcumNormal = false;
        if (!durumMetni || veri?.cells == null || veri.cells.Length != 12)
        {
            Debug.LogWarning("Panel veya batarya verisi eksik.");
            return;
        }
        if (veri.diagnosticModel != "batarya-rf-v1")
        {
            durumMetni.text = "Random Forest ölçümü bekleniyor.";
            return;
        }

        float toplam = 0f, alt = float.MaxValue, ust = float.MinValue;
        bool tutarli = true;
        var bulgular = new List<string>();
        foreach (var h in veri.cells)
        {
            if (h == null || !h.TahminGecerli)
            {
                durumMetni.text = "Eksik model sonucu. Ölçüm bekleniyor.";
                return;
            }
            toplam += h.temperatureC;
            if (h.voltageV < alt) alt = h.voltageV;
            if (h.voltageV > ust) ust = h.voltageV;
            if (h.ArizaVar) bulgular.Add($"Hücre {h.id:00} - {h.TeshisAdi}");
            tutarli &= h.temperatureC < sicaklikUyari && h.voltageV >= dusukGerilimUyari &&
                       h.voltageV <= yuksekGerilimUyari;
        }

        float fark = ust - alt;
        bool ariza = bulgular.Count > 0;
        SonOlcumNormal = !ariza && tutarli && fark < gerilimDengesizligiUyari;
        string durum = ariza ? "KRİTİK" : SonOlcumNormal ? "NORMAL" : "UYARI";
        string bulgu = ariza ? string.Join("\n", bulgular) :
            SonOlcumNormal ? "12 hücre normal." : "Ölçümler senaryo sınırları dışında.";
        string oneri = ariza ? "İşaretli hücreyi incele." :
            SonOlcumNormal ? "Ölçümler uygun." : "Montaj için yeni ölçüm bekle.";

        durumMetni.text =
            $"BATARYA DURUMU\n" +
            $"Paket: {veri.packId}\n" +
            $"Hücre sayısı: {veri.cells.Length}\n" +
            $"Ortalama sıcaklık: {toplam / veri.cells.Length:F1} °C\n" +
            $"En düşük gerilim: {alt:F2} V\n" +
            $"En yüksek gerilim: {ust:F2} V\n" +
            $"Gerilim farkı: {fark:F2} V\n" +
            $"Akıllı teşhis: {durum}\n" +
            $"Bulgular: {bulgu}\n" +
            $"Öneri: {oneri}";
    }
}
