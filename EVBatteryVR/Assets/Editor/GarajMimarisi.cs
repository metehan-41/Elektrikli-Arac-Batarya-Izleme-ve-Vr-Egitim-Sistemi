// EVBatteryVR • GarajEgitimi • 12 × 10 m
// Bu dosya Assets/Editor içinde durur. Hiçbir nesneye bileşen olarak eklenmez.
// Menü, yalnızca düzenleme modunda çalışır. Sahneyi kaydetmek kullanıcıya bırakılır.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

internal static class GarajMimarisi
{
    private const string Menu = "Tools/EVBatteryVR/Garaj Mimarisini Kur";
    private const string KokAdi = "Garaj_Mimarisi";
    private const string Klasor = "Assets/Materials/GarajMimarisi";
    private const string Islem = "Garaj mimarisini kur";
    private static readonly Dictionary<string, Material> palet = new Dictionary<string, Material>();
    private static Mesh kup;
    private static Shader lit;

    [MenuItem(Menu, true)]
    private static bool Hazir()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling
            && PrefabStageUtility.GetCurrentPrefabStage() == null;
    }

    [MenuItem(Menu, false, 46)]
    private static void Kur()
    {
        Scene sahne = SceneManager.GetActiveScene();
        if (!Hazir() || !sahne.isLoaded || sahne.name != "GarajEgitimi")
        {
            Debug.LogWarning("Play kapalıyken GarajEgitimi sahnesini açın.");
            return;
        }

        GameObject[] kokler = Array.FindAll(sahne.GetRootGameObjects(), g => g.name.Trim() == "GarajOrtami");
        if (kokler.Length != 1 || !kokler[0].activeInHierarchy)
        {
            Debug.LogError("Sahne kökünde tek bir etkin GarajOrtami olmalı. Sahne değiştirilmedi.");
            return;
        }

        Transform garaj = kokler[0].transform;
        Transform eski = garaj.Find(KokAdi);
        if (eski)
        {
            Selection.activeGameObject = eski.gameObject;
            Debug.Log("Garaj mimarisi zaten kurulu. Mevcut düzenlemeler korundu.", eski);
            return;
        }

        int grup = -1;
        try
        {
            // Kaynak nesnelerin konumları, ölçekleri ve collider bileşenleri değişmez.
            MeshRenderer zemin = Yuzey(garaj, "Zemin_Garaj_Kaba", new Vector3(0,-.1f,0), new Vector3(12,.2f,10));
            MeshRenderer tavan = Yuzey(garaj, "Tavan_Garaj_Kaba", new Vector3(0,3,0), new Vector3(12,.2f,10));
            MeshRenderer arka = Yuzey(garaj, "Duvar_Arka", new Vector3(0,1.5f,-4.9f), new Vector3(12,3,.2f));
            MeshRenderer sol = Yuzey(garaj, "Duvar_Sol", new Vector3(-5.9f,1.5f,0), new Vector3(.2f,3,10));
            MeshRenderer sag = Yuzey(garaj, "Duvar_Sag", new Vector3(5.9f,1.5f,0), new Vector3(.2f,3,10));
            kup = zemin.GetComponent<MeshFilter>().sharedMesh;
            if (!kup || kup.bounds.size != Vector3.one)
                throw new InvalidOperationException("Zeminde beklenen birim küp bulunamadı.");
            lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!lit) throw new InvalidOperationException("URP Lit shader bulunamadı.");
            PaletHazirla();

            Undo.IncrementCurrentGroup();
            grup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Islem);
            Transform kok = Grup(garaj, KokAdi, 0, 0, 0, 0);
            Mimari(kok);
            Ata(zemin, "Zemin");
            Ata(tavan, "Tavan");
            Ata(arka, "Duvar");
            Ata(sol, "Duvar");
            Ata(sag, "Duvar");
            Undo.CollapseUndoOperations(grup);
            EditorSceneManager.MarkSceneDirty(sahne);
            Selection.activeGameObject = kok.gameObject;
            Debug.Log("Garaj mimarisi hazır. Scene görünümünde inceleyip Ctrl+S ile kaydedin.", kok);
        }
        catch (Exception hata)
        {
            if (grup >= 0) Undo.RevertAllDownToGroup(grup);
            Debug.LogError("Garaj mimarisi kurulamadı. " + hata.Message, garaj);
        }
        finally
        {
            palet.Clear();
            kup = null;
            lit = null;
        }
    }

    private static MeshRenderer Yuzey(Transform ust, string ad, Vector3 konum, Vector3 olcek)
    {
        Transform nesne = null;
        foreach (Transform t in ust)
        {
            if (t.name.Trim() != ad) continue;
            if (nesne) throw new InvalidOperationException(ad + " birden fazla kez bulunuyor.");
            nesne = t;
        }
        if (!nesne || !nesne.gameObject.activeInHierarchy || !nesne.GetComponent<MeshFilter>()
            || !nesne.TryGetComponent<MeshRenderer>(out var r) || !r.enabled
            || Vector3.Distance(nesne.localPosition, konum) > .01f
            || Vector3.Distance(nesne.localScale, olcek) > .01f
            || Quaternion.Angle(nesne.localRotation, Quaternion.identity) > .1f)
            throw new InvalidOperationException(ad + " eksik veya 12 × 10 m garaj ölçüleriyle uyumsuz.");
        return r;
    }

    private static void Ata(MeshRenderer r, string anahtar)
    {
        Undo.RegisterCompleteObjectUndo(r, Islem);
        r.sharedMaterial = palet[anahtar];
        if (PrefabUtility.IsPartOfPrefabInstance(r))
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
    }

    private static void KlasorAc(string ust, string ad)
    {
        string yol = ust + "/" + ad;
        if (!AssetDatabase.IsValidFolder(yol)) AssetDatabase.CreateFolder(ust, ad);
        if (!AssetDatabase.IsValidFolder(yol))
            throw new IOException("Klasör açılamadı. " + yol);
    }

    private static void PaletHazirla()
    {
        KlasorAc("Assets", "Materials");
        KlasorAc("Assets/Materials", "GarajMimarisi");
        Malzeme("Zemin",     "#778692", .37f, 0);
        Malzeme("Duvar",     "#D6E1E5", .24f, 0);
        Malzeme("Tavan",     "#B5C4CC", .18f, 0);
        Malzeme("Grafit",    "#223849", .34f, .05f);
        Malzeme("Kaucuk",    "#12202C", .15f, 0);
        Malzeme("Turkuaz",   "#14CBB7", .32f, 0);
        Malzeme("Celik",     "#465E70", .38f, .18f);
        Malzeme("Aluminyum", "#ADBDC8", .43f, .25f);
        Malzeme("Kepenk",    "#91A5B3", .30f, .08f);
        Malzeme("Derz",      "#8497A2", .25f, 0);
        Malzeme("Fume",      "#14364B", .66f, .14f);
    }

    // Kurulum geri alınsa bile .mat dosyaları kalır. İkinci kurulumda yapılan renk ayarları korunur.
    private static void Malzeme(string ad, string kod, float parlaklik, float metal)
    {
        string yol = Klasor + "/Mat_" + ad + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(yol);
        if (!m)
        {
            if (File.Exists(yol) || File.Exists(yol + ".meta") || !ColorUtility.TryParseHtmlString(kod, out Color renk))
                throw new IOException("Materyal oluşturulamıyor. " + yol);
            m = new Material(lit) { name = "Mat_" + ad, enableInstancing = true };
            m.SetColor("_BaseColor", renk);
            m.SetFloat("_Smoothness", parlaklik);
            m.SetFloat("_Metallic", metal);
            if (ad == "Zemin")
            {
                m.SetTexture("_BaseMap", ZeminDokusu());
                m.SetTextureScale("_BaseMap", new Vector2(8,7));
            }
            Kaydet(m, yol);
        }
        palet.Add(ad, m);
    }

    private static void Kaydet(UnityEngine.Object varlik, string yol)
    {
        AssetDatabase.CreateAsset(varlik, yol);
        if (!AssetDatabase.Contains(varlik))
            throw new IOException("Dosya yazılamadı. " + yol);
    }

    private static Texture2D ZeminDokusu()
    {
        const string yol = Klasor + "/Zemin_Doku.asset";
        Texture2D doku = AssetDatabase.LoadAssetAtPath<Texture2D>(yol);
        if (doku) return doku;
        if (File.Exists(yol) || File.Exists(yol + ".meta"))
            throw new IOException("Mevcut doku okunamadı. " + yol);

        // Sabit tohum sayesinde zemin deseni her bilgisayarda aynı oluşur.
        const int n = 256;
        var rastgele = new System.Random(41);
        var pikseller = new Color32[n*n];
        for (int i = 0; i < pikseller.Length; i++)
        {
            byte v = (byte)rastgele.Next(244,256);
            pikseller[i] = new Color32(v,v,v,255);
        }
        doku = new Texture2D(n,n,TextureFormat.RGBA32,true)
        {
            name = "Zemin_Doku", wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Trilinear, anisoLevel = 4
        };
        doku.SetPixels32(pikseller);
        doku.Apply(true, false);
        Kaydet(doku, yol);
        return doku;
    }

    private static Transform Grup(Transform ust, string ad, float x, float y, float z, float aci)
    {
        if (ust.Find(ad)) ad += "_" + ust.childCount.ToString("00");
        var go = new GameObject(ad);
        Undo.RegisterCreatedObjectUndo(go, Islem);
        Transform t = go.transform;
        Undo.SetTransformParent(t, ust, Islem);
        Undo.RegisterCompleteObjectUndo(t, Islem);
        t.localPosition = new Vector3(x,y,z);
        t.localRotation = Quaternion.Euler(0,aci,0);
        t.localScale = Vector3.one;
        return t;
    }

    private static void Kutu(Transform ust, string ad, string malzeme, float x, float y, float z,
                             float genislik, float yukseklik, float derinlik)
    {
        // Tek ortak küp ağı kullanılır. Dekor, XR ışınlarını yakalayacak collider içermez.
        Transform t = Grup(ust, ad, x,y,z,0);
        t.localScale = new Vector3(genislik,yukseklik,derinlik);
        var filtre = Undo.AddComponent<MeshFilter>(t.gameObject);
        var r = Undo.AddComponent<MeshRenderer>(t.gameObject);
        Undo.RegisterCompleteObjectUndo(filtre, Islem);
        Undo.RegisterCompleteObjectUndo(r, Islem);
        filtre.sharedMesh = kup;
        r.sharedMaterial = palet[malzeme];
        r.shadowCastingMode = ShadowCastingMode.Off;
    }

    // Duvarların yerel -Z yönü garajın içine bakar. Tüm ölçüler metredir.
    private static void Duvar(Transform d, float en)
    {
        Kutu(d,"Alt_Kaplama","Grafit",0,.404f,-.009f, en,.808f,.018f);
        Kutu(d,"Supurgelik","Kaucuk",0,.060f,-.032f, en,.12f,.030f);
        Kutu(d,"Supurgelik_Profili","Celik",0,.127f,-.033f, en,.014f,.024f);
        Kutu(d,"Servis_Seridi","Turkuaz",0,.853f,-.010f, en,.066f,.020f);
        Kutu(d,"Ust_Profil","Celik",0,2.827f,-.036f, en,.146f,.072f);
        Kutu(d,"Golge_Derzi","Grafit",0,2.741f,-.005f, en,.026f,.010f);
        for (int i = 1; i < 6; ++i)
        {
            float x = en*(i/6f - .5f);
            Kutu(d,"Panel_Derzi","Derz",x,1.807f,-.003f, .011f,1.842f,.006f);
        }
    }

    private static void Tavan(Transform t)
    {
        // Kirişler liftin iki yanında. Ortadaki tavan yüksekliği korunur.
        for (int a = -1; a <= 1; a += 2)
        {
            Kutu(t,"Boyuna_Kiris","Celik",a*3.48f,-.052f,0, .18f,.103f,9.44f);
            Kutu(t,"Kiris_Alti","Grafit",a*3.48f,-.114f,0, .25f,.02f,9.44f);
            Kutu(t,"Ic_Derz","Derz",a*1.72f,-.004f,0, .016f,.008f,9.44f);
        }
        for (int i = -2; i <= 2; ++i)
            Kutu(t,"Enine_Derz","Derz",0,-.005f,i*1.60f, 11.44f,.010f,.016f);
    }

    private static void Giris(Transform g)
    {
        // Ön cephenin iç yüzü Z=4,80. Kapılar bu aşamada sabit.
        Kutu(g,"On_Cephe","Duvar",0,1.45f,.10f, 11.60f,2.90f,.20f);
        Kutu(g,"Ust_Profil","Celik",0,2.827f,-.036f, 11.6f,.146f,.072f);
        for (int a = -1; a <= 1; a += 2)
        {
            float x = a*4.035f;
            Kutu(g,"Alt_Panel","Grafit",x,.404f,-.009f, 3.53f,.808f,.018f);
            Kutu(g,"Alt_Profil","Kaucuk",x,.06f,-.032f, 3.53f,.12f,.030f);
            Kutu(g,"Serit","Turkuaz",x,.853f,-.010f, 3.53f,.066f,.020f);
            Kutu(g,"Dikme","Grafit",a*2.215f,1.35f,-.064f, .168f,2.70f,.128f);
            Kutu(g,"Dikme_Profili","Celik",a*2.215f,1.365f,-.134f, .066f,2.66f,.012f);
            Kutu(g,"Dikme_Koruma","Turkuaz",a*2.215f,.44f,-.147f, .17f,.78f,.016f);
            Kutu(g,"Alt_Pabuc","Kaucuk",a*2.215f,.075f,-.157f, .19f,.15f,.028f);
        }
        Kutu(g,"Kepenk_Kutusu","Grafit",0,2.649f,-.076f, 4.63f,.199f,.152f);
        Kutu(g,"Kepenk_Yuvasi","Kaucuk",0,1.277f,-.027f, 4.275f,2.554f,.054f);
        for (int i = 0; i < 5; ++i)
        {
            float y = .293f+.5f*i;
            Kutu(g,"Kepenk_Lameli","Kepenk",0,y,-.077f, 4.242f,.487f,.046f);
            Kutu(g,"Lamel_Profili","Celik",0,y-.21f,-.104f, 4.222f,.021f,.008f);
            if (i != 3)
                Kutu(g,"Lamel_Derzi","Derz",0,y,-.102f, 4.205f,.012f,.004f);
        }
        for (int i = 0; i < 4; ++i)
        {
            float x = (i-1.5f)*1.009f;
            Kutu(g,"Pencere_Fitili","Kaucuk",x,1.79f,-.115f, .849f,.331f,.030f);
            Kutu(g,"Fume_Pencere","Fume",x,1.79f,-.135f, .772f,.253f,.010f);
            Kutu(g,"Cam_Profili","Aluminyum",x,1.90f,-.142f, .745f,.013f,.005f);
        }
        Kutu(g,"Taban_Fitili","Kaucuk",0,.031f,-.087f, 4.25f,.062f,.091f);
        Kutu(g,"Kepenk_Tutamagi","Grafit",0,.757f,-.12f, .419f,.085f,.040f);
        Kutu(g,"Tutamak","Aluminyum",0,.766f,-.154f, .329f,.024f,.028f);

        // Yan kapının camı da opaktır. Dış mekân geometrisi gerekmez.
        Kutu(g,"Yan_Kapi_Kasasi","Kaucuk",-4.11f,1.125f,-.077f, 1.195f,2.25f,.077f);
        Kutu(g,"Yan_Kapi","Celik",-4.11f,1.096f,-.123f, 1.058f,2.157f,.025f);
        Kutu(g,"Cam_Kasasi","Grafit",-4.11f,1.602f,-.145f, .765f,.654f,.020f);
        Kutu(g,"Yan_Cam","Fume",-4.11f,1.602f,-.16f, .695f,.583f,.010f);
        Kutu(g,"Itme_Profili","Aluminyum",-4.11f,.199f,-.146f, .994f,.309f,.021f);
        Kutu(g,"Kapi_Kolu_Tabani","Grafit",-3.711f,1.02f,-.15f, .091f,.227f,.028f);
        Kutu(g,"Kapi_Kolu","Aluminyum",-3.792f,1.05f,-.182f, .218f,.033f,.04f);

        // Kabartma bölüm numarası.
        Kutu(g,"Bolum_Panosu","Grafit",4.04f,1.774f,-.022f, 1.954f,1.173f,.044f);
        Kutu(g,"Vurgu","Turkuaz",3.16f,1.774f,-.049f, .048f,.94f,.010f);
        Kutu(g,"Sifir","Duvar",3.853f,1.774f,-.052f, .541f,.766f,.016f);
        Kutu(g,"Sifir_Ici","Grafit",3.853f,1.774f,-.065f, .269f,.511f,.010f);
        Kutu(g,"Bir","Turkuaz",4.445f,1.774f,-.053f, .148f,.766f,.018f);
        Kutu(g,"Bir_Ust","Turkuaz",4.306f,2.09f,-.053f, .13f,.134f,.018f);
        Kutu(g,"Bir_Alt","Turkuaz",4.445f,1.453f,-.069f, .382f,.124f,.016f);
    }

    private static void Mimari(Transform kok)
    {
        Duvar(Grup(kok,"Arka_Duvar",0,0,-4.8f,180),11.56f);
        Duvar(Grup(kok,"Sol_Duvar",-5.8f,0,0,-90),9.56f);
        Duvar(Grup(kok,"Sag_Duvar",5.8f,0,0,90),9.56f);
        Tavan(Grup(kok,"Tavan_Profilleri",0,2.9f,0,0));
        Giris(Grup(kok,"Garaj_Girisi",0,0,4.8f,0));
    }
}
#endif
