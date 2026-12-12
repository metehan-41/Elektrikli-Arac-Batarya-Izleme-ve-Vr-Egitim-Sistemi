using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class BataryaPaketiGorunumu : MonoBehaviour
{
    private const int HucreSayisi = 12;
    private const int SutunSayisi = 4;

    [Header("Hücre Yerleşimi")]
    [SerializeField] private Transform hucreYerlestirmeNoktasi;
    [SerializeField] private Vector3 hucreOlcegi = new Vector3(0.30f, 0.14f, 0.30f);
    [SerializeField] private float xAraligi = 0.34f;
    [SerializeField] private float zAraligi = 0.36f;

    [Header("Telemetri Eşikleri")]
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
    private readonly Color normalRenk = new Color(0.2f, 0.7f, 0.25f);
    private readonly Color uyariRenk = new Color(1f, 0.65f, 0.1f);
    private readonly Color kritikRenk = new Color(0.85f, 0.12f, 0.1f);

    private bool tamirModuAktif;

    public bool TamirModuAktif => tamirModuAktif;

    private void Awake()
    {
        HucreleriOlustur();
        HucreCarpismalariniEngelle();
        TamirModunuAyarla(false);
    }

    private void HucreleriOlustur()
    {
        if (hucreYerlestirmeNoktasi == null)
        {
            Debug.LogError(
                "Hücre yerleştirme noktası atanmamış. BataryaGorunumu Inspector'ından Hucre_YerlestirmeNoktasi nesnesini bağlayın.",
                this
            );
            return;
        }

        for (int i = 0; i < HucreSayisi; i++)
        {
            GameObject hucre = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hucre.name = $"Hucre_{i}";
            hucre.transform.SetParent(hucreYerlestirmeNoktasi, false);

            int sutun = i % SutunSayisi;
            int satir = i / SutunSayisi;

            // Üç hücre X, dört hücre Z yönünde dizilir.
            // Bu düzen 1.2 x 1.57 birimlik kasa tabanına sığacak şekilde seçildi.
            hucre.transform.localPosition = new Vector3(
                (satir - 1f) * xAraligi,
                0f,
                (sutun - 1.5f) * zAraligi
            );

            hucre.transform.localScale = hucreOlcegi;

            // Yuvadaki hücre sabit kalır; kapağın veya komşu parçaların
            // çarpması hücreyi yerinden çıkaramaz. Yuvadan uzağa bırakılırsa
            // HucreYuvasi fizik ve yerçekimini yeniden etkinleştirir.
            Rigidbody hucreRigidbody = hucre.AddComponent<Rigidbody>();
            hucreRigidbody.isKinematic = true;
            hucreRigidbody.useGravity = false;
            hucreRigidbody.constraints = RigidbodyConstraints.FreezeRotation;

            XRGrabInteractable tutmaEtkilesimi =
                hucre.AddComponent<XRGrabInteractable>();
            tutmaEtkilesimi.throwOnDetach = false;

            hucre.AddComponent<HucreYuvasi>();

            hucreRigidbodyleri[i] = hucreRigidbody;
            hucreTutmaEtkilesimleri[i] = tutmaEtkilesimi;
            hucreYuvaKonumlari[i] = hucre.transform.localPosition;
            hucreYuvaRotasyonlari[i] = hucre.transform.localRotation;

            // Başlangıçta taşıma modundayız; hücreler tek başına tutulamaz.
            tutmaEtkilesimi.enabled = false;
            hucreRenderlari[i] = hucre.GetComponent<Renderer>();
            if (hucreRenderlari[i] != null)
            {
                hucreRenderlari[i].material.color = normalRenk;
                hucreRenkGeribildirimleri[i] =
                    hucre.AddComponent<XRGrabRenkGeribildirimi>();
                hucreRenkGeribildirimleri[i].TemelRengiAyarla(normalRenk);
            }

            hucreColliderlari[i] = hucre.GetComponent<Collider>();
        }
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
                    hucreRigidbody.linearVelocity = Vector3.zero;
                    hucreRigidbody.angularVelocity = Vector3.zero;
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

    private Color RengiBelirle(HucreTelemetri hucre)
    {
        if (hucre.temperatureC >= kritikSicaklik ||
            hucre.voltageV < kritikGerilim)
        {
            return kritikRenk;
        }

        if (hucre.temperatureC >= uyariSicakligi ||
            hucre.voltageV < dusukGerilim)
        {
            return uyariRenk;
        }
        return normalRenk;
    }
}


/// Hücre bırakıldığında kendi başlangıç yuvasına yeterince yakınsa
/// hücreyi yuvaya hizalar. Uzakta bırakılırsa fizik davranışı sürer.

public class HucreYuvasi : MonoBehaviour
{
    [SerializeField] private float yuvayaGeriDonmeMesafesi = 0.20f;

    private XRGrabInteractable tutmaEtkilesimi;
    private Rigidbody hucreRigidbody;
    private Transform baslangicEbeveyni;
    private Vector3 baslangicYerelKonumu;
    private Quaternion baslangicYerelRotasyonu;

    private void Awake()
    {
        tutmaEtkilesimi = GetComponent<XRGrabInteractable>();
        hucreRigidbody = GetComponent<Rigidbody>();
        baslangicEbeveyni = transform.parent;
        baslangicYerelKonumu = transform.localPosition;
        baslangicYerelRotasyonu = transform.localRotation;
    }

    private void OnEnable()
    {
        if (tutmaEtkilesimi != null)
        {
            tutmaEtkilesimi.selectEntered.AddListener(TutuluncaSabitTut);
            tutmaEtkilesimi.selectExited.AddListener(BirakilincaYuvayaYakinsaHizala);
        }
    }

    private void OnDisable()
    {
        if (tutmaEtkilesimi != null)
        {
            tutmaEtkilesimi.selectEntered.RemoveListener(TutuluncaSabitTut);
            tutmaEtkilesimi.selectExited.RemoveListener(BirakilincaYuvayaYakinsaHizala);
        }
    }

    private void TutuluncaSabitTut(SelectEnterEventArgs args)
    {
        if (hucreRigidbody == null)
            return;

        hucreRigidbody.useGravity = false;
        hucreRigidbody.isKinematic = true;
    }

    private void BirakilincaYuvayaYakinsaHizala(SelectExitEventArgs args)
    {
        if (baslangicEbeveyni == null)
            return;

        Vector3 yuvaDunyaKonumu = baslangicEbeveyni.TransformPoint(baslangicYerelKonumu);
        bool yuvayaGeriDondu =
            Vector3.Distance(transform.position, yuvaDunyaKonumu) <= yuvayaGeriDonmeMesafesi;

        if (yuvayaGeriDondu)
        {
            transform.SetParent(baslangicEbeveyni, true);
            transform.localPosition = baslangicYerelKonumu;
            transform.localRotation = baslangicYerelRotasyonu;
        }

        if (hucreRigidbody != null)
        {
            if (yuvayaGeriDondu)
            {
                hucreRigidbody.isKinematic = false;
                hucreRigidbody.linearVelocity = Vector3.zero;
                hucreRigidbody.angularVelocity = Vector3.zero;
                hucreRigidbody.position = transform.position;
                hucreRigidbody.rotation = transform.rotation;
                hucreRigidbody.useGravity = false;
                hucreRigidbody.isKinematic = true;
            }
            else
            {
                hucreRigidbody.isKinematic = false;
                hucreRigidbody.useGravity = true;
                hucreRigidbody.linearVelocity = Vector3.zero;
                hucreRigidbody.angularVelocity = Vector3.zero;
            }
        }
    }
}
