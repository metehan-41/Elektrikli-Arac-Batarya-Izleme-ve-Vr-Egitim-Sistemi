using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

/// Mevcut panel teşhisi hesaplar. Bu bileşen aynı ölçümleri duvarda gösterir.
[DisallowMultipleComponent]
public sealed class BataryaDuvarEkrani : MonoBehaviour, ITextPreprocessor
{
    private const int Adet = 12;
    [Header("Mevcut telemetri bağlantıları")]
    [SerializeField] private MqttTelemetriDinleyici kaynak;
    [SerializeField] private BataryaPaketiGorunumu paket;
    [SerializeField] private TMP_Text ozet;
    [SerializeField] private TMP_Text akis;
    [SerializeField] private TMP_Text saat;
    [SerializeField] private Image lamba;

    [Header("Hücreler • sıra MQTT kimliğidir")]
    [SerializeField] private TMP_Text[] numara = new TMP_Text[Adet];
    [SerializeField] private TMP_Text[] deger = new TMP_Text[Adet];
    [SerializeField] private Image[] zemin = new Image[Adet];
    [SerializeField] private Image[] isaret = new Image[Adet];

    [Header("Ekran renkleri")]
    [SerializeField] private Color vurgu = new Color32(79, 230, 194, 255);
    [SerializeField] private Color uyari = new Color32(255, 194, 91, 255);
    [SerializeField] private Color kritik = new Color32(255, 125, 105, 255);
    [SerializeField] private Color kart = new Color32(26, 49, 66, 255);
    [SerializeField] private Color kritikKart = new Color32(92, 40, 45, 255);

    [Header("Uzaktan okuma")]
    [Tooltip("Uzakta kısa özet, yakında tam teşhis ve öneriler gösterilir.")]
    [SerializeField] private bool uzaktanOkuma;
    [Tooltip("Ekranın merkezine olan uzaklık. VR kamerası yaklaşınca ayrıntılar açılır.")]
    [SerializeField, Min(0.5f)] private float detayMesafesi = 2.8f;
    [Tooltip("Boşsa sahnenin ana kamerası kullanılır.")]
    [SerializeField] private Camera izleyici;
    private bool uzak;

    private static readonly Color Beyaz = new Color32(239, 247, 250, 255);
    private static readonly Color Soluk = new Color32(159, 184, 198, 255);
    private const string Bos = "<color=#9FB8C6>Paket<pos=62%>-\nHücre sayısı<pos=62%>-\n" +
        "Ortalama sıcaklık<pos=62%>- °C\nEn düşük gerilim<pos=62%>- V\n" +
        "En yüksek gerilim<pos=62%>- V\nGerilim farkı<pos=62%>- V</color>\n\n" +
        "Ölçüm bekleniyor.";
    private const string BosDeger = "- V\n<size=83%>- °C</size>";
    private readonly HucreTelemetri[] veriler = new HucreTelemetri[Adet];
    private BataryaTelemetri son;
    private bool basladi, canli;
    private ITextPreprocessor onceki;

    private void OnEnable()
    {
        if (!kaynak || !paket || !ozet || !akis || !saat || !lamba ||
            numara.Length != Adet || deger.Length != Adet || zemin.Length != Adet || isaret.Length != Adet)
        {
            Debug.LogError("Duvar ekranı bağlantılarını kontrol et.", this);
            enabled = false;
            return;
        }
        for (int i = 0; i < Adet; i++)
            if (!numara[i] || !deger[i] || !zemin[i] || !isaret[i])
            {
                Debug.LogError($"Duvar ekranındaki {i} numaralı hücrenin bağlantısı eksik.", this);
                enabled = false;
                return;
            }
        onceki = ozet.textPreprocessor;
        ozet.textPreprocessor = this;
        basladi = uzak = false;
    }

    private void OnDisable()
    {
        if (ozet && ReferenceEquals(ozet.textPreprocessor, this))
        {
            ozet.textPreprocessor = onceki;
            ozet.SetVerticesDirty();
        }
    }

    private bool UzakGorunum()
    {
        if (!uzaktanOkuma) return false;
        var kamera = izleyici && izleyici.isActiveAndEnabled ? izleyici : Camera.main;
        if (!kamera && ozet.canvas) kamera = ozet.canvas.worldCamera;
        if (!kamera || !kamera.isActiveAndEnabled) return false;
        // Eşik çevresinde küçük baş hareketleriyle görünüm sürekli değişmesin.
        float esik = Mathf.Max(.5f, detayMesafesi) + (!basladi ? 0f : uzak ? -.15f : .15f);
        return (kamera.transform.position - transform.position).sqrMagnitude > esik * esik;
    }

    // Kaynak kendi Update metodunda paneli ve SonVeri'yi birlikte yeniler.
    private void LateUpdate()
    {
        var veri = kaynak ? kaynak.SonVeri : null;
        bool guncel = kaynak && kaynak.isActiveAndEnabled && kaynak.VeriGuncel;
        bool kisalt = UzakGorunum();
        bool gecis = uzak != kisalt;
        uzak = kisalt;
        if (basladi && ReferenceEquals(son, veri) && canli == guncel)
        {
            // Yalnızca konum değişti. Son veri alım saatini koru.
            if (gecis) ozet.ForceMeshUpdate(false, true);
            return;
        }
        basladi = true;
        son = veri;
        canli = guncel;
        System.Array.Clear(veriler, 0, Adet);
        int sayi = 0;
        if (guncel && veri != null && veri.cells != null)
            foreach (var h in veri.cells)
            {
                if (h == null || h.id < 0 || h.id >= Adet || veriler[h.id] != null ||
                    float.IsNaN(h.voltageV) || float.IsNaN(h.temperatureC) ||
                    float.IsInfinity(h.voltageV) || float.IsInfinity(h.temperatureC)) continue;
                veriler[h.id] = h;
                sayi++;
            }

        bool tam = veri?.cells != null && sayi == Adet && veri.cells.Length == Adet;
        akis.text = tam ? "MQTT   /   CANLI" : guncel ? "EKSİK VERİ" :
            veri == null ? "VERİ BEKLENİYOR" : "AKIŞ DURDU";
        lamba.color = akis.color = tam ? vurgu : uyari;
        if (guncel) saat.text = "Son alım   " + System.DateTime.Now.ToString("HH:mm:ss");
        if (!tam)
            ozet.text = !guncel ? Bos : $"Geçerli hücre sayısı   {sayi} / {Adet}\nTam paket bekleniyor.";
        for (int i = 0; i < Adet; i++)
        {
            var h = veriler[i];
            bool alarm = h != null && paket.KritikMi(h);
            zemin[i].color = alarm ? kritikKart : kart;
            isaret[i].color = numara[i].color = h == null ? Soluk : alarm ? kritik : vurgu;
            numara[i].text = i.ToString("00") + (alarm ? "  !" : "");
            deger[i].text = h == null ? BosDeger : uzaktanOkuma
                ? $"{h.voltageV:F2} V\n<size=90%>{h.temperatureC:F1} °C</size>"
                : $"{h.voltageV:F2} V\n<size=83%>{h.temperatureC:F1} °C</size>";
        }
        if (gecis) ozet.ForceMeshUpdate(false, true);
    }

    // Kararı ve yuvarlanmış ölçümleri mevcut panelden al. Metin düzeni
    // değişirse hiçbir değeri tahmin etmeden tam paneli göster.
    private string BuyukOzet(string[] satirlar)
    {
        if (satirlar.Length < 8 || !canli || !paket) return null;
        string Oku(int i, string etiket) =>
            satirlar[i].StartsWith(etiket, System.StringComparison.Ordinal)
                ? satirlar[i].Substring(etiket.Length) : null;
        string ad = Oku(1, "Paket: ");
        string sayi = Oku(2, "Hücre sayısı: ");
        string ort = Oku(3, "Ortalama sıcaklık: ");
        string alt = Oku(4, "En düşük gerilim: ");
        string ust = Oku(5, "En yüksek gerilim: ");
        string fark = Oku(6, "Gerilim farkı: ");
        string durum = Oku(7, "Akıllı teşhis: ");
        if (ad == null || sayi == null || ort == null || alt == null || ust == null ||
            fark == null || (durum != "NORMAL" && durum != "UYARI" && durum != "KRİTİK"))
            return null;

        int adet = 0;
        HucreTelemetri secili = null;
        float enSicak = float.MinValue;
        foreach (var h in veriler)
        {
            if (h == null) return null;
            enSicak = Mathf.Max(enSicak, h.temperatureC);
            if (!paket.KritikMi(h)) continue;
            adet++;
            secili = h;
        }
        Color renk = durum == "KRİTİK" ? kritik : durum == "NORMAL" ? vurgu : uyari;
        string baslik = adet == 1 ? $"Hücre {secili.id:00}" :
            adet > 1 ? $"{adet} kritik hücre" : $"{sayi} hücre";
        string olcum = adet == 1 ? $"{secili.voltageV:F2} V   /   {secili.temperatureC:F1} °C" :
            $"En sıcak   {enSicak:F1} °C";
        string Satir(string etiket, string deger) =>
            $"<color=#C7DAE6>{etiket}</color><pos=60%><b>{deger}</b>";
        return $"<b><size=245%><color=#{ColorUtility.ToHtmlStringRGB(renk)}>{durum}</color></size>\n" +
               $"<size=185%>{baslik}</size>\n<size=150%>{olcum}</size></b>\n\n" +
               "<size=127%>" + Satir("Paket", ad) + "\n" + Satir("Ort. sıcaklık", ort) + "\n" +
               Satir("En düşük", alt) + "\n" + Satir("En yüksek", ust) + "\n" +
               Satir("Gerilim farkı", fark) + "</size>";
    }

    // Yalnızca dizgiyi biçimlendir. Teşhis ve servis onayı BataryaDurumPaneli'nde kalır.
    public string PreprocessText(string metin)
    {
        if (uzak && metin == Bos) return "<b><size=160%>Ölçüm bekleniyor.</size></b>";
        if (string.IsNullOrEmpty(metin) || !metin.StartsWith("BATARYA DURUMU\n")) return metin;
        string[] satirlar = metin.Split('\n');
        if (uzak)
        {
            string kisa = BuyukOzet(satirlar);
            if (kisa != null) return kisa;
        }
        var sb = new StringBuilder(512);
        for (int i = 1; i < satirlar.Length; i++)
        {
            if (i > 1) sb.Append('\n');
            string satir = satirlar[i];
            int ayirac = satir.IndexOf(": ", System.StringComparison.Ordinal);
            if (ayirac < 0) { sb.Append(satir); continue; }
            string ad = satir.Substring(0, ayirac);
            string icerik = satir.Substring(ayirac + 2);
            if (ad == "Bulgular" || ad == "Öneri")
            {
                if (ad == "Öneri") sb.Append('\n');
                sb.Append("<b><color=#9FB8C6>").Append(ad).Append("   </color></b>")
                    .Append(icerik.Replace("düşük gerilim", "düşük\u00A0gerilim"));
            }
            else if (ad == "Akıllı teşhis")
            {
                Color renk = icerik == "KRİTİK" ? kritik : icerik == "NORMAL" ? vurgu : uyari;
                sb.Append("\n<b>Teşhis<pos=62%><color=#").Append(ColorUtility.ToHtmlStringRGB(renk))
                    .Append('>').Append(icerik).Append("</color></b>\n");
            }
            else if (i <= 7)
                sb.Append("<color=#9FB8C6>").Append(ad).Append("</color><pos=62%><b>").Append(icerik).Append("</b>");
            else sb.Append(satir);
        }
        return uzaktanOkuma ? sb.ToString().Replace("#9FB8C6", "#C7DAE6") : sb.ToString();
    }

#if UNITY_EDITOR
    private const string Menu = "Tools/EVBatteryVR/Batarya Duvar Ekranını Kur";
    private const string OkumaMenu = "Tools/EVBatteryVR/Uzaktan Okumayı Aç";
    private const string Grup = "Batarya panelini duvara taşı";
    private const string KokAdi = "Batarya_Duvar_Ekrani";
    private const float Olcek = .0017f;

    private static T[] Sahne<T>() where T : Component =>
        SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(k => k.GetComponentsInChildren<T>(true)).ToArray();

    [MenuItem(Menu, true)]
    private static bool Kurulabilir() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(OkumaMenu, true)]
    private static bool OkumaAyarlanabilir() => Kurulabilir();

    [MenuItem(OkumaMenu, false, 43)]
    private static void UzaktanOkumayiAc()
    {
        var sahne = SceneManager.GetActiveScene();
        var tum = Sahne<BataryaDuvarEkrani>();
        if (sahne.name != "GarajEgitimi" || tum.Length != 1 || !tum[0].ozet)
        {
            Debug.LogError("GarajEgitimi sahnesinde kurulu tek bir batarya ekranı gerekli.");
            return;
        }
        var ekran = tum[0];
        const string islem = "Duvar ekranını uzaktan okunur yap";
        var yazilar = ekran.GetComponentsInChildren<TextMeshProUGUI>(true);
        Undo.IncrementCurrentGroup();
        int grup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(islem);
        Undo.RecordObject(ekran, islem);
        Undo.RecordObject(ekran.transform, islem);
        Undo.RecordObjects(yazilar, islem);
        ekran.uzaktanOkuma = true;
        // Yalnızca varsayılan ölçüyü büyüt. Duvar konumunu, kalınlığı ve özel ölçekleri koru.
        Vector3 boyut = ekran.transform.localScale;
        if (Mathf.Approximately(boyut.x, 1f) && Mathf.Approximately(boyut.y, 1f))
            ekran.transform.localScale = new Vector3(1.30f, 1.30f, boyut.z);
        foreach (var t in yazilar)
        {
            float boy;
            if (t == ekran.ozet) boy = 35f;
            else if (t == ekran.akis) boy = 41f;
            else if (t == ekran.saat) boy = 34f;
            else if (ekran.numara.Contains(t)) boy = 42f;
            else if (ekran.deger.Contains(t)) boy = 46f;
            else if (t.name == "Hucre_Basligi" || t.name == "Ozet_Basligi") boy = 39f;
            else if (t.name == "Ekran_Basligi") boy = 62f;
            else continue;
            t.enableAutoSizing = true;
            t.fontSizeMax = t.fontSize = boy;
            t.overflowMode = TextOverflowModes.Truncate;
            if (t == ekran.saat) t.color = new Color32(199, 218, 230, 255);
            if (PrefabUtility.IsPartOfPrefabInstance(t))
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }
        if (PrefabUtility.IsPartOfPrefabInstance(ekran))
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(ekran);
            PrefabUtility.RecordPrefabInstancePropertyModifications(ekran.transform);
        }
        EditorSceneManager.MarkSceneDirty(sahne);
        Undo.CollapseUndoOperations(grup);
        Selection.activeGameObject = ekran.gameObject;
        Debug.Log("Uzaktan okuma açıldı. Sahneyi Ctrl+S ile kaydet. Play modunda ekrana yaklaşarak ayrıntıları görebilirsin.", ekran);
    }

    [MenuItem(Menu, false, 42)]
    private static void Kur()
    {
        var sahne = SceneManager.GetActiveScene();
        if (sahne.name != "GarajEgitimi")
        {
            Debug.LogError("GarajEgitimi sahnesini aç.");
            return;
        }
        var eski = Sahne<BataryaDuvarEkrani>().FirstOrDefault();
        if (eski)
        {
            // Daha önce kaydedilmiş monitörü konumuna ve bağlantılarına dokunmadan güncelle.
            var metinler = eski.GetComponentsInChildren<TextMeshProUGUI>(true);
            var degisecek = metinler.Where(t => t.overflowMode == TextOverflowModes.Ellipsis).ToArray();
            if (degisecek.Length > 0)
            {
                Undo.RecordObjects(degisecek, "Monitör yazılarının taşma ayarını düzelt");
                foreach (var yazi in degisecek)
                {
                    yazi.overflowMode = TextOverflowModes.Truncate;
                    if (PrefabUtility.IsPartOfPrefabInstance(yazi))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(yazi);
                }
                EditorSceneManager.MarkSceneDirty(sahne);
            }
            Debug.Log($"Duvar ekranında {metinler.Length} metin kontrol edildi. " +
                $"{degisecek.Length} metnin taşma ayarı güncellendi. Mevcut düzen korundu.", eski);
            Odak(eski.transform);
            return;
        }

        Undo.IncrementCurrentGroup();
        int grup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(Grup);
        BataryaDuvarEkrani ekran;
        try
        {
            var tum = Sahne<Transform>();
            if (tum.Any(t => t.name == KokAdi))
                throw new InvalidOperationException("Batarya_Duvar_Ekrani nesnesi zaten var. Önce bileşenini kontrol et.");
            var garaj = tum.FirstOrDefault(t => t.name == "GarajOrtami");
            var duvar = garaj ? garaj.Find("Duvar_Sol") : null;
            if (!duvar || !duvar.TryGetComponent<BoxCollider>(out var duvarKutusu) ||
                !duvar.gameObject.activeInHierarchy)
                throw new InvalidOperationException("GarajOrtami altında etkin Duvar_Sol ve Box Collider gerekli.");
            if ((garaj.lossyScale - Vector3.one).sqrMagnitude > .0001f)
                throw new InvalidOperationException("GarajOrtami dünya ölçeği (1, 1, 1) olmalı.");
            var dinleyiciler = Sahne<MqttTelemetriDinleyici>();
            if (dinleyiciler.Length != 1)
                throw new InvalidOperationException("Bu sahnede bir MqttTelemetriDinleyici bekleniyor.");
            var dinleyici = dinleyiciler[0];
            // Pasif panellere de ulaşmak için dinleyicinin gerçek bağlantısını oku.
            var panel = new SerializedObject(dinleyici).FindProperty("durumPaneli")?.objectReferenceValue
                as BataryaDurumPaneli;
            if (!panel || panel.gameObject.scene != sahne || !panel.TryGetComponent<Canvas>(out var canvas) ||
                canvas.renderMode != RenderMode.WorldSpace || !dinleyici.TryGetComponent<BataryaPaketiGorunumu>(out var p))
                throw new InvalidOperationException("MQTT üzerindeki Durum Paneli ve World Space Canvas bağlantılarını kontrol et.");
            var metin = new SerializedObject(panel).FindProperty("durumMetni")?.objectReferenceValue
                as TextMeshProUGUI;
            if (!metin || !metin.font || !metin.transform.IsChildOf(canvas.transform) ||
                !metin.transform.parent.TryGetComponent<Image>(out var arka) || arka.transform.parent != canvas.transform)
                throw new InvalidOperationException("Panel içinde DurumArkaPlani ve altında DurumMetni gerekli.");

            var govde = Malzeme("Govde", new Color32(39, 51, 63, 255), .35f);
            var kenar = Malzeme("Cerceve", new Color32(11, 18, 25, 255), .14f);
            var celik = Malzeme("Metal", new Color32(133, 155, 164, 255), .56f);
            var kok = EbeveyneEkle(new GameObject(KokAdi), garaj);
            // Duvarın iç yüzü +X. Ekranın izleyiciye bakan yüzü yerel -Z.
            Vector3 yuz = duvar.TransformPoint(duvarKutusu.center + Vector3.right * (duvarKutusu.size.x * .5f));
            Vector3 merkez = garaj.InverseTransformPoint(yuz);
            float yariBoy = duvarKutusu.size.y * duvar.lossyScale.y * .5f;
            float yariEn = duvarKutusu.size.z * duvar.lossyScale.z * .5f;
            if (yariBoy < .86f || yariEn < 1.48f)
                throw new InvalidOperationException("Sol duvar ekran için çok küçük.");
            merkez.x += .132f;
            merkez.y = Mathf.Clamp(1.65f, merkez.y - yariBoy + .86f, merkez.y + yariBoy - .86f);
            merkez.z += Mathf.Clamp(1.80f, 0, yariEn - 1.48f);
            kok.SetLocalPositionAndRotation(merkez, Quaternion.Euler(0, -90, 0));
            Cerceve(kok, govde, kenar, celik);
            ekran = Ekle<BataryaDuvarEkrani>(kok);
            ekran.kaynak = dinleyici;
            ekran.paket = p;
            ekran.ozet = metin;

            Undo.RegisterFullObjectHierarchyUndo(panel.gameObject, Grup);
            Undo.SetTransformParent(canvas.transform, kok, Grup);
            var r = (RectTransform)canvas.transform;
            r.anchorMin = r.anchorMax = r.pivot = Vector2.one * .5f;
            r.sizeDelta = new Vector2(1600, 900);
            r.localScale = Vector3.one * Olcek;
            r.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (!canvas.worldCamera && Camera.main) canvas.worldCamera = Camera.main;
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 |
                AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            panel.gameObject.SetActive(true);
            arka.gameObject.SetActive(true);
            metin.gameObject.SetActive(true);
            arka.enabled = canvas.enabled = metin.enabled = true;
            ekran.EkraniDuzenle(arka, metin);
            EditorUtility.SetDirty(ekran);
            foreach (var obj in new UnityEngine.Object[] { panel.gameObject, canvas, r, arka, arka.rectTransform,
                arka.gameObject, metin.gameObject, metin, metin.rectTransform })
                if (PrefabUtility.IsPartOfPrefabInstance(obj)) PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
            EditorSceneManager.MarkSceneDirty(sahne);
            Undo.CollapseUndoOperations(grup);
        }
        catch (Exception hata)
        {
            Undo.RevertAllDownToGroup(grup);
            Debug.LogError("Duvar ekranı kurulamadı. " + hata.Message);
            return;
        }
        Debug.Log("Batarya duvar ekranı hazır. Konumu kontrol et ve Ctrl+S ile kaydet.", ekran);
        Odak(ekran.transform);
    }

    private static void Odak(Transform t)
    {
        Selection.activeGameObject = t.gameObject;
        SceneVisibilityManager.instance.ExitIsolation();
        var pencere = EditorWindow.GetWindow<SceneView>();
        pencere.Focus();
        pencere.LookAt(t.position, t.rotation, 1.76f, false);
    }

    private static T Ekle<T>(Transform t) where T : Component
    {
        var b = Undo.AddComponent<T>(t.gameObject);
        Undo.RegisterCompleteObjectUndo(b, Grup);
        return b;
    }

    private static Transform EbeveyneEkle(GameObject go, Transform ebeveyn)
    {
        Undo.RegisterCreatedObjectUndo(go, Grup);
        Undo.SetTransformParent(go.transform, ebeveyn, Grup);
        Undo.RegisterCompleteObjectUndo(go.transform, Grup);
        go.transform.localScale = Vector3.one;
        go.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        return go.transform;
    }

    private static Material Malzeme(string ad, Color renk, float metal)
    {
        const string klasor = "Assets/Materials/BataryaMonitoru";
        if (!AssetDatabase.IsValidFolder(klasor)) AssetDatabase.CreateFolder("Assets/Materials", "BataryaMonitoru");
        string yol = klasor + "/Mat_Monitor_" + ad + ".mat";
        var mevcut = AssetDatabase.LoadAssetAtPath<Material>(yol);
        if (mevcut) return mevcut;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader || System.IO.File.Exists(yol)) throw new InvalidOperationException("Malzeme oluşturulamadı. " + yol);
        var m = new Material(shader) { name = "Mat_Monitor_" + ad };
        m.SetColor("_BaseColor", renk);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", .32f);
        AssetDatabase.CreateAsset(m, yol);
        if (!AssetDatabase.Contains(m)) throw new InvalidOperationException("Malzeme kaydedilemedi. " + yol);
        return m;
    }

    private static void Cerceve(Transform kok, Material govde, Material kenar, Material celik)
    {
        var sase = EbeveyneEkle(new GameObject("Monitor_Kasasi"), kok);
        void Kutu(string ad, Vector3 yer, Vector3 boy, Material m, bool vida = false)
        {
            var go = GameObject.CreatePrimitive(vida ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            go.name = ad;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            var t = EbeveyneEkle(go, sase);
            t.localPosition = yer;
            t.localScale = boy;
            if (vida) t.localRotation = Quaternion.Euler(90, 0, 0);
            var r = go.GetComponent<Renderer>();
            Undo.RegisterCompleteObjectUndo(r, Grup);
            r.sharedMaterial = m;
        }
        // Ekran ön yüzü Z = 0. Montaj rayları arkada duvara kadar uzanır.
        Kutu("Arka_Govde", new Vector3(0, 0, .06f), new Vector3(2.83f, 1.64f, .074f), govde);
        Kutu("On_Cerceve", new Vector3(0, 0, .016f), new Vector3(2.81f, 1.62f, .024f), kenar);
        foreach (int i in new[] { -1, 1 })
        {
            string ad = i < 0 ? "Sol" : "Sag";
            Kutu("Montaj_Rayi_" + ad, new Vector3(.81f * i, 0, .1145f), new Vector3(.09f, 1.21f, .035f), celik);
            foreach (int j in new[] { -1, 1 })
                Kutu("Pim_" + ad + (j < 0 ? "_Alt" : "_Ust"), new Vector3(i * 1.382f, j * .786f, .003f),
                    new Vector3(.015f, .002f, .015f), celik, true);
        }
        for (int i = -3; i <= 3; i++)
            Kutu("Izgara_" + (4 + i), new Vector3(.028f * i, -.788f, .003f), new Vector3(.016f, .006f, .004f), govde);
    }

    private static void Konum(RectTransform r, float x, float y, float w, float h)
    {
        r.anchorMin = r.anchorMax = new Vector2(0, 1);
        r.pivot = Vector2.one * .5f;
        r.localScale = Vector3.one;
        r.localRotation = Quaternion.identity;
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition3D = new Vector3(x + w * .5f, -y - h * .5f, 0f);
    }

    private static RectTransform Alan(Transform ust, string ad, float x, float y, float w, float h)
    {
        var go = new GameObject(ad, typeof(RectTransform)) { layer = ust.gameObject.layer };
        var r = (RectTransform)EbeveyneEkle(go, ust);
        Konum(r, x, y, w, h);
        return r;
    }

    private static Image Boya(RectTransform r, Color renk)
    {
        var img = Ekle<Image>(r);
        img.color = renk;
        img.raycastTarget = false;
        return img;
    }

    private static void YaziAyari(TMP_Text t, Color renk, float boy, bool kalin, TextAlignmentOptions hiza)
    {
        t.color = renk;
        t.alignment = hiza;
        t.fontStyle = kalin ? FontStyles.Bold : FontStyles.Normal;
        t.raycastTarget = false;
        t.richText = true;
        t.margin = Vector4.zero;
        t.enableAutoSizing = true;
        t.fontSizeMax = t.fontSize = boy;
        t.fontSizeMin = Mathf.Max(16f, boy * .60f);
        t.lineSpacing = 0;
        // LiberationSans SDF üzerinde üç nokta glifi bulunmayabilir.
        t.overflowMode = TextOverflowModes.Truncate;
    }

    private TMP_Text Yazi(RectTransform r, string deger, float boy, Color renk, bool kalin = false,
        TextAlignmentOptions hiza = TextAlignmentOptions.Left)
    {
        var t = Ekle<TextMeshProUGUI>(r);
        t.font = ozet.font;
        YaziAyari(t, renk, boy, kalin, hiza);
        t.text = deger;
        t.ForceMeshUpdate(true, true);
        foreach (var alt in t.GetComponentsInChildren<TMP_SubMeshUI>(true))
            if (alt.transform.parent == r) Undo.RegisterCreatedObjectUndo(alt.gameObject, Grup);
        return t;
    }

    private void EkraniDuzenle(Image arka, TextMeshProUGUI metin)
    {
        var ana = arka.rectTransform;
        Konum(ana, 0, 0, 1600, 900);
        var lacivert = new Color32(10, 24, 36, 255);
        var cizgi = new Color32(48, 76, 94, 255);
        arka.sprite = null;
        arka.type = Image.Type.Simple;
        arka.color = lacivert;
        arka.raycastTarget = false;

        var ust = Alan(ana, "Ust_Bant", 0, 0, 1600, 140);
        Boya(Alan(ust, "Vurgu", 0, 0, 1600, 8), vurgu);
        Boya(Alan(ust, "Ayirici", 54, 138, 1492, 2), cizgi);
        var ikon = Alan(ust, "Batarya_Simgesi", 54, 53, 78, 43);
        Boya(ikon, vurgu);
        Boya(Alan(ikon, "Kutup", 80, 12, 7, 19), vurgu);
        for (int i = 0; i < 3; i++)
            Boya(Alan(ikon, "Bolme_" + i, 8 + 23 * i, 7, 16, 29), lacivert);
        Yazi(Alan(ust, "Ekran_Basligi", 169, 26, 786, 92), "Batarya izleme", 56, Beyaz, true);
        akis = Yazi(Alan(ust, "Veri_Akisi", 977, 37, 513, 72), "VERİ BEKLENİYOR", 33,
            uyari, true, TextAlignmentOptions.Right);
        lamba = Boya(Alan(ust, "Durum_Isigi", 1514, 61, 25, 25), uyari);

        Yazi(Alan(ana, "Ozet_Basligi", 54, 166, 592, 54), "PAKET ÖZETİ", 32, vurgu, true);
        Boya(Alan(ana, "Orta_Cizgi", 711, 177, 2, 668), cizgi);
        Konum(metin.rectTransform, 54, 244, 621, 610);
        YaziAyari(metin, Beyaz, 35, false, TextAlignmentOptions.TopLeft);
        metin.fontSizeMin = 18;
        metin.text = Bos;

        var alan = Alan(ana, "Hucre_Olcumleri", 760, 166, 786, 684);
        Yazi(Alan(alan, "Hucre_Basligi", 0, 0, 416, 54), "HÜCRE ÖLÇÜMLERİ", 32, vurgu, true);
        saat = Yazi(Alan(alan, "Son_Alim", 417, 0, 369, 54), "Son alım   --:--:--", 27,
            Soluk, false, TextAlignmentOptions.Right);
        for (int i = 0; i < Adet; i++)
        {
            var hucre = Alan(alan, "Olcum_" + i.ToString("00"), i % 4 * 200, 78 + i / 4 * 205, 186, 190);
            zemin[i] = Boya(hucre, kart);
            numara[i] = Yazi(Alan(hucre, "Kimlik", 17, 9, 105, 49), i.ToString("00"), 33, Soluk, true);
            isaret[i] = Boya(Alan(hucre, "Isaret", 137, 29, 30, 7), Soluk);
            deger[i] = Yazi(Alan(hucre, "Gerilim_Sicaklik", 15, 62, 158, 109),
                BosDeger, 39, Beyaz, true);
        }
    }
#endif
}
