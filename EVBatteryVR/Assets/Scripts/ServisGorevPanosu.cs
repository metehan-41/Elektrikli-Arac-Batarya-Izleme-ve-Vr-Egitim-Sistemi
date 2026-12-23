using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Sadece okur. Hareket, erişim ve MQTT kararları mevcut servis akışında kalır.
[DisallowMultipleComponent]
[DefaultExecutionOrder(150)]
public sealed class ServisGorevPanosu : MonoBehaviour
{
    public const int GorevSayisi = 10;

    [Header("Lift paneli")]
    public BataryaServisAkisi akis;
    public TMP_Text baslik;
    public TMP_Text oran;
    public TMP_Text ozet;
    public RectTransform dolgu;
    public TMP_Text[] gorevler;
    public TMP_Text[] numaralar;
    public Image[] satirlar;

    [Header("Tabla üzerindeki ilerleme")]
    public TMP_Text tablaDurumu;
    public TMP_Text tablaOrani;

    [Header("Durum renkleri")]
    public Color vurgu = new Color32(86, 233, 198, 255);
    public Color normal = new Color32(193, 209, 222, 255);
    public Color aktifZemin = new Color32(23, 72, 79, 255);
    public Color zemin = new Color32(15, 31, 45, 255);

    private int sonDeger = -1;

    public bool BaglantilarTam()
    {
        if (!akis || !baslik || !oran || !ozet || !dolgu || !tablaDurumu || !tablaOrani ||
            gorevler == null || numaralar == null || satirlar == null ||
            gorevler.Length != GorevSayisi || numaralar.Length != GorevSayisi ||
            satirlar.Length != GorevSayisi) return false;
        for (int i = 0; i < GorevSayisi; i++)
            if (!numaralar[i] || !gorevler[i] || !satirlar[i]) return false;
        return true;
    }

    private void OnEnable()
    {
        sonDeger = -1;
    }

    private void Start()
    {
        if (BaglantilarTam()) return;
        Debug.LogError("Görev panosunda eksik bağlantı var. Tools > EVBatteryVR > Görev Takibini Kur menüsünden kontrol et.", this);
        enabled = false;
    }

    private void LateUpdate()
    {
        if (!akis || !akis.isActiveAndEnabled) return;
        int sayi = akis.TamamlananGorevSayisi;
        if (sayi != sonDeger) Goster(sayi);
    }

    // Kurulumda da aynı görünümü kullanarak ilk görevi düzenleme modunda göster.
    public void Goster(int sayi)
    {
        sayi = Mathf.Clamp(sayi, 0, GorevSayisi);
        sonDeger = sayi;
        bool bitti = sayi == GorevSayisi;
        baslik.text = bitti ? "Eğitim tamamlandı" : "Servis eğitimi";
        ozet.text = $"{sayi} / {GorevSayisi} görev tamamlandı";
        oran.text = $"%{100 * sayi / GorevSayisi}";
        dolgu.anchorMax = new Vector2((float)sayi / GorevSayisi, 1f);
        tablaOrani.text = oran.text;
        tablaDurumu.text = bitti ? "Eğitim tamamlandı" :
            $"Görev {sayi + 1:00} / {GorevSayisi}    {gorevler[sayi].text}";

        for (int i = 0; i < GorevSayisi; i++)
        {
            bool tamam = i < sayi;
            bool sirada = i == sayi;
            satirlar[i].color = sirada ? aktifZemin : zemin;
            numaralar[i].text = tamam ? "Bitti" : (i + 1).ToString("00");
            numaralar[i].color = tamam || sirada ? vurgu : normal;
            gorevler[i].color = tamam ? vurgu : sirada ? Color.white : normal;
            gorevler[i].fontStyle = sirada ? FontStyles.Bold : FontStyles.Normal;
        }
    }
}
