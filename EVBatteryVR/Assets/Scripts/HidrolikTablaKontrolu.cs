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
    public Transform Platform => tablaPlatformu;
    public float YukariMesafesi => yukariMesafesi;
    public bool Harekette => !Mathf.Approximately(ilerleme, hedef);
    public bool Asagida => !Harekette && ilerleme < 0.0001f;
    public bool Yukarida => !Harekette && ilerleme > 0.9999f;
    public System.Func<bool> KaldirmaIzni { get; set; }
    public System.Func<bool> IndirmeIzni { get; set; }
    internal event System.Action HareketReddedildi;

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
        if ((hedef > ilerleme && KaldirmaIzni != null && !KaldirmaIzni()) ||
            (hedef < ilerleme && IndirmeIzni != null && !IndirmeIzni()))
            HareketiDurdur();
        float sure = Mathf.Max(0.001f, yukariMesafesi) / Mathf.Max(hareketHizi, 0.01f);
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

    public void YukariBaslat()
    {
        if (KaldirmaIzni == null || KaldirmaIzni()) hedef = 1f;
        else HareketReddedildi?.Invoke();
    }

    public void AsagiBaslat()
    {
        if (IndirmeIzni == null || IndirmeIzni()) hedef = 0f;
        else HareketReddedildi?.Invoke();
    }
    public void HareketiDurdur() => hedef = ilerleme;
}
