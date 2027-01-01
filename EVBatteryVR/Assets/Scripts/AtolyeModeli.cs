using System.Collections.Generic;
using UnityEngine;

// Sahnedeki tornavidaya kalıcı, çalışma anındaki parçalara geçici malzeme verir.
internal sealed class AtolyeModeli
{
    private readonly Dictionary<int, Material> renkler = new Dictionary<int, Material>();
    private Shader shader;
    public static Transform Kok(Transform ebeveyn, string ad, Vector3 konum)
    {
        var t = new GameObject(ad).transform;
        t.SetParent(ebeveyn, false);
        t.localPosition = konum;
        return t;
    }
    public Material Renk(int rgb)
    {
        if (renkler.TryGetValue(rgb, out var mat)) return mat;
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            const string klasor = "Assets/Materials/GarajMimarisi";
            string dizin = UnityEditor.AssetDatabase.IsValidFolder(klasor) ? klasor : "Assets";
            string ad = "Mat_Tornavida_" + rgb.ToString("X6");
            string yol = dizin + "/" + ad + ".mat";
            mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(yol);
            if (!mat)
            {
                mat = YeniMalzeme(rgb);
                mat.name = ad;
                UnityEditor.AssetDatabase.CreateAsset(mat, UnityEditor.AssetDatabase.GenerateUniqueAssetPath(yol));
            }
            renkler.Add(rgb, mat);
            return mat;
        }
#endif
        mat = YeniMalzeme(rgb);
        renkler.Add(rgb, mat);
        return mat;
    }
    private Material YeniMalzeme(int rgb)
    {
        if (!shader) shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(shader) { name = "VR_" + rgb.ToString("X6") };
        mat.color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", .32f);
        if ((rgb == 0x19E2C8 || rgb == 0xFFB322) && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", mat.color * .34f);
        }
        return mat;
    }
    public Transform Parca(Transform kok, string ad, Vector3 konum, Vector3 boyut, int renk,
        PrimitiveType tur = PrimitiveType.Cube)
    {
        var go = GameObject.CreatePrimitive(tur);
        go.name = ad;
        go.transform.SetParent(kok, false);
        var c = go.GetComponent<Collider>();
        if (c)
        {
            c.enabled = false;
            if (Application.isPlaying) Object.Destroy(c);
            else Object.DestroyImmediate(c);
        }
        go.transform.localPosition = konum;
        go.transform.localScale = boyut;
        go.GetComponent<MeshRenderer>().sharedMaterial = Renk(renk);
        return go.transform;
    }
    public void Temizle()
    {
        foreach (var mat in renkler.Values)
        {
            if (!mat) continue;
#if UNITY_EDITOR
            if (UnityEditor.EditorUtility.IsPersistent(mat)) continue;
#endif
            Object.Destroy(mat);
        }
        renkler.Clear();
    }
}
