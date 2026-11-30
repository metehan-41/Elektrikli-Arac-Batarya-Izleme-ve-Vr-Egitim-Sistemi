using UnityEngine;

public class BataryaPaketiGorunumu : MonoBehaviour
{
    private const int HucreSayisi = 12;
    private const int SutunSayisi = 4;

    private readonly Renderer[] hucreRenderlari =
        new Renderer[HucreSayisi];

    [SerializeField] private float uyariSicakligi = 45f;
    [SerializeField] private float kritikSicaklik = 60f;
    [SerializeField] private float dusukGerilim = 3.5f;
    [SerializeField] private float kritikGerilim = 3.4f;

    private readonly Color normalRenk = new Color(0.2f, 0.7f, 0.25f);
    private readonly Color uyariRenk = new Color(1f, 0.65f, 0.1f);
    private readonly Color kritikRenk = new Color(0.85f, 0.12f, 0.1f);

    private void Awake()
    {
        HucreleriOlustur();
    }

    private void HucreleriOlustur()
    {
        for (int i = 0; i < HucreSayisi; i++)
        {
            GameObject hucre = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hucre.name = $"Hucre_{i}";
            hucre.transform.SetParent(transform, false);

            int sutun = i % SutunSayisi;
            int satir = i / SutunSayisi;

            hucre.transform.localPosition = new Vector3(
                (sutun - 1.5f) * 0.45f,
                0f,
                (satir - 1f) * 0.45f
            );

            hucre.transform.localScale = new Vector3(0.4f, 0.18f, 0.4f);

            hucreRenderlari[i] = hucre.GetComponent<Renderer>();
            hucreRenderlari[i].material.color = normalRenk;
        }
    }

    public void TelemetriyiUygula(BataryaTelemetri veri)
    {
        if (veri == null || veri.cells == null)
            return;

        foreach (HucreTelemetri hucre in veri.cells)
        {
            if (hucre == null || hucre.id < 0 || hucre.id >= HucreSayisi)
                continue;

            hucreRenderlari[hucre.id].material.color = RengiBelirle(hucre);
        }
    }

    private Color RengiBelirle(HucreTelemetri hucre)
    {
        if (hucre.temperatureC >= kritikSicaklik ||
            hucre.voltageV < kritikGerilim)
        {
            return kritikRenk;
        }

        if (hucre.temperatureC >= uyariSicakligi ||
            hucre.voltageV < dusukGerilim)
        {
            return uyariRenk;
        }

        return normalRenk;
    }
}