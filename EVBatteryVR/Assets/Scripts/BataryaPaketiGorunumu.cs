using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class BataryaPaketiGorunumu : MonoBehaviour
{
    public const int HucreSayisi = 12;
    private const int SutunSayisi = 4;

    [Header("Hücre yerleşimi • ölçüler ilk kurulum içindir")]
    [SerializeField] private Transform hucreYerlestirmeNoktasi;
    [SerializeField] private Vector3 hucreOlcegi = new Vector3(0.30f, 0.14f, 0.30f);
    [SerializeField] private float xAraligi = 0.34f;
    [SerializeField] private float zAraligi = 0.36f;

    [Tooltip("Dizinin sırası telemetrideki hücre kimliğidir. Hücreleri sahnede taşıyabilirsin.")]
    [SerializeField] private HucreYuvasi[] sahneHucreleri = new HucreYuvasi[HucreSayisi];

    [Header("Yalnızca çevrimdışı örnek sahnesinin renkleri")]
    [SerializeField] private float uyariSicakligi = 45f;
    [SerializeField] private float kritikSicaklik = 60f;
    [SerializeField] private float dusukGerilim = 3.5f;
    [SerializeField] private float kritikGerilim = 3.4f;

    private readonly Renderer[] hucreRenderlari = new Renderer[HucreSayisi];
    private readonly Collider[] hucreColliderlari = new Collider[HucreSayisi];
    private readonly XRGrabRenkGeribildirimi[] hucreRenkGeribildirimleri =
        new XRGrabRenkGeribildirimi[HucreSayisi];
    private readonly Rigidbody[] hucreRigidbodyleri =
        new Rigidbody[HucreSayisi];
    private readonly XRGrabInteractable[] hucreTutmaEtkilesimleri =
        new XRGrabInteractable[HucreSayisi];
    private readonly Vector3[] hucreYuvaKonumlari =
        new Vector3[HucreSayisi];
    private readonly Quaternion[] hucreYuvaRotasyonlari =
        new Quaternion[HucreSayisi];
    private readonly Vector3[] hucreYuvaOlcekleri = new Vector3[HucreSayisi];
    [SerializeField] private Color normalRenk = new Color(0.2f, 0.7f, 0.25f);
    [SerializeField] private Color uyariRenk = new Color(1f, 0.65f, 0.1f);
    [SerializeField] private Color kritikRenk = new Color(0.85f, 0.12f, 0.1f);

    public Transform HucreMerkezi => hucreYerlestirmeNoktasi;
    public Vector3 HucreOlcegi => hucreOlcegi;
    private bool tamirModuAktif;

    public bool TamirModuAktif => tamirModuAktif;

    public bool HucrelerHazir { get; private set; }

    public Vector3 IlkYuvaKonumu(int id) => new Vector3(
        (id / SutunSayisi - 1f) * xAraligi, 0f, (id % SutunSayisi - 1.5f) * zAraligi);

    public bool HucreleriDogrula(out string hata)
    {
        hata = "12 hücre ve Hucre_YerlestirmeNoktasi bağlantıları gerekli.";
        if (!hucreYerlestirmeNoktasi || sahneHucreleri == null ||
            sahneHucreleri.Length != HucreSayisi) return false;

        for (int i = 0; i < HucreSayisi; i++)
        {
            var h = sahneHucreleri[i];
            hata = $"Hücre {i} bağlantısını, ebeveynini ve XR bileşenlerini kontrol et.";
            if (!h || !h.enabled || !h.gameObject.activeInHierarchy ||
                h.transform.parent != hucreYerlestirmeNoktasi ||
                !h.GetComponent<Rigidbody>() || !h.GetComponent<XRGrabInteractable>() ||
                !h.GetComponent<Renderer>() || !h.GetComponent<Collider>() ||
                !h.GetComponent<XRGrabRenkGeribildirimi>()) return false;
            for (int j = 0; j < i; j++)
            {
                if (sahneHucreleri[j] != h) continue;
                hata = $"Hücre {i} ve {j} aynı nesneye bağlı.";
                return false;
            }
        }
        hata = null;
        return true;
    }

    private void Awake()
    {
        if (!HucreleriDogrula(out var hata))
        {
            Debug.LogError(hata + " Tools > EVBatteryVR > Servis Sahnesini Kalıcı Kur", this);
            return;
        }
        for (int i = 0; i < HucreSayisi; i++)
        {
            // Hücrenin adı veya Hierarchy sırası kimliğini değiştirmez.
            var h = sahneHucreleri[i];
            hucreYuvaKonumlari[i] = h.transform.localPosition;
            hucreYuvaRotasyonlari[i] = h.transform.localRotation;
            hucreYuvaOlcekleri[i] = h.transform.localScale;
            Kaydet(i, h);
        }
        HucreCarpismalariniEngelle();
        TamirModunuAyarla(false);
        HucrelerHazir = true;
    }

    private void Kaydet(int id, HucreYuvasi hucre)
    {
        hucreRigidbodyleri[id] = hucre.GetComponent<Rigidbody>();
        hucreTutmaEtkilesimleri[id] = hucre.GetComponent<XRGrabInteractable>();
        hucreRenderlari[id] = hucre.GetComponent<Renderer>();
        hucreRenkGeribildirimleri[id] = hucre.GetComponent<XRGrabRenkGeribildirimi>();
        hucreColliderlari[id] = hucre.GetComponent<Collider>();
    }

    public HucreYuvasi Yuvadaki(int id) =>
        hucreTutmaEtkilesimleri[id].GetComponent<HucreYuvasi>();

    public Quaternion YuvaRotasyonu(int id) => hucreYerlestirmeNoktasi.rotation * hucreYuvaRotasyonlari[id];

    public Vector3 YuvaKonumu(int id) =>
        hucreYerlestirmeNoktasi.TransformPoint(hucreYuvaKonumlari[id]);

    // Eski hücre sehpadadır. Sonraki telemetri aynı kimlikle yeni parçayı boyar.
    public void YedegiYuvayaTak(int id, HucreYuvasi yedek)
    {
        yedek.YuvayiDegistir(hucreYerlestirmeNoktasi, hucreYuvaKonumlari[id], hucreYuvaRotasyonlari[id]);
        yedek.transform.localScale = hucreYuvaOlcekleri[id];
        yedek.name = $"Hucre_{id}";
        if (yedek.kimlikEtiketi) yedek.kimlikEtiketi.text = id.ToString("00");
        Kaydet(id, yedek);
        HucreCarpismalariniEngelle();
    }

    private void HucreCarpismalariniEngelle()
    {
        for (int i = 0; i < hucreColliderlari.Length; i++)
        {
            if (hucreColliderlari[i] == null)
                continue;

            for (int j = i + 1; j < hucreColliderlari.Length; j++)
            {
                if (hucreColliderlari[j] != null)
                    Physics.IgnoreCollision(hucreColliderlari[i], hucreColliderlari[j]);
            }
        }
    }


    /// Tamir modunda hücreleri tek tek tutmaya izin verir.
    /// Taşıma modunda hücreleri yuvalarına döndürüp fiziklerini sabitler.

    public void TamirModunuAyarla(bool aktif)
    {
        for (int i = 0; i < HucreSayisi; i++)
        {
            XRGrabInteractable tutmaEtkilesimi = hucreTutmaEtkilesimleri[i];
            Rigidbody hucreRigidbody = hucreRigidbodyleri[i];

            if (!aktif)
            {
                if (hucreYerlestirmeNoktasi != null && tutmaEtkilesimi != null)
                {
                    Transform hucreTransform = tutmaEtkilesimi.transform;
                    hucreTransform.SetParent(hucreYerlestirmeNoktasi, false);
                    hucreTransform.localPosition = hucreYuvaKonumlari[i];
                    hucreTransform.localRotation = hucreYuvaRotasyonlari[i];
                }
                if (hucreRigidbody != null)
                {
                    if (!hucreRigidbody.isKinematic)
                    {
                        hucreRigidbody.linearVelocity = Vector3.zero;
                        hucreRigidbody.angularVelocity = Vector3.zero;
                    }
                    hucreRigidbody.useGravity = false;
                    hucreRigidbody.isKinematic = true;
                }
            }

            if (tutmaEtkilesimi != null)
                tutmaEtkilesimi.enabled = aktif;
        }

        tamirModuAktif = aktif;
    }

    public void TelemetriyiUygula(BataryaTelemetri veri)
    {
        if (veri == null || veri.cells == null)
            return;

        foreach (HucreTelemetri hucre in veri.cells)
        {
            if (hucre == null || hucre.id < 0 || hucre.id >= HucreSayisi)
                continue;

            Renderer renderer = hucreRenderlari[hucre.id];
            if (renderer == null)
                continue;

            Color telemetriRengi = RengiBelirle(hucre);
            if (hucreRenkGeribildirimleri[hucre.id] != null)
                hucreRenkGeribildirimleri[hucre.id].TemelRengiAyarla(telemetriRengi);
            else
                renderer.material.color = telemetriRengi;
        }
    }

    // MQTT ölçümlerinin tamamı modelden geçer. Eski yerel örnek nesnesi tahmin taşımaz.
    public bool KritikMi(HucreTelemetri hucre) => hucre.TahminGecerli ? hucre.ArizaVar :
        hucre.temperatureC >= kritikSicaklik || hucre.voltageV <= kritikGerilim;

    private Color RengiBelirle(HucreTelemetri hucre)
    {
        if (KritikMi(hucre))
        {
            return kritikRenk;
        }

        if (hucre.TahminGecerli) return normalRenk;
        if (hucre.temperatureC >= uyariSicakligi ||
            hucre.voltageV < dusukGerilim)
        {
            return uyariRenk;
        }
        return normalRenk;
    }
}
