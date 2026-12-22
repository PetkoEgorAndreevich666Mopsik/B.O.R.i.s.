using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

static class CodexRunBrushScrewTests
{
    const string Command = "BORis/Проверки/Кисть и отвёртка";
    static TestRunnerApi api;

    [MenuItem(Command, true)]
    static bool CanRun() => !Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode
        && !EditorApplication.isCompiling;

    [MenuItem(Command)]
    static void Run()
    {
        if (!CanRun()) return;
        api = ScriptableObject.CreateInstance<TestRunnerApi>();
        api.RegisterCallbacks(new Callbacks());
        Debug.Log("CODEX_BRUSH_SCREW_TESTS_STARTED");
        api.Execute(new ExecutionSettings(new Filter
        {
            testMode = TestMode.PlayMode,
            testNames = new[]
            {
                "ScrewdriverFlowTests.ScrewColliderIsNotOccludedByRobotProxyColliders",
                "ScrewdriverFlowTests.ScrewWorksWithoutSelectingToolAndBrushTogglesOff",
                "BrushFlowTests.RealMouseSelectsBrushAndLocallyCleans_StationaryHoldDoesNothing"
            }
        }));
    }

    sealed class Callbacks : ICallbacks
    {
        public void RunStarted(ITestAdaptor testsToRun) { }

        public void RunFinished(ITestResultAdaptor result) =>
            Debug.Log($"CODEX_BRUSH_SCREW_TESTS_FINISHED {result.TestStatus} pass={result.PassCount} fail={result.FailCount}");

        public void TestStarted(ITestAdaptor test) { }

        public void TestFinished(ITestResultAdaptor result) =>
            Debug.Log($"CODEX_TEST_RESULT {result.FullName} {result.TestStatus} {result.Message}");
    }
}
