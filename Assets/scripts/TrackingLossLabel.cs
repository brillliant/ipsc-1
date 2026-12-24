using TMPro;
using UnityEngine;

/// <summary>
/// Метка потери трекинга контроллера, который держит пистолет.
/// Красная — шлем не видит контроллер, поза только по датчикам движения. Зелёная — трекинг вернулся, сколько длилась потеря.
/// </summary>
public class TrackingLossLabel : MonoBehaviour {
    [SerializeField] private TMP_Text label;
    [SerializeField] private HandednessService handedness;
    [SerializeField] private float backSeconds = 1f;   // сколько висит зелёная метка: по ней заметна и очень короткая потеря
    [SerializeField] private Color lostColor = Color.red;
    [SerializeField] private Color backColor = Color.green;

    private bool wasTracked;   // пока контроллер ни разу не увидели (старт, редактор), терять нечего
    private bool lost;
    private float lostTime;
    private float backTime;

    void Start() {
        label.gameObject.SetActive(false);
    }

    void LateUpdate() {
        showTracking(OVRInput.GetControllerPositionTracked(handedness.PistolController));
    }

    private void showTracking(bool tracked) {
        if (!tracked && wasTracked && !lost) showLost();
        if (tracked && lost) showBack();
        if (tracked) wasTracked = true;
        if (!lost && label.gameObject.activeSelf && Time.time - backTime >= backSeconds) label.gameObject.SetActive(false);
    }

    private void showLost() {
        lost = true;
        lostTime = Time.time;
        show("TRACKING\nLOST", lostColor);
        bool valid = OVRInput.GetControllerPositionValid(handedness.PistolController);
        Debug.Log("[Tracking] lost, position valid=" + valid);
    }

    private void showBack() {
        lost = false;
        backTime = Time.time;
        string seconds = (backTime - lostTime).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
        show("TRACKING\nBACK " + seconds + " s", backColor);
        Debug.Log("[Tracking] back after " + seconds + " s");
    }

    private void show(string text, Color color) {
        label.text = text;
        label.color = color;
        label.gameObject.SetActive(true);
    }
}
