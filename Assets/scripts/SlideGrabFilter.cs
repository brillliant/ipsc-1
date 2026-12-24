using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using UnityEngine;

/// <summary>
/// Кто может взять затвор рукой. При хвате двумя руками левая рука сжата под затвором, а захват Meta достаёт на 5 см,
/// поэтому затвор «передёргивался» сам. Берём, только если ладонь не ниже затвора и пистолет не поворачивают резко:
/// при взмахе положение руки отстаёт от контроллера, и рука на миг оказывается «над» затвором.
/// Подключается в Interactor Filters у HandGrabInteractable затвора.
/// </summary>
public class SlideGrabFilter : MonoBehaviour, IGameObjectFilter {
    [SerializeField] private HandGrabInteractable slideGrab;
    [SerializeField] private BoxCollider slideCollider;
    // м от середины затвора до ладони, плюс — вверх. Щепоть не считаем: при хвате двумя руками она бывает у самого затвора
    [SerializeField] private float minHandHeight = -0.005f;
    [SerializeField] private float maxTurnSpeed = 120f;      // градусов в секунду. По логу 24.12: захваты при взмахе от 227, в спокойном положении до 104
    [SerializeField] private float turnHoldSeconds = 0.3f;   // сколько после взмаха руке ещё не верим

    private const float refusalLogSeconds = 2f;
    private const float turnSmoothingSeconds = 0.05f;
    private float lastRefusalTime = -10f;
    private Quaternion previousRotation;
    private float turnSpeed;
    private float lastFastTurnTime = -10f;

    void OnEnable() {
        previousRotation = slideCollider.transform.rotation;
        turnSpeed = 0f;
        slideGrab.WhenSelectingInteractorAdded.Action += logGrab;
    }

    void OnDisable() {
        slideGrab.WhenSelectingInteractorAdded.Action -= logGrab;
    }

    void Update() {
        measureTurn();
    }

    private void measureTurn() {
        Quaternion rotation = slideCollider.transform.rotation;
        if (Time.deltaTime > 0f) {
            float speed = Quaternion.Angle(previousRotation, rotation) / Time.deltaTime;
            turnSpeed = Mathf.Lerp(turnSpeed, speed, 1f - Mathf.Exp(-Time.deltaTime / turnSmoothingSeconds));
        }
        previousRotation = rotation;
        if (turnSpeed > maxTurnSpeed) lastFastTurnTime = Time.time;
    }

    private bool isTurningFast() {
        return Time.time - lastFastTurnTime < turnHoldSeconds;
    }

    public bool Filter(GameObject interactorObject) {
        if (!interactorObject.TryGetComponent(out HandGrabInteractor hand)) return true;
        if (hand.SelectedInteractable == slideGrab) return true;   // уже держит — не вырываем
        if (heightOf(hand.PalmPoint) >= minHandHeight && !isTurningFast()) return true;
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
    /// рука сжата рядом с затвором, но брать его нельзя: по этим числам подбираются пороги
    /// </summary>
    private void logRefusal(HandGrabInteractor hand) {
        if (Time.time - lastRefusalTime < refusalLogSeconds) return;
        if (!hand.HandGrabApi.IsHandPalmGrabbing(slideGrab.PalmGrabRules) && !hand.HandGrabApi.IsHandPinchGrabbing(slideGrab.PinchGrabRules)) return;
        if ((hand.PalmPoint.position - slideCollider.ClosestPoint(hand.PalmPoint.position)).magnitude > 0.05f) return;
        lastRefusalTime = Time.time;
        Debug.Log((isTurningFast() ? "[Slide] резкий поворот, не берём, " : "[Slide] рука ниже затвора, не берём, ") + describe(hand));
    }

    private string describe(HandGrabInteractor hand) {
        return $"ладонь {heightOf(hand.PalmPoint) * 1000f:F0} мм, щепоть {heightOf(hand.PinchPoint) * 1000f:F0} мм от середины затвора, поворот {turnSpeed:F0} °/с";
    }
}
