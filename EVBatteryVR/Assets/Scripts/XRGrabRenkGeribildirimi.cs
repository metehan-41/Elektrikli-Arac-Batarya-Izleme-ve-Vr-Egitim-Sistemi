using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// XR ile tutulabilen nesnenin tüm alt görsellerini hover/tutma durumunda vurgular.
/// Hücrelerde telemetri rengi temel renk olarak korunur.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class XRGrabRenkGeribildirimi : MonoBehaviour
{
    [Header("Etkileşim Renkleri")]
    [SerializeField] private Color uzerineGelmeRengi = new Color(0.2f, 0.85f, 1f);
    [SerializeField] private Color tutulmaRengi = new Color(1f, 0.45f, 0.05f);
    [SerializeField, Range(0f, 1f)] private float uzerineGelmeKarismasi = 0.5f;
    [SerializeField, Range(0f, 1f)] private float tutulmaKarismasi = 0.75f;

    private XRGrabInteractable tutmaEtkilesimi;
    private Renderer[] nesneRendererlari;
    private Color[][] temelRenkler;
    private bool uzerinde;
    private bool tutuluyor;

    private void Awake()
    {
        tutmaEtkilesimi = GetComponent<XRGrabInteractable>();
        nesneRendererlari = GetComponentsInChildren<Renderer>(true);
        temelRenkler = new Color[nesneRendererlari.Length][];

        for (int i = 0; i < nesneRendererlari.Length; i++)
        {
            Material[] malzemeler = nesneRendererlari[i].sharedMaterials;
            temelRenkler[i] = new Color[malzemeler.Length];

            for (int j = 0; j < malzemeler.Length; j++)
                temelRenkler[i][j] = MalzemeRenginiOku(malzemeler[j]);
        }
    }

    private void OnEnable()
    {
        if (tutmaEtkilesimi == null)
            return;

        tutmaEtkilesimi.firstHoverEntered.AddListener(UzerineGelindi);
        tutmaEtkilesimi.lastHoverExited.AddListener(UzerindenCikildi);
        tutmaEtkilesimi.selectEntered.AddListener(Tutuldu);
        tutmaEtkilesimi.selectExited.AddListener(Birakildi);
    }

    private void OnDisable()
    {
        if (tutmaEtkilesimi == null)
            return;

        tutmaEtkilesimi.firstHoverEntered.RemoveListener(UzerineGelindi);
        tutmaEtkilesimi.lastHoverExited.RemoveListener(UzerindenCikildi);
        tutmaEtkilesimi.selectEntered.RemoveListener(Tutuldu);
        tutmaEtkilesimi.selectExited.RemoveListener(Birakildi);
        VurguyuUygula(Color.white, 0f);
    }

    /// <summary>Hücre telemetrisinden gelen normal/uyarı/kritik rengini günceller.</summary>
    public void TemelRengiAyarla(Color renk)
    {
        for (int i = 0; i < temelRenkler.Length; i++)
        {
            for (int j = 0; j < temelRenkler[i].Length; j++)
                temelRenkler[i][j] = renk;
        }

        RengiGuncelle();
    }

    private void UzerineGelindi(HoverEnterEventArgs args)
    {
        uzerinde = true;
        RengiGuncelle();
    }

    private void UzerindenCikildi(HoverExitEventArgs args)
    {
        uzerinde = false;
        RengiGuncelle();
    }

    private void Tutuldu(SelectEnterEventArgs args)
    {
        tutuluyor = true;
        RengiGuncelle();
    }

    private void Birakildi(SelectExitEventArgs args)
    {
        tutuluyor = false;
        RengiGuncelle();
    }

    private void RengiGuncelle()
    {
        if (tutuluyor)
            VurguyuUygula(tutulmaRengi, tutulmaKarismasi);
        else if (uzerinde)
            VurguyuUygula(uzerineGelmeRengi, uzerineGelmeKarismasi);
        else
            VurguyuUygula(Color.white, 0f);
    }

    private void VurguyuUygula(Color vurgu, float karisim)
    {
        if (nesneRendererlari == null)
            return;

        for (int i = 0; i < nesneRendererlari.Length; i++)
        {
            Renderer renderer = nesneRendererlari[i];
            if (renderer == null)
                continue;

            for (int j = 0; j < temelRenkler[i].Length; j++)
            {
                MaterialPropertyBlock blok = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(blok, j);
                Color renk = Color.Lerp(temelRenkler[i][j], vurgu, karisim);
                blok.SetColor("_BaseColor", renk);
                blok.SetColor("_Color", renk);
                renderer.SetPropertyBlock(blok, j);
            }
        }
    }

    private static Color MalzemeRenginiOku(Material malzeme)
    {
        if (malzeme == null)
            return Color.white;

        if (malzeme.HasProperty("_BaseColor"))
            return malzeme.GetColor("_BaseColor");

        if (malzeme.HasProperty("_Color"))
            return malzeme.GetColor("_Color");

        return Color.white;
    }
}
