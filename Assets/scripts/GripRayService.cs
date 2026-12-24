using Oculus.Interaction;
using UnityEngine;

/// <summary>
/// Направляет правый луч (меню и расстановка объектов) под выбранный хват.
/// Standard — родной луч контроллера, Reverse — вдоль ствола: контроллер в макете 2.0 перевёрнут,
/// и его родной луч смотрит на стрелка.
/// </summary>
public class GripRayService : MonoBehaviour {
    [SerializeField] private RayInteractor rayInteractor;
    [SerializeField] private Transform controllerRayOrigin;   // ControllerPointerPose — родной луч
    [SerializeField] private Transform barrelRayOrigin;       // пустой объект в RightControllerAnchor
    [SerializeField] private Transform bulletPoint;           // дуло пистолета, forward — направление выстрела

    /// <summary>
    /// Переключает начало и направление луча. Пистолет к этому моменту уже стоит в позе нового хвата.
    /// </summary>
    public void switchRay(GripStyle gripStyle) {
        if (gripStyle == GripStyle.Reverse) {
            alignBarrelRayWithMuzzle();
            rayInteractor.InjectRayOrigin(barrelRayOrigin);
        } else {
            rayInteractor.InjectRayOrigin(controllerRayOrigin);
        }
    }

    /// <summary>
    /// Ставит начало луча в дуло. Отдельный объект нужен, чтобы отдача пистолета не качала луч.
    /// </summary>
    private void alignBarrelRayWithMuzzle() {
        barrelRayOrigin.SetPositionAndRotation(bulletPoint.position, bulletPoint.rotation);
    }
}
