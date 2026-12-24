using System;
using UnityEngine;

/// <summary>
/// Поза пистолета относительно RightControllerAnchor: как в инспекторе, позиция в метрах и углы в градусах.
/// </summary>
[Serializable]
public class GripPose {
    public Vector3 position;
    public Vector3 angles;

    public GripPose(Vector3 position, Vector3 angles) {
        this.position = position;
        this.angles = angles;
    }

    /// <summary>
    /// Поворот из углов инспектора.
    /// </summary>
    public Quaternion rotation() {
        return Quaternion.Euler(angles);
    }
}
