using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// XR bırakma işlemi bitince servis kurallarını ya da normal yuva davranışını uygular.
[DisallowMultipleComponent]
[RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
public class HucreYuvasi : MonoBehaviour
{
    [Tooltip("Yedek takıldığında numara, devraldığı MQTT hücre kimliğine güncellenir.")]
    public TMPro.TMP_Text kimlikEtiketi;
    [SerializeField] private float yuvayaGeriDonmeMesafesi = 0.20f;

    private XRGrabInteractable tutmaEtkilesimi;
    private Rigidbody hucreRigidbody;
    public System.Action<HucreYuvasi, bool> ServisteBirakildi { get; set; }
    public bool Tutuluyor => tutmaEtkilesimi && tutmaEtkilesimi.isSelected;
    public bool Birakiliyor { get; private set; }

    public void TutmaIzni(bool izin)
    {
        if (tutmaEtkilesimi && !Tutuluyor && tutmaEtkilesimi.enabled != izin)
            tutmaEtkilesimi.enabled = izin;
    }

    public void YuvayiDegistir(Transform kok, Vector3 yerelKonum, Quaternion? donus = null)
    {
        baslangicEbeveyni = kok;
        baslangicYerelKonumu = yerelKonum;
        baslangicYerelRotasyonu = donus ?? Quaternion.identity;
        YuvayaDon();
    }

    public void YuvayaDon()
    {
        hucreRigidbody.useGravity = false;
        hucreRigidbody.isKinematic = true;
        transform.SetParent(baslangicEbeveyni, true);
        transform.SetLocalPositionAndRotation(baslangicYerelKonumu, baslangicYerelRotasyonu);
        hucreRigidbody.position = transform.position;
        hucreRigidbody.rotation = transform.rotation;
    }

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
        if (isActiveAndEnabled && baslangicEbeveyni != null)
            StartCoroutine(BirakmayiBitir(args.isCanceled));
    }

    private System.Collections.IEnumerator BirakmayiBitir(bool iptal)
    {
        // XR, bırakma işlemini karenin sonunda tamamlar.
        Birakiliyor = true;
        yield return null;
        Birakiliyor = false;
        if (Tutuluyor || baslangicEbeveyni == null) yield break;

        if (ServisteBirakildi != null)
        {
            ServisteBirakildi(this, iptal);
            yield break;
        }

        Vector3 hedef = baslangicEbeveyni.TransformPoint(baslangicYerelKonumu);
        if (iptal || Vector3.Distance(transform.position, hedef) <= yuvayaGeriDonmeMesafesi)
        {
            YuvayaDon();
        }
        else
        {
            transform.SetParent(null, true);
            hucreRigidbody.isKinematic = false;
            hucreRigidbody.useGravity = true;
            hucreRigidbody.linearVelocity = Vector3.zero;
            hucreRigidbody.angularVelocity = Vector3.zero;
        }
    }
}
