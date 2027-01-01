using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Sayılar ve geometriler yalnızca bu VR sahnesinin oyun mekaniğine aittir.
internal sealed class VidaAtolyesi
{
    public enum Islem { Yok, AltSok, UstSok, UstTak, AltTak }
    public bool Etkin { get; }
    private readonly AtolyeModeli model = new AtolyeModeli();
    private readonly Transform[] hedefler = new Transform[8], baslar = new Transform[8];
    private readonly MeshRenderer[] isaretler = new MeshRenderer[8];
    private readonly Transform[] kilavuzlar = new Transform[8];
    private Transform matkap, uc, mil, cerceve, alt, ust;
    private readonly bool sahnedeKayitli;
    private Material ilkLamba;
    private XRGrabInteractable tut;
    public bool Elde => tut && tut.isSelected;
    private Rigidbody govde;
    private TornavidaYuvasi park;
    private EVGarajAletSesi ses;
    private MeshRenderer led;
    private int acik, sonHedef = -1;
    private Islem sonIslem;
    private float sure;
    private bool tetik, tetigiBirak, tetikBasiliydi;
    internal bool YeniTetik { get; private set; }
    internal bool Isliyor => sure > 0f;
    private enum Ipucu { AletiAl, Yaklas, Cevir, GeriCek, Hazir, Birak }
    private Ipucu ipucu, sonIpucu;
    private int sonYuzde;
    private const float GerekliSure = .75f;
    private const int Sari = 0xFFB322, Turkuaz = 0x19E2C8, Koyu = 0x222E3B, Metal = 0xAFC4CC;
    public bool AltSabit => (acik & 15) == 0;
    public bool UstSabit => (acik & 240) == 0;
    public bool AltAcik => (acik & 15) == 15;
    public bool UstAcik => (acik & 240) == 240;
    private bool Acik(int i) => (acik & (1 << i)) != 0;
    private int Say(int bas)
    {
        int n = 0;
        for (int i = bas; i < bas+4; ++i) if (Acik(i)) n++;
        return n;
    }
    private string sayacMetni, yonergeMetni;
    private Islem mesajIslemi;
    public string Baslik(Islem islem) => Ust(islem) ? "KAPAK VİDALARI" : "ALT VİDALAR";
    public string Sayac(Islem islem)
    {
        if (mesajIslemi != islem || sayacMetni == null) Yonerge(islem);
        return sayacMetni;
    }
    private static bool Ust(Islem islem) => islem == Islem.UstSok || islem == Islem.UstTak;
    private static bool Tak(Islem islem) => islem == Islem.AltTak || islem == Islem.UstTak;
    public string Yonerge(Islem islem)
    {
        // Yüzdeyi onar onar güncelle, her karede yeni metin üretme.
        int yuzde = (int)(sure * 10f / GerekliSure) * 10;
        if (yonergeMetni != null && mesajIslemi == islem &&
            sonIpucu == ipucu && sonYuzde == yuzde) return yonergeMetni;
        sonIpucu = ipucu;
        sonYuzde = yuzde;
        if (mesajIslemi != islem) sayacMetni = null;
        mesajIslemi = islem;
        bool u = Ust(islem), t = Tak(islem);
        int tamam = Say(u ? 4 : 0);
        sayacMetni ??= $"VİDA {(t ? 4-tamam : tamam)}/4";
        if (yuzde > 0)
            return yonergeMetni = (t ? "Sıkılıyor" : "Sökülüyor") + $" %{yuzde}. Sabit tut.";
        switch (ipucu)
        {
            case Ipucu.Birak: return yonergeMetni = "Sıradaki vida için tetiği bırak.";
            case Ipucu.GeriCek: return yonergeMetni = "Ucu biraz geri çek.";
            case Ipucu.Cevir: return yonergeMetni = u ? "Ucu aşağı doğru çevir." : "Ucu yukarı doğru çevir.";
            case Ipucu.Hazir:
#if UNITY_EDITOR
                return yonergeMetni = "Hizalandı. Tetiği veya F8'i basılı tut.";
#else
                return yonergeMetni = "Hizalandı. Tetiği basılı tut.";
#endif
            case Ipucu.Yaklas:
                return yonergeMetni = u ? "Mavi kılavuza üstten yaklaş." : "Mavi kılavuza alttan yaklaş.";
            default: return yonergeMetni = t ? "Vidaları sıkmak için tornavidayı al." :
                                                "Vidaları sökmek için tornavidayı al.";
        }
    }
    public VidaAtolyesi(Transform paket, Transform yuva, Transform kapak, Transform aletYeri,
                         bool vidaEkle, bool cerceveEkle, Transform sahneTornavidasi = null)
    {
        Etkin = vidaEkle;
        // Kasanın üst ve alt yüzlerini paket uzayında hesapla.
        Transform taban = paket.Find("Batarya_Kasa_Prototip");
        float altY = taban ? taban.localPosition.y - .5f * taban.localScale.y : .008f;
        float ustY = kapak.localPosition.y + .5f * kapak.localScale.y;
        float x = kapak.localScale.x * .5f, z = kapak.localScale.z * .5f;
        if (cerceveEkle)
        {
            // Araçta kalan açık çerçeve. Kasa ve destek altından geçebilir.
            cerceve = AtolyeModeli.Kok(yuva, "Sase_Batarya_Cercevesi", Vector3.zero);
            float tepe = ustY + .004f, dip = altY - .002f;
            float y = (tepe + dip) / 2f;
            foreach (int yon in new[] { -1, 1 })
            {
                model.Parca(cerceve, "Marspiyel_" + yon, new Vector3((x+.018f)*yon,y,0),
                    new Vector3(.024f,tepe-dip,z*2+.062f),0x1F2932);
                model.Parca(cerceve, "Travers_" + yon, new Vector3(0,y,(z+.018f)*yon),
                    new Vector3(x*2+.012f,tepe-dip,.024f),0x1F2932);
            }
        }
        if (!Etkin) return;
        var panel = paket.GetComponent<BataryaServisAkisi>().Panel;
        alt = AtolyeModeli.Kok(paket, "Paket_Vidalari", Vector3.up * altY);
        ust = AtolyeModeli.Kok(paket, "Kapak_Vidalari", Vector3.up * ustY);
        for (int i = 0; i < 8; i++)
        {
            var p = new Vector3((i%2 == 0 ? -1 : 1)*(x-.046f), 0,
                                (i%4 < 2 ? 1 : -1)*(z-.053f));
            var h = hedefler[i] = AtolyeModeli.Kok(i < 4 ? alt : ust, "Vida_" + (i%4+1), p);
            if (i < 4) h.localRotation = Quaternion.Euler(180,0,0);
            isaretler[i] = model.Parca(h,"Halka",Vector3.up * .001f,
                new Vector3(.053f,.001f,.053f),Koyu, PrimitiveType.Cylinder).GetComponent<MeshRenderer>();
            kilavuzlar[i] = KilavuzOlustur(h, isaretler[i], panel);
            model.Parca(h,"Yuva",Vector3.up * .002f,new Vector3(.027f,.00075f,.027f),0x0D121E, PrimitiveType.Cylinder);
            var b = baslar[i] = AtolyeModeli.Kok(h, "Bas", Vector3.zero);
            model.Parca(b,"Baslik",Vector3.up*.005f,new Vector3(.033f,.003f,.033f),Metal,PrimitiveType.Cylinder);
            for (int a = 0; a < 2; ++a)
                model.Parca(b,"Yiv",Vector3.up*(.0082f+a*.0001f),
                    new Vector3(.021f,.0007f,.004f),Koyu).localRotation = Quaternion.Euler(0,a*90,0);
        }
        ust.gameObject.SetActive(false);
        sahnedeKayitli = sahneTornavidasi != null;
        matkap = sahneTornavidasi;
        if (!matkap)
        {
            var tezgah = GameObject.Find("Servis_Tezgahi");
            matkap = TornavidaGorseli(model, aletYeri, tezgah ? tezgah.transform : null);
        }
        TornavidayiEtkinlestir(panel);
    }

    // Vida yuvasının eksenini kısa bir lokma hologramıyla göster.
    // Bu kopyanın collider'ı yoktur. Tetik ve temas kontrolü gerçek uçla yapılır.
    private static Transform KilavuzOlustur(Transform h, MeshRenderer halka, ServisGorseli panel)
    {
        var kok = AtolyeModeli.Kok(h, "Vida_Ucu_Hologrami", Vector3.zero);
        kok.gameObject.SetActive(false);
        var ag = halka.GetComponent<MeshFilter>().sharedMesh;
        void Silindir(string ad, float yukseklik, float cap, float boy)
        {
            var parca = AtolyeModeli.Kok(kok, ad, Vector3.up * yukseklik);
            parca.localScale = new Vector3(cap, boy * .5f, cap);
            parca.gameObject.AddComponent<MeshFilter>().sharedMesh = ag;
            var r = parca.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = panel.yuvaIsareti.sharedMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ServisGorseli.Renk(r, panel.yaklasmaRengi);
        }
        Silindir("Lokma", .025f, .035f, .03f);
        Silindir("Mil", .063f, .016f, .046f);
        return kok;
    }

    internal static bool ModelGecerli(Transform alet)
    {
        if (!alet) return false;
        var mil = alet.Find("Mil");
        var lamba = alet.Find("Durum_Lambasi");
        return mil && mil.Find("Uc") && lamba && lamba.GetComponent<MeshRenderer>();
    }

    // Editör yerleştirmesi ve daha önce kaydedilmiş eski sahneler aynı modeli kullanır.
    internal static Transform TornavidaGorseli(AtolyeModeli model, Transform yer, Transform tezgah)
    {
        var matkap = AtolyeModeli.Kok(null,"Sarjli_Tornavida",Vector3.zero);
        try
        {
            if (yer) matkap.SetPositionAndRotation(yer.position, yer.rotation);
            else if (tezgah) matkap.SetPositionAndRotation(
                tezgah.TransformPoint(.915f,.997f,-.075f), tezgah.rotation);
            else matkap.position = new Vector3(-2.2f,1.04f,1.7f);
            ParcalariEkle(matkap, model);
            return matkap;
        }
        catch
        {
            if (Application.isPlaying) Object.Destroy(matkap.gameObject);
            else Object.DestroyImmediate(matkap.gameObject);
            throw;
        }
    }

    private static void ParcalariEkle(Transform matkap, AtolyeModeli model)
    {
        model.Parca(matkap,"Sap",Vector3.zero,new Vector3(.046f,.128f,.064f),Koyu);
        model.Parca(matkap,"Sap_Kaplamasi",new Vector3(0,-.017f,-.017f),
            new Vector3(.048f,.077f,.036f),0x111C26);
        model.Parca(matkap,"Taban",new Vector3(0,-.092f,.011f),new Vector3(.093f,.010f,.133f),0x111C26);
        model.Parca(matkap,"Tetik",new Vector3(0,.028f,.037f),new Vector3(.032f,.033f,.017f),Sari);
        model.Parca(matkap,"Akü",new Vector3(0,-.075f,.011f),new Vector3(.091f,.044f,.13f),Koyu);
        model.Parca(matkap,"Serit",new Vector3(0,-.06f,.011f),new Vector3(.093f,.009f,.132f),Sari);
        model.Parca(matkap,"Motor",new Vector3(0,.087f,.008f),new Vector3(.089f,.092f,.089f),
            Sari,PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90,0,0);
        for (int a = 0; a < 4; a++)
            model.Parca(matkap,"Izgara",new Vector3(0,.087f,-.058f+.013f*a),new Vector3(.092f,.033f,.006f),Koyu);
        model.Parca(matkap,"Arka_Kapak",new Vector3(0,.087f,-.085f),new Vector3(.083f,.005f,.083f),
            Koyu,PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90,0,0);
        model.Parca(matkap,"Durum_Lambasi",new Vector3(0,.087f,-.091f),
            new Vector3(.037f,.009f,.003f),Koyu);
        model.Parca(matkap,"On_Halka",new Vector3(0,.087f,.093f),new Vector3(.092f,.007f,.092f),
            Koyu,PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90,0,0);
        var mil = AtolyeModeli.Kok(matkap,"Mil",new Vector3(0,.087f,.1f));
        model.Parca(mil,"Mandren",new Vector3(0,0,.02f),new Vector3(.063f,.022f,.063f),
            Koyu,PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90,0,0);
        model.Parca(mil,"Uc_Halkasi",new Vector3(0,0,.046f),new Vector3(.037f,.007f,.037f),
            Metal,PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90,0,0);
        model.Parca(mil,"Uzatma",new Vector3(0,0,.118f),new Vector3(.012f,.012f,.16f),Metal);
        model.Parca(mil,"Lokma",new Vector3(0,0,.198f),new Vector3(.024f,.013f,.024f),
            Metal,PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90,0,0);
        AtolyeModeli.Kok(mil,"Uc",new Vector3(0,0,.211f));
    }

    // Yalnızca Play sırasında etkileşim, fizik ve ses bağlanır.
    private void TornavidayiEtkinlestir(ServisGorseli panel)
    {
        matkap.gameObject.SetActive(false);
        mil = matkap.Find("Mil");
        uc = mil.Find("Uc");
        led = matkap.Find("Durum_Lambasi").GetComponent<MeshRenderer>();
        ilkLamba = led.sharedMaterial;
        govde = matkap.gameObject.AddComponent<Rigidbody>();
        govde.useGravity = false;
        govde.isKinematic = true;
        govde.mass = 1.25f;
        govde.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        // Tek gövde üzerinde sap, akü, motor, mandren ve uç için ayrı temas yüzeyleri.
        var kutular = new[] {
            Kutu(new Vector3(0,0,0), new Vector3(.048f,.123f,.068f)),
            Kutu(new Vector3(0,-.075f,.011f), new Vector3(.093f,.044f,.133f)),
            Kutu(new Vector3(0,.087f,.004f), new Vector3(.089f,.089f,.192f)),
            Kutu(new Vector3(0,.087f,.123f), new Vector3(.063f,.063f,.046f)),
            Kutu(new Vector3(0,.087f,.228f), new Vector3(.018f,.018f,.166f))
        };
        tut = matkap.gameObject.AddComponent<XRGrabInteractable>();
        tut.colliders.Clear();
        foreach (var kutu in kutular) tut.colliders.Add(kutu);
        tut.movementType = XRBaseInteractable.MovementType.Instantaneous;
        tut.retainTransformParent = false;
        tut.forceGravityOnDetach = false;
        tut.useDynamicAttach = false;
        tut.throwOnDetach = false;
        tut.trackScale = false;
        tut.activated.AddListener(_ => tetik = true);
        tut.deactivated.AddListener(_ => tetik = false);
        tut.selectExited.AddListener(_ => tetik = false);
        park = new TornavidaYuvasi(govde, tut, panel);
        matkap.gameObject.SetActive(true);
        // Mevcut garaj seslerini paylaş. Garaj yöneticisi ikinci bir bileşen eklemez.
        ses = matkap.gameObject.AddComponent<EVGarajAletSesi>();
    }

    private BoxCollider Kutu(Vector3 merkez, Vector3 boyut)
    {
        var kutu = matkap.gameObject.AddComponent<BoxCollider>();
        kutu.size = boyut;
        kutu.center = merkez;
        return kutu;
    }

#if UNITY_EDITOR
    private bool deneme, provaOncesiSerbest, eldeF8;
    private Pose eskiYer;
    // Editör provasında da vida konumu, işlem sırası ve süre kontrol edilir.
    private bool EditorProva(Islem islem, Keyboard kb)
    {
        bool basili = kb != null && kb.f8Key.isPressed;
        if (!basili && eldeF8)
        {
            eldeF8 = false;
            if (!tetik) ses.Durdur();
        }
        // Elde F8 yalnızca tetiktir. XR'ın verdiği poza müdahale etme.
        if (tut.isSelected)
        {
            if (deneme && !tetik) ses.Durdur();
            deneme = false;
            eldeF8 = basili;
            if (eldeF8 && !tetigiBirak) ses.Baslat();
            return eldeF8;
        }
        // Tutuşu bırakırken aynı tuş basışı otomatik provaya dönüşmesin.
        bool istendi = !park.Birakiliyor && basili && !eldeF8 && islem != Islem.Yok && !tetigiBirak;
        if (istendi)
        {
            for (int i = 0; i < 8; ++i)
            {
                if ((i >= 4) != Ust(islem) || Acik(i) != Tak(islem)) continue;
                if (!deneme)
                {
                    eskiYer = new Pose(matkap.position, matkap.rotation);
                    provaOncesiSerbest = !govde.isKinematic;
                    park.Durdur();
                    deneme = true;
                    ses.Baslat();
                }
                var h = hedefler[i];
                Vector3 ofset = matkap.InverseTransformPoint(uc.position);
                var yon = Quaternion.LookRotation(-h.up, h.forward);
                Vector3 yer = h.position + h.up*.013f - yon*ofset;
                matkap.SetPositionAndRotation(yer, yon);
                govde.position = yer;
                govde.rotation = yon;
                return true;
            }
        }
        if (deneme)
        {
            ses.Durdur();
            matkap.SetPositionAndRotation(eskiYer.position,eskiYer.rotation);
            govde.position = eskiYer.position;
            govde.rotation = eskiYer.rotation;
            if (provaOncesiSerbest) park.SerbestBirak();
            deneme = false;
        }
        return false;
    }
#endif

    // Ucun yan kayması ve yüzeye uzaklığı ayrı ölçülür. Hedefe girince
    // biraz daha geniş bir aralık, küçük el hareketlerinde teması korur.
    private Ipucu Hizalama(Transform h, bool kilitli)
    {
        Vector3 fark = uc.position - h.position;
        if (fark.sqrMagnitude > .16f * .16f) return Ipucu.Yaklas;
        Vector3 normal = h.up;
        float derinlik = Vector3.Dot(fark, normal);
        if (Vector3.Dot(uc.forward, -normal) < (kilitli ? .50f : .60f) ||
            Vector3.Dot(matkap.position - h.position, normal) <= 0f)
            return Ipucu.Cevir;
        if (derinlik < (kilitli ? -.026f : -.018f)) return Ipucu.GeriCek;
        float yaricap = kilitli ? .075f : .055f;
        if (derinlik > (kilitli ? .085f : .065f) ||
            (fark - normal * derinlik).sqrMagnitude > yaricap * yaricap) return Ipucu.Yaklas;
        return Ipucu.Hazir;
    }

    // Tetik basılı olsa bile yalnızca sıradaki grupta, doğru yöndeki tek vida ilerler.
    public bool Guncelle(Islem islem, bool kapakYerinde)
    {
        YeniTetik = false;
        if (!Etkin || !tut) return false;
        if (ust.gameObject.activeSelf != kapakYerinde) ust.gameObject.SetActive(kapakYerinde);
        var klavye = Keyboard.current;
        if (!tut.isSelected && klavye != null && klavye.f7Key.wasPressedThisFrame && Camera.main)
        {
#if UNITY_EDITOR
            if (deneme) { ses.Durdur(); deneme = false; }
#endif
            park.OneGetir(Camera.main.transform);
        }
        bool etkin = tut.isSelected && tetik;
        bool aletElde = tut.isSelected;
        bool birakildi = !etkin;
#if UNITY_EDITOR
        if (EditorProva(islem,klavye)) etkin = aletElde = true;
        birakildi &= klavye == null || !klavye.f8Key.isPressed;
#endif
        // Başarılı bir vidadan sonra tetiği basılı tutmak yeni bir deneme sayılmaz.
        YeniTetik = !birakildi && !tetikBasiliydi && !tetigiBirak;
        tetikBasiliydi = !birakildi;
        park.Guncelle(aletElde && !tut.isSelected);
        if (birakildi) tetigiBirak = false;
        bool tak = Tak(islem);
        int yakin = -1;
        ipucu = aletElde ? Ipucu.Yaklas : Ipucu.AletiAl;
        for (int i = 0; i < 8; i++)
        {
            bool uygun = islem != Islem.Yok && (i >= 4) == Ust(islem) && Acik(i) == tak;
            bool kilitli = islem == sonIslem && sonHedef == i;
            var durum = uygun && aletElde ? Hizalama(hedefler[i], kilitli) : Ipucu.Yaklas;
            if (durum != Ipucu.Yaklas) ipucu = durum;
            bool temas = durum == Ipucu.Hazir;
            if (temas) yakin = i;
            bool goster = uygun && Elde && !temas;
            if (kilavuzlar[i].gameObject.activeSelf != goster)
                kilavuzlar[i].gameObject.SetActive(goster);
            var mat = model.Renk(temas ? Turkuaz : uygun ? Sari : Koyu);
            var halka = isaretler[i];
            if (halka.sharedMaterial != mat) halka.sharedMaterial = mat;
            float cap = temas ? .076f + (kilitli ? .020f * sure / GerekliSure : 0f) :
                uygun ? .064f : .053f;
            if (halka.transform.localScale.x != cap)
                halka.transform.localScale = new Vector3(cap,.001f,cap);
        }
        if (tetigiBirak) ipucu = Ipucu.Birak;
        var lamba = model.Renk(yakin >= 0 ? Turkuaz : islem == Islem.Yok ? Koyu : Sari);
        if (led.sharedMaterial != lamba) led.sharedMaterial = lamba;
        if (islem != sonIslem || yakin != sonHedef || !etkin || tetigiBirak)
        {
            if (sonHedef >= 0) Goster(sonHedef);
            sonHedef = yakin;
            sonIslem = islem;
            sure = 0;
        }
        if (etkin && !tetigiBirak) mil.Rotate(0,0,(tak ? 1 : -1)*1050*Time.deltaTime);
        if (!etkin || tetigiBirak || yakin < 0) return false;
        sure += Time.deltaTime;
        float oran = Mathf.Clamp01(sure/GerekliSure);
        var vida = baslar[yakin];
        vida.gameObject.SetActive(true);
        vida.localPosition = Vector3.up * .012f * (tak ? 1-oran : oran);
        vida.localRotation = Quaternion.Euler(0,(tak ? 1 : -1)*oran*720,0);
        if (oran < 1) return false;
        if (tak) acik &= ~(1<<yakin);
        else acik |= 1<<yakin;
        sayacMetni = yonergeMetni = null;
        Goster(yakin);
        sonHedef = -1;
        ses.Durdur();
        tetigiBirak = true;
        ipucu = Ipucu.Birak;
        sure = 0;
        return true;
    }
    private void Goster(int i)
    {
        baslar[i].localPosition = Vector3.zero;
        baslar[i].localRotation = Quaternion.identity;
        baslar[i].gameObject.SetActive(!Acik(i));
    }
    public void Temizle()
    {
        park?.Temizle();
        if (sahnedeKayitli)
        {
            if (ses) ses.enabled = false;
            if (tut) tut.enabled = false;
            if (led) led.sharedMaterial = ilkLamba;
        }
        else if (matkap) Object.Destroy(matkap.gameObject);
        if (cerceve) Object.Destroy(cerceve.gameObject);
        if (alt) Object.Destroy(alt.gameObject);
        if (ust) Object.Destroy(ust.gameObject);
        model.Temizle();
    }
}
