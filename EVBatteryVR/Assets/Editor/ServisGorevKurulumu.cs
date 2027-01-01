using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

internal static class ServisGorevKurulumu
{
    private const string Menu = "Tools/EVBatteryVR/Görev Takibini Kur";
    private const string Islem = "Servis görev panosunu ekle";
    private const string PanoAdi = "Egitim_Gorevleri";
    private const string SeritAdi = "Gorev_Ilerlemesi";
    private static readonly Color Koyu = new Color32(11, 23, 36, 255);
    private static readonly Color Cizgi = new Color32(45, 72, 89, 255);

    [MenuItem(Menu, true)]
    private static bool Uygun() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(Menu, false, 30)]
    private static void Kur()
    {
        var sahne = SceneManager.GetActiveScene();
        if (!Uygun() || sahne.name != "GarajEgitimi" || PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogError("Play kapalıyken GarajEgitimi sahnesini açıp tekrar dene.");
            return;
        }
        var kokler = sahne.GetRootGameObjects();
        var akislar = kokler.SelectMany(k => k.GetComponentsInChildren<BataryaServisAkisi>(true)).ToArray();
        if (akislar.Length != 1 || !akislar[0].enabled || !akislar[0].gameObject.activeInHierarchy || !akislar[0].Panel)
        {
            Debug.LogError("Sahnede paneli bağlı tek bir etkin BataryaServisAkisi bulunmalı.");
            return;
        }
        var akis = akislar[0];
        var servis = akis.Panel;
        if (!servis.Dogrula(akis, out string neden))
        {
            Debug.LogError("Önce servis bağlantısını kontrol et. " + neden, servis);
            return;
        }
        var lift = servis.aktar.transform.parent as RectTransform;
        var yonerge = servis.yonerge as RectTransform;
        var bilgi = servis.baslik.transform.parent as RectTransform;
        if (!lift || !yonerge || !bilgi || bilgi.parent != lift || !servis.baslik.font)
        {
            Debug.LogError("Lift kumandasını, servis yönergesini ve yazı tipini kontrol et.", servis);
            return;
        }
        var bulunan = kokler.SelectMany(k => k.GetComponentsInChildren<ServisGorevPanosu>(true)).ToArray();
        if (bulunan.Length > 0)
        {
            if (bulunan.Length == 1 && bulunan[0].akis == akis && bulunan[0].BaglantilarTam())
            {
                Guncelle(bulunan[0], sahne);
            }
            else Debug.LogError("Görev panosu yinelenmiş veya bağlantıları eksik. Yeni kopya oluşturulmadı.", bulunan[0]);
            return;
        }
        if (lift.Find(PanoAdi) || yonerge.Find(SeritAdi))
        {
            Debug.LogError("Önceki kurulumdan kalan görev nesneleri var. Mevcut nesneler korundu.", servis);
            return;
        }

        Undo.IncrementCurrentGroup();
        int grup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(Islem);
        try
        {
            // Kumandanın sağında, üst kenarı mevcut bilgi alanıyla aynı hizada.
            const float genislik = 496f, yukseklik = 652f;
            float x = bilgi.anchoredPosition.x + bilgi.rect.xMax + 18f + genislik / 2f;
            float y = bilgi.anchoredPosition.y + bilgi.rect.yMax - yukseklik / 2f;
            var kok = Alan(lift, PanoAdi, x, y, genislik, yukseklik);
            var pano = Undo.AddComponent<ServisGorevPanosu>(kok.gameObject);
            Undo.RegisterCompleteObjectUndo(pano, Islem);
            pano.akis = akis;
            var font = servis.baslik.font;
            Boya(kok, Koyu);
            Boya(Alan(kok, "Ust_Serit", 0, 322, 496, 8), pano.vurgu);
            pano.baslik = Metin(kok, "Baslik", -50, 281, 344, 48, font, 34, Color.white, true);
            pano.oran = Metin(kok, "Yuzde", 172, 281, 102, 48, font, 31, pano.vurgu, true, TextAlignmentOptions.Right);
            pano.ozet = Metin(kok, "Ozet", 0, 239, 444, 38, font, 23, pano.normal);
            var hat = Alan(kok, "Ilerleme", 0, 204, 444, 10);
            Boya(hat, Cizgi);
            pano.dolgu = Alan(hat, "Dolgu", 0, 0, 0, 0);
            pano.dolgu.anchorMin = Vector2.zero;
            pano.dolgu.anchorMax = Vector2.up;
            pano.dolgu.offsetMin = Vector2.zero;
            pano.dolgu.offsetMax = Vector2.zero;
            Boya(pano.dolgu, pano.vurgu);

            pano.gorevler = new TMP_Text[ServisGorevPanosu.GorevSayisi];
            pano.numaralar = new TMP_Text[ServisGorevPanosu.GorevSayisi];
            pano.satirlar = new Image[ServisGorevPanosu.GorevSayisi];
            for (int i = 0; i < ServisGorevPanosu.GorevSayisi; i++)
            {
                var satir = Alan(kok, $"Gorev_{i+1:00}", 0, 164 - 50*i, 460, 46);
                pano.satirlar[i] = Boya(satir, pano.zemin);
                pano.numaralar[i] = Metin(satir, "Durum", -189, 0, 68, 39,
                    font, 21, pano.normal, true, TextAlignmentOptions.Center);
                pano.gorevler[i] = Metin(satir, "Baslik", 36, 0, 366, 40,
                    font, 23, pano.normal);
            }

            // Tabla hareket ettiğinde şerit de mevcut servis yönergesiyle birlikte hareket eder.
            var serit = Alan(yonerge, SeritAdi, 0, yonerge.rect.yMin - 41, 936, 70);
            Boya(serit, Koyu);
            pano.tablaDurumu = Metin(serit, "Guncel_Gorev", -70, 0, 734, 56,
                font, 32, pano.normal, true);
            pano.tablaOrani = Metin(serit, "Yuzde", 367, 0, 140, 56,
                font, 35, pano.vurgu, true, TextAlignmentOptions.Right);

            if (!pano.Hazirla()) throw new InvalidOperationException("Görev bağlantıları eksik.");
            MetinleriKaydet(kok);
            MetinleriKaydet(serit);
            EditorUtility.SetDirty(pano);
            EditorSceneManager.MarkSceneDirty(sahne);
            Undo.CollapseUndoOperations(grup);
            Selection.activeGameObject = kok.gameObject;
            Debug.Log($"Görev takibi hazır. {pano.Toplam} görev bağlandı. Ctrl+S ile sahneyi kaydet.", pano);
        }
        catch (Exception hata)
        {
            Undo.RevertAllDownToGroup(grup);
            Debug.LogException(hata);
        }
    }

    private static void Guncelle(ServisGorevPanosu pano, Scene sahne)
    {
        const string ad = "Servis görevlerini güncelle";
        Undo.IncrementCurrentGroup();
        int grup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(ad);
        try
        {
            Undo.RegisterFullObjectHierarchyUndo(pano.gameObject, ad);
            Undo.RegisterCompleteObjectUndo(pano.tablaDurumu, ad);
            Undo.RegisterCompleteObjectUndo(pano.tablaOrani, ad);
            if (!pano.Hazirla()) throw new InvalidOperationException("Eski paneldeki son görev satırını kontrol et.");
            EditorUtility.SetDirty(pano);
            EditorSceneManager.MarkSceneDirty(sahne);
            Undo.CollapseUndoOperations(grup);
            Selection.activeGameObject = pano.gameObject;
            Debug.Log($"Görev panosu güncellendi. {pano.Toplam} görev bağlandı. Ctrl+S ile kaydet.", pano);
        }
        catch (Exception hata)
        {
            Undo.RevertAllDownToGroup(grup);
            Debug.LogException(hata);
        }
    }

    private static RectTransform Alan(Transform ust, string isim, float x, float y, float w, float h)
    {
        var nesne = new GameObject(isim, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(nesne, Islem);
        nesne.layer = ust.gameObject.layer;
        var r = (RectTransform)nesne.transform;
        Undo.SetTransformParent(r, ust, Islem);
        Undo.RegisterCompleteObjectUndo(r, Islem);
        r.localScale = Vector3.one;
        r.localRotation = Quaternion.identity;
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
        r.sizeDelta = new Vector2(w, h);
        r.anchoredPosition3D = new Vector3(x, y, 0);
        return r;
    }

    private static Image Boya(RectTransform r, Color renk)
    {
        var im = Undo.AddComponent<Image>(r.gameObject);
        im.raycastTarget = false;
        im.color = renk;
        return im;
    }

    private static TMP_Text Metin(Transform ust, string isim, float x, float y, float w, float h,
        TMP_FontAsset font, float boy, Color renk, bool kalin = false,
        TextAlignmentOptions hiza = TextAlignmentOptions.Left)
    {
        var r = Alan(ust, isim, x, y, w, h);
        var t = Undo.AddComponent<TextMeshProUGUI>(r.gameObject);
        t.font = font;
        t.raycastTarget = false;
        t.alignment = hiza;
        t.fontStyle = kalin ? FontStyles.Bold : FontStyles.Normal;
        t.fontSize = boy;
        t.enableAutoSizing = true;
        t.fontSizeMin = boy * .68f;
        t.fontSizeMax = boy;
        t.color = renk;
        return t;
    }

    private static void MetinleriKaydet(Transform kok)
    {
        foreach (var t in kok.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            t.ForceMeshUpdate(true, true);
            foreach (var parca in t.GetComponentsInChildren<TMP_SubMeshUI>(true))
                if (parca.transform.parent == t.transform)
                {
                    parca.raycastTarget = false;
                    Undo.RegisterCreatedObjectUndo(parca.gameObject, Islem);
                }
            EditorUtility.SetDirty(t);
        }
    }
}
