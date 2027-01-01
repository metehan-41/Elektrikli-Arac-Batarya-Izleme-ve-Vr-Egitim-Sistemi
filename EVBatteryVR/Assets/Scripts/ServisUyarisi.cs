using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Aktarım düğmesine çalışma anında eklenir. Kilitli Button tıklamayı
// çalıştırmaz, fakat kullanıcı basmayı denediğinde nedenini gösterebiliriz.
[DisallowMultipleComponent]
public sealed class ServisUyarisi : MonoBehaviour, IPointerDownHandler
{
    internal System.Action AktarimaBasildi;
    private Canvas kutu;
    private TMP_Text aciklama;
    private float bitis;
    private ServisGorevi gorev;

    public void OnPointerDown(PointerEventData veri)
    {
        if (veri.button == PointerEventData.InputButton.Left)
            AktarimaBasildi?.Invoke();
    }

    internal void Goster(ServisGorevi adim, string mesaj, TMP_FontAsset font)
    {
        if (!isActiveAndEnabled || adim == ServisGorevi.Bitti || string.IsNullOrEmpty(mesaj)) return;
        var kamera = Camera.main;
        if (!kamera) return;
        if (!kutu) Olustur(font);
        if (kutu.transform.parent != kamera.transform)
        {
            kutu.transform.SetParent(kamera.transform, false);
            kutu.worldCamera = kamera;
            float uzaklik = Mathf.Max(.55f, kamera.nearClipPlane + .05f);
            kutu.transform.localScale = Vector3.one * (.001f * uzaklik);
            kutu.transform.localPosition = new Vector3(0, .14f * uzaklik, uzaklik);
            kutu.transform.localRotation = Quaternion.identity;
        }
        gorev = adim;
        aciklama.text = mesaj;
        bitis = Time.unscaledTime + 2f;
        kutu.gameObject.SetActive(true);
    }

    internal void Guncelle(ServisGorevi adim)
    {
        if (kutu && kutu.gameObject.activeSelf && (adim != gorev || Time.unscaledTime >= bitis))
            Kapat();
    }

    internal void Kapat()
    {
        if (kutu && kutu.gameObject.activeSelf) kutu.gameObject.SetActive(false);
    }

    // İki göz için aynı dünya alanı panelini kullan. Raycaster eklenmez,
    // kutu kumanda ve tornavida etkileşimlerinin önüne geçmez.
    private void Olustur(TMP_FontAsset font)
    {
        var kok = new GameObject("Servis_Uyarisi", typeof(RectTransform));
        kok.SetActive(false);
        kutu = kok.AddComponent<Canvas>();
        kutu.renderMode = RenderMode.WorldSpace;
        kutu.sortingOrder = 200;
        ((RectTransform)kok.transform).sizeDelta = new Vector2(660, 122);
        var zemin = kok.AddComponent<Image>();
        zemin.color = new Color32(11, 26, 38, 245);
        zemin.raycastTarget = false;
        var vurgu = new Color32(255, 184, 67, 255);
        var cizgi = Alan("Vurgu", -326, 0, 8, 122).AddComponent<Image>();
        cizgi.color = vurgu;
        cizgi.raycastTarget = false;
        var baslik = Alan("Baslik", 4, 35, 620, 32).AddComponent<TextMeshProUGUI>();
        if (font) baslik.font = font;
        baslik.raycastTarget = false;
        baslik.alignment = TextAlignmentOptions.Center;
        baslik.fontStyle = FontStyles.Bold;
        baslik.fontSize = 23;
        baslik.color = vurgu;
        baslik.text = "HATALI ADIM";
        aciklama = Alan("Aciklama", 4, -16, 614, 73).AddComponent<TextMeshProUGUI>();
        if (font) aciklama.font = font;
        aciklama.raycastTarget = false;
        aciklama.alignment = TextAlignmentOptions.Center;
        aciklama.color = Color.white;
        aciklama.enableAutoSizing = true;
        aciklama.fontSizeMin = 19;
        aciklama.fontSizeMax = 29;

        GameObject Alan(string ad, float x, float y, float en, float boy)
        {
            var alan = new GameObject(ad, typeof(RectTransform));
            var rect = (RectTransform)alan.transform;
            rect.SetParent(kok.transform, false);
            rect.sizeDelta = new Vector2(en, boy);
            rect.anchoredPosition = new Vector2(x, y);
            return alan;
        }
    }

    private void OnDisable() => Kapat();

    private void OnDestroy()
    {
        if (kutu) Destroy(kutu.gameObject);
    }
}
