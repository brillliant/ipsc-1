using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;

/// <summary>
/// Метка трекинга контроллера, который держит пистолет: состояние и короткая история.
/// LOST — Quest сам сообщил, что не видит контроллер. DRIFT, FROZEN, JUMP — ранние косвенные признаки из TrackingSignals.
/// </summary>
public class TrackingLossLabel : MonoBehaviour {
    private enum State { Ok, Frozen, Drift, Lost }

    [SerializeField] private TMP_Text label;
    [SerializeField] private TrackingSignals signals;
    [SerializeField] private float eventSeconds = 1f;     // сколько висит короткое событие: BACK, JUMP
    [SerializeField] private float historySeconds = 10f;  // сколько после последнего события видна история
    [SerializeField] private int historySize = 4;
    [SerializeField] private Color lostColor = Color.red;
    [SerializeField] private Color driftColor = new Color(1f, 0.5f, 0f);
    [SerializeField] private Color frozenColor = Color.yellow;
    [SerializeField] private Color jumpColor = Color.magenta;
    [SerializeField] private Color backColor = Color.green;

    private readonly List<string> history = new List<string>();
    private bool wasTracked;   // пока контроллер ни разу не увидели (старт, редактор), терять нечего
    private bool shown = true;
    private State state = State.Ok;
    private float stateTime;
    private string eventText = "";
    private float eventTime = float.NegativeInfinity;
    private float historyTime = float.NegativeInfinity;

    void Start() {
        label.gameObject.SetActive(false);
    }

    /// <summary>
    /// переключатель Tracking в главном меню: прячет метки и историю, измерения, лог и запись в файл продолжаются
    /// </summary>
    public void setShown(bool value) {
        shown = value;
    }

    void LateUpdate() {
        signals.measure();
        if (signals.Tracked) wasTracked = true;
        if (!wasTracked) return;

        State next = currentState();
        if (next != state) changeState(next);
        if (signals.Jump > 0f && state != State.Lost) showEvent("JUMP " + (signals.Jump * 1000f).ToString("0", CultureInfo.InvariantCulture) + " mm", jumpColor);
        draw();
    }

    /// <summary>
    /// самое тяжёлое из текущих состояний
    /// </summary>
    private State currentState() {
        if (!signals.Tracked) return State.Lost;
        if (signals.Drifting) return State.Drift;
        return signals.Frozen ? State.Frozen : State.Ok;
    }

    private void changeState(State next) {
        if (state != State.Ok) {
            string seconds = (Time.time - stateTime).ToString("0.00", CultureInfo.InvariantCulture);
            remember(nameOf(state) + " " + seconds + " s", colorOf(state));
            if (state == State.Lost) showEvent("BACK " + seconds + " s", backColor, false);
        }
        state = next;
        stateTime = Time.time;
        if (state != State.Ok) Debug.Log("[Tracking] " + nameOf(state) + " началось");
    }

    private void showEvent(string text, Color color, bool toHistory = true) {
        eventText = colored(text, color);
        eventTime = Time.time;
        if (toHistory) remember(text, color);
    }

    /// <summary>
    /// добавляет строку в историю, новые сверху
    /// </summary>
    private void remember(string text, Color color) {
        history.Insert(0, colored(DateTime.Now.ToString("mm:ss", CultureInfo.InvariantCulture) + " " + text, color));
        if (history.Count > historySize) history.RemoveAt(history.Count - 1);
        historyTime = Time.time;
        Debug.Log("[Tracking] " + text);
    }

    private void draw() {
        string top = "";
        if (state != State.Ok) top = colored(nameOf(state), colorOf(state));
        else if (Time.time - eventTime < eventSeconds) top = eventText;

        bool showHistory = history.Count > 0 && Time.time - historyTime < historySeconds;
        bool visible = shown && (top != "" || showHistory);
        if (label.gameObject.activeSelf != visible) label.gameObject.SetActive(visible);
        if (!visible) return;

        // верхняя строка есть всегда, чтобы история не прыгала
        label.text = (top == "" ? " " : top) + (showHistory ? "\n<size=50%>" + string.Join("\n", history) + "</size>" : "");
    }

    private static string nameOf(State value) {
        switch (value) {
            case State.Lost: return "LOST";
            case State.Drift: return "DRIFT";
            case State.Frozen: return "FROZEN";
            default: return "OK";
        }
    }

    private Color colorOf(State value) {
        switch (value) {
            case State.Lost: return lostColor;
            case State.Drift: return driftColor;
            case State.Frozen: return frozenColor;
            default: return backColor;
        }
    }

    private static string colored(string text, Color color) {
        return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + text + "</color>";
    }
}
