using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Düzen, malzemeler ve düğme olayı sahnede saklanır.
// Oyun sırasında yalnızca duruma bağlı görünürlük, yazı ve hizalama güncellenir.
[DisallowMultipleComponent]
public sealed class ServisGorseli : MonoBehaviour
{
    [Header("Lift kumandası")]
    public Button aktar;
    public TMP_Text butonMetni;
    public TMP_Text baslik;
    public TMP_Text aciklama;
    [Tooltip("Başlangıç yazısı düğmenin TMP bileşeninden alınır.")]
    public string geriTakMetni = "ARACA TAK";
    public string takildiMetni = "TAKILDI";
    public string tabladaBasligi = "PAKET TABLADA";
    public string bittiBasligi = "MONTAJ TAMAM";

    [Header("Bakım istasyonu")]
    public Transform tezgah;
    public Transform kapakStandi;
    public Transform arizaliAlani;
    public HucreYuvasi yedek;
    public Transform yonerge;
    public TMP_Text tezgahMetni;
    public bool yonergeKamerayaBaksin = true;

    [Header("Hizalama işaretleri")]
    public Renderer hedef;
    public Renderer yuvaIsareti;
    public Color yaklasmaRengi = new Color(.04f, .83f, 1f, .37f);
    public Color hazirRenk = new Color(.1f, 1f, .24f, .55f);

    private string ilkDugme, ilkBaslik;
    private Transform kamera;
    private Transform yuva;
    private Vector3 yerelFark;
    private static MaterialPropertyBlock blok;

    public bool Dogrula(BataryaServisAkisi akis, out string hata)
    {
        hata = "Servis_Istasyonu üzerinde lift düğmesi veya bilgi paneli eksik.";
        if (!aktar || !butonMetni || !baslik || !aciklama || !aktar.image ||
            !aktar.enabled || !aktar.gameObject.activeInHierarchy) return false;
        hata = "Aktarım düğmesinin On Click alanında BataryaServisAkisi.Aktar bir kez bağlı olmalı.";
        int baglanti = 0;
        for (int i = 0; i < aktar.onClick.GetPersistentEventCount(); i++)
            if (aktar.onClick.GetPersistentTarget(i) == akis &&
                aktar.onClick.GetPersistentMethodName(i) == nameof(BataryaServisAkisi.Aktar) &&
                aktar.onClick.GetPersistentListenerState(i) != UnityEngine.Events.UnityEventCallState.Off)
                baglanti++;
        if (baglanti != 1) return false;

        hata = "Bakım tezgâhının kapak, arızalı bölüm veya yedek hücre bağlantısı eksik.";
        if (!tezgah || !kapakStandi || !arizaliAlani || !yedek ||
            !yedek.enabled || !yedek.GetComponent<Rigidbody>() ||
            !yedek.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>() ||
            !yedek.GetComponent<Collider>() || !yedek.GetComponent<XRGrabRenkGeribildirimi>() ||
            !yedek.transform.IsChildOf(tezgah) || !kapakStandi.IsChildOf(tezgah) ||
            !arizaliAlani.IsChildOf(tezgah)) return false;

        hata = "Servis istasyonu, yönerge veya hologram bağlantıları eksik.";
        if (!enabled || !gameObject.activeInHierarchy || !transform.parent || !yonerge ||
            !tezgahMetni || !hedef || !yuvaIsareti || !hedef.sharedMaterial ||
            !yuvaIsareti.sharedMaterial || !tezgah.IsChildOf(transform) ||
            !yonerge.IsChildOf(transform) || yonerge == transform || tezgah == transform) return false;
        hata = null;
        return true;
    }

    public void Hazirla(Transform tablaYuvasi)
    {
        yuva = tablaYuvasi;
        // Ölçekli platforma bağlamadan, kullanıcının düzenlediği yerel farkı koru.
        yerelFark = transform.localPosition - transform.parent.InverseTransformPoint(yuva.position);
        ilkDugme = butonMetni.text;
        ilkBaslik = baslik.text;
        aktar.interactable = false;
        hedef.enabled = false;
        yonerge.gameObject.SetActive(false);
    }

    public void PlatformuIzle()
    {
        var yer = transform.parent.InverseTransformPoint(yuva.position) + yerelFark;
        if (transform.localPosition != yer) transform.localPosition = yer;
    }

    public static void Renk(Renderer r, Color renk)
    {
        if (blok == null) blok = new MaterialPropertyBlock();
        // XR tutma vurgusuyla aynı malzeme dizinini kullan.
        r.GetPropertyBlock(blok, 0);
        blok.SetColor("_Color", renk);
        blok.SetColor("_BaseColor", renk);
        r.SetPropertyBlock(blok, 0);
    }

    public void Goster(bool tablada, bool bitti, string mesaj, bool hazir, bool bakim,
        string adimBasligi = null, string adimDugmesi = null)
    {
        string durum = adimBasligi ?? (bitti ? bittiBasligi : tablada ? tabladaBasligi : ilkBaslik);
        string islem = adimDugmesi ?? (bitti ? takildiMetni : tablada ? geriTakMetni : ilkDugme);
        if (baslik.text != durum) baslik.text = durum;
        if (aciklama.text != mesaj) aciklama.text = mesaj;
        if (butonMetni.text != islem) butonMetni.text = islem;
        if (aktar.interactable != hazir) aktar.interactable = hazir;
        if (yonerge.gameObject.activeSelf != bakim) yonerge.gameObject.SetActive(bakim);
        if (!bakim) return;
        if (tezgahMetni.text != mesaj) tezgahMetni.text = mesaj;
        if (!yonergeKamerayaBaksin) return;
        if (!kamera && Camera.main) kamera = Camera.main.transform;
        if (!kamera) return;
        Vector3 bakis = yonerge.position - kamera.position;
        if (bakis.sqrMagnitude > .001f)
            yonerge.rotation = Quaternion.LookRotation(bakis, Vector3.up);
    }

    public void Hizalama(Vector3 merkez, bool goster, bool yakin)
    {
        hedef.enabled = goster;
        if (!goster) return;
        hedef.transform.position = merkez;
        Renk(hedef, yakin ? hazirRenk : yaklasmaRengi);
    }
}
