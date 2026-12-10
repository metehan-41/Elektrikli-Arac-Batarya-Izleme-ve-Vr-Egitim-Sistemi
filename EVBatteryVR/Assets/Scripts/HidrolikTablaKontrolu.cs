using UnityEngine;

public class HidrolikTablaKontrolu : MonoBehaviour
{
    [Header("Hareket Edecek Parçalar")]
    [SerializeField] private Transform tablaPlatformu;
    [SerializeField] private Transform makasKoluA;
    [SerializeField] private Transform makasKoluB;
    [SerializeField] private Transform makasMerkezMili;
    [SerializeField] private Transform hidrolikPistonMili;

    [Header("Hareket Ayarları")]
    [SerializeField] private float yukariMesafesi = 0.23f;
    [SerializeField] private float kolAcilmaAcisi = 20f;
    [SerializeField] private float pistonUzamaMesafesi = 0.23f;
    [SerializeField] private float hareketHizi = 0.12f;

    private Vector3 platformBaslangicKonumu;
    private Vector3 kolABaslangicKonumu;
    private Vector3 kolBBaslangicKonumu;
    private Vector3 merkezMiliBaslangicKonumu;
    private Vector3 pistonBaslangicKonumu;
    private Vector3 pistonBaslangicOlcegi;

    private Quaternion kolABaslangicRotasyonu;
    private Quaternion kolBBaslangicRotasyonu;

    private float ilerleme;
    private float hedef;

    private void Awake()
    {
        if (tablaPlatformu == null || makasKoluA == null ||
            makasKoluB == null || makasMerkezMili == null ||
            hidrolikPistonMili == null)
        {
            Debug.LogError("HidrolikTablaKontrolu: Inspector'daki parça alanlarını doldur.");
            enabled = false;
            return;
        }

        platformBaslangicKonumu = tablaPlatformu.localPosition;
        kolABaslangicKonumu = makasKoluA.localPosition;
        kolBBaslangicKonumu = makasKoluB.localPosition;
        merkezMiliBaslangicKonumu = makasMerkezMili.localPosition;

        kolABaslangicRotasyonu = makasKoluA.localRotation;
        kolBBaslangicRotasyonu = makasKoluB.localRotation;

        pistonBaslangicKonumu = hidrolikPistonMili.localPosition;
        pistonBaslangicOlcegi = hidrolikPistonMili.localScale;
    }

    private void Update()
    {
        float sure = yukariMesafesi / Mathf.Max(hareketHizi, 0.01f);
        ilerleme = Mathf.MoveTowards(ilerleme, hedef, Time.deltaTime / sure);

        Vector3 yukariHareket = Vector3.up * yukariMesafesi * ilerleme;
        Vector3 merkezYukselmesi = Vector3.up * yukariMesafesi * 0.5f * ilerleme;

        tablaPlatformu.localPosition = platformBaslangicKonumu + yukariHareket;

        makasKoluA.localPosition = kolABaslangicKonumu + merkezYukselmesi;
        makasKoluB.localPosition = kolBBaslangicKonumu + merkezYukselmesi;
        makasMerkezMili.localPosition = merkezMiliBaslangicKonumu + merkezYukselmesi;

        makasKoluA.localRotation =
            kolABaslangicRotasyonu * Quaternion.Euler(kolAcilmaAcisi * ilerleme, 0f, 0f);

        makasKoluB.localRotation =
            kolBBaslangicRotasyonu * Quaternion.Euler(-kolAcilmaAcisi * ilerleme, 0f, 0f);

        float pistonUzatma = pistonUzamaMesafesi * ilerleme;

        hidrolikPistonMili.localScale =
            pistonBaslangicOlcegi + Vector3.up * pistonUzatma * 0.5f;

        hidrolikPistonMili.localPosition =
            pistonBaslangicKonumu + Vector3.up * pistonUzatma * 0.5f;
    }

    public void YukariBaslat() => hedef = 1f;
    public void AsagiBaslat() => hedef = 0f;
    public void HareketiDurdur() => hedef = ilerleme;
}