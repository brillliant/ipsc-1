using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using UnityEngine;

/// <summary>
/// Кто может взять затвор рукой. При хвате двумя руками левая рука сжата под затвором, а захват Meta достаёт на 5 см,
/// поэтому затвор «передёргивался» сам. Берём, только если ладонь или щепоть на высоте затвора или выше.
/// Подключается в Interactor Filters у HandGrabInteractable затвора.
/// </summary>
public class SlideGrabFilter : MonoBehaviour, IGameObjectFilter {
    [SerializeField] private HandGrabInteractable slideGrab;
    [SerializeField] private BoxCollider slideCollider;
    [SerializeField] private float minHandHeight = -0.005f;   // м от середины затвора, плюс — вверх

    private const float refusalLogSeconds = 2f;
    private float lastRefusalTime = -10f;

    void OnEnable() {
        slideGrab.WhenSelectingInteractorAdded.Action += logGrab;
    }

    void OnDisable() {
        slideGrab.WhenSelectingInteractorAdded.Action -= logGrab;
    }

    public bool Filter(GameObject interactorObject) {
        if (!interactorObject.TryGetComponent(out HandGrabInteractor hand)) return true;
        if (hand.SelectedInteractable == slideGrab) return true;   // уже держит — не вырываем
        if (heightOf(hand.PalmPoint) >= minHandHeight || heightOf(hand.PinchPoint) >= minHandHeight) return true;
        logRefusal(hand);
        return false;
    }

    /// <summary>
    /// высота точки руки над серединой затвора вдоль вертикали пистолета, м
    /// </summary>
    private float heightOf(Transform point) {
        Vector3 center = slideCollider.transform.TransformPoint(slideCollider.center);
        return Vector3.Dot(point.position - center, slideCollider.transform.up);
    }

    private void logGrab(HandGrabInteractor hand) {
        Debug.Log("[Slide] затвор взят рукой, " + describe(hand));
    }

    /// <summary>
    /// рука сжата рядом с затвором, но ниже его: по этим числам подбирается minHandHeight
    /// </summary>
    private void logRefusal(HandGrabInteractor hand) {
        if (Time.time - lastRefusalTime < refusalLogSeconds) return;
        if (!hand.HandGrabApi.IsHandPalmGrabbing(slideGrab.PalmGrabRules) && !hand.HandGrabApi.IsHandPinchGrabbing(slideGrab.PinchGrabRules)) return;
        if ((hand.PalmPoint.position - slideCollider.ClosestPoint(hand.PalmPoint.position)).magnitude > 0.05f) return;
        lastRefusalTime = Time.time;
        Debug.Log("[Slide] рука ниже затвора, не берём, " + describe(hand));
    }

    private string describe(HandGrabInteractor hand) {
        return $"ладонь {heightOf(hand.PalmPoint) * 1000f:F0} мм, щепоть {heightOf(hand.PinchPoint) * 1000f:F0} мм от середины затвора";
    }
}
