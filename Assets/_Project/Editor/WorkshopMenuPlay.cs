using System;
using System.IO;
using BORis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class WorkshopMenuPlay
{
    const string Three = "BORis/Меню/Три мастерские";
    const string First = "BORis/Меню/Первый запуск";
    const string Grip = "BORis/Меню/Панель и жилет";
    const string Cover = "BORis/Борис/Последний винт";
    const string Menu = "Assets/_Project/Scenes/main_menu.unity";
    const string Previous = "BORis.MenuTrial.PreviousScene";

    static WorkshopMenuPlay()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode) RestoreScene();
            if (state == PlayModeStateChange.EnteredEditMode) EndTrial();
        };
    }

    [MenuItem(Three, true)]
    [MenuItem(First, true)]
    [MenuItem(Grip, true)]
    [MenuItem(Cover, true)]
    static bool CanPlay() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

    [MenuItem(Three)]
    public static void ThreeWorkshops() => Launch(Populate);

    [MenuItem(First)]
    public static void FirstLaunch() => Launch(null);

    [MenuItem(Grip)]
    public static void GripTrial() => Launch(PopulateGrip);

    [MenuItem(Cover)]
    public static void CoverTrial() => Launch(() =>
    {
        Seed(1, new WorkshopProgress
        {
            version = 2, day = 1, nextOrder = "boris-introduction", activeOrder = "boris-introduction",
            activeInstance = Guid.NewGuid().ToString("N"), hasSolderingStation = true,
            arrival = Arrived(), introductionAtWorkbench = true, introductionCleanZones = 7,
            introductionRepair = new IntroductionRepair { removed = 7 }
        });
        if (!WorkshopProfiles.TrySelect(1, out var reason)) throw new IOException(reason);
    });

    static void Launch(Action populate)
    {
        if (!CanPlay()) return;
        var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Menu);
        if (!scene) throw new InvalidOperationException("Не найдено главное меню.");
        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrEmpty(documents)) throw new IOException("Папка документов недоступна.");
        string folder = Path.Combine(documents, "Codex", "BORis", "temp", "Day22", "Trials", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "workshop.json");
        SessionState.SetString(WorkshopProgressStore.MenuTrialKey, path);
        try
        {
            // Fail closed if the save root has not switched. Never seed the player's slots.
            if (WorkshopProgressStore.DefaultPath != path)
                throw new IOException("Не удалось открыть отдельную папку для пробы.");
            populate?.Invoke();
            var previous = EditorSceneManager.playModeStartScene;
            SessionState.SetString(Previous, previous ? AssetDatabase.GetAssetPath(previous) : "-");
            EditorSceneManager.playModeStartScene = scene;
            EditorApplication.EnterPlaymode();
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode) EndTrial();
            };
        }
        catch (Exception error)
        {
            EndTrial();
            Debug.LogError(error.Message);
        }
    }

    static void RestoreScene()
    {
        string path = SessionState.GetString(Previous, "");
        if (path.Length == 0) return;
        EditorSceneManager.playModeStartScene = path == "-" ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        SessionState.EraseString(Previous);
    }

    static void EndTrial()
    {
        SessionState.EraseString(WorkshopProgressStore.MenuTrialKey);
        RestoreScene();
    }

    static FirstArrival.State Arrived() => new FirstArrival.State
    {
        visited = true, packedByHand = true, photoTaken = true, leaseTaken = true, keyTaken = true,
        unlocked = true, casePlaced = true, caseOpen = true, tabletTaken = true, connected = true,
        messageRead = true, messageSeen = true
    };

    static void Populate()
    {
        const string intro = "boris-introduction";
        var arrival = Arrived();
        Seed(1, new WorkshopProgress { version = 2, day = 1, nextOrder = intro, hasSolderingStation = true });
        Seed(2, new WorkshopProgress
        {
            version = 2, day = 2, playSeconds = 1260, hasSolderingStation = true, arrival = arrival,
            coast = new CoastalWeather.State { started = true, hour = 9.25f, front = 1, storm = .35f },
            nextOrder = intro, activeOrder = intro, activeInstance = Guid.NewGuid().ToString("N"),
            introductionAtWorkbench = true, introductionCoverParked = true, introductionCleanZones = 7,
            introductionRepair = new IntroductionRepair
                { drive = IntroductionDrive.Replacement, powerObserved = true, probe = ArmProbe.Silent }
        });
        Seed(3, new WorkshopProgress
        {
            version = 2, day = 3, playSeconds = 5040, hasSolderingStation = true, arrival = arrival,
            coast = new CoastalWeather.State { started = true, hour = 18.75f, front = 2, storm = .86f },
            lastDeliveredInstance = Guid.NewGuid().ToString("N"), nextOrder = "A-001", activeOrder = "A-001",
            activeReward = 100, activeInstance = Guid.NewGuid().ToString("N"),
            customer = new CustomerRepair { location = CustomerLocation.Workbench, stickerLifted = true }
        });
        if (!WorkshopProfiles.TrySelect(3, out var reason)) throw new IOException(reason);
    }

    static void PopulateGrip()
    {
        static WorkshopProgress AtBench(string order, int reward) => new WorkshopProgress
        {
            version = 2, day = 1, hasSolderingStation = true, nextOrder = order, activeOrder = order,
            activeInstance = Guid.NewGuid().ToString("N"), activeReward = reward,
            customer = new CustomerRepair { location = CustomerLocation.Workbench }
        };

        var mira = AtBench("A-001", 100);
        mira.customer.warehouseDust = true;
        mira.customer.coverParked = true;
        mira.customer.assembly.disconnected = true;
        Seed(1, mira);

        var bob = AtBench("B-001", 120);
        var state = new BobBenchState();
        state.table.greeted = true;
        foreach (var part in new[] { BobBenchState.Part.StudTop, BobBenchState.Part.StudLow, BobBenchState.Part.Vest })
            if (state.Toggle(part) is string error) throw new InvalidOperationException(error);
        bob.customer.bob = state.Save();
        Seed(2, bob);
        if (!WorkshopProfiles.TrySelect(1, out var reason)) throw new IOException(reason);
    }

    static void Seed(int slot, WorkshopProgress progress)
    {
        var store = new WorkshopProgressStore(WorkshopProfiles.PathFor(slot), 2);
        if (!store.TryReset(progress, out var reason)) throw new IOException(reason);
    }
}
