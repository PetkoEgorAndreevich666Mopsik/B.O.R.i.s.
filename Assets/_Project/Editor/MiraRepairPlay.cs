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
public static class MiraRepairPlay
{
    const string Command = "BORis/Мира/Ремонт в мастерской";
    const string Trial = "BORis/Мира/Первый заказ A-001";
    const string BrushTrial = "BORis/Мира/Проба щётки";
    const string MasterTrial = "BORis/Мастер/Прогулка и работа руками";
    const string StartByBench = "BORis.MasterPreview.Spawn";
    const string Workshop = "Assets/_Project/Scenes/CoastalWorkshop.unity";
    const string Pending = "BORis.MiraRepair.PreviousScene";

    static MiraRepairPlay()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state is PlayModeStateChange.EnteredEditMode or PlayModeStateChange.EnteredPlayMode)
                Restore();
        };
    }

    [MenuItem(Trial, true)]
    [MenuItem(BrushTrial, true)]
    [MenuItem(MasterTrial, true)]
    [MenuItem(Command, true)]
    static bool CanPlay() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

    [MenuItem(Trial)]
    public static void PlayOrder() => Launch(true);

    [MenuItem(BrushTrial)]
    public static void PlayBrush() => Launch(true, atBench: true);

    [MenuItem(MasterTrial)]
    public static void PlayMaster() => Launch(true, atBench: true, byBench: true);

    [MenuItem(Command)]
    public static void Play() => Launch(false);

    static void Launch(bool order, bool atBench = false, bool byBench = false)
    {
        if (!CanPlay()) return;
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Workshop);
        if (!scene) throw new System.InvalidOperationException("Не найдена мастерская");
        SessionState.EraseString(WorkshopProgressStore.TrialPathKey);
        var previous = EditorSceneManager.playModeStartScene;
        SessionState.SetString(Pending, previous ? AssetDatabase.GetAssetPath(previous) : "-");
        void CancelLaunch()
        {
            Restore();
            if (order) SessionState.EraseString(WorkshopProgressStore.MenuTrialKey);
        }
        try
        {
            if (order) PrepareTrial(atBench);
            if (byBench) SessionState.SetBool(StartByBench, true);
            EditorSceneManager.playModeStartScene = scene;
            EditorApplication.EnterPlaymode();
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode) CancelLaunch();
            };
        }
        catch
        {
            CancelLaunch();
            throw;
        }
    }

    static void PrepareTrial(bool atBench)
    {
        string documents = System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrEmpty(documents)) throw new IOException("Папка документов недоступна.");
        string path = Path.Combine(documents, "Codex", "BORis", "temp", "MiraRepair", "Trials",
            System.Guid.NewGuid().ToString("N"), "workshop.json");
        // Isolate all three slots, including saves from pause or after returning to the menu.
        // WorkshopMenuPlay clears the root when leaving Play Mode.
        SessionState.SetString(WorkshopProgressStore.MenuTrialKey, path);
        if (WorkshopProgressStore.DefaultPath != path)
            throw new IOException("Не удалось открыть отдельную папку для пробы.");
        var store = new WorkshopProgressStore(WorkshopProfiles.PathFor(1), 2);
        var progress = new WorkshopProgress
        {
            version = 2, day = 1, nextOrder = "A-001", hasSolderingStation = true,
            lastDeliveredInstance = System.Guid.NewGuid().ToString("N"),
            arrival = new FirstArrival.State
            {
                visited = true, packedByHand = true, photoTaken = true, leaseTaken = true, keyTaken = true,
                unlocked = true, casePlaced = true, caseOpen = true, tabletTaken = true, connected = true,
                messageRead = true, messageSeen = true
            }
        };
        if (atBench)
        {
            progress.activeOrder = progress.nextOrder;
            progress.activeInstance = System.Guid.NewGuid().ToString("N");
            progress.activeReward = 100;
            progress.customer = new CustomerRepair { location = CustomerLocation.Workbench, warehouseDust = true };
        }
        if (!store.TryReset(progress, out string reason)) throw new IOException(reason);
    }

    static void Restore()
    {
        SessionState.EraseBool(StartByBench);
        string path = SessionState.GetString(Pending, "");
        if (path.Length == 0) return;
        EditorSceneManager.playModeStartScene = path == "-" ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        SessionState.EraseString(Pending);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!Application.isPlaying || scene.path != Workshop || SessionState.GetString(Pending, "") == "") return;
        if (SessionState.GetBool(StartByBench, false))
        {
            SessionState.EraseBool(StartByBench);
            var session = Object.FindAnyObjectByType<WorkshopSession>();
            if (!session) return;
            using var workshop = new SerializedObject(session);
            var marker = workshop.FindProperty("introductionStart").objectReferenceValue as Transform;
            var table = workshop.FindProperty("workbench").objectReferenceValue as Workbench;
            if (table && marker)
                marker.SetPositionAndRotation(table.transform.TransformPoint(0,.035f,-2.4f),table.transform.rotation);
            return;
        }
        if (SessionState.GetString(WorkshopProgressStore.MenuTrialKey, "") != "") return;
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

        var rig = new MiraRig(scene);
        rig.Apply(bench.TransformPoint(MiraRig.BenchLocal),
            bench.rotation * Quaternion.Euler(settings.FindProperty("repairTilt").floatValue, 0, 0),
            0, 0, 0, 0, 0);
        var driver = bench.GetComponentInChildren<ScrewdriverTool>(true);
        camera.nearClipPlane = .025f;
        camera.useOcclusionCulling = false;
        bench.gameObject.AddComponent<MiraBench>().Bind(rig, camera, driver.transform,
            station.TestButton.transform, AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Repair/ScrewTurn.wav"),
            AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/ScrewGhost.mat"));
    }
}
