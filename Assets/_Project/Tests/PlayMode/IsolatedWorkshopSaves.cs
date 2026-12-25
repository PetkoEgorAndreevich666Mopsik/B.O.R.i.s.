using System;
using System.IO;
using NUnit.Framework.Interfaces;
using UnityEngine.TestRunner;

[assembly: TestRunCallback(typeof(IsolatedWorkshopSaves))]

public sealed class IsolatedWorkshopSaves : ITestRunCallback
{
    string previousPath;
    string directory;

    public void RunStarted(ITest testsToRun) { }
    public void RunFinished(ITestResult testResults) { }

    public void TestStarted(ITest test)
    {
        if (test.IsSuite) return;
        previousPath = Environment.GetEnvironmentVariable("BORIS_SAVE_PATH");
        directory = Path.Combine(Path.GetTempPath(), "BORisTests", Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("BORIS_SAVE_PATH", Path.Combine(directory, "workshop.json"));
    }

    public void TestFinished(ITestResult result)
    {
        if (result.Test.IsSuite) return;
        Environment.SetEnvironmentVariable("BORIS_SAVE_PATH", previousPath);
        if (directory == null || !Directory.Exists(directory)) return;
        foreach (string profile in new[] { "workshop.json", "workshop.intro.json", "workshop.coastal.json",
            "workshop.coastal.selected", "workshop.coastal.slot1.json", "workshop.coastal.slot2.json", "workshop.coastal.slot3.json" })
            foreach (string suffix in new[] { "", ".tmp", ".bak", ".bak2", ".bak.new", ".bak2.new", ".bak.old", ".bak2.old" })
            {
                string file = Path.Combine(directory, profile + suffix);
                if (File.Exists(file)) File.Delete(file);
            }
        if (Directory.GetFileSystemEntries(directory).Length == 0) Directory.Delete(directory);
    }
}
