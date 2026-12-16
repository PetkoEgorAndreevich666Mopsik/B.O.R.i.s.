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

    [MenuItem(Command, true)]
    static bool CanPlay() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

    [MenuItem(Command)]
    public static void Play()
    {
        if (!CanPlay()) return;
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Workshop);
        if (!scene) throw new System.InvalidOperationException("Не найдена мастерская");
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
            station.TestButton.transform, AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Repair/ScrewTurn.wav"));
    }
}
