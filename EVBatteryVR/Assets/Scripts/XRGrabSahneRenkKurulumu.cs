using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Sahnedeki tüm XRGrabInteractable nesnelerine renk vurgusu ekler.
/// </summary>
public class XRGrabSahneRenkKurulumu : MonoBehaviour
{
    private void Start()
    {
        XRGrabInteractable[] tutulanNesneler = FindObjectsByType<XRGrabInteractable>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None
        );

        foreach (XRGrabInteractable tutulanNesne in tutulanNesneler)
        {
            if (tutulanNesne == null)
                continue;

            if (!tutulanNesne.TryGetComponent<XRGrabRenkGeribildirimi>(out _))
                tutulanNesne.gameObject.AddComponent<XRGrabRenkGeribildirimi>();
        }
    }
}
