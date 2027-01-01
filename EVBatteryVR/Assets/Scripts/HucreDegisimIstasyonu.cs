using UnityEngine;

// Bu sınıfın ömrü bir eğitim oturumudur. Sökülen ve takılan hücreler ayrı XR nesneleridir.
internal sealed class HucreDegisimIstasyonu
{
    private enum Adim { Sok, Tak, OlcumBekle, Tamam }
    private Adim adim;
    private readonly BataryaPaketiGorunumu gorunum;
    private readonly MqttTelemetriDinleyici mqtt;
    private readonly BataryaKasaKapakYuvasi kapak;
    private readonly Transform tezgah, arizaliAlani;
    private readonly HucreYuvasi yedek;
    private readonly Renderer yuvaIsareti;
    private readonly ServisGorseli panel;
    private readonly HucreYuvasi[] hucreler = new HucreYuvasi[BataryaPaketiGorunumu.HucreSayisi];
    private const float YuvaToleransi = 0.145f;
    private const float TepsiToleransi = 0.21f;
    private string oturum;
    private int hedef = -1;
    private float tekrarBildir, uyariSonu;
    private string uyari;
    internal event System.Action<string> HataliBirakildi;
    private bool erisim;

    private bool AyniOturum => oturum != null && mqtt.SonVeri != null &&
        mqtt.SonVeri.trainingId == oturum && mqtt.SonVeri.faultCellId == hedef;
    public bool ArizaliHucreAyrildi => adim != Adim.Sok;
    public bool Onayli => adim == Adim.Tamam && AyniOturum &&
        mqtt.SonVeri.replacementConfirmed && mqtt.OlcumNormal;
    public bool OnayBekleniyor => adim == Adim.OlcumBekle || (adim == Adim.Tamam && !Onayli);
    public bool KapakKapanabilir => (adim == Adim.Sok || adim == Adim.Tamam) && !EldeParcaVar;
    public bool EldeParcaVar
    {
        get
        {
            if (yedek.Tutuluyor || yedek.Birakiliyor) return true;
            foreach (var h in hucreler)
                if (h.Tutuluyor || h.Birakiliyor) return true;
            return false;
        }
    }

    public HucreDegisimIstasyonu(BataryaPaketiGorunumu gorunum,
        MqttTelemetriDinleyici mqtt, BataryaKasaKapakYuvasi kapak, ServisGorseli panel)
    {
        this.gorunum = gorunum;
        this.mqtt = mqtt;
        this.kapak = kapak;
        this.panel = panel;
        tezgah = panel.tezgah;
        kapak.ParkYeri = panel.kapakStandi;
        kapak.KapatmaIzni = () => KapakKapanabilir;
        arizaliAlani = panel.arizaliAlani;
        yedek = panel.yedek;
        yedek.ServisteBirakildi = Birakildi;
        for (int i = 0; i < hucreler.Length; i++)
        {
            hucreler[i] = gorunum.Yuvadaki(i);
            hucreler[i].ServisteBirakildi = Birakildi;
        }
        yuvaIsareti = panel.yuvaIsareti;
        yuvaIsareti.enabled = false;
        tezgah.gameObject.SetActive(false);
    }

    private bool GecerliAriza(BataryaTelemetri veri)
    {
        if (veri == null || veri.cells == null || !mqtt.VeriGuncel || string.IsNullOrEmpty(veri.trainingId) ||
            veri.replacementConfirmed || veri.faultCellId < 0 || veri.faultCellId >= hucreler.Length)
            return false;
        foreach (var h in veri.cells)
            if (h != null && h.id == veri.faultCellId) return gorunum.KritikMi(h);
        return false;
    }

    public void Guncelle(bool calismaYerinde)
    {
        var veri = mqtt.SonVeri;
        bool acik = calismaYerinde && !kapak.Kapali && !kapak.Tutuluyor && !kapak.Bekliyor;
        if (oturum == null && acik && GecerliAriza(veri))
        {
            oturum = veri.trainingId;
            hedef = veri.faultCellId;
        }

        if (adim == Adim.OlcumBekle && AyniOturum && mqtt.VeriGuncel)
        {
            if (veri.replacementConfirmed && mqtt.OlcumNormal)
                adim = Adim.Tamam;
            else if (!veri.replacementConfirmed && Time.unscaledTime >= tekrarBildir)
            {
                tekrarBildir = Time.unscaledTime + 2f;
                mqtt.DegisimiBildir(oturum, hedef);
            }
        }

        // Kapağı tutarken park yeri etkin kalır. Soket boşken hücreleri sıfırlama.
        bool goster = calismaYerinde && (!kapak.Kapali || kapak.Tutuluyor || kapak.Bekliyor);
        if (tezgah.gameObject.activeSelf != goster) tezgah.gameObject.SetActive(goster);
        erisim = acik && AyniOturum && GecerliAriza(veri);
        if (acik && !gorunum.TamirModuAktif)
            gorunum.TamirModunuAyarla(true);
        if (kapak.Kapali && gorunum.TamirModuAktif && KapakKapanabilir)
            gorunum.TamirModunuAyarla(false);

        bool bos = !EldeParcaVar;
        foreach (var h in hucreler)
            h.TutmaIzni(bos && erisim && adim == Adim.Sok);
        yedek.TutmaIzni(bos && erisim && adim == Adim.Tak);

        yuvaIsareti.enabled = adim == Adim.Tak;
        if (yuvaIsareti.enabled)
        {
            yuvaIsareti.transform.SetPositionAndRotation(gorunum.YuvaKonumu(hedef), gorunum.YuvaRotasyonu(hedef));
            bool yakin = YedekHizali();
            ServisGorseli.Renk(yuvaIsareti, yakin
                ? panel.hazirRenk : panel.yaklasmaRengi);
        }
    }

    private bool YedekHizali() => hedef >= 0 &&
        Vector3.Distance(yedek.transform.position, gorunum.YuvaKonumu(hedef)) <= YuvaToleransi;

    private bool Tepside(HucreYuvasi hucre) =>
        Vector3.Distance(hucre.transform.position, arizaliAlani.position) <= TepsiToleransi;

    private void Birakildi(HucreYuvasi parca, bool iptal)
    {
        if (iptal || !erisim || !AyniOturum || !GecerliAriza(mqtt.SonVeri) || kapak.Kapali)
        {
            parca.YuvayaDon();
            return;
        }

        if (adim == Adim.Sok && parca == hucreler[hedef] && Tepside(parca))
        {
            parca.YuvayiDegistir(arizaliAlani, Vector3.zero);
            parca.name = $"Cikan_Hucre_{hedef}";
            adim = Adim.Tak;
            uyariSonu = 0f;
            return;
        }

        if (adim == Adim.Tak && parca == yedek && YedekHizali())
        {
            gorunum.YedegiYuvayaTak(hedef, yedek);
            adim = Adim.OlcumBekle;
            uyariSonu = 0f;
            return;
        }

        parca.YuvayaDon();
        uyari = parca == yedek ? "Yedek parçayı boş yuvaya yaklaştır." :
            parca != hucreler[hedef] ? $"Bu hücre sağlam. Hücre {hedef} arızalı." :
            "Arızalı parçayı kırmızı bölmeye bırak.";
        uyariSonu = Time.unscaledTime + 2f;
        HataliBirakildi?.Invoke(uyari);
    }

    public string Yonerge()
    {
        if (kapak.Tutuluyor) return adim == Adim.Tamam ? "Kapağı yeşil hedefte bırak." :
            "Kapağı kasadan uzaklaştır ve bırak.";
        if (kapak.Bekliyor) return "Kapak yerleşiyor.";
        if (!mqtt.VeriGuncel) return "Güncel MQTT ölçümü bekleniyor.";
        if (oturum != null && !AyniOturum) return "Oturum değişti. Eğitimi yeniden başlat.";
        if (Time.unscaledTime < uyariSonu) return uyari;
        if (Onayli) return $"Hücre {hedef} normal. Kapağı kapat.";
        if (adim == Adim.OlcumBekle || adim == Adim.Tamam)
            return "Yedek takıldı. Normal ölçüm bekleniyor.";
        if (string.IsNullOrEmpty(mqtt.SonVeri.trainingId))
            return "Simülatörde eğitim modunu başlat.";
        if (mqtt.SonVeri.replacementConfirmed) return "Yeni bir eğitim oturumu başlat.";
        if (!erisim) return "Arızalı hücre ölçümü bekleniyor.";
        if (adim == Adim.Sok && hucreler[hedef].Tutuluyor && Tepside(hucreler[hedef]))
            return "Hücre kırmızı bölmede. Şimdi bırak.";
        return adim == Adim.Sok ? $"Hücre {hedef} arızalı. Kırmızı bölmeye bırak." :
            "Mavi yedeği boş yuvaya götür. Yeşilken bırak.";
    }
}
