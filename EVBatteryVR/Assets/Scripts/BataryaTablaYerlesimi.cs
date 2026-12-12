using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(XRGrabInteractable))]
[RequireComponent(typeof(Rigidbody))]
public class BataryaTablaYerlesimi : MonoBehaviour
{
    [Header("Yerleştirme Hedefi")]
    [SerializeField] private Transform yuvaNoktasi;
    [SerializeField, Min(0.05f)] private float hologramMesafesi = 0.9f;
    [SerializeField, Min(0.05f)] private float oturtmaMesafesi = 0.35f;
    [SerializeField] private BataryaPaketiGorunumu bataryaGorunumu;

    [Header("Hologram")]
    [SerializeField] private Material hologramMateryali;
    [SerializeField, Range(0.05f, 0.8f)] private float hologramSaydamligi = 0.3f;
    [SerializeField] private Color yaklasiyorRengi = new Color(0.05f, 0.8f, 1f);
    [SerializeField] private Color hazirRengi = new Color(0.1f, 1f, 0.25f);

    private XRGrabInteractable tutmaEtkilesimi;
    private Rigidbody bataryaRigidbody;
    private GameObject hologramKoku;
    private readonly List<MeshRenderer> hologramRenderlari =
        new List<MeshRenderer>();
    private MaterialPropertyBlock renkBloku;
    private bool tutuluyor;

    private void Awake()
    {
        tutmaEtkilesimi = GetComponent<XRGrabInteractable>();
        bataryaRigidbody = GetComponent<Rigidbody>();
        if (bataryaGorunumu == null)
            bataryaGorunumu = GetComponent<BataryaPaketiGorunumu>();
        renkBloku = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        if (tutmaEtkilesimi == null)
            return;

        tutmaEtkilesimi.selectEntered.AddListener(BataryaTutuldu);
        tutmaEtkilesimi.selectExited.AddListener(BataryaBirakildi);
    }

    private void Start()
    {
        if (yuvaNoktasi == null)
        {
            Debug.LogError("Batarya yerleştirme hedefi atanmamış.", this);
            return;
        }

        if (bataryaGorunumu == null)
        {
            Debug.LogError(
                "BataryaPaketiGorunumu atanmamış. Hücre modunun değişmesi için Inspector'dan bu bileşeni bağlayın.",
                this
            );
        }

        if (hologramMateryali == null)
        {
            Debug.LogError("Batarya hologram materyali atanmamış.", this);
            return;
        }
        HologramOlustur();
    }

    private void OnDisable()
    {
        if (tutmaEtkilesimi == null)
            return;

        tutmaEtkilesimi.selectEntered.RemoveListener(BataryaTutuldu);
        tutmaEtkilesimi.selectExited.RemoveListener(BataryaBirakildi);
    }

    private void OnDestroy()
    {
        if (hologramKoku != null)
            Destroy(hologramKoku);
    }

    private void Update()
    {
        if (hologramKoku == null || yuvaNoktasi == null || !tutuluyor)
        {
            if (hologramKoku != null && hologramKoku.activeSelf)
                hologramKoku.SetActive(false);
            return;
        }

        float uzaklik = Vector3.Distance(transform.position, yuvaNoktasi.position);
        bool goster = uzaklik <= hologramMesafesi;

        if (hologramKoku.activeSelf != goster)
            hologramKoku.SetActive(goster);

        if (!goster)
            return;

        hologramKoku.transform.SetPositionAndRotation(
            yuvaNoktasi.position,
            yuvaNoktasi.rotation
        );
        hologramKoku.transform.localScale = transform.lossyScale;

        Color renk = uzaklik <= oturtmaMesafesi
            ? hazirRengi
            : yaklasiyorRengi;

        HologramRenginiAyarla(renk);
    }

    private void BataryaTutuldu(SelectEnterEventArgs args)
    {
        tutuluyor = true;

        // Batarya platforma sabitlenmişse eldeyken platformdan ayrılır.
        if (yuvaNoktasi != null && transform.parent == yuvaNoktasi.parent)
            transform.SetParent(null, true);

        if (bataryaRigidbody != null)
        {
            bataryaRigidbody.linearVelocity = Vector3.zero;
            bataryaRigidbody.angularVelocity = Vector3.zero;
            bataryaRigidbody.useGravity = false;
            bataryaRigidbody.isKinematic = true;
        }

        if (bataryaGorunumu != null)
            bataryaGorunumu.TamirModunuAyarla(false);
    }

    private void BataryaBirakildi(SelectExitEventArgs args)
    {
        tutuluyor = false;

        if (hologramKoku != null)
            hologramKoku.SetActive(false);

        if (yuvaNoktasi == null)
            return;

        float uzaklik = Vector3.Distance(transform.position, yuvaNoktasi.position);
        bool yuvayaYakin = uzaklik <= oturtmaMesafesi;

        if (yuvayaYakin)
        {
            transform.SetParent(yuvaNoktasi.parent, true);
            transform.SetPositionAndRotation(
                yuvaNoktasi.position,
                yuvaNoktasi.rotation
            );
            if (bataryaGorunumu != null)
                bataryaGorunumu.TamirModunuAyarla(true);
        }
        else if (bataryaGorunumu != null)
        {
            bataryaGorunumu.TamirModunuAyarla(false);
        }

        if (bataryaRigidbody != null)
        {
            bataryaRigidbody.linearVelocity = Vector3.zero;
            bataryaRigidbody.angularVelocity = Vector3.zero;
            bataryaRigidbody.useGravity = false;
            bataryaRigidbody.isKinematic = true;
        }
    }

    private void HologramOlustur()
    {
        hologramKoku = new GameObject("Batarya_Yerlesim_Hologrami");

        MeshFilter[] kaynakFiltreler = GetComponentsInChildren<MeshFilter>(true);
        Vector3 kokDunyaOlcegi = transform.lossyScale;

        foreach (MeshFilter kaynak in kaynakFiltreler)
        {
            if (kaynak.sharedMesh == null)
                continue;

            MeshRenderer kaynakRenderer = kaynak.GetComponent<MeshRenderer>();
            if (kaynakRenderer == null)
                continue;

            GameObject parca = new GameObject(kaynak.name + "_Hologram");
            parca.transform.SetParent(hologramKoku.transform, false);
            parca.transform.localPosition = transform.InverseTransformPoint(
                kaynak.transform.position
            );
            parca.transform.localRotation =
                Quaternion.Inverse(transform.rotation) * kaynak.transform.rotation;
            parca.transform.localScale = OlcekBol(
                kaynak.transform.lossyScale,
                kokDunyaOlcegi
            );

            MeshFilter hologramFiltre = parca.AddComponent<MeshFilter>();
            hologramFiltre.sharedMesh = kaynak.sharedMesh;

            MeshRenderer hologramRenderer = parca.AddComponent<MeshRenderer>();
            int materyalSayisi = Mathf.Max(1, kaynak.sharedMesh.subMeshCount);
            Material[] materyaller = new Material[materyalSayisi];

            for (int i = 0; i < materyaller.Length; i++)
                materyaller[i] = hologramMateryali;

            hologramRenderer.sharedMaterials = materyaller;
            hologramRenderer.shadowCastingMode = ShadowCastingMode.Off;
            hologramRenderer.receiveShadows = false;
            hologramRenderer.enabled = kaynakRenderer.enabled;
            hologramRenderlari.Add(hologramRenderer);
        }

        if (hologramRenderlari.Count == 0)
        {
            Debug.LogWarning(
                "Batarya paketi altında hologram için MeshRenderer bulunamadı.",
                this
            );
            Destroy(hologramKoku);
            hologramKoku = null;
            return;
        }

        HologramRenginiAyarla(yaklasiyorRengi);
        hologramKoku.SetActive(false);
    }

    private void HologramRenginiAyarla(Color renk)
    {
        renk.a = hologramSaydamligi;

        foreach (MeshRenderer renderer in hologramRenderlari)
        {
            if (renderer == null)
                continue;
            renkBloku.Clear();
            renkBloku.SetColor("_BaseColor", renk);
            renkBloku.SetColor("_Color", renk);
            renderer.SetPropertyBlock(renkBloku);
        }
    }

    private static Vector3 OlcekBol(Vector3 a, Vector3 b)
    {
        return new Vector3(
            b.x == 0f ? a.x : a.x / b.x,
            b.y == 0f ? a.y : a.y / b.y,
            b.z == 0f ? a.z : a.z / b.z
        );
    }
}
