using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Sıra, hem ilerleme hesabı hem de iki görev panosu için ortaktır.
internal enum ServisGorevi
{
    AraciKaldir, TablayiYukselt, AltSok, TablayaAktar, AlanaTasi, UstSok, KapagiParkEt,
    ArizaliyiAyir, YedegiTak, KapagiKapat, UstTak, AracaTak, AltTak, AraciIndir, Bitti
}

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

    [Header("Şarjlı tornavida ve vidalar")]
    [SerializeField] private bool vidaliServis = true;
    [Tooltip("Turuncu kenarı araç üzerindeyken örten isteğe bağlı görsel çerçeve.")]
    [SerializeField] private bool saseCercevesi = false;
    [Tooltip("İlk yerleştirme noktası. Kayıtlı tornavida varsa kendi konumunda başlar.")]
    [SerializeField] private Transform tornavidaBaslangici;
    [Tooltip("Tools > EVBatteryVR > Tornavidayı Sahneye Yerleştir komutuyla bağlanır.")]
    [SerializeField] private Transform sahneTornavidasi;
    private VidaAtolyesi vidalar;
    private bool Vidali => vidalar != null && vidalar.Etkin;
    private bool AltKilit => Vidali && !Tablada && !vidalar.AltSabit;
    private bool UstKilit => Vidali && Tablada && !vidalar.UstSabit;
    private bool DestekHazir => Serbest && Hizada && lift.Yukarida && hidrolik.Yukarida &&
        Mathf.Abs(aracYuvasi.position.y - tablaYuvasi.position.y) < .01f;
    private bool Bakimda => Tablada && CalismaAlaninda && !tablaTutma.isSelected && !hidrolik.Harekette;
    private bool GeriMontajHazir => !Vidali || vidalar.AltSabit;
    private enum Adim { Aracta, Tablada, GeriTakildi }
    private Adim adim;
    private HucreDegisimIstasyonu istasyon;
    private ServisUyarisi uyari;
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
    private bool Aktarilabilir => adim != Adim.GeriTakildi && DestekHazir &&
        !istasyon.EldeParcaVar &&
        (Tablada ? istasyon.Onayli && !UstKilit : (!Vidali || vidalar.AltAcik));

    private BataryaTablaYerlesimi elleYerlesim;

    // Önce doğrudan sahne bağlantısı, eski kurulumlarda ise tezgâhın altındaki nesne.
    private Transform KayitliTornavida()
    {
        if (sahneTornavidasi) return sahneTornavidasi;
        var tezgah = GameObject.Find("Servis_Tezgahi");
        if (!tezgah || tezgah.scene != gameObject.scene) return null;
        return tezgah.transform.Find("Sarjli_Tornavida");
    }

#if UNITY_EDITOR
    [UnityEditor.MenuItem("Tools/EVBatteryVR/Tornavidayı Sahneye Yerleştir")]
    private static void TornavidayiSahneyeYerlestir()
    {
        if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode ||
            UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogWarning("Önce Play ve Prefab modlarından çıkıp GarajEgitimi sahnesini aç.");
            return;
        }
        var sahne = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var tezgah = GameObject.Find("Servis_Tezgahi");
        var paket = GameObject.Find("Batarya_Paketi_Grup");
        var akis = paket ? paket.GetComponent<BataryaServisAkisi>() : null;
        if (!akis || !tezgah || paket.scene != sahne || tezgah.scene != sahne)
        {
            Debug.LogError("Aktif sahnede Servis_Tezgahi veya Batarya_Paketi_Grup üzerindeki BataryaServisAkisi bulunamadı. GarajEgitimi sahnesini aç.");
            return;
        }

        const string islem = "Tornavidayı Sahneye Yerleştir";
        var alet = akis.KayitliTornavida();
        if (alet && (!VidaAtolyesi.ModelGecerli(alet) || alet.gameObject.scene != sahne))
        {
            Debug.LogError("Kayıtlı tornavidanın Mil/Uc ve Durum_Lambasi parçalarını kontrol et.", alet);
            return;
        }
        if (!alet)
        {
            alet = VidaAtolyesi.TornavidaGorseli(new AtolyeModeli(), akis.tornavidaBaslangici, tezgah.transform);
            alet.SetParent(tezgah.transform, true);
            UnityEditor.Undo.RegisterCreatedObjectUndo(alet.gameObject, islem);
        }
        if (akis.sahneTornavidasi != alet)
        {
            UnityEditor.Undo.RecordObject(akis, islem);
            akis.sahneTornavidasi = alet;
            if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(akis))
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(akis);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(sahne);
        }
        UnityEditor.Selection.activeGameObject = alet.gameObject;
        var gorunum = UnityEditor.SceneView.lastActiveSceneView;
        if (gorunum) gorunum.FrameSelected();
    }
#endif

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
        if (vidaliServis)
        {
            sahneTornavidasi = KayitliTornavida();
            if (sahneTornavidasi && (!VidaAtolyesi.ModelGecerli(sahneTornavidasi) ||
                sahneTornavidasi.gameObject.scene != gameObject.scene))
            {
                KurulumHatasi("Sahne tornavidasının Mil/Uc ve Durum_Lambasi parçalarını kontrol et.");
                return;
            }
        }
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
        hidrolik.IndirmeIzni = () => Serbest && !AltKilit && !UstKilit;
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
        uyari = panel.aktar.gameObject.AddComponent<ServisUyarisi>();
        uyari.AktarimaBasildi = AktarimiKontrolEt;
        istasyon.HataliBirakildi += Uyar;
        lift.IndirmeReddedildi += SirayiHatirlat;
        hidrolik.HareketReddedildi += SirayiHatirlat;
        if (vidaliServis || saseCercevesi)
        {
            vidalar = new VidaAtolyesi(transform, aracYuvasi, kapak.transform,
                tornavidaBaslangici, vidaliServis, saseCercevesi, sahneTornavidasi);
        }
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
        if (!Serbest || !lift.Yukarida || adim == Adim.GeriTakildi || UstKilit) return false;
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

    private void Uyar(string mesaj)
    {
        if (isActiveAndEnabled && uyari)
            uyari.Goster(SiradakiGorev(), mesaj, panel.aciklama.font);
    }

    // Yalnızca reddedilen bir komut için çağrılır. İzin sorguları sessiz kalır.
    private void SirayiHatirlat()
    {
        if (!isActiveAndEnabled || !uyari) return;
        var islem = SiradakiVida();
        Uyar(islem == VidaAtolyesi.Islem.Yok ? Yonerge() :
            $"{ServisGorevPanosu.Ad(SiradakiGorev())}.  {vidalar.Sayac(islem)}");
    }

    private void AktarimiKontrolEt()
    {
        if (!panel.aktar.interactable && !Aktarilabilir) SirayiHatirlat();
    }

    public void Aktar()
    {
        if (!isActiveAndEnabled || istasyon == null || panel == null) return;
        if (!Aktarilabilir)
        {
            SirayiHatirlat();
            return;
        }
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
        lift.IndirmeKilitli = AltKilit || Tablada || !CalismaAlaninda || tablaTutma.isSelected || !hidrolik.Asagida;
        bool tasinabilir = lift.Yukarida && hidrolik.Asagida && Kapali && !AltKilit && !UstKilit;
        if (!tablaTutma.isSelected && tablaTutma.enabled != tasinabilir)
            tablaTutma.enabled = tasinabilir;
        istasyon.Guncelle(Bakimda);
        bool kapakSerbest = !Vidali || (vidalar.UstAcik &&
            (!kapak.Kapali || (!istasyon.Onayli && !istasyon.OnayBekleniyor)));
        kapak.ErisimiAyarla(Bakimda && kapakSerbest && !kapak.Bekliyor && istasyon.KapakKapanabilir);
    }

    private VidaAtolyesi.Islem SiradakiVida()
    {
        if (!Vidali || !Kapali || istasyon.EldeParcaVar) return VidaAtolyesi.Islem.Yok;
        if (adim == Adim.Aracta && DestekHazir && !vidalar.AltAcik)
            return VidaAtolyesi.Islem.AltSok;
        if (adim == Adim.GeriTakildi && DestekHazir && !vidalar.AltSabit)
            return VidaAtolyesi.Islem.AltTak;
        if (Bakimda)
        {
            if (istasyon.Onayli && !vidalar.UstSabit) return VidaAtolyesi.Islem.UstTak;
            if (!istasyon.Onayli && !istasyon.OnayBekleniyor && !vidalar.UstAcik)
                return VidaAtolyesi.Islem.UstSok;
        }
        return VidaAtolyesi.Islem.Yok;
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
        if (Vidali)
        {
            var hedef = SiradakiVida();
            bool bitti = vidalar.Guncelle(hedef, Tablada && Kapali);
            if (bitti) KilitleriGuncelle();
            if (bitti || vidalar.Isliyor) uyari.Kapat();
            else if (vidalar.YeniTetik)
                Uyar(hedef == VidaAtolyesi.Islem.Yok ? Yonerge() : vidalar.Yonerge(hedef));
        }
        if (Keyboard.current != null && Keyboard.current.f6Key.wasPressedThisFrame)
            Aktar();
        // Önce tabla veya liftin bu karedeki hareketi, ardından kapak ve takılı hücreler.
        TakiliParcalariHizala();

        Vector3 merkez = aracYuvasi.position;
        merkez.y = tablaYuvasi.position.y + .02f;
        panel.Hizalama(merkez, tutuluyor && adim != Adim.GeriTakildi && Mesafe < 1.65f,
            Mesafe <= merkezlemeMesafesi);
        // Aynı görev ikinci kez tamamlanınca puan veya aşama ekleme.
        var siradaki = SiradakiGorev();
        uyari.Guncelle(siradaki);
        int tamam = Vidali ? (int)siradaki : System.Array.IndexOf(VidasizSira, siradaki);
        TamamlananGorevSayisi = Mathf.Max(TamamlananGorevSayisi, tamam);
        var islem = SiradakiVida();
        bool vidaAdimi = islem != VidaAtolyesi.Islem.Yok;
        string mesaj = vidaAdimi ? vidalar.Yonerge(islem) : Yonerge();
        VidaSayaci = vidaAdimi ? vidalar.Sayac(islem) : null;
        panel.Goster(Tablada, adim == Adim.GeriTakildi && GeriMontajHazir, mesaj,
            Aktarilabilir, Tablada && CalismaAlaninda && !tutuluyor,
            vidaAdimi ? vidalar.Baslik(islem) : null, VidaSayaci);
    }

    public int TamamlananGorevSayisi { get; private set; }
    internal string VidaSayaci { get; private set; }
    private static readonly ServisGorevi[] TamSira =
        (ServisGorevi[])System.Enum.GetValues(typeof(ServisGorevi));
    private static readonly ServisGorevi[] VidasizSira =
        System.Array.FindAll(TamSira, g => !VidaGorevi(g));
    internal ServisGorevi[] GorevSirasi => vidaliServis ? TamSira : VidasizSira;

    internal static bool VidaGorevi(ServisGorevi g) =>
        g == ServisGorevi.AltSok || g == ServisGorevi.UstSok ||
        g == ServisGorevi.UstTak || g == ServisGorevi.AltTak;

    // Fizik ve MQTT koşullarını değiştirmeden ilk bitmemiş görevi bul.
    private ServisGorevi SiradakiGorev()
    {
        if (adim == Adim.GeriTakildi)
        {
            if (!GeriMontajHazir) return ServisGorevi.AltTak;
            bool parkta = hidrolik.Asagida && !tablaTutma.isSelected && CalismaAlaninda;
            bool aracIndi = lift.transform.localPosition.y <= lift.AltSinir + .001f;
            return parkta && aracIndi ? ServisGorevi.Bitti : ServisGorevi.AraciIndir;
        }

        if (adim == Adim.Aracta)
        {
            if (!lift.Yukarida) return ServisGorevi.AraciKaldir;
            if (!DestekHazir) return ServisGorevi.TablayiYukselt;
            return Vidali && !vidalar.AltAcik ? ServisGorevi.AltSok : ServisGorevi.TablayaAktar;
        }

        if (istasyon.Onayli)
        {
            if (!Kapali) return ServisGorevi.KapagiKapat;
            return UstKilit ? ServisGorevi.UstTak : ServisGorevi.AracaTak;
        }
        if (istasyon.ArizaliHucreAyrildi) return ServisGorevi.YedegiTak;
        if (!Bakimda) return ServisGorevi.AlanaTasi;
        if (Vidali && !vidalar.UstAcik) return ServisGorevi.UstSok;
        bool kapakStantta = !kapak.Kapali && !kapak.Tutuluyor && !kapak.Bekliyor &&
            kapak.transform.parent == panel.kapakStandi;
        return kapakStantta ? ServisGorevi.ArizaliyiAyir : ServisGorevi.KapagiParkEt;
    }

    private string Yonerge()
    {
        if (adim == Adim.GeriTakildi && !GeriMontajHazir)
            return "Alt vidalar için tabla hizasını kontrol et.";
        if (adim == Adim.GeriTakildi)
        {
            if (!hidrolik.Asagida) return "Boş tablayı tamamen indir.";
            if (tablaTutma.isSelected || !CalismaAlaninda) return "Tablayı araçtan uzaklaştır ve bırak.";
            if (lift.transform.localPosition.y > lift.AltSinir + .001f) return "Aracı indir.";
            return "Hücre değişimi ve geri montaj tamamlandı.";
        }
        if (!lift.Yukarida) return "ARACI KALDIR ile lifti üst sınıra getir.";
        if (Tablada && istasyon.OnayBekleniyor) return istasyon.Yonerge();
        if (Tablada && !istasyon.Onayli)
        {
            if (!CalismaAlaninda || tablaTutma.isSelected)
                return !hidrolik.Asagida ? "Paketi taşıyan tablayı indir." :
                    "Tablayı araçtan uzaklaştır ve bırak.";
            if (hidrolik.Harekette) return "Tablanın durmasını bekle.";
            if (!Kapali) return istasyon.Yonerge();
            if (!mqtt.VeriGuncel) return "Güncel MQTT ölçümü bekleniyor.";
            if (string.IsNullOrEmpty(mqtt.SonVeri.trainingId)) return "Eğitim modunu başlat.";
            if (mqtt.SonVeri.replacementConfirmed) return "Yeni bir eğitim oturumu başlat.";
            return "Kapağı tut, kaldır ve yuvadan uzakta bırak.";
        }
        if (!Kapali) return istasyon.Yonerge();
        if (istasyon.EldeParcaVar) return "Önce elindeki hücreyi yuvasına bırak.";
        if (tablaTutma.isSelected)
            return Mesafe <= merkezlemeMesafesi ? "Hizalandı. Tablayı bırak." :
                "Tablayı araç altındaki hedefe yaklaştır.";
        if (hidrolik.Harekette) return "Tablanın durmasını bekle.";
        if (!Hizada)
            return !hidrolik.Asagida ? "Taşımak için tablayı indir." :
                "Tablayı araç altına götür. Yeşilken bırak.";
        if (!hidrolik.Yukarida) return "TABLA KALDIR ile tablayı sonuna kadar yükselt.";
        if (!DestekHazir) return "Araç ve tabla yuvaları aynı yükseklikte olmalı.";
        if (!Aktarilabilir) return "Aktarım için servis adımını kontrol et.";
        return Tablada ? "Yuva hazır. ARACA TAK düğmesine bas." :
            "Tabla hazır. TABLAYA AL düğmesine bas.";
    }

    private void OnDisable()
    {
        if (uyari) uyari.Kapat();
    }

    private void OnDestroy()
    {
        if (uyari)
        {
            uyari.AktarimaBasildi = null;
            Destroy(uyari);
        }
        if (istasyon != null) istasyon.HataliBirakildi -= Uyar;
        vidalar?.Temizle();
        if (lift != null)
        {
            lift.IndirmeReddedildi -= SirayiHatirlat;
            lift.ServisYuksekligi = null;
            lift.IndirmeKilitli = false;
        }
        if (hidrolik != null)
        {
            hidrolik.HareketReddedildi -= SirayiHatirlat;
            hidrolik.KaldirmaIzni = null;
            hidrolik.IndirmeIzni = null;
        }
        if (kapak != null) kapak.KapatmaIzni = null;
        if (kapak != null) kapak.ParkYeri = null;
    }
}
