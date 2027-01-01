using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Servis tezgâhındaki kayıtlı pozu korur. XR tutarken aleti hareket ettirmez.
internal sealed class TornavidaYuvasi
{
    private const float GostermeMesafesi = .35f;
    private const float OturtmaMesafesi = .18f;
    private const float DonusPayi = .025f;
    private readonly Transform alet, hedef;
    private readonly Rigidbody govde;
    private readonly XRGrabInteractable tut;
    private readonly ServisGorseli panel;
    private readonly List<Renderer> isaretler = new List<Renderer>(8);
    private bool parkta = true, sonRenkYesil, yuvadanAliniyor;
    private float enUzakMesafe;
    private int islem;
    public bool Birakiliyor { get; private set; }

    public TornavidaYuvasi(Rigidbody govde, XRGrabInteractable tut, ServisGorseli panel)
    {
        this.govde = govde;
        this.tut = tut;
        this.panel = panel;
        alet = govde.transform;

        // Hedef, aletin kardeşidir. Alet eldeyken tezgâhta kalır.
        hedef = AtolyeModeli.Kok(alet.parent, "Tornavida_Yerlesim_Hologrami", alet.localPosition);
        hedef.localRotation = alet.localRotation;
        hedef.localScale = alet.localScale;
        hedef.gameObject.SetActive(false);
        HologramOlustur();

        tut.selectEntered.AddListener(Tutuldu);
        tut.selectExited.AddListener(Birakildi);
    }

    private void HologramOlustur()
    {
        // Hücre hologramının saydam malzemesini ve aletin mevcut meshlerini kullan.
        // Kopyalarda fizik, ses, XR veya tutma bileşeni yoktur.
        var mil = alet.Find("Mil");
        foreach (var ad in new[] { "Akü", "Sap", "Tetik", "Motor", "Mandren", "Uzatma", "Lokma" })
        {
            var parca = alet.Find(ad);
            if (!parca) parca = mil.Find(ad);
            if (!parca) continue;
            var filtre = parca.GetComponent<MeshFilter>();
            if (!filtre || !filtre.sharedMesh) continue;
            GorselEkle(ad, filtre.sharedMesh, alet.InverseTransformPoint(parca.position),
                Quaternion.Inverse(alet.rotation) * parca.rotation, parca.localScale);
        }
        // Tornavida gölgeyi örttüğünde bile hazır rengi tabanın çevresinden okunur.
        var taban = alet.Find("Taban");
        var kutu = taban ? taban.GetComponent<MeshFilter>() : null;
        if (kutu && kutu.sharedMesh)
            GorselEkle("Park_Isareti", kutu.sharedMesh,
                taban.localPosition + Vector3.up * (.003f - taban.localScale.y * .5f),
                Quaternion.identity, new Vector3(.145f,.004f,.185f));
    }

    private void GorselEkle(string ad, Mesh ag, Vector3 konum, Quaternion donus, Vector3 boyut)
    {
        var parca = AtolyeModeli.Kok(hedef, ad, konum);
        parca.localRotation = donus;
        parca.localScale = boyut;
        parca.gameObject.AddComponent<MeshFilter>().sharedMesh = ag;
        var r = parca.gameObject.AddComponent<MeshRenderer>();
        r.sharedMaterial = panel.yuvaIsareti.sharedMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        isaretler.Add(r);
    }

    private float YuvayaMesafe()
    {
        // Sap tezgâhın altındaysa hologram ve otomatik yerleşim devre dışı.
        var fark = alet.position - hedef.position;
        return Vector3.Dot(fark, hedef.up) < -.075f ? float.PositiveInfinity : fark.magnitude;
    }

    public void Guncelle(bool prova)
    {
        if (!hedef || !alet || !tut) return;
        bool elde = tut.isSelected && !Birakiliyor && !prova;
        float mesafe = elde ? YuvayaMesafe() : float.PositiveInfinity;

        // Tezgâhtan alırken işareti yakma. Kısa bir kaldırıp geri koyma
        // hareketinde de elin yön değiştirdiğini algıla, küçük titreşimleri yoksay.
        if (elde && yuvadanAliniyor)
        {
            enUzakMesafe = Mathf.Max(enUzakMesafe, mesafe);
            if (mesafe > GostermeMesafesi || enUzakMesafe - mesafe >= DonusPayi)
                yuvadanAliniyor = false;
        }

        bool goster = elde && !yuvadanAliniyor && mesafe <= GostermeMesafesi;
        bool gorunuyor = hedef.gameObject.activeSelf;
        if (goster != gorunuyor) hedef.gameObject.SetActive(goster);
        if (!goster) return;
        bool yesil = mesafe <= OturtmaMesafesi;
        if (gorunuyor && sonRenkYesil == yesil) return;
        sonRenkYesil = yesil;
        var renk = yesil ? panel.hazirRenk : panel.yaklasmaRengi;
        foreach (var r in isaretler) ServisGorseli.Renk(r, renk);
    }

    private void Tutuldu(SelectEnterEventArgs olay)
    {
        // Elde konumu doğrudan XR belirler. Yalnızca serbest düşüşte ara değerleme kullan.
        govde.interpolation = RigidbodyInterpolation.None;
        // Hemen yeniden tutulursa önceki bırakma artık uygulanmaz.
        ++islem;
        Birakiliyor = false;
        yuvadanAliniyor = parkta;
        enUzakMesafe = 0f;
        parkta = false;
    }

    private void Birakildi(SelectExitEventArgs olay)
    {
        if (!tut || !tut.isActiveAndEnabled || tut.isSelected || !hedef) return;
        bool oturt = YuvayaMesafe() <= OturtmaMesafesi;
        if (hedef.gameObject.activeSelf) hedef.gameObject.SetActive(false);
        Durdur();
        Birakiliyor = true;
        tut.StartCoroutine(BirakmayiBitir(++islem, oturt));
    }

    private IEnumerator BirakmayiBitir(int sira, bool oturt)
    {
        // XR, tutuşu karenin sonunda sonlandırır. Son kararı sonraki karede uygula.
        yield return null;
        if (sira != islem) yield break;
        Birakiliyor = false;
        if (!tut || tut.isSelected || !govde || !alet) yield break;
        if (oturt && hedef)
        {
            Durdur();
            alet.SetParent(hedef.parent, true);
            alet.SetPositionAndRotation(hedef.position, hedef.rotation);
            govde.position = hedef.position;
            govde.rotation = hedef.rotation;
            parkta = true;
        }
        else SerbestBirak();
    }

    public void Durdur()
    {
        govde.interpolation = RigidbodyInterpolation.None;
        govde.useGravity = false;
        if (govde.isKinematic) return;
        govde.linearVelocity = Vector3.zero;
        govde.angularVelocity = Vector3.zero;
        govde.isKinematic = true;
    }

    public void SerbestBirak()
    {
        parkta = false;
        alet.SetParent(null, true);
        govde.isKinematic = false;
        govde.useGravity = true;
        govde.interpolation = RigidbodyInterpolation.Interpolate;
        govde.linearVelocity = Vector3.zero;
        govde.angularVelocity = Vector3.zero;
        govde.WakeUp();
    }

    // F7, simülatörde erişim için aleti eskisi gibi kullanıcının önünde bekletir.
    public void OneGetir(Transform bas)
    {
        ++islem;
        Birakiliyor = false;
        parkta = false;
        Durdur();
        alet.SetParent(null, true);
        alet.SetPositionAndRotation(bas.TransformPoint(.19f,-.2f,.47f), bas.rotation);
        govde.position = alet.position;
        govde.rotation = alet.rotation;
    }

    public void Temizle()
    {
        ++islem;
        if (tut)
        {
            tut.selectEntered.RemoveListener(Tutuldu);
            tut.selectExited.RemoveListener(Birakildi);
        }
        if (hedef) Object.Destroy(hedef.gameObject);
    }
}
