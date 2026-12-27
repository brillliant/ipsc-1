using TMPro;
using UnityEngine;

/// <summary>
/// Строка в главном меню с номером и временем сборки. Файл пишет BuildInfoWriter перед каждой сборкой APK.
/// </summary>
public class BuildInfoLabel : MonoBehaviour {
    public const string resourceName = "BuildInfo";

    [SerializeField] private TMP_Text label;

    void Start() {
        TextAsset info = Resources.Load<TextAsset>(resourceName);
        if (info == null) {
            label.text = "Build -";
            return;
        }
        string[] lines = info.text.Split('\n');
        label.text = $"Build {lines[0]}   {lines[1]}";
        Debug.Log($"[Build] номер {lines[0]}, собрано {lines[1]}");
    }
}
