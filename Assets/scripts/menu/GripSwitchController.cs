using TMPro;
using UnityEngine;

/// <summary>
/// Переключатель хвата в главном меню: влево — Standard grip, вправо — Reverse grip.
/// Подпись выбранного хвата яркая, второго — приглушённая.
/// </summary>
public class GripSwitchController : MonoBehaviour {
    [SerializeField] private PistolGripService pistolGripService;
    [SerializeField] private GripRayService gripRayService;
    [SerializeField] private TMP_Text standardGripLabel;
    [SerializeField] private TMP_Text reverseGripLabel;

    [Header("Цвет подписей")]
    [SerializeField] private Color activeLabelColor = new Color(1f, 1f, 1f, 0.9f);
    [SerializeField] private Color inactiveLabelColor = new Color(1f, 1f, 1f, 0.4f);

    /// <summary>
    /// Обработчик переключателя: true — ползунок справа, включён reverse grip.
    /// </summary>
    public void onGripSwitched(bool isReverseGrip) {
        GripStyle gripStyle = isReverseGrip ? GripStyle.Reverse : GripStyle.Standard;
        pistolGripService.switchGrip(gripStyle);
        gripRayService.switchRay(gripStyle);   // после пистолета: луч reverse grip ставится по его стволу
        highlightActiveLabel(isReverseGrip);
    }

    /// <summary>
    /// Подсвечивает подпись выбранного хвата.
    /// </summary>
    private void highlightActiveLabel(bool isReverseGrip) {
        standardGripLabel.color = isReverseGrip ? inactiveLabelColor : activeLabelColor;
        reverseGripLabel.color = isReverseGrip ? activeLabelColor : inactiveLabelColor;
    }
}
