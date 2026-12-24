using UnityEngine;

/// <summary>
/// Ставит пистолет относительно контроллера под выбранный макет (GripStyle).
/// Поза прежнего хвата берётся из сцены при старте, позы reverse grip заданы числами из модели грипа 2.0.
/// </summary>
public class PistolGripService : MonoBehaviour {
    [SerializeField] private PistolScript pistolScript;

    [Header("Reverse grip 2.0: поза Glock17 относительно RightControllerAnchor")]
    // контроллер в макете сдвинули — пересчитать: _v7_work/unity_pose_reverse_grip/refit_reverse_grip.py
    [SerializeField] private ReverseGripShell reverseGripShell = ReverseGripShell.V5;
    [SerializeField] private GripPose reverseGripV5 = new GripPose(
        new Vector3(-0.011509f, -0.022620f, 0.046788f), new Vector3(-48.257f, -10.324f, -1.677f));
    [SerializeField] private GripPose reverseGripV6 = new GripPose(
        new Vector3(-0.011379f, -0.024525f, 0.045965f), new Vector3(-45.509f, -10.439f, -1.593f));

    private Vector3 standardGripPosition;
    private Quaternion standardGripRotation;

    void Awake() {
        rememberStandardGrip();
    }

    /// <summary>
    /// Переключает позиционирование пистолета на указанный хват.
    /// </summary>
    public void switchGrip(GripStyle gripStyle) {
        if (gripStyle == GripStyle.Reverse) {
            GripPose pose = reverseGripPose();
            pistolScript.setRestPose(pose.position, pose.rotation());
        } else {
            pistolScript.setRestPose(standardGripPosition, standardGripRotation);
        }
    }

    /// <summary>
    /// Поза reverse grip под выбранную в инспекторе версию корпуса.
    /// </summary>
    private GripPose reverseGripPose() {
        return reverseGripShell == ReverseGripShell.V6 ? reverseGripV6 : reverseGripV5;
    }

    /// <summary>
    /// Запоминает позу прежнего хвата, выставленную у пистолета в сцене.
    /// </summary>
    private void rememberStandardGrip() {
        standardGripPosition = pistolScript.transform.localPosition;
        standardGripRotation = pistolScript.transform.localRotation;
    }
}
