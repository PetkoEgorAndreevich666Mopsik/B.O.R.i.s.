using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

static class CodexRunWorkbenchClearanceTests
{
    const string Command = "BORis/Проверки/Верстак и осмотр";
    static TestRunnerApi api;

    [MenuItem(Command, true)]
    static bool CanRun() => !Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode
        && !EditorApplication.isCompiling;

    [MenuItem(Command)]
    static void Run()
    {
        if (!CanRun()) return;
        api = ScriptableObject.CreateInstance<TestRunnerApi>();
        api.Execute(new ExecutionSettings(new Filter
        {
            testMode = TestMode.PlayMode,
            testNames = new[]
            {
                "WorkbenchInspectionTests.RotationAndZoomNeverPushRobotThroughWorkbench",
                "WorkbenchInspectionTests.OrbitRotatesRobotFullyWhileCameraAndLoosePartsStayFixed",
                "WorkbenchInspectionTests.ZoomMovesRobotWhileCameraAndTraysStayFixed",
                "PhysicalInputTests.RightMouseStopsBrushStrokeAndRotatesObjectWithoutMovingCamera"
            }
        }));
    }
}
