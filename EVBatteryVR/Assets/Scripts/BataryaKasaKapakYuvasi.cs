using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using System.Collections;

[RequireComponent(typeof(XRGrabInteractable))]
[RequireComponent(typeof(Rigidbody))]
public class BataryaKasaKapakYuvasi : MonoBehaviour
{
    [Header("Hareketli Batarya Paketi")]
    [SerializeField] private Transform hareketliBataryaPaketi;

    [Header("Otomatik Yerine Oturtma")]
    [SerializeField, Min(0.05f)] private float otomatikOturtmaMesafesi = 0.25f;
    [SerializeField, Min(0.01f)] private float kapaliSayilmaMesafesi = 0.12f;
    [SerializeField, Range(1f, 90f)] private float izinVerilenAciFarki = 35f;

    [Header("Yerleşim Hologramı")]
    [SerializeField, Range(0.05f, 0.8f)] private float hologramSaydamligi = 0.24f;
    [SerializeField] private Color uzakkenRenk = new Color(0.05f, 0.8f, 1f);
    [SerializeField] private Color hazirRenk = new Color(0.1f, 1f, 0.25f);

    private XRGrabInteractable tutmaEtkilesimi;
    private Rigidbody kapakRigidbody;

    private Vector3 kapaliYerelKonumu;
    private Quaternion kapaliYerelRotasyonu;
    private Vector3 kapaliDunyaKonumu;
    private Quaternion kapaliDunyaRotasyonu;

    [SerializeField] private MeshRenderer hologramRenderer;
    public MeshRenderer Hologram => hologramRenderer;
    private GameObject hologramNesnesi => hologramRenderer ? hologramRenderer.gameObject : null;
    private bool kapakTutuluyor;
    public bool Kapali { get; private set; }
    public bool Bekliyor { get; private set; }
    public bool Tutuluyor => kapakTutuluyor || tutmaEtkilesimi.isSelected;
    public Transform ParkYeri { get; set; }
    public System.Func<bool> KapatmaIzni { get; set; }
    private bool Kapatilabilir => KapatmaIzni == null || KapatmaIzni();

    public void ErisimiAyarla(bool acik)
    {
        if (!Tutuluyor && tutmaEtkilesimi.enabled != acik)
            tutmaEtkilesimi.enabled = acik;
    }

    private void Awake()
    {
        tutmaEtkilesimi = GetComponent<XRGrabInteractable>();
        kapakRigidbody = GetComponent<Rigidbody>();

        if (hareketliBataryaPaketi == null)
        {
            Debug.LogError(
                "Hareketli Batarya Paketi alanına Batarya_Paketi_Grup nesnesini ata.",
                this
            );

            kapaliDunyaKonumu = transform.position;
            kapaliDunyaRotasyonu = transform.rotation;
        }
        else
        {
            // Kapağın kapalı pozunu pakete göre kaydet.
            kapaliYerelKonumu =
                hareketliBataryaPaketi.InverseTransformPoint(transform.position);

            kapaliYerelRotasyonu =
                Quaternion.Inverse(hareketliBataryaPaketi.rotation) * transform.rotation;

            HedefPozunuGuncelle();
            Kapali = true;
        }

        if (hologramNesnesi) hologramNesnesi.SetActive(false);
    }

    private void OnEnable()
    {
        if (tutmaEtkilesimi == null)
            return;

        tutmaEtkilesimi.selectEntered.AddListener(KapakTutuldu);
        tutmaEtkilesimi.selectExited.AddListener(KapakBirakildi);
    }

    private void OnDisable()
    {
        if (tutmaEtkilesimi == null)
            return;

        tutmaEtkilesimi.selectEntered.RemoveListener(KapakTutuldu);
        tutmaEtkilesimi.selectExited.RemoveListener(KapakBirakildi);
    }

    private void Update()
    {
        HedefPozunuGuncelle();

        if (hologramNesnesi == null)
            return;

        float uzaklik = Vector3.Distance(transform.position, kapaliDunyaKonumu);
        float aciFarki = Quaternion.Angle(transform.rotation, kapaliDunyaRotasyonu);

        bool konumUygun = uzaklik <= otomatikOturtmaMesafesi;
        bool aciUygun = aciFarki <= izinVerilenAciFarki;
        bool kapakYuvada = Kapali && uzaklik <= kapaliSayilmaMesafesi &&
            aciUygun && !kapakTutuluyor;

        hologramNesnesi.SetActive(!kapakYuvada && !Bekliyor && Kapatilabilir);

        if (!hologramNesnesi.activeSelf)
            return;

        RengiAyarla(konumUygun && aciUygun ? hazirRenk : uzakkenRenk);
    }

    private void HedefPozunuGuncelle()
    {
        if (hareketliBataryaPaketi == null)
            return;

        kapaliDunyaKonumu =
            hareketliBataryaPaketi.TransformPoint(kapaliYerelKonumu);

        kapaliDunyaRotasyonu =
            hareketliBataryaPaketi.rotation * kapaliYerelRotasyonu;

        if (hologramNesnesi != null)
        {
            hologramNesnesi.transform.SetPositionAndRotation(
                kapaliDunyaKonumu,
                kapaliDunyaRotasyonu
            );
        }
    }

    private void KapakTutuldu(SelectEnterEventArgs args)
    {
        Kapali = false;
        kapakTutuluyor = true;

        if (kapakRigidbody == null)
            return;

        kapakRigidbody.useGravity = false;
        kapakRigidbody.isKinematic = true;

    }

    private void KapakBirakildi(SelectExitEventArgs args)
    {
        kapakTutuluyor = false;
        if (!isActiveAndEnabled || kapakRigidbody == null) return;
        HedefPozunuGuncelle();
        bool oturt = Kapatilabilir &&
            Vector3.Distance(transform.position, kapaliDunyaKonumu) <= otomatikOturtmaMesafesi &&
            Quaternion.Angle(transform.rotation, kapaliDunyaRotasyonu) <= izinVerilenAciFarki;
        StartCoroutine(BirakmayiBitir(oturt));
    }

    private IEnumerator BirakmayiBitir(bool oturt)
    {
        Bekliyor = true;
        yield return null;
        Bekliyor = false;
        if (Tutuluyor) yield break;

        Kapali = oturt && Kapatilabilir;
        if (!Kapali && ParkYeri == null)
        {
            transform.SetParent(null, true);
            kapakRigidbody.isKinematic = false;
            kapakRigidbody.useGravity = true;
            yield break;
        }

        HedefPozunuGuncelle();
        kapakRigidbody.useGravity = false;
        kapakRigidbody.isKinematic = true;
        transform.SetParent(Kapali ? hareketliBataryaPaketi : ParkYeri, true);
        transform.SetPositionAndRotation(
            Kapali ? kapaliDunyaKonumu : ParkYeri.position,
            Kapali ? kapaliDunyaRotasyonu : ParkYeri.rotation);
        kapakRigidbody.position = transform.position;
        kapakRigidbody.rotation = transform.rotation;
    }

    private void RengiAyarla(Color renk)
    {
        renk.a = hologramSaydamligi;
        ServisGorseli.Renk(hologramRenderer, renk);
    }
}
