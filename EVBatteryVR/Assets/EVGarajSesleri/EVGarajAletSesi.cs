using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Sonradan eklenen aletlere takılabilir. Baslat ve Durdur, UnityEvent ile de kullanılabilir.
[DisallowMultipleComponent]
public sealed class EVGarajAletSesi : MonoBehaviour
{
    [Tooltip("Boş bırakırsan paketteki şarjlı tornavida kullanılır.")]
    public AudioClip motor;
    [Tooltip("Alet dururken duyulan kısa mekanik ses.")]
    public AudioClip durus;
    [Range(0f,1f)] public float ses = .40f;
    [Range(.6f,1.6f)] public float perde = 1f;
    public bool durusSesi = true;
    private XRGrabInteractable tut;
    private AudioSource calisma, fren;
    private bool aktif;
    private float baslama;

    private void Awake()
    {
        if (!motor) motor=EVGarajSesleri.Klip("Tornavida");
        if (!durus) durus=EVGarajSesleri.Klip("Mandren");
        calisma=EVGarajSesleri.Kaynak(transform,"Alet_Motor",true);
        fren=EVGarajSesleri.Kaynak(transform,"Alet_Fren",false);
        calisma.clip=motor;
    }
    private void OnEnable()
    {
        tut=GetComponent<XRGrabInteractable>();
        if (!tut) return;
        tut.activated.AddListener(Tetik);
        tut.deactivated.AddListener(Birak);
        tut.selectExited.AddListener(Bos);
    }
    private void Tetik(ActivateEventArgs e) => Baslat();
    private void Birak(DeactivateEventArgs e) => Durdur();
    private void Bos(SelectExitEventArgs e) => Durdur();

    public void Baslat()
    {
        if (aktif || !isActiveAndEnabled || !motor || Time.timeScale<=0 || AudioListener.pause) return;
        aktif=true;
        baslama=Time.unscaledTime;
        fren.Stop();
        calisma.clip=motor;
        calisma.pitch=perde*.8f;
        if (!calisma.isPlaying) calisma.Play();
    }
    public void Durdur()
    {
        if (!aktif) return;
        aktif=false;
        if (durusSesi && durus && Time.unscaledTime-baslama>.075f && isActiveAndEnabled)
        {
            fren.volume=ses*.72f;
            fren.pitch=perde;
            fren.PlayOneShot(durus);
        }
    }
    private void Update()
    {
        if (Time.timeScale<=0 || AudioListener.pause)
        {
            if (aktif || calisma.volume>0 || fren.isPlaying) Sifirla();
            return;
        }
        if (!aktif && calisma.volume<=0) return;
        float dt=Time.unscaledDeltaTime;
        calisma.volume=Mathf.MoveTowards(calisma.volume,aktif ? ses : 0f,dt*10f);
        calisma.pitch=Mathf.MoveTowards(calisma.pitch,aktif ? perde : perde*.74f,dt*4f);
        if (!aktif && calisma.volume<=0) calisma.Stop();
    }
    private void Sifirla()
    {
        aktif=false;
        if (calisma) { calisma.Stop(); calisma.volume=0; }
        if (fren) fren.Stop();
    }
    private void OnDisable()
    {
        if (tut)
        {
            tut.activated.RemoveListener(Tetik);
            tut.deactivated.RemoveListener(Birak);
            tut.selectExited.RemoveListener(Bos);
        }
        Sifirla();
    }
    private void OnApplicationPause(bool durdu) { if (durdu) Sifirla(); }
}
