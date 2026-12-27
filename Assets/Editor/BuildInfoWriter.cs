using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Перед каждой сборкой APK пишет в Resources номер (на 1 больше прошлого) и время сборки. В меню их показывает BuildInfoLabel.
/// Файл не в git: счётчик свой на каждом компьютере и не сбивается при смене ветки.
/// </summary>
public class BuildInfoWriter : IPreprocessBuildWithReport {
    private const string filePath = "Assets/Resources/" + BuildInfoLabel.resourceName + ".txt";

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report) {
        int number = lastNumber() + 1;
        File.WriteAllText(filePath, $"{number}\n{DateTime.Now:dd.MM.yyyy HH:mm}");
        AssetDatabase.ImportAsset(filePath, ImportAssetOptions.ForceSynchronousImport);
        Debug.Log($"[Build] сборка {number}");
    }

    private static int lastNumber() {
        if (!File.Exists(filePath)) return 0;
        return int.TryParse(File.ReadAllLines(filePath)[0], out int number) ? number : 0;
    }
}
