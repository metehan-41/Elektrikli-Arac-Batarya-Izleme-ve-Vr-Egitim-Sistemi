using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Sadece okur. Hareket, erişim ve MQTT kararları mevcut servis akışında kalır.
[DisallowMultipleComponent]
[DefaultExecutionOrder(150)]
public sealed class ServisGorevPanosu : MonoBehaviour
{
    public const int GorevSayisi = (int)ServisGorevi.Bitti;
    private const int EskiSatirSayisi = 10;

    internal static string Ad(ServisGorevi gorev) => gorev switch
    {
        ServisGorevi.AraciKaldir    => "Aracı servis konumuna kaldır",
        ServisGorevi.TablayiYukselt => "Tablayı hizala ve yükselt",
        ServisGorevi.AltSok         => "Alt vidaları sök",
        ServisGorevi.TablayaAktar   => "Paketi tablaya aktar",
        ServisGorevi.AlanaTasi      => "Paketi çalışma alanına taşı",
        ServisGorevi.UstSok         => "Kapak vidalarını sök",
        ServisGorevi.KapagiParkEt   => "Kapağı standa bırak",
        ServisGorevi.ArizaliyiAyir  => "Arızalı hücreyi bölmeye koy",
        ServisGorevi.YedegiTak      => "Yedeği tak ve onayı bekle",
        ServisGorevi.KapagiKapat    => "Kapağı kapat",
        ServisGorevi.UstTak         => "Kapak vidalarını sık",
        ServisGorevi.AracaTak       => "Paketi araca geri tak",
        ServisGorevi.AltTak         => "Alt vidaları sık",
        ServisGorevi.AraciIndir     => "Tablayı park et ve aracı indir",
        _ => "Eğitim tamamlandı"
    };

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
    private string sonVida;
    public int Toplam => akis.GorevSirasi.Length - 1; // Bitti, ayrıca sayılmaz.

    public bool BaglantilarTam()
    {
        if (!akis || !baslik || !oran || !ozet || !dolgu || !tablaDurumu || !tablaOrani ||
            gorevler == null || numaralar == null || satirlar == null ||
            (satirlar.Length != EskiSatirSayisi && satirlar.Length != GorevSayisi) ||
            gorevler.Length != satirlar.Length || numaralar.Length != satirlar.Length) return false;
        for (int i = 0; i < satirlar.Length; i++)
            if (!numaralar[i] || !gorevler[i] || !satirlar[i]) return false;
        return true;
    }

    // Kaydedilmiş on satırı ve bağlı iki paneli koru. Sadece eksik satırları kopyala.
    private bool SatirlariTamamla()
    {
        if (satirlar.Length >= Toplam) return true;
        var kaynak = satirlar[satirlar.Length - 1];
        string durumAdi = numaralar[numaralar.Length - 1].name;
        string baslikAdi = gorevler[gorevler.Length - 1].name;
        if (kaynak.transform.Find(durumAdi) != numaralar[numaralar.Length - 1].transform ||
            kaynak.transform.Find(baslikAdi) != gorevler[gorevler.Length - 1].transform) return false;

        int eski = satirlar.Length;
        System.Array.Resize(ref satirlar, GorevSayisi);
        System.Array.Resize(ref numaralar, GorevSayisi);
        System.Array.Resize(ref gorevler, GorevSayisi);
        for (int i = eski; i < GorevSayisi; i++)
        {
            var yeni = Instantiate(kaynak, kaynak.transform.parent, false);
            yeni.gameObject.name = $"Gorev_{i + 1:00}";
#if UNITY_EDITOR
            if (!Application.isPlaying)
                UnityEditor.Undo.RegisterCreatedObjectUndo(yeni.gameObject, "Vida görevlerini ekle");
#endif
            satirlar[i] = yeni;
            numaralar[i] = yeni.transform.Find(durumAdi).GetComponent<TMP_Text>();
            gorevler[i] = yeni.transform.Find(baslikAdi).GetComponent<TMP_Text>();
        }
        return true;
    }

    public bool Hazirla()
    {
        if (!BaglantilarTam() || !SatirlariTamamla()) return false;
        // 496 x 652 panonun başlığı ve ilerleme çubuğu yerinde kalır.
        bool tam = Toplam == GorevSayisi;
        for (int i = 0; i < satirlar.Length; i++)
        {
            satirlar[i].gameObject.SetActive(i < Toplam);
            if (i >= Toplam) continue;
            var r = satirlar[i].rectTransform;
            r.anchoredPosition = new Vector2(0, tam ? 171f - 36f * i : 164f - 50f * i);
            r.sizeDelta = new Vector2(460, tam ? 32 : 46);
            numaralar[i].rectTransform.sizeDelta = new Vector2(68, tam ? 32 : 39);
            gorevler[i].rectTransform.sizeDelta = new Vector2(366, tam ? 32 : 40);
            gorevler[i].fontSizeMax = tam ? 22 : 23;
        }
        Goster(0);
        return true;
    }

    private void OnEnable() => sonDeger = -1;

    private void Start()
    {
        if (Hazirla()) return;
        Debug.LogError("Görev panosunun satırlarını ve servis bağlantılarını kontrol et.", this);
        enabled = false;
    }

    private void LateUpdate()
    {
        if (!akis || !akis.isActiveAndEnabled) return;
        int sayi = akis.TamamlananGorevSayisi;
        if (sayi != sonDeger || sonVida != akis.VidaSayaci) Goster(sayi);
    }

    public void Goster(int sayi)
    {
        int toplam = Toplam;
        sayi = Mathf.Clamp(sayi, 0, toplam);
        sonDeger = sayi;
        sonVida = akis.VidaSayaci;
        bool bitti = sayi == toplam;
        baslik.text = bitti ? "Eğitim tamamlandı" : "Servis eğitimi";
        ozet.text = $"{sayi} / {toplam} görev tamamlandı";
        oran.text = $"%{100 * sayi / toplam}";
        dolgu.anchorMax = new Vector2((float)sayi / toplam, 1f);
        tablaOrani.text = oran.text;
        for (int i = 0; i < toplam; i++)
        {
            var gorev = akis.GorevSirasi[i];
            bool tamam = i < sayi, sirada = i == sayi;
            var metin = Ad(gorev);
            if (BataryaServisAkisi.VidaGorevi(gorev))
            {
                if (tamam) metin += "    4/4";
                else if (sirada && !string.IsNullOrEmpty(sonVida))
                    metin += "    " + sonVida.Substring(sonVida.LastIndexOf(' ') + 1);
            }
            satirlar[i].color = sirada ? aktifZemin : zemin;
            numaralar[i].text = tamam ? "Bitti" : (i + 1).ToString("00");
            numaralar[i].color = tamam || sirada ? vurgu : normal;
            gorevler[i].text = metin;
            gorevler[i].color = tamam ? vurgu : sirada ? Color.white : normal;
            gorevler[i].fontStyle = sirada ? FontStyles.Bold : FontStyles.Normal;
        }
        tablaDurumu.text = bitti ? "Eğitim tamamlandı" :
            $"Görev {sayi + 1:00} / {toplam}    {gorevler[sayi].text}";
    }
}
