using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class FirstShiftBuild
{
    [MenuItem("BORis/Демо/Собрать для Windows")]
    public static void Build()
    {
        string folder = Environment.GetEnvironmentVariable("BORIS_DEMO_BUILD");
        if (string.IsNullOrWhiteSpace(folder))
        {
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrEmpty(documents)) throw new BuildFailedException("Папка документов недоступна.");
            folder = Path.Combine(documents, "Codex", "BORis", "builds", $"FirstShiftDemo-{DateTime.Now:yyyyMMdd-HHmmss}");
        }
        string output = Path.Combine(Directory.CreateDirectory(folder).FullName, "BORis.exe");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/_Project/Scenes/main_menu.unity", "Assets/_Project/Scenes/CoastalWorkshop.unity" },
            locationPathName = output,
            targetGroup = BuildTargetGroup.Standalone,
            target = BuildTarget.StandaloneWindows64,
            subtarget = (int)StandaloneBuildSubtarget.Player,
            options = BuildOptions.None,
            extraScriptingDefines = new[] { "BORIS_DEMO" }
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException($"Демо не собрано ({report.summary.result}). Ошибок {report.summary.totalErrors}.");
        Debug.Log($"Первая смена собрана. Файл {output}");
    }
}
