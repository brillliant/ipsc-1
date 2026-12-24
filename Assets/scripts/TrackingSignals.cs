using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

/// <summary>
/// Косвенные признаки того, что шлем плохо видит контроллер с пистолетом. Признак «tracked» Quest снимает
/// с опозданием, поэтому здесь каждый кадр измеряется поведение позы. Пороги предварительные, подбираются по записи tracking_*.csv.
/// </summary>
public class TrackingSignals : MonoBehaviour {
    [SerializeField] private HandednessService handedness;

    [Header("Рука уходит от контроллера (нужно, чтобы шлем видел руку)")]
    [SerializeField] private float driftDistance = 0.05f;   // м
    [SerializeField] private float driftSpeedSeconds = 0.05f;   // рука и контроллер обновляются не одновременно: порог растёт на скорость × это время
    [SerializeField] private float speedHoldSeconds = 0.3f;     // сколько после быстрого движения порог ещё повышен
    [SerializeField] private float maxHandDistance = 0.25f;     // м, дальше — рука не держит контроллер, сравнивать не с чем
    [SerializeField] private float handFastSeconds = 0.1f;  // сглаживание дрожи руки
    [SerializeField] private float handSlowSeconds = 5f;    // за это время привыкает к новому хвату

    [Header("Позиция замерла, а поворот меняется")]
    [SerializeField] private float freezeSeconds = 0.15f;
    [SerializeField] private float freezeDistance = 0.0001f;  // м, сдвиг за freezeSeconds
    [SerializeField] private float freezeMinAngle = 0.3f;     // градусы за freezeSeconds; меньше — контроллер просто лежит

    [Header("Скачок позиции, не объяснимый скоростью")]
    [SerializeField] private float jumpDistance = 0.005f;     // м за кадр
    [SerializeField] private float jumpSpeedShare = 0.5f;     // запас на резкие движения: доля пути, пройденного за кадр

    [Header("Покадровая запись для подбора порогов")]
    [SerializeField] private bool writeFrames = true;
    [SerializeField] private int keepFiles = 5;

    public bool Tracked { get; private set; }
    public bool Drifting { get; private set; }
    public bool Frozen { get; private set; }
    public float Jump { get; private set; }   // м, 0 — скачка в этом кадре нет

    private Vector3 position;
    private Quaternion rotation;
    private Vector3 velocity;
    private Vector3 previousPosition;
    private Vector3 previousVelocity;
    private bool hasPrevious;

    private Vector3 handFast;
    private Vector3 handSlow;
    private bool hasHand;
    private float handDeviation;
    private float recentSpeed;

    private Vector3 freezePosition;
    private Quaternion freezeRotation;
    private float freezeStart;

    private StreamWriter writer;

    void OnEnable() {
        hasPrevious = false;
        hasHand = false;
        if (writeFrames) openFile();
    }

    void OnDisable() {
        writer?.Dispose();
        writer = null;
    }

    /// <summary>
    /// шлем сняли или игру свернули: дописать файл, приложение могут закрыть без предупреждения
    /// </summary>
    void OnApplicationPause(bool paused) {
        if (paused) writer?.Flush();
    }

    /// <summary>
    /// читает позу и обновляет признаки, вызывается раз в кадр из TrackingLossLabel
    /// </summary>
    public void measure() {
        OVRInput.Controller controller = handedness.PistolController;
        position = OVRInput.GetLocalControllerPosition(controller);
        rotation = OVRInput.GetLocalControllerRotation(controller);
        velocity = OVRInput.GetLocalControllerVelocity(controller);
        Tracked = OVRInput.GetControllerPositionTracked(controller);

        measureJump();
        measureFreeze();
        measureDrift();
        if (writer != null) writeFrame(controller);

        previousPosition = position;
        previousVelocity = velocity;
        hasPrevious = true;
    }

    private void measureJump() {
        Jump = 0f;
        if (!hasPrevious) return;
        Vector3 expected = (previousVelocity + velocity) * (0.5f * Time.unscaledDeltaTime);
        float error = (position - previousPosition - expected).magnitude;
        if (error > Mathf.Max(jumpDistance, expected.magnitude * jumpSpeedShare)) Jump = error;
    }

    private void measureFreeze() {
        if (!hasPrevious || (position - freezePosition).magnitude > freezeDistance) {
            freezePosition = position;
            freezeRotation = rotation;
            freezeStart = Time.unscaledTime;
            Frozen = false;
            return;
        }
        if (Time.unscaledTime - freezeStart < freezeSeconds) return;
        if (Quaternion.Angle(freezeRotation, rotation) >= freezeMinAngle) Frozen = true;
    }

    /// <summary>
    /// рука в системе координат контроллера при жёстком хвате неподвижна; быстрое среднее отошло от медленного — контроллер уплыл
    /// </summary>
    private void measureDrift() {
        recentSpeed = Mathf.Max(velocity.magnitude, recentSpeed * Mathf.Exp(-Time.unscaledDeltaTime / speedHoldSeconds));
        OVRInput.Controller hand = handOf(handedness.PistolController);
        Vector3 offset = Quaternion.Inverse(rotation) * (OVRInput.GetLocalControllerPosition(hand) - position);
        if (!OVRInput.GetControllerPositionTracked(hand) || offset.magnitude > maxHandDistance) {
            hasHand = false;
            Drifting = false;
            handDeviation = 0f;
            return;
        }

        if (!hasHand) {
            handFast = offset;
            handSlow = offset;
            hasHand = true;
        }
        handFast = Vector3.Lerp(handFast, offset, 1f - Mathf.Exp(-Time.unscaledDeltaTime / handFastSeconds));
        handSlow = Vector3.Lerp(handSlow, offset, 1f - Mathf.Exp(-Time.unscaledDeltaTime / handSlowSeconds));
        handDeviation = (handFast - handSlow).magnitude;
        Drifting = handDeviation > driftDistance + recentSpeed * driftSpeedSeconds;
    }

    private static OVRInput.Controller handOf(OVRInput.Controller controller) {
        return controller == OVRInput.Controller.LTouch ? OVRInput.Controller.LHand : OVRInput.Controller.RHand;
    }

    /// <summary>
    /// новый файл на каждый запуск, старые удаляются, чтобы запись не росла без конца
    /// </summary>
    private void openFile() {
        string folder = Application.persistentDataPath;
        try {
            var old = new List<string>(Directory.GetFiles(folder, "tracking_*.csv"));
            old.Sort(StringComparer.Ordinal);
            for (int i = 0; i <= old.Count - keepFiles; i++) File.Delete(old[i]);

            string path = Path.Combine(folder, "tracking_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv");
            writer = new StreamWriter(path);
            writer.WriteLine("time,dt,tracked,valid,px,py,pz,rx,ry,rz,rw,vx,vy,vz,handTracked,handConfidence,hx,hy,hz,handDev,drift,frozen,jump");
            Debug.Log("[Tracking] покадровая запись: " + path);
        } catch (IOException e) {
            writer = null;
            Debug.LogWarning("[Tracking] запись не открыта: " + e.Message);
        }
    }

    private void writeFrame(OVRInput.Controller controller) {
        OVRInput.Controller hand = handOf(controller);
        Vector3 h = OVRInput.GetLocalControllerPosition(hand);
        FormattableString line = $"{DateTime.Now:HH:mm:ss.fff},{Time.unscaledDeltaTime:F4},{(Tracked ? 1 : 0)},{(OVRInput.GetControllerPositionValid(controller) ? 1 : 0)},{position.x:F5},{position.y:F5},{position.z:F5},{rotation.x:F5},{rotation.y:F5},{rotation.z:F5},{rotation.w:F5},{velocity.x:F3},{velocity.y:F3},{velocity.z:F3},{(OVRInput.GetControllerPositionTracked(hand) ? 1 : 0)},{handConfidence(hand)},{h.x:F5},{h.y:F5},{h.z:F5},{handDeviation:F4},{(Drifting ? 1 : 0)},{(Frozen ? 1 : 0)},{Jump:F4}";
        try {
            writer.WriteLine(line.ToString(CultureInfo.InvariantCulture));
        } catch (IOException e) {
            Debug.LogWarning("[Tracking] запись остановлена: " + e.Message);
            writer = null;
        }
    }

    private OVRPlugin.HandState handState = new OVRPlugin.HandState();

    /// <summary>
    /// уверенность шлема в руке: 1 высокая, 0 низкая, -1 данных нет
    /// </summary>
    private int handConfidence(OVRInput.Controller hand) {
        OVRPlugin.Hand side = hand == OVRInput.Controller.LHand ? OVRPlugin.Hand.HandLeft : OVRPlugin.Hand.HandRight;
        if (!OVRPlugin.GetHandState(OVRPlugin.Step.Render, side, ref handState)) return -1;
        return handState.HandConfidence == OVRPlugin.TrackingConfidence.High ? 1 : 0;
    }
}
