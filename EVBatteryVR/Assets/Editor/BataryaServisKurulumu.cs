using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Yalnızca kullanıcı menüden çağırınca çalışır. Aynı sahnede tekrar uygulanabilir.
internal static class BataryaServisKurulumu
{
    private const string Menu = "Tools/EVBatteryVR/";
    private const string Komut = Menu + "Servis Sahnesini Kalıcı Kur";
    private const string Grup = "Batarya servis akışını kur";

    [MenuItem(Komut, true)]
    private static bool Etkin() => !EditorApplication.isPlayingOrWillChangePlaymode;
    [MenuItem(Menu + "Servis Sahnesini Kontrol Et", true)]
    private static bool KontrolEtkin() => Etkin();
    [MenuItem(Menu + "İstasyona Odaklan", true)]
    private static bool IstasyonEtkin() => Etkin();
    [MenuItem(Menu + "Düğmeye Odaklan", true)]
    private static bool DugmeEtkin() => Etkin();
    [MenuItem(Menu + "Hücreleri Göster", true)]
    private static bool HucreEtkin() => Etkin();
    [MenuItem(Menu + "Garajı Göster", true)]
    private static bool GarajEtkin() => Etkin();

    [MenuItem(Komut, false, 10)]
    private static void Kur()
    {
        Undo.IncrementCurrentGroup();
        int grup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(Grup);
        try
        {
            var sahne = SceneManager.GetActiveScene();
            if (sahne.name != "GarajEgitimi")
                throw new InvalidOperationException("Önce GarajEgitimi sahnesini aç.");

            // Daha önce yerleştirilen nesneleri adlarına göre yeniden üretme.
            if (Sahnedekiler<ServisGorseli>().Length > 0)
            {
                var varOlan = Dogrula();
                Selection.activeGameObject = varOlan.gameObject;
                Debug.Log("Kalıcı servis sahnesi zaten kurulu. Düzenlemeler korundu.", varOlan);
                return;
            }
            if (Sahnedekiler<HucreYuvasi>().Length != 0 ||
                Sahnedekiler<Transform>().Any(t => t.name == "Servis_Istasyonu" ||
                    t.name == "Btn_Paket_Aktar" || t.name == "Servis_Bilgisi" ||
                    t.name == "Bakim_Tezgahi" || t.name == "Kapak_Yerlesim_Hologrami"))
                throw new InvalidOperationException("Önceden eklenmiş servis parçaları bulundu. Kopya oluşturulmadı. Önce bağlantıları kontrol et.");

            var paket = Bul("Batarya_Paketi_Grup");
            var lift = Bilesen<LiftHareketKontrolu>(Bul("Lift_Hareketli_Grup"));
            var tabla = Bul("Batarya_Hidrolik_Tabla");
            var hidrolik = Bilesen<HidrolikTablaKontrolu>(Bul("Tabla_Hareketli_Grup"));
            var gorunum = Bilesen<BataryaPaketiGorunumu>(Bul("BataryaGorunumu"));
            var mqtt = Bilesen<MqttTelemetriDinleyici>(gorunum.gameObject);
            var kapak = Bilesen<BataryaKasaKapakYuvasi>(Bul("Batarya_Kasa_Kapak"));
            var indir = Bilesen<Button>(Bul("Btn_Lift_Indir"));
            var panel = Bul("TablaKontrolPaneli").transform;
            var platform = hidrolik.Platform;
            var anahtar = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_BataryaYuva_Hologram.mat");
            if (!anahtar || !platform || !platform.IsChildOf(tabla.transform))
                throw new InvalidOperationException("Tabla_Platformu ve Mat_BataryaYuva_Hologram bağlantılarını kontrol et.");
            if (!paket.transform.IsChildOf(lift.transform) || !kapak.transform.IsChildOf(paket.transform) ||
                !gorunum.HucreMerkezi || !gorunum.HucreMerkezi.IsChildOf(paket.transform))
                throw new InvalidOperationException("Paket lift altında, kapak ve hücre merkezi paket altında olmalı.");
            if (!indir.GetComponentInChildren<TMPro.TMP_Text>(true) || !indir.image)
                throw new InvalidOperationException("Btn_Lift_Indir üzerinde Image ve TMP metni gerekli.");
            if (!kapak.enabled || !gorunum.enabled || !lift.enabled || !hidrolik.enabled || !mqtt.enabled)
                throw new InvalidOperationException("Kapak, batarya görünümü, lift, tabla ve MQTT bileşenlerini etkinleştir.");
            var kapakAyarlari = new SerializedObject(kapak);
            kapakAyarlari.FindProperty("hareketliBataryaPaketi").objectReferenceValue = paket.transform;
            kapakAyarlari.ApplyModifiedProperties();
            var mqttAyarlari = new SerializedObject(mqtt);
            if (mqttAyarlari.FindProperty("durumPaneli").objectReferenceValue == null)
                throw new InvalidOperationException("MqttTelemetriDinleyici üzerindeki Durum Paneli alanını bağla.");

            var arac = lift.transform.Find("AracBataryaYuvasi");
            if (!arac) arac = Nokta("AracBataryaYuvasi", lift.transform,
                paket.transform.position, paket.transform.rotation);

            Transform yuva = TablaNoktasiniBul(paket, platform);
            if (!yuva)
            {
                var taban = Bilesen<BoxCollider>(Bul("Batarya_Kasa_Prototip"));
                var yuzey = Bilesen<BoxCollider>(platform.gameObject);
                Vector3 hedef = yuzey.bounds.center;
                hedef.y = yuzey.bounds.max.y - (taban.bounds.min.y - paket.transform.position.y);
                yuva = Nokta("BataryaYuvaNoktasi", platform, hedef, arac.rotation);
            }

            if (yuva.TryGetComponent<XRSocketInteractor>(out var soket))
            {
                Undo.RecordObject(soket, Grup);
                soket.enabled = false;
            }
            if (yuva.TryGetComponent<BoxCollider>(out var tetik) && tetik.isTrigger)
            {
                Undo.RecordObject(tetik, Grup);
                tetik.enabled = false;
            }
            if (!panel.IsChildOf(tabla.transform)) Undo.SetTransformParent(panel, tabla.transform, Grup);
            if (!tabla.TryGetComponent<Rigidbody>(out var govde))
            {
                govde = Undo.AddComponent<Rigidbody>(tabla);
                govde.isKinematic = true;
                govde.useGravity = false;
            }
            bool yeniTutma = !tabla.TryGetComponent<XRGrabInteractable>(out var tutma);
            if (yeniTutma)
            {
                tutma = Undo.AddComponent<XRGrabInteractable>(tabla);
                tutma.movementType = XRBaseInteractable.MovementType.Kinematic;
                tutma.trackRotation = false;
                tutma.trackScale = false;
                tutma.throwOnDetach = false;
                tutma.useDynamicAttach = true;
            }
            if (yeniTutma || tutma.colliders.Count == 0)
            {
                Undo.RecordObject(tutma, Grup);
                tutma.colliders.Clear();
                tutma.colliders.Add(Bilesen<BoxCollider>(Bul("Tabla_Taban")));
                tutma.colliders.Add(Bilesen<BoxCollider>(platform.gameObject));
                EditorUtility.SetDirty(tutma);
            }
            if (!paket.TryGetComponent<BataryaServisAkisi>(out var akis))
                akis = Undo.AddComponent<BataryaServisAkisi>(paket);

            // Yuvayı görsellerden önce kaydet ve bileşenden geri okuyarak doğrula.
            var baglar = new SerializedObject(akis);
            void Bagla(string ad, UnityEngine.Object nesne)
            {
                baglar.FindProperty(ad).objectReferenceValue = nesne;
            }
            Bagla("lift", lift);
            Bagla("hidrolik", hidrolik);
            Bagla("aracYuvasi", arac);
            Bagla("tablaYuvasi", yuva);
            Bagla("tablaTutma", tutma);
            Bagla("gorunum", gorunum);
            Bagla("kapak", kapak);
            Bagla("mqtt", mqtt);
            baglar.ApplyModifiedProperties();
            baglar.Update();
            var kayitliYuva = TablaNoktasiniDogrula(baglar, hidrolik);
            if (kayitliYuva != yuva)
                throw new InvalidOperationException("Kaydedilen tabla hedefi seçilen yuvayla eşleşmiyor.");
            var sunum = KaliciServisSahnesi.Kur(akis, indir, gorunum, kapak,
                tabla.transform, hidrolik.transform, arac, kayitliYuva, anahtar);
            baglar.Update();
            Bagla("panel", sunum);
            baglar.ApplyModifiedProperties();
            Undo.RecordObject(akis, Grup);
            akis.enabled = true;
            Dogrula();
            EditorSceneManager.MarkSceneDirty(sahne);
            Undo.CollapseUndoOperations(grup);
            Selection.activeGameObject = sunum.gameObject;
            Debug.Log("Kalıcı servis sahnesi hazır. 12 hücre, 1 yedek ve aktarım düğmesi bağlandı. Ctrl+S ile kaydet.", sunum);
        }
        catch (Exception hata)
        {
            Undo.RevertAllDownToGroup(grup);
            Debug.LogError($"Servis kurulamadı. {hata.Message}");
        }
    }

    private static T[] Sahnedekiler<T>() where T : Component =>
        SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(k => k.GetComponentsInChildren<T>(true)).ToArray();

    // Önce mevcut kalibrasyonu kullan. Pasif bir hedefi görünür yapma.
    private static Transform TablaNoktasiniBul(GameObject paket, Transform platform)
    {
        if (paket.TryGetComponent<BataryaServisAkisi>(out var eski))
        {
            var onceki = new SerializedObject(eski).FindProperty("tablaYuvasi").objectReferenceValue as Transform;
            if (onceki && onceki != platform && onceki.IsChildOf(platform)) return onceki;
        }

        var adaylar = Sahnedekiler<Transform>()
            .Where(t => t.name == "BataryaYuvaNoktasi" && t != platform).ToArray();
        var yerel = adaylar.Where(t => t.IsChildOf(platform)).ToArray();
        if (yerel.Length == 1) return yerel[0];
        if (adaylar.Length > 1)
            throw new InvalidOperationException("Birden çok BataryaYuvaNoktasi bulundu. BataryaServisAkisi üzerindeki Tabla Yuvasi alanına doğru hedefi bağla.");
        if (adaylar.Length == 0) return null;
        var tek = adaylar[0];
        if (platform.IsChildOf(tek))
            throw new InvalidOperationException("BataryaYuvaNoktasi platformun üst nesnesi olamaz.");
        Undo.SetTransformParent(tek, platform, Grup);
        return tek;
    }

    private static Transform TablaNoktasiniDogrula(SerializedObject baglar, HidrolikTablaKontrolu hidrolik)
    {
        var yuva = baglar.FindProperty("tablaYuvasi").objectReferenceValue as Transform;
        if (!yuva)
            throw new InvalidOperationException("BataryaServisAkisi üzerindeki Tabla Yuvasi bağlantısı boş.");
        if (yuva.gameObject.scene != hidrolik.gameObject.scene)
            throw new InvalidOperationException("Tabla Yuvasi başka bir sahneye bağlı.");
        var platform = hidrolik.Platform;
        if (!platform || !platform.gameObject.activeInHierarchy)
            throw new InvalidOperationException("HidrolikTablaKontrolu üzerindeki Tabla Platformu boş veya platform etkin değil.");
        if (yuva == platform || !yuva.IsChildOf(platform))
            throw new InvalidOperationException($"Tabla hedefi {yuva.name}, {platform.name} altında olmalı.");
        // Yalnızca Transform okunur. Eski XR soketi ve pasif hedef kapalı kalabilir.
        return yuva;
    }

    // Salt okunur denetim, kaydedilip yeniden açılan sahnede de kullanılabilir.
    private static ServisGorseli Dogrula()
    {
        if (SceneManager.GetActiveScene().name != "GarajEgitimi")
            throw new InvalidOperationException("GarajEgitimi sahnesini aç.");
        var akislar = Sahnedekiler<BataryaServisAkisi>();
        var gorseller = Sahnedekiler<ServisGorseli>();
        if (akislar.Length != 1 || gorseller.Length != 1)
            throw new InvalidOperationException("Sahnede tek bir servis akışı ve servis istasyonu olmalı.");
        var akis = akislar[0];
        var s = gorseller[0];
        if (!akis.enabled || !akis.gameObject.activeInHierarchy || akis.Panel != s)
            throw new InvalidOperationException("BataryaServisAkisi üzerinde Panel bağlantısını kontrol et.");
        if (!s.Dogrula(akis, out string hata)) throw new InvalidOperationException(hata);
        var baglar = new SerializedObject(akis);
        foreach (var ad in new[] { "lift", "hidrolik", "aracYuvasi",
            "tablaTutma", "panel", "gorunum", "kapak", "mqtt" })
        {
            var nesne = baglar.FindProperty(ad).objectReferenceValue as Component;
            if (!nesne || nesne.gameObject.scene != akis.gameObject.scene ||
                !nesne.gameObject.activeInHierarchy)
                throw new InvalidOperationException("Servis bağlantısını kontrol et. Alan = " + ad);
        }

        var gorunum = (BataryaPaketiGorunumu)baglar.FindProperty("gorunum").objectReferenceValue;
        if (!gorunum.HucreleriDogrula(out hata)) throw new InvalidOperationException(hata);
        var kapak = (BataryaKasaKapakYuvasi)baglar.FindProperty("kapak").objectReferenceValue;
        if (!kapak.Hologram || !kapak.Hologram.sharedMaterial || !kapak.Hologram.transform.IsChildOf(s.transform))
            throw new InvalidOperationException("Kapak hologramını kontrol et.");
        var hidrolik = (HidrolikTablaKontrolu)baglar.FindProperty("hidrolik").objectReferenceValue;
        TablaNoktasiniDogrula(baglar, hidrolik);
        if (s.transform.parent != hidrolik.transform)
            throw new InvalidOperationException("İstasyon hareketli grupta olmalı.");
        if (Sahnedekiler<HucreYuvasi>().Length != BataryaPaketiGorunumu.HucreSayisi + 1 ||
            !s.yedek.gameObject.activeInHierarchy || !s.yedek.enabled)
            throw new InvalidOperationException("Paket ve tezgâhta toplam 13 hücre olmalı. Yedek hücreyi etkin tut.");
        if (Sahnedekiler<Button>().Count(b => b.name == "Btn_Paket_Aktar") > 1)
            throw new InvalidOperationException("Birden fazla aktarım düğmesi bulundu.");
        if (!s.hedef.gameObject.activeInHierarchy || !s.yuvaIsareti.gameObject.activeInHierarchy ||
            !s.yonerge.gameObject.activeInHierarchy || !s.tezgah.gameObject.activeInHierarchy)
            throw new InvalidOperationException("Edit modunda tezgâh, yönerge ve hedefleri etkin tut.");
        return s;
    }

    [MenuItem(Menu + "Servis Sahnesini Kontrol Et", false, 11)]
    private static void KontrolEt()
    {
        try
        {
            var s = Dogrula();
            string kayit = SceneManager.GetActiveScene().isDirty ? " Kaydedilmemiş değişiklikler var. Ctrl+S kullan." : "";
            Debug.Log("Servis bağlantıları doğru. 12 hücre, 1 yedek ve 1 aktarım bağlantısı bulundu." + kayit, s);
        }
        catch (Exception e) { Debug.LogError(e.Message); }
    }

    [MenuItem(Menu + "Hücreleri Göster", false, 32)]
    private static void HucreleriGoster()
    {
        var g = Sahnedekiler<BataryaPaketiGorunumu>().FirstOrDefault();
        if (!g || !g.HucreMerkezi || !g.HucreleriDogrula(out _))
        {
            Debug.LogWarning("Önce GarajEgitimi sahnesinde kalıcı kurulumu uygula.");
            return;
        }
        var merkez = g.HucreMerkezi;
        Selection.activeGameObject = merkez.gameObject;
        var pencere = EditorWindow.GetWindow<SceneView>();
        pencere.Focus();
        SceneVisibilityManager.instance.ExitIsolation();
        SceneVisibilityManager.instance.Isolate(merkez.gameObject, true);
        pencere.LookAt(merkez.position, merkez.rotation * Quaternion.Euler(68, 180, 0), .94f, true);
    }

    [MenuItem(Menu + "Garajı Göster", false, 33)]
    private static void GarajiGoster()
    {
        SceneVisibilityManager.instance.ExitIsolation();
        var kok = Sahnedekiler<Transform>().FirstOrDefault(t => t.name == "GarajOrtami");
        if (!kok) return;
        var pencere = EditorWindow.GetWindow<SceneView>();
        pencere.Focus();
        pencere.LookAt(kok.TransformPoint(new Vector3(0, .54f, .9f)),
            kok.rotation * Quaternion.Euler(22, 150, 0), 4.15f, true);
    }

    [MenuItem(Menu + "İstasyona Odaklan", false, 30)]
    private static void IstasyonaGit() => Odaklan(false);

    [MenuItem(Menu + "Düğmeye Odaklan", false, 31)]
    private static void DugmeyeGit() => Odaklan(true);

    private static void Odaklan(bool dugme)
    {
        var s = Sahnedekiler<ServisGorseli>().FirstOrDefault();
        if (!s || (dugme && !s.aktar))
        {
            Debug.LogWarning("Önce GarajEgitimi sahnesinde kalıcı kurulumu uygula.");
            return;
        }
        SceneVisibilityManager.instance.ExitIsolation();
        Transform t = dugme ? s.aktar.transform : s.transform;
        // Duvarın ya da araç gövdesinin sunum açısını kapatmasını engelle.
        Component grup = dugme ? (Component)t.GetComponentInParent<Canvas>() :
            t.GetComponentInParent<XRGrabInteractable>();
        if (grup) SceneVisibilityManager.instance.Isolate(grup.gameObject, true);
        Selection.activeGameObject = t.gameObject;
        var pencere = EditorWindow.GetWindow<SceneView>();
        pencere.Focus();
        if (dugme)
            pencere.LookAt(t.position + t.up * .26f, t.rotation, .46f, true);
        else
            pencere.LookAt(t.TransformPoint(new Vector3(-.37f, .20f, 0)),
                t.rotation * Quaternion.Euler(29, 164, 0), 1.94f, true);
    }

    private static GameObject Bul(string ad, bool gerekli = true)
    {
        var nesne = GameObject.Find(ad);
        if (nesne && nesne.scene == SceneManager.GetActiveScene()) return nesne;
        if (gerekli) throw new InvalidOperationException($"Sahnede etkin {ad} bulunamadı.");
        return null;
    }

    private static T Bilesen<T>(GameObject nesne) where T : Component
    {
        if (nesne.TryGetComponent<T>(out var sonuc)) return sonuc;
        throw new InvalidOperationException($"{nesne.name} üzerinde {typeof(T).Name} bulunamadı.");
    }

    private static Transform Nokta(string ad, Transform ebeveyn, Vector3 yer, Quaternion donus)
    {
        var nesne = new GameObject(ad);
        Undo.RegisterCreatedObjectUndo(nesne, Grup);
        Undo.SetTransformParent(nesne.transform, ebeveyn, Grup);
        Undo.RecordObject(nesne.transform, Grup);
        nesne.transform.SetPositionAndRotation(yer, donus);
        nesne.transform.localScale = Vector3.one;
        return nesne.transform;
    }
}
