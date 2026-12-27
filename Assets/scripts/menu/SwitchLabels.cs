using TMPro;
using UnityEngine;

/// <summary>
/// Подписи переключателя вкл/выкл в главном меню: выбранная яркая, вторая приглушённая.
/// Само действие подключено вторым обработчиком в On Value Changed этого переключателя.
/// </summary>
public class SwitchLabels : MonoBehaviour {
    [SerializeField] private TMP_Text offLabel;
    [SerializeField] private TMP_Text onLabel;

    [Header("Цвет подписей")]
    [SerializeField] private Color activeLabelColor = new Color(1f, 1f, 1f, 0.9f);
    [SerializeField] private Color inactiveLabelColor = new Color(1f, 1f, 1f, 0.4f);

    /// <summary>
    /// Обработчик переключателя: true — ползунок справа, включено.
    /// </summary>
    public void highlight(bool isOn) {
        offLabel.color = isOn ? inactiveLabelColor : activeLabelColor;
        onLabel.color = isOn ? activeLabelColor : inactiveLabelColor;
    }
}
