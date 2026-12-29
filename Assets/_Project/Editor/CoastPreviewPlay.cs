using System;
using System.Collections;
using System.IO;
using BORis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Direct playable visits. A return to the title screen stays in the same isolated folder.
[InitializeOnLoad]
public static class CoastPreviewPlay
{
    const string Before = "BORis/Побережье/Берег до работ";
    const string Light = "BORis/Побережье/Первый свет маяка";
    const string Ferry = "BORis/Побережье/Паром и обустроенный балкон";
    const string Descent = "BORis/Сектор C-07/01 Спуск на грузовом лифте";
    const string Dispatch = "BORis/Сектор C-07/02 Холл и обесточенная мастерская";
    const string Furnished = "BORis/Сектор C-07/03 Мастерская после заказа Миры";
    const string Workshop = "Assets/_Project/Scenes/CoastalWorkshop.unity";
    const string Previous = "BORis.CoastPreview.PreviousScene";
    const string Root = "BORis.CoastPreview.Root";
    const string Visit = "BORis.CoastPreview.Visit";

    static CoastPreviewPlay()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode) RestoreScene();
            if (state == PlayModeStateChange.EnteredEditMode) Finish();
        };
    }

    [MenuItem(Before, true)]
    [MenuItem(Light, true)]
    [MenuItem(Ferry, true)]
    [MenuItem(Descent, true)]
    [MenuItem(Dispatch, true)]
    [MenuItem(Furnished, true)]
    static bool CanLaunch() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling
        && SessionState.GetString(WorkshopProgressStore.TrialPathKey, "") == ""
        && SessionState.GetString(WorkshopProgressStore.MenuTrialKey, "") == "";

    [MenuItem(Before, false, 100)]
    public static void Coast() => Launch(Before);
    [MenuItem(Light, false, 101)]
    public static void Lighthouse() => Launch(Light);
    [MenuItem(Ferry, false, 102)]
    public static void Evening() => Launch(Ferry);

    [MenuItem(Descent, false, 100)]
    public static void Freight() => Launch(Descent);
    [MenuItem(Dispatch, false, 101)]
    public static void Hall() => Launch(Dispatch);
    [MenuItem(Furnished, false, 102)]
    public static void Interior() => Launch(Furnished);

    static void Launch(string visit)
    {
        if (!CanLaunch()) return;
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Workshop);
        if (!scene) throw new InvalidOperationException("Не найдена мастерская.");
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrEmpty(documents)) throw new IOException("Папка документов недоступна.");
        string root = Path.Combine(documents, "Codex", "BORis", "temp", "Coast", "Trials",
            Guid.NewGuid().ToString("N"), "workshop.json");
        try
        {
            SessionState.SetString(Root, root);
            SessionState.SetString(WorkshopProgressStore.MenuTrialKey, root);
            string slot = Path.ChangeExtension(root, "coastal.slot1.json");
            if (WorkshopProgressStore.DefaultPath != root || WorkshopProfiles.PathFor(1) != slot)
                throw new IOException("Не удалось изолировать пробную мастерскую.");
            var store = new WorkshopProgressStore(slot, 2);
            if (!store.TryReset(Profile(visit), out string reason)) throw new IOException(reason);

            SessionState.SetString(WorkshopProgressStore.TrialPathKey, slot);
            SessionState.SetString(Visit, visit);
            var previous = EditorSceneManager.playModeStartScene;
            SessionState.SetString(Previous, previous ? AssetDatabase.GetAssetPath(previous) : "-");
            EditorSceneManager.playModeStartScene = scene;
            EditorApplication.EnterPlaymode();
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode) Finish();
            };
        }
        catch (Exception error)
        {
            Finish();
            Debug.LogError(error.Message);
        }
    }

    static WorkshopProgress Profile(string visit)
    {
        if (visit is Descent or Dispatch)
        {
            bool landed=visit==Dispatch;
            return new WorkshopProgress
            {
                version=2, day=1, nextOrder="boris-introduction", hasSolderingStation=true,
                arrival=new FirstArrival.State
                {
                    visited=landed, packedByHand=landed, keyTaken=landed, photoTaken=landed,
                    leaseTaken=landed, caseCarried=landed, isolatedFeeds=landed ? 7 : 0
                }
            };
        }
        if (visit==Furnished)
            return new WorkshopProgress
            {
                version=2, day=2, nextOrder="B-001", hasSolderingStation=true,
                completedOrders=1, completedOrderIds=new[]{"A-001"},
                arrival=new FirstArrival.State
                {
                    visited=true, packedByHand=true, casePlaced=true, unlocked=true,
                    caseOpen=true, tabletTaken=true, connected=true, messageSeen=true
                },
                room=new WorkshopOpening.SavedState
                {
                    captured=true, mainLight=true, benchLight=true, windowLight=true,
                    stockLight=true, calibrationLight=true, curtainsOpen=true
                },
                coast=new CoastalWeather.State { started=true, hour=18.5f }
            };
        return CoastProfile(visit);
    }

    static WorkshopProgress CoastProfile(string visit) => new()
    {
        version = 2, day = visit == Before ? 2 : visit == Light ? 3 : 8,
        nextOrder = "A-001", hasSolderingStation = true,
        room = new WorkshopOpening.SavedState
        {
            captured = true, mainLight = true, benchLight = true, curtainsOpen = true, balconyOpen = true
        },
        coast = new CoastalWeather.State
        {
            started = true, hour = visit == Before ? 13f : visit == Light ? 19.7f : 19.6f,
            works = visit == Ferry ? new CoastalWeather.Works
            {
                keeper = true, lantern = true, pierFinishedDay = 5,
                inspectorReturned = true, newCover = true,
                bench = true, plant = true, lamp = true, oakRail = true
            } : default
        }
    };

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        string visit = SessionState.GetString(Visit, "");
        if (!Application.isPlaying || scene.path != Workshop || visit == "") return;
        SessionState.EraseString(Visit);
        string root = SessionState.GetString(Root, "");
        string slot = Path.ChangeExtension(root, "coastal.slot1.json");
        var session = UnityEngine.Object.FindAnyObjectByType<WorkshopSession>();
        if (!session || session.gameObject.scene != scene) return;
        if (root == "" || WorkshopProgressStore.DefaultPath != root || WorkshopProgressStore.CoastalPath != slot)
        {
            session.enabled = false;
            Debug.LogError("Просмотр остановлен. Отдельная мастерская недоступна.");
            EditorApplication.ExitPlaymode();
            return;
        }
        // Only the runtime copy of the spawn marker is moved, before WorkshopSession.Start.
        if (visit is Descent or Dispatch) return;
        using var data = new SerializedObject(session);
        var spawn = data.FindProperty("introductionStart").objectReferenceValue as Transform;
        if (visit==Furnished)
        {
            if (spawn) spawn.SetPositionAndRotation(new Vector3(1.52f,.05f,-5.21f),Quaternion.Euler(7,-12,0));
            return;
        }
        if (spawn) spawn.SetPositionAndRotation(new Vector3(1.1f, .05f, 5.38f),
            Quaternion.Euler(0, visit == Ferry ? 54 : 14, 0));
        if (visit == Light) session.StartCoroutine(FirstLight(session, slot));
    }

    static IEnumerator FirstLight(WorkshopSession session, string slot)
    {
        yield return new WaitForSeconds(3);
        var coast = UnityEngine.Object.FindAnyObjectByType<CoastalWeather>();
        if (!coast || !session.IsProgressReady || session.SavePath != slot) yield break;
        var works = coast.Progress;
        works.keeper = true;
        coast.SetWorks(works);
        yield return new WaitForSeconds(7);
        if (!coast || !session.IsProgressReady || session.SavePath != slot) yield break;
        works = coast.Progress; // Keep any changes the player made on the balcony.
        works.lantern = true;
        coast.SetWorks(works);
    }

    static void RestoreScene()
    {
        string previous = SessionState.GetString(Previous, "");
        if (previous == "") return;
        EditorSceneManager.playModeStartScene = previous == "-" ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
        SessionState.EraseString(Previous);
    }

    static void Finish()
    {
        string root = SessionState.GetString(Root, "");
        if (root == "") return;
        if (SessionState.GetString(WorkshopProgressStore.MenuTrialKey, "") == root)
            SessionState.EraseString(WorkshopProgressStore.MenuTrialKey);
        if (SessionState.GetString(WorkshopProgressStore.TrialPathKey, "") == Path.ChangeExtension(root, "coastal.slot1.json"))
            SessionState.EraseString(WorkshopProgressStore.TrialPathKey);
        SessionState.EraseString(Root);
        SessionState.EraseString(Visit);
        RestoreScene();
    }
}
