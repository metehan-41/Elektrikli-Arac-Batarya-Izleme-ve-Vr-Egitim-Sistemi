using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// Kurulum menüsü bu bileşeni Batarya_Paketi_Grup nesnesine ekler.
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody), typeof(XRGrabInteractable))]
public sealed class BataryaServisAkisi : MonoBehaviour
{
    [Header("Araç ve tabla")]
    [SerializeField] private LiftHareketKontrolu lift;
    [SerializeField] private HidrolikTablaKontrolu hidrolik;
    [SerializeField] private Transform aracYuvasi;
    [SerializeField] private Transform tablaYuvasi;
    [SerializeField] private XRGrabInteractable tablaTutma;
    [SerializeField] private ServisGorseli panel;
    public ServisGorseli Panel => panel;
    [Header("Paket ve ölçümler")]
    [SerializeField] private BataryaPaketiGorunumu gorunum;
    [SerializeField] private BataryaKasaKapakYuvasi kapak;
    [SerializeField] private MqttTelemetriDinleyici mqtt;
    [Header("Sahne mesafeleri (metre)")]
    [SerializeField, Range(.05f, .5f)] private float merkezlemeMesafesi = .28f;
    [SerializeField, Min(1.6f)] private float calismaMesafesi = 2.2f;
    [SerializeField, Min(2.5f)] private float boyunaAciklik = 3.1f;
    [SerializeField, Min(2.5f)] private float parkMesafesi = 3.4f;

    private enum Adim { Aracta, Tablada, GeriTakildi }
    private Adim adim;
    private HucreDegisimIstasyonu istasyon;
    private Rigidbody tablaGovde;
    private Quaternion tablaDonusu;
    private float zeminY;
    private bool tablaTutuluyordu;

    // Parçanın kimliği değişse de pakete göre yuva aynı kalır.
    private Rigidbody kapakGovde;
    private Pose kapakYuvasi;
    private readonly Pose[] hucreYuvalari = new Pose[BataryaPaketiGorunumu.HucreSayisi];
    private readonly Rigidbody[] takiliHucreler = new Rigidbody[BataryaPaketiGorunumu.HucreSayisi];
    private bool paketKilitli;

    private Vector3 MerkezFarki => Vector3.ProjectOnPlane(aracYuvasi.position - tablaYuvasi.position, Vector3.up);
    private float Mesafe => MerkezFarki.magnitude;
    private bool Hizada => Mesafe < .008f;
    private bool Tablada => adim == Adim.Tablada;
    private bool CalismaAlaninda
    {
        get
        {
            Vector3 fark = Quaternion.Inverse(aracYuvasi.rotation) * MerkezFarki;
            return Mathf.Abs(fark.x) >= calismaMesafesi || Mathf.Abs(fark.z) >= boyunaAciklik;
        }
    }
    private bool Kapali => kapak.Kapali && !kapak.Tutuluyor && !kapak.Bekliyor;
    private bool Serbest => !tablaTutma.isSelected && Kapali;
    private bool Aktarilabilir => adim != Adim.GeriTakildi && Serbest && Hizada &&
        lift.Yukarida && hidrolik.Yukarida && !istasyon.EldeParcaVar &&
        Mathf.Abs(aracYuvasi.position.y - tablaYuvasi.position.y) < .01f &&
        (!Tablada || istasyon.Onayli);

    private BataryaTablaYerlesimi elleYerlesim;

    private void Awake()
    {
        // Aynı paket için iki farklı bırakma ve yerleştirme sistemi çalışmasın.
        if (enabled && TryGetComponent<BataryaTablaYerlesimi>(out var eski) && eski.enabled)
        {
            elleYerlesim = eski;
            eski.enabled = false;
        }
    }

    private void Start()
    {
        if (!lift || !hidrolik || !hidrolik.Platform || !tablaTutma || !aracYuvasi ||
            !tablaYuvasi || !gorunum || !kapak || !mqtt || !panel || !kapak.Hologram || !gorunum.HucrelerHazir ||
            !gorunum.HucreMerkezi || !hidrolik.isActiveAndEnabled || !kapak.isActiveAndEnabled ||
            !tablaYuvasi.IsChildOf(hidrolik.Platform) ||
            !tablaTutma.TryGetComponent(out tablaGovde))
        {
            KurulumHatasi("Servis bağlantıları eksik. Tools > EVBatteryVR menüsünden kurulumu yenile.");
            return;
        }

        if (!panel.Dogrula(this, out string neden))
        {
            KurulumHatasi(neden);
            return;
        }

        // Hedefin ofseti, platform kalınlığını ve kullanıcının hologram ayarını zaten içerir.
        Transform liftKoku = lift.transform.parent;
        Vector3 strok = hidrolik.Platform.parent.TransformVector(Vector3.up * hidrolik.YukariMesafesi);
        float yukselme = tablaYuvasi.position.y + strok.y - aracYuvasi.position.y;
        float servisY = lift.transform.localPosition.y +
            (liftKoku ? liftKoku.InverseTransformVector(Vector3.up * yukselme).y : yukselme);
        if (servisY <= lift.AltSinir || servisY > lift.UstSinir + .001f || strok.y <= 0f)
        {
            KurulumHatasi($"Yuva yüksekliği lift aralığı dışında ({servisY:F3}). Yuva konumlarını kontrol et.");
            return;
        }

        lift.ServisYuksekligi = Mathf.Min(lift.UstSinir, servisY);
        hidrolik.KaldirmaIzni = Kaldirilabilir;
        hidrolik.IndirmeIzni = () => Serbest;
        tablaTutma.trackScale = false;
        tablaTutma.trackRotation = false;
        tablaTutma.throwOnDetach = false;
        var kapakTutma = kapak.GetComponent<XRGrabInteractable>();
        kapakTutma.retainTransformParent = false;
        kapakTutma.throwOnDetach = false;
        kapakTutma.trackRotation = false;
        kapakTutma.trackScale = false;
        kapakGovde = kapak.GetComponent<Rigidbody>();
        kapakGovde.useGravity = false;
        kapakGovde.isKinematic = true;
        kapakYuvasi = new Pose(transform.InverseTransformPoint(kapak.transform.position),
            Quaternion.Inverse(transform.rotation) * kapak.transform.rotation);
        for (int i = 0; i < hucreYuvalari.Length; i++)
        {
            var hucre = gorunum.Yuvadaki(i).transform;
            hucreYuvalari[i] = new Pose(hucre.localPosition, hucre.localRotation);
        }
        tablaGovde.useGravity = false;
        tablaGovde.isKinematic = true;
        tablaGovde.constraints |= RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
        zeminY = tablaTutma.transform.position.y;
        tablaDonusu = Quaternion.Inverse(tablaTutma.transform.rotation) * aracYuvasi.rotation;

        // Daha sonra elle aracın altına taşınmışsa ilk çalıştırmada çakışmayı önle.
        if (!CalismaAlaninda)
        {
            Vector3 yon = Vector3.ProjectOnPlane(aracYuvasi.forward, Vector3.up).normalized;
            TablaTasi(MerkezFarki + yon * Mathf.Max(parkMesafesi, boyunaAciklik + .3f));
        }

        GetComponent<XRGrabInteractable>().enabled = false;
        var govde = GetComponent<Rigidbody>();
        govde.useGravity = false;
        govde.isKinematic = true;
        AracaBagla();
        kapak.ErisimiAyarla(false);
        panel.Hazirla(tablaYuvasi);
        istasyon = new HucreDegisimIstasyonu(gorunum, mqtt, kapak, panel);
        KilitleriGuncelle();
        TakiliParcalariHizala();
    }

    private void KurulumHatasi(string mesaj)
    {
        Debug.LogError(mesaj, this);
        if (elleYerlesim != null) elleYerlesim.enabled = true;
        enabled = false;
    }

    private void TablaTasi(Vector3 fark)
    {
        Vector3 yer = tablaTutma.transform.position + fark;
        yer.y = zeminY;
        tablaTutma.transform.position = yer;
        tablaGovde.position = yer;
    }

    private bool Kaldirilabilir()
    {
        if (!Serbest || !lift.Yukarida || adim == Adim.GeriTakildi) return false;
        if (Tablada && CalismaAlaninda) return true;
        return Hizada && (!Tablada || istasyon.Onayli);
    }

    private void AracaBagla()
    {
        transform.SetParent(aracYuvasi.parent, true);
        transform.SetPositionAndRotation(aracYuvasi.position, aracYuvasi.rotation);
    }

    private void TablayiIzle()
    {
        // Platformun ölçeği (1.4, 0.1, 1). Paket bu ölçeği devralmadan hedefi izler.
        transform.SetPositionAndRotation(tablaYuvasi.position, tablaTutma.transform.rotation * tablaDonusu);
    }

    // XR tutuşu ve bırakma işlemi sürerken hiçbir parçayı zorla yerine çekme.
    private void TakiliParcalariHizala()
    {
        if (!Kapali || gorunum.TamirModuAktif || !istasyon.KapakKapanabilir)
        {
            paketKilitli = false;
            return;
        }

        bool ilkKilit = !paketKilitli;
        if (ilkKilit)
        {
            // YedegiYuvayaTak, değişen hücrenin kaydını yeni nesneyle günceller.
            // Kırmızı bölmeye bırakılmış eski hücreyi pakete geri getirme.
            for (int i = 0; i < takiliHucreler.Length; i++)
                takiliHucreler[i] = gorunum.Yuvadaki(i).GetComponent<Rigidbody>();
            paketKilitli = true;
        }

        bool esitle = YuvadaTut(kapakGovde, transform, kapakYuvasi);
        for (int i = 0; i < takiliHucreler.Length; i++)
            esitle |= YuvadaTut(takiliHucreler[i], gorunum.HucreMerkezi, hucreYuvalari[i]);

        // Tek seferde eşitle. Duran ve hizalı bir pakette ek iş gerekmez.
        if (ilkKilit || esitle) Physics.SyncTransforms();
    }

    private static bool YuvadaTut(Rigidbody govde, Transform ebeveyn, Pose yuva)
    {
        Transform parca = govde.transform;
        bool degisti = false;
        if (!govde.isKinematic || govde.useGravity || govde.interpolation != RigidbodyInterpolation.None)
        {
            govde.useGravity = false;
            govde.isKinematic = true;
            govde.interpolation = RigidbodyInterpolation.None;
            degisti = true;
        }
        if (parca.parent != ebeveyn)
        {
            parca.SetParent(ebeveyn, true);
            degisti = true;
        }
        if (parca.localPosition != yuva.position || parca.localRotation != yuva.rotation)
        {
            parca.SetLocalPositionAndRotation(yuva.position, yuva.rotation);
            degisti = true;
        }
        // Üst nesne hareket edince yerel konum aynı kalsa da fizik gövdesi geride kalabilir.
        return degisti || govde.position != parca.position || govde.rotation != parca.rotation;
    }

    public void Aktar()
    {
        if (!isActiveAndEnabled || istasyon == null || panel == null || !Aktarilabilir) return;
        if (adim == Adim.Aracta)
        {
            adim = Adim.Tablada;
            transform.SetParent(hidrolik.transform, true);
            TablayiIzle();
            Debug.Log("Batarya araçtan tablaya aktarıldı.", this);
        }
        else
        {
            adim = Adim.GeriTakildi;
            AracaBagla();
            Debug.Log("Değişim doğrulandı. Batarya aracın yuvasında.", this);
        }
        KilitleriGuncelle();
        TakiliParcalariHizala();
    }

    private void KilitleriGuncelle()
    {
        lift.IndirmeKilitli = Tablada || !CalismaAlaninda || tablaTutma.isSelected || !hidrolik.Asagida;
        bool tasinabilir = lift.Yukarida && hidrolik.Asagida && Kapali;
        if (!tablaTutma.isSelected && tablaTutma.enabled != tasinabilir)
            tablaTutma.enabled = tasinabilir;
        bool bakim = Tablada && CalismaAlaninda && !tablaTutma.isSelected && !hidrolik.Harekette;
        istasyon.Guncelle(bakim);
        kapak.ErisimiAyarla(bakim && !kapak.Bekliyor && istasyon.KapakKapanabilir);
    }

    private void LateUpdate()
    {
        bool tutuluyor = tablaTutma.isSelected;
        if (tutuluyor && Mathf.Abs(tablaTutma.transform.position.y - zeminY) > .0001f)
            TablaTasi(Vector3.zero);
        if (tablaTutuluyordu && !tutuluyor && hidrolik.Asagida && lift.Yukarida)
        {
            Vector3 duzeltme = Mesafe <= merkezlemeMesafesi && adim != Adim.GeriTakildi
                ? MerkezFarki : Vector3.zero;
            TablaTasi(duzeltme);
        }
        tablaTutuluyordu = tutuluyor;
        if (Tablada) TablayiIzle();
        panel.PlatformuIzle();

        KilitleriGuncelle();
        if (Keyboard.current != null && Keyboard.current.f6Key.wasPressedThisFrame)
            Aktar();
        // Önce tabla veya liftin bu karedeki hareketi, ardından kapak ve takılı hücreler.
        TakiliParcalariHizala();

        Vector3 merkez = aracYuvasi.position;
        merkez.y = tablaYuvasi.position.y + .02f;
        panel.Hizalama(merkez, tutuluyor && adim != Adim.GeriTakildi && Mesafe < 1.65f,
            Mesafe <= merkezlemeMesafesi);
        // Tekrarlar sayacı artırmaz. Tamamlanan görevler oturum boyunca korunur.
        TamamlananGorevSayisi = Mathf.Max(TamamlananGorevSayisi, DogrulananGorevSayisi());
        panel.Goster(Tablada, adim == Adim.GeriTakildi, Yonerge(),
            Aktarilabilir, Tablada && CalismaAlaninda && !tutuluyor);
    }

    // Eğitimde yalnızca gerçekleşmiş işlemleri say. Tutma ve bekleme tek başına yeterli değil.
    public int TamamlananGorevSayisi { get; private set; }

    private int DogrulananGorevSayisi()
    {
        if (adim == Adim.GeriTakildi)
        {
            bool parkta = hidrolik.Asagida && !tablaTutma.isSelected && CalismaAlaninda;
            bool aracIndi = lift.transform.localPosition.y <= lift.AltSinir + .001f;
            return parkta && aracIndi ? 10 : 9;
        }

        if (adim == Adim.Aracta)
        {
            if (!lift.Yukarida) return 0;
            return Hizada && !tablaTutma.isSelected && hidrolik.Yukarida ? 2 : 1;
        }

        // Onayli, bu oturumun değişim bildirimini ve güncel normal ölçümü birlikte denetler.
        if (istasyon.Onayli) return Kapali ? 8 : 7;
        if (istasyon.ArizaliHucreAyrildi) return 6;
        if (!CalismaAlaninda || tablaTutma.isSelected || hidrolik.Harekette) return 3;

        bool kapakStantta = !kapak.Kapali && !kapak.Tutuluyor && !kapak.Bekliyor &&
            kapak.transform.parent == panel.kapakStandi;
        return kapakStantta ? 5 : 4;
    }
    private string Yonerge()
    {
        if (adim == Adim.GeriTakildi)
        {
            if (!hidrolik.Asagida) return "Boş tablayı tamamen indir.";
            if (tablaTutma.isSelected || !CalismaAlaninda) return "Tablayı araçtan uzaklaştır ve bırak.";
            if (lift.transform.localPosition.y > lift.AltSinir + .001f) return "Aracı indir.";
            return "Hücre değişimi ve geri montaj tamamlandı.";
        }
        if (!lift.Yukarida) return "Aracı liftin servis konumuna kaldır.";
        if (Tablada && !istasyon.Onayli)
        {
            if (!CalismaAlaninda || tablaTutma.isSelected)
                return !hidrolik.Asagida ? "Paketi taşıyan tablayı indir." :
                    "Tablayı araçtan uzaklaştır ve bırak.";
            if (hidrolik.Harekette) return "Tablanın durmasını bekle.";
            if (!Kapali || istasyon.OnayBekleniyor) return istasyon.Yonerge();
            if (!mqtt.VeriGuncel) return "Güncel MQTT ölçümü bekleniyor.";
            if (string.IsNullOrEmpty(mqtt.SonVeri.trainingId)) return "Eğitim modunu başlat.";
            if (mqtt.SonVeri.replacementConfirmed) return "Yeni bir eğitim oturumu başlat.";
            return "Kapağı tut, kaldır ve yuvadan uzakta bırak.";
        }
        if (!Kapali) return istasyon.Yonerge();
        if (tablaTutma.isSelected)
            return Mesafe <= merkezlemeMesafesi ? "Hizalandı. Tablayı bırak." :
                "Tablayı araç altındaki hedefe yaklaştır.";
        if (!Hizada)
            return !hidrolik.Asagida ? "Taşımak için tablayı indir." :
                "Tablayı araç altına götür. Yeşilken bırak.";
        if (!hidrolik.Yukarida) return "Tablayı üst sınıra kaldır.";
        if (!Aktarilabilir) return "Araç ve tabla yüksekliklerini kontrol et.";
        return Tablada ? "Yuva hazır. ARACA TAK düğmesine bas." :
            "Tabla hazır. TABLAYA AL düğmesine bas.";
    }

    private void OnDestroy()
    {
        if (lift != null)
        {
            lift.ServisYuksekligi = null;
            lift.IndirmeKilitli = false;
        }
        if (hidrolik != null)
        {
            hidrolik.KaldirmaIzni = null;
            hidrolik.IndirmeIzni = null;
        }
        if (kapak != null) kapak.KapatmaIzni = null;
        if (kapak != null) kapak.ParkYeri = null;
    }
}
