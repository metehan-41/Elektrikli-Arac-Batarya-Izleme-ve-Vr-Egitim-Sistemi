using System;
using UnityEngine;

public class OrnekTelemetriGonderici : MonoBehaviour
{
    [SerializeField] private BataryaDurumPaneli durumPaneli;
    private void Start()
    {
        BataryaPaketiGorunumu bataryaGorunumu =
            GetComponent<BataryaPaketiGorunumu>();

        if (bataryaGorunumu == null)
        {
            Debug.LogError("Batarya görünümü bu nesnede bulunamadı.");
            return;
        }

        HucreTelemetri[] hucreler = new HucreTelemetri[12];

        // Önce 12 hücrenin tamamına normal değerler veriyoruz.
        for (int i = 0; i < hucreler.Length; i++)
        {
            hucreler[i] = new HucreTelemetri
            {
                id = i,
                voltageV = 3.65f,
                temperatureC = 28f
            };
        }

        // İki hücreye örnek arıza değeri veriyoruz.
        hucreler[2].temperatureC = 80f; // Aşırı sıcaklık
        hucreler[7].voltageV = 2.5f;    // Düşük gerilim

        BataryaTelemetri veri = new BataryaTelemetri
        {
            packId = "pack-01",
            timestampUtc = DateTime.UtcNow.ToString("O"),
            cells = hucreler
        };

        bataryaGorunumu.TelemetriyiUygula(veri);
        if (durumPaneli != null)
        {
            durumPaneli.TelemetriyiGoster(veri);
        }
        else
        {
            Debug.LogWarning("Batarya durum paneli OrnekTelemetriGonderici'ye atanmamış.");
        }
    }
}