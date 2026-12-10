using UnityEngine;
using UnityEngine.InputSystem;

/// Lift_Hareketli_Grup nesnesini 0-1 yerel Y aralığında hareket ettirir.
/// I/K klavye tuşları prototip kontrolüdür; UI düğmeleri de aşağıdaki
/// public metotlara bağlanabilir.

public class LiftHareketKontrolu : MonoBehaviour
{
    [Header("Hareket Sınırları (Yerel Y)")]
    [SerializeField] private float altKonumY = 0f;
    [SerializeField] private float ustKonumY = 1f;

    [Header("Hareket")]
    [SerializeField, Min(0.05f)] private float hareketHizi = 0.35f;

    private int uiHareketYonu;

    private void Update()
    {
        int yon = uiHareketYonu;
        Keyboard klavye = Keyboard.current;

        if (klavye != null)
        {
            if (klavye.iKey.isPressed)
                yon = 1;
            else if (klavye.kKey.isPressed)
                yon = -1;
        }

        if (yon == 0)
            return;
        Vector3 yerelKonum = transform.localPosition;
        yerelKonum.y = Mathf.Clamp(
            yerelKonum.y + yon * hareketHizi * Time.deltaTime,
            altKonumY,
            ustKonumY
        );
        transform.localPosition = yerelKonum;

        if ((yon > 0 && yerelKonum.y >= ustKonumY) ||
            (yon < 0 && yerelKonum.y <= altKonumY))
        {
            uiHareketYonu = 0;
        }
    }

    /// UI Kaldır düğmesine bağlanır.
    public void YukariBaslat()
    {
        uiHareketYonu = 1;
    }

    /// UI İndir düğmesine bağlanır.
    public void AsagiBaslat()
    {
        uiHareketYonu = -1;
    }

    /// UI Durdur düğmesine bağlanır.
    public void HareketiDurdur()
    {
        uiHareketYonu = 0;
    }

    private void OnApplicationFocus(bool odaklandi)
    {
        if (!odaklandi)
            uiHareketYonu = 0;
    }
}
