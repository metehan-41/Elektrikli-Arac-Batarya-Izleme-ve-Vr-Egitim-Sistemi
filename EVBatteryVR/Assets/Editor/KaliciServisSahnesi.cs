using System;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Sadece Edit modundaki menüden çalışır. Oluşan tüm parçalar normal sahne nesneleridir.
internal sealed class KaliciServisSahnesi
{
    private const string Grup = "Servis sahnesini kalıcı kur";
    private const string Klasor = "Assets/Materials/Servis";
    private static readonly Color Lacivert = new Color32(14, 29, 43, 255);
    private static readonly Color Nane = new Color32(74, 236, 192, 255);
    private static readonly Color Acik = new Color32(231, 243, 250, 255);
    private static readonly Color Cizgi = new Color32(66, 94, 112, 255);

    private readonly TMP_FontAsset font;
    private readonly Material metal, lastik, celik, kirmizi, mavi, turkuaz, hucre, yedek, isaret;

    private KaliciServisSahnesi(TMP_FontAsset font, Material ornek)
    {
        this.font = font;
        if (!AssetDatabase.IsValidFolder(Klasor))
        {
            AssetDatabase.CreateFolder("Assets/Materials", "Servis");
            if (!AssetDatabase.IsValidFolder(Klasor))
                throw new InvalidOperationException("Servis malzeme klasörü oluşturulamadı.");
        }
        metal = Malzeme("Antrasit", new Color32(48, 66, 81, 255), .48f);
        lastik = Malzeme("Kaucuk", new Color32(24, 35, 44, 255), 0f);
        celik = Malzeme("Fircalanmis_Celik", new Color32(171, 192, 201, 255), .65f);
        kirmizi = Malzeme("Arizali_Tepsisi", new Color32(205, 55, 47, 255), .08f);
        mavi = Malzeme("Yedek_Tepsisi", new Color32(18, 103, 180, 255), .08f);
        turkuaz = Malzeme("Serit", Nane, .1f);
        hucre = Malzeme("Hucre", new Color(.2f, .7f, .25f), .15f);
        yedek = Malzeme("Yedek_Hucre", new Color(.08f, .64f, 1f), .15f);
        isaret = Malzeme("Hologram", new Color(.04f, .83f, 1f, .28f), 0f, ornek);
    }

    // Yeni malzemeler proje varlığıdır. Sonradan yapılan düzenlemeler korunur.
    private static Material Malzeme(string ad, Color renk, float metalik, Material ornek = null)
    {
        string yol = Klasor + "/Mat_Servis_" + ad + ".mat";
        var eski = AssetDatabase.LoadAssetAtPath<Material>(yol);
        if (eski) return eski;
        if (AssetDatabase.LoadMainAssetAtPath(yol) || System.IO.File.Exists(yol))
            throw new InvalidOperationException(yol + " yolunda başka bir dosya var.");
        bool saydam = ornek != null;
        var shader = saydam && ornek.shader && ornek.shader.name == "Universal Render Pipeline/Unlit"
            ? ornek.shader : Shader.Find(saydam ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
        if (!shader) throw new InvalidOperationException("URP Lit ve Unlit shader ayarlarını kontrol et.");
        var m = new Material(shader) { name = "Mat_Servis_" + ad };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", renk);
        if (m.HasProperty("_Color")) m.SetColor("_Color", renk);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metalik);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", metalik > 0f ? .38f : .12f);
        if (saydam)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        AssetDatabase.CreateAsset(m, yol);
        if (!AssetDatabase.Contains(m)) throw new InvalidOperationException(yol + " oluşturulamadı.");
        AssetDatabase.SaveAssetIfDirty(m);
        return m;
    }

    private static T Ekle<T>(Transform t) where T : Component
    {
        var b = Undo.AddComponent<T>(t.gameObject);
        if (!b) throw new InvalidOperationException(t.name + " üzerine " + typeof(T).Name + " eklenemedi.");
        Undo.RegisterCompleteObjectUndo(b, Grup);
        return b;
    }

    private static Transform Bagla(GameObject go, Transform kok, Vector3 yer)
    {
        Undo.RegisterCreatedObjectUndo(go, Grup);
        Undo.SetTransformParent(go.transform, kok, Grup);
        Undo.RegisterCompleteObjectUndo(go.transform, Grup);
        go.transform.SetLocalPositionAndRotation(yer, Quaternion.identity);
        go.transform.localScale = Vector3.one;
        return go.transform;
    }

    private static Transform Nokta(Transform kok, string ad, Vector3 yer) =>
        Bagla(new GameObject(ad), kok, yer);

    private static MeshRenderer Parca(Transform kok, string ad, Vector3 yer, Vector3 boy,
        Material mat, bool fizik = false, PrimitiveType tip = PrimitiveType.Cube)
    {
        var go = GameObject.CreatePrimitive(tip);
        go.name = ad;
        // Yalnızca bu yeni dekorun varsayılan collider'ı kaldırılır.
        if (!fizik) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        Transform t = Bagla(go, kok, yer);
        t.localScale = boy;
        var r = go.GetComponent<MeshRenderer>();
        Undo.RegisterCompleteObjectUndo(r, Grup);
        r.sharedMaterial = mat;
        if (mat.renderQueue >= (int)RenderQueue.Transparent)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        return r;
    }

    private static RectTransform Alan(Transform kok, string ad, float x, float y, float w, float h)
    {
        var go = new GameObject(ad, typeof(RectTransform));
        int ui = LayerMask.NameToLayer("UI");
        go.layer = ui >= 0 ? ui : kok.gameObject.layer;
        var r = (RectTransform)Bagla(go, kok, Vector3.zero);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition3D = new Vector3(x, y, 0f);
        return r;
    }

    private static Image Zemin(RectTransform alan, Color renk)
    {
        var resim = Ekle<Image>(alan);
        resim.raycastTarget = false;
        resim.color = renk;
        return resim;
    }

    private static void Serit(Transform kok, string ad, float x, float y, float w, float h, Color renk) =>
        Zemin(Alan(kok, ad, x, y, w, h), renk);

    private TMP_Text Yazi(RectTransform alan, string metin, float boy, Color renk,
        TextAlignmentOptions hiza = TextAlignmentOptions.Left, bool kalin = false)
    {
        var t = Ekle<TextMeshProUGUI>(alan);
        t.font = font;
        t.raycastTarget = false;
        t.alignment = hiza;
        t.fontStyle = kalin ? FontStyles.Bold : FontStyles.Normal;
        t.fontSize = boy;
        t.enableAutoSizing = true;
        t.fontSizeMin = boy * .68f;
        t.fontSizeMax = boy;
        t.color = renk;
        t.text = metin;
        // Bu alan yalnızca yeni etiket içindir. Türkçe karakterlere ait ek
        // yazı tipi parçalarını da aynı geri alma grubuna kaydet.
        t.ForceMeshUpdate(true, true);
        foreach (var parca in t.GetComponentsInChildren<TMP_SubMeshUI>(true))
        {
            if (parca.transform.parent == alan)
                Undo.RegisterCreatedObjectUndo(parca.gameObject, Grup);
        }
        return t;
    }

    // Liftin mevcut üç düğmesine ve olaylarına dokunmadan dördüncü düğmeyi ekle.
    private void Kumanda(ServisGorseli s, Transform panel, BataryaServisAkisi akis)
    {
        var bilgi = Alan(panel, "Servis_Bilgisi", 0, 286, 456, 182);
        Zemin(bilgi, Lacivert);
        Serit(bilgi, "Sol_Vurgu", -225, 0, 6, 182, Nane);
        Serit(bilgi, "Ayirici", 0, 23, 406, 2, Cizgi);
        var ikon = Alan(bilgi, "Paket_Simgesi", -176, 56, 50, 26);
        Zemin(ikon, Nane);
        Serit(ikon, "Kutup", 27, 0, 5, 11, Nane);
        for (int i = 0; i < 3; i++)
            Serit(ikon, "Bolme_" + (i + 1), -14 + i * 14, 0, 10, 18, Lacivert);
        s.baslik = Yazi(Alan(bilgi, "Paket_Durumu", 39, 56, 338, 48),
            "PAKET ARAÇTA", 28, Nane, TextAlignmentOptions.Left, true);
        s.aciklama = Yazi(Alan(bilgi, "Sonraki_Adim", 3, -32, 404, 90),
            "Aracı liftin servis konumuna kaldır.", 25, Acik);

        var btn = Alan(panel, "Btn_Paket_Aktar", 0, -228, 240, 85);
        var resim = Zemin(btn, Color.white);
        resim.raycastTarget = true;
        var aktar = Ekle<Button>(btn);
        aktar.targetGraphic = resim;
        aktar.transition = Selectable.Transition.ColorTint;
        var renkler = aktar.colors;
        renkler.normalColor = Nane;
        renkler.highlightedColor = new Color32(146, 255, 220, 255);
        renkler.pressedColor = new Color32(37, 193, 153, 255);
        renkler.selectedColor = renkler.highlightedColor;
        renkler.disabledColor = new Color32(157, 180, 192, 255);
        aktar.colors = renkler;
        s.butonMetni = Yazi(Alan(btn, "Aktarim_Metni", 0, 0, 218, 70), "TABLAYA AL",
            27, Lacivert, TextAlignmentOptions.Center, true);
        UnityEventTools.AddPersistentListener(aktar.onClick, akis.Aktar);
        EditorUtility.SetDirty(aktar);
        s.aktar = aktar;
    }

    private static RectTransform Pano(Transform kok, string ad, Vector3 yer, float w, float h)
    {
        var r = Alan(kok, ad, 0, 0, w, h);
        var canvas = Ekle<Canvas>(r);
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 |
            AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
        if (Camera.main) canvas.worldCamera = Camera.main;
        r.sizeDelta = new Vector2(w, h);
        r.localPosition = yer;
        r.localRotation = Quaternion.identity;
        r.localScale = Vector3.one * .001f;
        return r;
    }

    private void Yonerge(ServisGorseli s)
    {
        var pano = Pano(s.transform, "Servis_Yonergesi", new Vector3(0, .565f, -.89f), 936, 214);
        pano.localRotation = Quaternion.Euler(0, 180, 0);
        Zemin(pano, Lacivert);
        Serit(pano, "Ust_Serit", 0, 103, 936, 8, Nane);
        Serit(pano, "Dikey_Cizgi", -297, 0, 2, 150, Cizgi);
        Yazi(Alan(pano, "Istasyon_No", -380, 15, 142, 114), "01", 88, Nane,
            TextAlignmentOptions.Center, true);
        Yazi(Alan(pano, "Istasyon_Etiketi", -380, -54, 138, 41), "SERVİS", 28, Acik,
            TextAlignmentOptions.Center, true);
        Yazi(Alan(pano, "Islem_Basligi", 84, 57, 696, 52), "BATARYA BAKIMI", 30, Nane,
            TextAlignmentOptions.Left, true);
        s.tezgahMetni = Yazi(Alan(pano, "Gorev_Metni", 84, -28, 696, 112),
            "Kapağı kaldır ve standa bırak.", 40, Acik);
        s.yonerge = pano;
    }

    private HucreYuvasi Hucre(Transform kok, string ad, Vector3 yer, Vector3 olcek, Material mat, int id = -1)
    {
        var t = Parca(kok, ad, yer, olcek, mat, true).transform;
        var rb = Ekle<Rigidbody>(t);
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        var tutma = Ekle<XRGrabInteractable>(t);
        tutma.enabled = false;
        tutma.throwOnDetach = false;
        tutma.trackRotation = false;
        tutma.trackScale = false;
        tutma.retainTransformParent = false;
        tutma.colliders.Clear();
        tutma.colliders.Add(t.GetComponent<BoxCollider>());
        Ekle<XRGrabRenkGeribildirimi>(t);
        var h = Ekle<HucreYuvasi>(t);

        // Plaka hücreyle birlikte taşınır. UI üzerinde raycaster veya fizik gövdesi yoktur.
        // Yerel eksenler, üst yüze döndürülen etikette X, Z, Y sırasına geçer.
        var levha = Pano(t, "Kimlik_Plakasi", new Vector3(0, .509f, 0), 162, 64);
        levha.localRotation = Quaternion.Euler(90, 180, 0);
        levha.localScale = new Vector3(.001f / olcek.x, .001f / olcek.z, .001f / olcek.y);
        Zemin(levha, Lacivert);
        Serit(levha, "Sol_Serit", -78, 0, 6, 64, Nane);
        h.kimlikEtiketi = Yazi(Alan(levha, "Kimlik", -25, 0, 90, 59),
            id < 0 ? "YDK" : id.ToString("00"), 43, Acik, TextAlignmentOptions.Center, true);
        for (int i = 0; i < 3; i++)
            Serit(levha, "Kademe_" + (i + 1), 30 + i * 13, 0, 8, 29, Nane);
        EditorUtility.SetDirty(h);
        return h;
    }

    private void HucreleriYerlestir(BataryaPaketiGorunumu g)
    {
        var hucreler = new HucreYuvasi[BataryaPaketiGorunumu.HucreSayisi];
        for (int i = 0; i < hucreler.Length; i++)
            hucreler[i] = Hucre(g.HucreMerkezi, "Hucre_" + i, g.IlkYuvaKonumu(i), g.HucreOlcegi, hucre, i);
        var veri = new SerializedObject(g);
        var liste = veri.FindProperty("sahneHucreleri");
        liste.arraySize = hucreler.Length;
        for (int i = 0; i < liste.arraySize; i++)
            liste.GetArrayElementAtIndex(i).objectReferenceValue = hucreler[i];
        veri.ApplyModifiedProperties();
    }

    private void KapakStandi(ServisGorseli s, Vector3 boy)
    {
        var sol = Nokta(s.tezgah, "Kapak_Standi", new Vector3(-1.28f, 0, 0));
        float en = boy.x + .046f;
        float derinlik = boy.z + .044f;
        Parca(sol, "Alt_Sase", new Vector3(0, .074f, 0), new Vector3(en, .04f, derinlik), metal);
        for (int i = -1; i <= 1; i += 2)
        {
            string taraf = i < 0 ? "Sol" : "Sag";
            Parca(sol, "Destek_" + taraf, new Vector3(.48f, .015f, i * .47f),
                new Vector3(.76f, .078f, .062f), celik);
            Parca(sol, "Kaydirmaz_" + taraf, new Vector3(i * en * .29f, .097f, 0),
                new Vector3(.095f, .006f, derinlik - .08f), lastik);
            Parca(sol, "Kenar_" + taraf, new Vector3(i * (en * .5f - .008f), .108f, 0),
                new Vector3(.016f, .028f, derinlik), celik);
            Parca(sol, "Isaret_" + taraf, new Vector3(0, .0955f, i * (derinlik / 2 - .013f)),
                new Vector3(.54f, .003f, .012f), turkuaz);
        }
        s.kapakStandi = Nokta(sol, "Kapak_Oturma_Noktasi", new Vector3(0, .1f + boy.y / 2, 0));
    }

    private Transform Bolme(Transform raf, bool arizali, float yukseklik)
    {
        var bolme = Nokta(raf, arizali ? "Arizali_Bolmesi" : "Yedek_Bolmesi",
            new Vector3(0, 0, arizali ? .26f : -.26f));
        Parca(bolme, "Renkli_Tepsi", new Vector3(0, .107f, 0), new Vector3(.44f, .014f, .47f),
            arizali ? kirmizi : mavi);
        var plaka = Pano(bolme, "Bolme_Etiketi", new Vector3(0, .116f, .193f), 406, 58);
        plaka.localRotation = Quaternion.Euler(90, 180, 0);
        Yazi(Alan(plaka, "Etiket", 0, 0, 400, 56), arizali ? "ARIZALI" : "YEDEK",
            37, Color.white, TextAlignmentOptions.Center, true);
        return Nokta(bolme, "Hucre_Merkezi", new Vector3(0, .115f + yukseklik * .5f, 0));
    }

    private void HucreSehpasi(ServisGorseli s, Vector3 boy)
    {
        var raf = Nokta(s.tezgah, "Hucre_Sehpasi", new Vector3(.87f, 0, 0));
        Parca(raf, "Gövde", new Vector3(0, .07f, 0), new Vector3(.53f, .06f, 1.11f), metal);
        Parca(raf, "Ayirici", new Vector3(0, .113f, 0), new Vector3(.48f, .026f, .018f), celik);
        for (int i = -1; i <= 1; i += 2)
        {
            string taraf = i < 0 ? "On" : "Arka";
            Parca(raf, "Travers_" + taraf, new Vector3(-.235f, .009f, i * .35f),
                new Vector3(.46f, .062f, .05f), celik);
            for (int j = -1; j <= 1; j += 2)
                Parca(raf, "Pim_" + taraf + (j < 0 ? "_Sol" : "_Sag"),
                    new Vector3(j * .241f, .102f, i * .524f), new Vector3(.021f, .002f, .021f),
                    celik, false, PrimitiveType.Cylinder);
        }
        s.arizaliAlani = Bolme(raf, true, boy.y);
        var yuva = Bolme(raf, false, boy.y);
        s.yedek = Hucre(yuva, "Yedek_Hucre", Vector3.zero, boy, yedek);
    }

    private void Isaretler(ServisGorseli s, BataryaPaketiGorunumu g,
        BataryaKasaKapakYuvasi kapak, Transform paket, Transform arac)
    {
        // Düzenleme sırasında kapak ve hücre hedeflerini boş tabla üzerinde göster.
        // Play'de etkin hedefler kendilerine ait gerçek yuvaya hizalanır.
        var k = kapak.transform;
        var hayalet = Parca(s.transform, "Kapak_Yerlesim_Hologrami",
            paket.InverseTransformPoint(k.position), k.lossyScale, isaret);
        hayalet.transform.localRotation = Quaternion.Inverse(paket.rotation) * k.rotation;
        if (k.TryGetComponent<MeshFilter>(out var kaynak) && kaynak.sharedMesh)
            hayalet.GetComponent<MeshFilter>().sharedMesh = kaynak.sharedMesh;
        var bag = new SerializedObject(kapak);
        bag.FindProperty("hologramRenderer").objectReferenceValue = hayalet;
        bag.ApplyModifiedProperties();

        s.yuvaIsareti = Parca(s.tezgah, "Hucre_Yuva_Hologrami",
            paket.InverseTransformPoint(g.HucreMerkezi.position), g.HucreOlcegi * .97f, isaret);
        s.hedef = Parca(arac, "Tabla_Hizalama_Hologrami", new Vector3(0, -.012f, 0),
            new Vector3(1.06f, .014f, 1.44f), isaret);
    }

    private static void ParkEt(BataryaServisAkisi akis, Transform tabla, Transform yuva, Transform arac)
    {
        var ayar = new SerializedObject(akis);
        float en = ayar.FindProperty("calismaMesafesi").floatValue;
        float boy = ayar.FindProperty("boyunaAciklik").floatValue;
        float park = ayar.FindProperty("parkMesafesi").floatValue;
        var fark = Vector3.ProjectOnPlane(arac.position - yuva.position, Vector3.up);
        var uzaklik = Quaternion.Inverse(arac.rotation) * fark;
        if (Mathf.Abs(uzaklik.x) >= en || Mathf.Abs(uzaklik.z) >= boy) return;
        var yon = Vector3.ProjectOnPlane(arac.forward, Vector3.up).normalized;
        Undo.RegisterCompleteObjectUndo(tabla, Grup);
        tabla.position += fark + yon * Mathf.Max(park, boy + .3f);
        if (PrefabUtility.IsPartOfPrefabInstance(tabla)) PrefabUtility.RecordPrefabInstancePropertyModifications(tabla);
    }

    public static ServisGorseli Kur(BataryaServisAkisi akis, Button indir, BataryaPaketiGorunumu g,
        BataryaKasaKapakYuvasi kapak, Transform tabla, Transform hareketli, Transform arac,
        Transform yuva, Material ornek)
    {
        var font = indir.GetComponentInChildren<TMP_Text>(true).font;
        if (!font) throw new InvalidOperationException("Lift düğmesinde yazı tipi bulunamadı.");
        if (!yuva.IsChildOf(hareketli) || !hareketli.IsChildOf(tabla))
            throw new InvalidOperationException("BataryaYuvaNoktasi, hareketli platform altında olmalı.");
        if ((hareketli.lossyScale - Vector3.one).sqrMagnitude > .0001f)
            throw new InvalidOperationException("Tabla_Hareketli_Grup dünya ölçeği (1, 1, 1) olmalı.");
        if (g.HucreOlcegi.x <= 0 || g.HucreOlcegi.y <= 0 || g.HucreOlcegi.z <= 0)
            throw new InvalidOperationException("Hücre ölçülerini kontrol et.");
        var tasarim = new KaliciServisSahnesi(font, ornek);
        ParkEt(akis, tabla, yuva, arac);
        var kok = Nokta(hareketli, "Servis_Istasyonu", hareketli.InverseTransformPoint(yuva.position));
        kok.rotation = arac.rotation;
        var s = Ekle<ServisGorseli>(kok);
        s.tezgah = Nokta(kok, "Bakim_Tezgahi", Vector3.zero);
        tasarim.Kumanda(s, indir.transform.parent, akis);
        tasarim.Yonerge(s);
        tasarim.HucreleriYerlestir(g);
        tasarim.KapakStandi(s, kapak.transform.lossyScale);
        tasarim.HucreSehpasi(s, g.HucreOlcegi);
        tasarim.Isaretler(s, g, kapak, akis.transform, arac);
        EditorUtility.SetDirty(s);
        return s;
    }
}
