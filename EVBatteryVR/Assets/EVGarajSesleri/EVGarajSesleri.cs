using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// EVBatteryVR • Var olan hareketleri izler. Kumanda ve servis durumlarına yazmaz.
[DisallowMultipleComponent, DefaultExecutionOrder(950)]
public sealed class EVGarajSesleri : MonoBehaviour
{
    [Header("Garaj ses düzeyleri")]
    [Range(0f,1f)] public float genel = .82f;
    [Range(0f,1f)] public float liftSesi = .76f;
    [Range(0f,1f)] public float tablaSesi = .72f;
    [Range(0f,1f)] public float tekerSesi = .65f;
    [Range(0f,1f)] public float parcaSesi = .83f;

    private LiftHareketKontrolu lift;
    private HidrolikTablaKontrolu tabla;
    private BataryaServisAkisi paket;
    private BataryaKasaKapakYuvasi kapak;
    private HucreYuvasi[] hucreler;
    private Transform[] sonYuvalar;
    private Transform direk, platform;
    private AudioSource darbe1, darbe2, darbe3;
    private AudioClip role, altDur, ustDur, oturma, kapakMetal, klik;
    private Motor liftMotor, tablaMotor, tekerMotor;
    private float sonLiftY, sonTablaY;
    private Vector3 sonKonum;
    private bool tablada, kapali, stantta, hazir, ornekAl;
    private float tekerSon, tekerHiz;
    private int sira;

    // Başlangıç sahnesinde ve daha sonra açılan sahnelerde birer örnek.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Dinle()
    {
        SceneManager.sceneLoaded -= Kur;
        SceneManager.sceneLoaded += Kur;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void IlkSahne()
    {
        for (int i=0; i<SceneManager.sceneCount; i++) Kur(SceneManager.GetSceneAt(i),LoadSceneMode.Additive);
    }

    private static T Bul<T>(GameObject[] kokler) where T : Component
    {
        foreach (GameObject kok in kokler)
        {
            T b = kok.GetComponentInChildren<T>(true);
            if (b) return b;
        }
        return null;
    }

    private static void Kur(Scene sahne, LoadSceneMode mod)
    {
        if (!sahne.IsValid() || !sahne.isLoaded) return;
        var kokler = sahne.GetRootGameObjects();
        if (Bul<EVGarajSesleri>(kokler)) return;
        var l = Bul<LiftHareketKontrolu>(kokler);
        var t = Bul<HidrolikTablaKontrolu>(kokler);
        if (!l && !t) return;
        var go = new GameObject("Garaj_Sesleri");
        if (go.scene != sahne) SceneManager.MoveGameObjectToScene(go, sahne);
        go.AddComponent<EVGarajSesleri>();
    }

    internal static AudioClip Klip(string ad)
    {
        var k = Resources.Load<AudioClip>("EVGarajSesleri/" + ad);
        if (!k) Debug.LogWarning("Garaj sesi bulunamadı • " + ad);
        return k;
    }

    internal static AudioSource Kaynak(Transform kok, string ad, bool dongu)
    {
        var go = new GameObject(ad);
        go.transform.SetParent(kok,false);
        var a = go.AddComponent<AudioSource>();
        a.playOnAwake = false;
        a.loop = dongu;
        a.spatialBlend = 1f;
        a.dopplerLevel = 0;
        a.minDistance = 1.25f;
        a.maxDistance = 11f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.reverbZoneMix = .16f;
        a.priority = 105;
        a.volume = 0;
        return a;
    }

    private void Start()
    {
        var kokler = gameObject.scene.GetRootGameObjects();
        lift = Bul<LiftHareketKontrolu>(kokler);
        tabla = Bul<HidrolikTablaKontrolu>(kokler);
        paket = Bul<BataryaServisAkisi>(kokler);
        kapak = Bul<BataryaKasaKapakYuvasi>(kokler);
        var liste = new List<HucreYuvasi>();
        foreach (var k in kokler) liste.AddRange(k.GetComponentsInChildren<HucreYuvasi>(true));
        hucreler = liste.ToArray();
        sonYuvalar = new Transform[hucreler.Length];
        if (lift && lift.transform.parent)
        {
            foreach (Transform parca in lift.transform.parent)
                if (parca.name.Trim() == "Lift_Sag_Dikme") { direk=parca; break; }
        }
        if (tabla) platform = tabla.Platform;
        role = Klip("Role");
        altDur = Klip("Tabla_Durus");
        ustDur = Klip("Lift_Kilit");
        oturma = Klip("Paket_Oturma");
        kapakMetal = Klip("Kapak_Metal");
        klik = Klip("Hucre_Klik");
        darbe1 = Kaynak(transform,"Parca_1",false);
        darbe2 = Kaynak(transform,"Parca_2",false);
        darbe3 = Kaynak(transform,"Parca_3",false);
        liftMotor = new Motor(transform,"Lift",Klip("Lift_Yukari"),Klip("Lift_Asagi"));
        tablaMotor = new Motor(transform,"Hidrolik",Klip("Tabla_Yukari"),Klip("Tabla_Asagi"));
        tekerMotor = new Motor(transform,"Teker",Klip("Tabla_Teker"),null);
        // Önceki isteğe bağlı tornavida çalışma sırasında üretilir. Normal sahnede aranıp geçilir.
        foreach (var k in kokler)
        {
            if (k.name == "Sarjli_Tornavida" && !k.GetComponent<EVGarajAletSesi>())
                k.AddComponent<EVGarajAletSesi>();
        }
        bool dinleyici = false;
        foreach (var k in kokler)
        {
            foreach (var kulak in k.GetComponentsInChildren<AudioListener>(false))
                if (kulak.isActiveAndEnabled) { dinleyici = true; break; }
            if (dinleyici) break;
        }
        if (!dinleyici)
            Debug.LogWarning("Bu sahnede etkin Audio Listener bulunamadı. XR kamerasını kontrol et.",this);
        hazir = true;
        ornekAl = true;
        Debug.Log("Garaj sesleri hazır • Lift " + (lift ? "var" : "yok") +
                  " • Tabla " + (platform ? "var" : "yok"),this);
    }

    private void Darbe(AudioClip k,Vector3 yer,float duzey,float perde=1f)
    {
        if (!k || duzey<=0 || genel<=0) return;
        int no = sira++ % 3;
        AudioSource a = no==0 ? darbe1 : no==1 ? darbe2 : darbe3;
        a.Stop();
        a.transform.position = yer;
        a.clip = k;
        a.pitch = perde;
        a.volume = duzey*genel;
        a.Play();
    }

    private bool PaketTablada => paket && tabla && paket.transform.parent == tabla.transform;
    private bool KapakStantta => kapak && kapak.ParkYeri && kapak.transform.parent == kapak.ParkYeri;

    private void IlkDegerler()
    {
        if (lift) sonLiftY = lift.transform.localPosition.y;
        if (platform)
        {
            sonTablaY = platform.localPosition.y;
            sonKonum = platform.position;
        }
        tablada = PaketTablada;
        kapali = kapak && kapak.Kapali;
        stantta = KapakStantta;
        for (int i=0;i<hucreler.Length;i++)
            if (hucreler[i]) sonYuvalar[i] = hucreler[i].transform.parent;
        tekerHiz=0;
        tekerSon=-1;
        ornekAl=false;
    }

    private void LateUpdate()
    {
        if (!hazir) return;
        if (Time.timeScale<=0 || AudioListener.pause)
        {
            if (!ornekAl) Sustur();
            return;
        }
        if (ornekAl) { IlkDegerler(); return; }
        float dt = Mathf.Max(.0001f,Time.unscaledDeltaTime);
        if (lift && lift.isActiveAndEnabled)
        {
            Vector3 yer = direk ? direk.position : lift.transform.position + Vector3.up*.45f;
            float y = lift.transform.localPosition.y;
            int yon = Yon(y-sonLiftY);
            sonLiftY = y;
            bool sinir = lift.Yukarida || Mathf.Abs(y-lift.AltSinir) < .001f;
            Sur(liftMotor,yon,yer,liftSesi,sinir,true,dt);
        }
        else
        {
            liftMotor.Sus();
            if (lift) sonLiftY=lift.transform.localPosition.y;
        }
        if (platform && tabla && tabla.isActiveAndEnabled)
        {
            float y = platform.localPosition.y;
            Vector3 p = platform.position;
            int yon = Yon(y-sonTablaY);
            sonTablaY = y;
            Sur(tablaMotor,yon,p,tablaSesi,tabla.Asagida || tabla.Yukarida,false,dt);
            // Kaldırma, tekerlek sesini başlatmaz. XR fiziği her görüntü karesinde yenilenmeyebilir.
            Vector3 fark = p - sonKonum;
            fark.y = 0;
            sonKonum = p;
            float d = fark.magnitude;
            if (d > .00025f && d < .15f && d/dt < 6f)
            {
                tekerSon=Time.unscaledTime;
                tekerHiz=Mathf.Lerp(tekerHiz,Mathf.Clamp01(d/dt/1.15f),.43f);
            }
            if (Time.unscaledTime-tekerSon>.075f || d>=.15f) tekerHiz=0;
            tekerMotor.Sur(tekerHiz>.015f ? 1 : 0,p-Vector3.up*.22f,
                genel*tekerSesi*Mathf.Lerp(.24f,.79f,tekerHiz),Mathf.Lerp(.76f,1.14f,tekerHiz),dt);
        }
        else
        {
            tablaMotor.Sus();
            tekerMotor.Sus();
            tekerHiz=0;
            if (platform) { sonTablaY=platform.localPosition.y; sonKonum=platform.position; }
        }
        ParcalariDinle();
    }

    private static int Yon(float fark) => fark>.000003f ? 1 : fark<-.000003f ? -1 : 0;

    private void Sur(Motor motor,int yon,Vector3 p,float seviye,bool sinir,bool buyuk,float dt)
    {
        int onceki = motor.Yon;
        float sure = motor.Sure;
        float carp = buyuk ? .79f : .70f;
        if (yon!=0 && onceki!=yon)
            Darbe(role,p,seviye*.36f,buyuk ? .93f : 1.16f);
        if (yon==0 && onceki!=0 && sure>.055f)
        {
            if (sinir) Darbe(buyuk ? ustDur : altDur,p,seviye*.65f,onceki>0 ? 1 : .92f);
            else Darbe(role,p,seviye*.33f,.84f);
        }
        motor.Sur(yon,p,genel*seviye*carp,1f,dt);
    }

    private void ParcalariDinle()
    {
        if (paket && paket.isActiveAndEnabled && tabla)
        {
            bool suAn = PaketTablada;
            if (tablada!=suAn) Darbe(oturma,paket.transform.position,parcaSesi*.8f,suAn ? .94f : 1.08f);
            tablada=suAn;
        }
        if (kapak && kapak.isActiveAndEnabled)
        {
            if (kapak.Tutuluyor) { kapali=false; stantta=false; }
            else if (!kapak.Bekliyor)
            {
                if (!kapali && kapak.Kapali) Darbe(kapakMetal,kapak.transform.position,parcaSesi*.68f);
                else if (!stantta && KapakStantta) Darbe(kapakMetal,kapak.transform.position,parcaSesi*.45f,.84f);
                kapali=kapak.Kapali;
                stantta=KapakStantta;
            }
        }
        for (int i=0;i<hucreler.Length;i++)
        {
            var h=hucreler[i];
            if (!h || !h.isActiveAndEnabled || h.Tutuluyor || h.Birakiliyor) continue;
            Transform yuva=h.transform.parent;
            if (!yuva || yuva==sonYuvalar[i]) continue;
            if (sonYuvalar[i]) Darbe(klik,h.transform.position,parcaSesi*.57f);
            sonYuvalar[i]=yuva;
        }
    }

    private void Sustur()
    {
        ornekAl=true;
        if (!hazir) return;
        liftMotor.Sus(); tablaMotor.Sus(); tekerMotor.Sus();
        if (darbe1) darbe1.Stop();
        if (darbe2) darbe2.Stop();
        if (darbe3) darbe3.Stop();
    }
    private void OnDisable() => Sustur();
    private void OnApplicationPause(bool durdu) { if (durdu) Sustur(); }

    // Ters yönde harekete geçerken önceki sesi kısa bir sürede söndür.
    private sealed class Motor
    {
        private readonly AudioSource ileri, geri;
        public int Yon {get; private set;}
        public float Sure {get; private set;}

        public Motor(Transform kok,string ad,AudioClip cik,AudioClip inis)
        {
            ileri=Kaynak(kok,ad+"_1",true);
            ileri.clip=cik;
            if (inis) { geri=Kaynak(kok,ad+"_2",true); geri.clip=inis; }
        }

        public void Sur(int yon,Vector3 yer,float vol,float perde,float dt)
        {
            if (yon!=Yon) Sure=0;
            Yon=yon;
            if (yon!=0) Sure+=dt;
            Uygula(ileri,yer,yon>0 ? vol : 0,perde,dt);
            if (geri) Uygula(geri,yer,yon<0 ? vol : 0,perde,dt);
        }
        private static void Uygula(AudioSource a,Vector3 yer,float hedef,float perde,float dt)
        {
            if (!a || !a.clip) return;
            if (hedef<=0 && a.volume<=0) return;
            a.transform.position=yer;
            if (hedef>0 && !a.isPlaying) { a.pitch=perde; a.Play(); }
            a.pitch=Mathf.MoveTowards(a.pitch,perde,dt*3);
            a.volume=Mathf.MoveTowards(a.volume,hedef,dt*8);
            if (a.volume<=0 && a.isPlaying) a.Stop();
        }
        public void Sus()
        {
            Yon=0; Sure=0;
            if (ileri) { ileri.Stop(); ileri.volume=0; }
            if (geri) { geri.Stop(); geri.volume=0; }
        }
    }
}
