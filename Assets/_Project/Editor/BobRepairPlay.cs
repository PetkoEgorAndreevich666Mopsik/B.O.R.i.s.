using System.IO;
using System.Linq;
using BORis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Only the menu arms this launch. Opening CoastalWorkshop or pressing Play normally
// must continue to use the story, including after cancelling entry into Play Mode.
[InitializeOnLoad]
public static class BobRepairPlay
{
    const string Command = "BORis/Боб/Ремонт в мастерской";
    const string Trial = "BORis/Боб/Пробный заказ B-001";
    const string ZhuzhaTrial = "BORis/Жужа/Пробный заказ Z-001";
    const string EndingTrial = "BORis/Демо/После третьего заказа";
    const string Workshop = "Assets/_Project/Scenes/CoastalWorkshop.unity";
    const string Pending = "BORis.BobRepair.PreviousScene";

    static BobRepairPlay()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state is PlayModeStateChange.EnteredEditMode or PlayModeStateChange.EnteredPlayMode)
                Restore();
            if (state == PlayModeStateChange.EnteredEditMode)
                SessionState.EraseString(WorkshopProgressStore.TrialPathKey);
        };
    }

    [MenuItem(ZhuzhaTrial, true)]
    [MenuItem(EndingTrial, true)]
    [MenuItem(Trial, true)]
    [MenuItem(Command, true)]
    static bool CanPlay() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

    [MenuItem(Trial)]
    static void PlayOrder() => Launch("B-001");

    [MenuItem(ZhuzhaTrial)]
    static void PlayZhuzha() => Launch(OrderDefinition.ZhuzhaId);

    [MenuItem(EndingTrial)]
    static void PlayEnding() => Launch("D-001", true);

    [MenuItem(Command)]
    public static void Play() => Launch(null);

    static void Launch(string order, bool ending = false)
    {
        if (!CanPlay()) return;
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Workshop);
        if (!scene) throw new System.InvalidOperationException("Не найдена мастерская");
        SessionState.EraseString(WorkshopProgressStore.TrialPathKey);
        if (order != null)
        {
            // A separate profile per launch. Never overwrite a player's workshop.
            string path = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments),
                "Codex","BORis","temp",ending ? "FirstShiftFinal" : order == OrderDefinition.ZhuzhaId ? "ZhuzhaRepair" : "BobRepair","Trials",System.Guid.NewGuid().ToString("N")+".json");
            string slot = Path.ChangeExtension(path, "coastal.slot1.json");
            var store = new WorkshopProgressStore(slot,2);
            bool afterBob = order == OrderDefinition.ZhuzhaId;
            if (!store.TryReset(new WorkshopProgress
            {
                version = 2, nextOrder = order, visitorCalled = !afterBob && !ending,
                firstShiftDemo = ending || afterBob, ending = ending ? ShiftEnding.Close : ShiftEnding.None,
                balance = ending ? 360 : afterBob ? 220 : 100, hasSolderingStation = true,
                completedOrders = ending ? 3 : afterBob ? 2 : 0, miraServiced = afterBob || ending,
                completedOrderIds = ending ? new[] { "A-001", "B-001", OrderDefinition.ZhuzhaId }
                    : afterBob ? new[] { "A-001", "B-001" } : null
            },out string reason))
            {
                Debug.LogError(reason);
                return;
            }
            // Loading from pause or returning to main_menu stays inside this trial.
            SessionState.SetString(WorkshopProgressStore.MenuTrialKey, path);
            SessionState.SetString(WorkshopProgressStore.TrialPathKey, slot);
        }
        var previous = EditorSceneManager.playModeStartScene;
        SessionState.SetString(Pending, previous ? AssetDatabase.GetAssetPath(previous) : "-");
        EditorSceneManager.playModeStartScene = scene;
        EditorApplication.EnterPlaymode();
    }

    static void Restore()
    {
        string path = SessionState.GetString(Pending, "");
        if (path.Length == 0) return;
        EditorSceneManager.playModeStartScene = path == "-" ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        SessionState.EraseString(Pending);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!Application.isPlaying || scene.path != Workshop || SessionState.GetString(Pending, "") == "") return;
        if (SessionState.GetString(WorkshopProgressStore.TrialPathKey,"") != "") return;
        var roots = scene.GetRootGameObjects();
        // sceneLoaded precedes WorkshopSession.Start (profile loading and order creation).
        foreach (var root in roots)
        foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
            if (behaviour && behaviour.GetType().Assembly == typeof(Workbench).Assembly &&
                behaviour is not WorkshopAmbience)
                behaviour.enabled = false;

        var all = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
        var bench = all.First(t => t.name == "Workbench");
        var camera = all.First(t => t.name == "PlayerCamera").GetComponent<Camera>();
        var station = bench.GetComponent<Workbench>();
        MiraWorkshopPreview.PrepareWorkshop(bench, all);
        using var settings = new SerializedObject(station);
        var mask = settings.FindProperty("inspectionOccluders");
        for (int i = 0; i < mask.arraySize; i++)
            if (mask.GetArrayElementAtIndex(i).objectReferenceValue is Renderer r) r.forceRenderingOff = true;

        const string key = "BORis.BobRepair.";
        var rig = new BobRig(scene);
        var driver = bench.GetComponentInChildren<ScrewdriverTool>(true);
        camera.nearClipPlane = .025f;
        camera.useOcclusionCulling = false;
        var cases = new[] { BobBenchState.Restore(SessionState.GetString(key+"0",""),false),
                            BobBenchState.Restore(SessionState.GetString(key+"1",""),true) };
        bench.gameObject.AddComponent<BobBench>().Bind(rig, camera, driver.transform, cases,
            state => SessionState.SetString(key + (state.Slip ? "1" : "0"), state.Save()));
    }
}
