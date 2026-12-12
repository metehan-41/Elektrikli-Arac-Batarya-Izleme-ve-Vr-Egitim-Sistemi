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

    private GameObject hologramNesnesi;
    private MeshRenderer hologramRenderer;
    private Material hologramMateryali;
    private bool kapakTutuluyor;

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
        }

        HologramOlustur();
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

    private void OnDestroy()
    {
        if (hologramMateryali != null)
            Destroy(hologramMateryali);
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
        bool kapakYuvada =
            uzaklik <= kapaliSayilmaMesafesi &&
            aciUygun &&
            !kapakTutuluyor;

        hologramNesnesi.SetActive(!kapakYuvada);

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
        kapakTutuluyor = true;

        if (kapakRigidbody == null)
            return;

        kapakRigidbody.useGravity = false;
        kapakRigidbody.isKinematic = true;
       
    }

    private void KapakBirakildi(SelectExitEventArgs args)
    {
        float uzaklik = Vector3.Distance(transform.position, kapaliDunyaKonumu);
        bool yuvayaYakin = uzaklik <= otomatikOturtmaMesafesi;

        kapakTutuluyor = false;

        if (kapakRigidbody == null)
            return;

        kapakRigidbody.linearVelocity = Vector3.zero;
        kapakRigidbody.angularVelocity = Vector3.zero;

        if (yuvayaYakin)
        {
            kapakRigidbody.useGravity = false;
            kapakRigidbody.isKinematic = true;
            StartCoroutine(YuvayaOturt());
        }
        else
        {
            kapakRigidbody.isKinematic = false;
            kapakRigidbody.useGravity = true;
        }
    }
    private IEnumerator YuvayaOturt()
    {
        yield return new WaitForFixedUpdate();

        transform.SetPositionAndRotation(kapaliDunyaKonumu, kapaliDunyaRotasyonu);

        kapakRigidbody.position = kapaliDunyaKonumu;
        kapakRigidbody.rotation = kapaliDunyaRotasyonu;
        kapakRigidbody.linearVelocity = Vector3.zero;
        kapakRigidbody.angularVelocity = Vector3.zero;
    }
    private void HologramOlustur()
    {
        MeshFilter kaynakMesh = GetComponent<MeshFilter>();

        if (kaynakMesh == null || kaynakMesh.sharedMesh == null)
        {
            Debug.LogWarning(
                "Kapakta Mesh Filter bulunamadı; yerleşim hologramı oluşturulamadı.",
                this
            );
            return;
        }

        hologramNesnesi = new GameObject("Kapak_Yerlesim_Hologrami");
        hologramNesnesi.transform.SetPositionAndRotation(
            kapaliDunyaKonumu,
            kapaliDunyaRotasyonu
        );
        hologramNesnesi.transform.localScale = transform.lossyScale;

        MeshFilter hologramMesh = hologramNesnesi.AddComponent<MeshFilter>();
        hologramMesh.sharedMesh = kaynakMesh.sharedMesh;

        hologramRenderer = hologramNesnesi.AddComponent<MeshRenderer>();
        hologramRenderer.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;
        hologramRenderer.receiveShadows = false;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");

        if (shader == null)
            shader = Shader.Find("Unlit/Color");

        if (shader == null)
        {
            Debug.LogWarning("Hologram için Unlit shader bulunamadı.", this);
            Destroy(hologramNesnesi);
            hologramNesnesi = null;
            return;
        }

        hologramMateryali = new Material(shader);
        hologramMateryali.name = "Kapak_Yerlesim_Hologrami_Materyali";
        hologramMateryali.renderQueue =
            (int)UnityEngine.Rendering.RenderQueue.Transparent;

        hologramMateryali.SetFloat("_Surface", 1f);
        hologramMateryali.SetFloat("_Blend", 0f);
        hologramMateryali.SetFloat("_ZWrite", 0f);
        hologramMateryali.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        hologramMateryali.SetOverrideTag("RenderType", "Transparent");
        hologramMateryali.SetInt(
            "_SrcBlend",
            (int)UnityEngine.Rendering.BlendMode.SrcAlpha
        );
        hologramMateryali.SetInt(
            "_DstBlend",
            (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha
        );

        hologramRenderer.sharedMaterial = hologramMateryali;
        RengiAyarla(uzakkenRenk);
        hologramNesnesi.SetActive(false);
    }

    private void RengiAyarla(Color renk)
    {
        if (hologramMateryali == null)
            return;

        renk.a = hologramSaydamligi;

        if (hologramMateryali.HasProperty("_BaseColor"))
            hologramMateryali.SetColor("_BaseColor", renk);

        if (hologramMateryali.HasProperty("_Color"))
            hologramMateryali.SetColor("_Color", renk);
    }
}