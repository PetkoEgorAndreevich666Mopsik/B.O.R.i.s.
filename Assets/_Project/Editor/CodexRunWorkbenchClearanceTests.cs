using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

[InitializeOnLoad]
static class CodexRunWorkbenchClearanceTests
{
    const string SessionKey = "Codex.WorkbenchClearanceTests.20261214.v3";
    static TestRunnerApi api;

    static CodexRunWorkbenchClearanceTests() => EditorApplication.delayCall += RunOnce;

    static void RunOnce()
    {
        if (Application.isBatchMode || SessionState.GetBool(SessionKey, false)
            || EditorApplication.isPlayingOrWillChangePlaymode) return;
        SessionState.SetBool(SessionKey, true);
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
