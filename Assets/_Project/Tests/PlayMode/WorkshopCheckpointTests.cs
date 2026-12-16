using System.Collections;
using System.IO;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Part = BORis.BobBenchState.Part;

public sealed class WorkshopCheckpointTests
{
    readonly InputTestFixture input = new();
    WorkshopProgressStore store;
    WorkshopSession session;

    [SetUp]
    public void SetUp()
    {
        Assert.That(System.Environment.GetEnvironmentVariable("BORIS_SAVE_PATH"), Is.Not.Null.And.Not.Empty);
        input.Setup();
        InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
    }

    [UnityTest]
    public IEnumerator DirectEntryFromOldBackupWritesOnlyToTheNewSlot()
    {
        var old = new WorkshopProgressStore(WorkshopProfiles.LegacyPath, 2);
        Assert.That(old.TryReset(new WorkshopProgress { version = 2, nextOrder = "A-001", balance = 100 },
            out var reason), Is.True, reason);
        string backup = File.ReadAllText(old.FilePath + ".bak");
        File.WriteAllText(old.FilePath, "{broken");
        yield return Reload();
        Assert.That(session.SavePath, Is.EqualTo(WorkshopProfiles.PathFor(1)));
        Assert.That(session.Balance, Is.EqualTo(100));
        Assert.That(session.TrySaveNow(out reason), Is.True, reason);
        yield return SceneManager.LoadSceneAsync("main_menu");
        Assert.That(File.ReadAllText(old.FilePath), Is.EqualTo("{broken"));
        Assert.That(File.ReadAllText(old.FilePath + ".bak"), Is.EqualTo(backup));
    }

    [UnityTearDown]
    public IEnumerator Close()
    {
        Time.timeScale = 1;
        yield return SceneManager.LoadSceneAsync("main_menu");
        input.TearDown();
    }

    IEnumerator Reload(WorkshopProgress start = null)
    {
        if (start != null) Assert.That(store.TryReset(start, out var reason), Is.True, reason);
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.IsProgressReady, Is.True, session.SaveStatus);
    }

    WorkshopProgress Read()
    {
        Assert.That(store.TryLoad(out var saved, out var reason), Is.True, reason);
        Assert.That(saved, Is.Not.Null);
        Assert.That(saved.savedUtcTicks, Is.EqualTo(session.LastSavedUtcTicks).And.Positive);
        return saved;
    }

    [UnityTest]
    public IEnumerator FreeWorkshopSavesAfter45SecondsAndRetriesAfterThree()
    {
        // Use the real play clock. No purchase, contract change, day switch or menu save
        // should be needed for the first checkpoint.
        yield return Reload(new WorkshopProgress
        {
            version = 2, nextOrder = "A-001", hasSolderingStation = true, playSeconds = 120,
            coast = new CoastalWeather.State { started = true, hour = 13 }
        });
        var before = Read();
        session.Opening.Interact(GameObject.Find("Stock switch").GetComponent<Collider>());
        yield return new WaitUntil(() => session.LastSavedUtcTicks != before.savedUtcTicks,
            System.TimeSpan.FromSeconds(70), () => Assert.Fail("No periodic save in a free workshop."));
        var periodic = Read();
        Assert.That(periodic.playSeconds, Is.GreaterThanOrEqualTo(before.playSeconds + 45));
        Assert.That(periodic.room.stockLight, Is.True);
        Assert.That(periodic.coast.hour, Is.GreaterThan(before.coast.hour));
        session.Opening.Interact(GameObject.Find("Stock switch").GetComponent<Collider>());
        double failedAt = session.PlaySeconds;
        using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.That(session.TrySaveNow(out _), Is.False);
        Assert.That(Read().room.stockLight, Is.True);
        yield return new WaitUntil(() => session.LastSavedUtcTicks != periodic.savedUtcTicks,
            System.TimeSpan.FromSeconds(9), () => Assert.Fail("The failed save was not retried."));
        var retried = Read();
        Assert.That(retried.playSeconds, Is.GreaterThanOrEqualTo(failedAt + 3));
        Assert.That(retried.room.stockLight, Is.False);
    }

    [UnityTest]
    public IEnumerator NewDayAndWorkshopControlsSurvivePauseAndReload()
    {
        yield return Reload(new WorkshopProgress
        {
            version = 2, day = 4, playSeconds = 120, nextOrder = "A-001", hasSolderingStation = true
        });
        input.Press(Keyboard.current.nKey, queueEventOnly: true);
        yield return new WaitUntil(() => session.Day == 5, System.TimeSpan.FromSeconds(6),
            () => Assert.Fail("The next shift did not start."));
        input.Release(Keyboard.current.nKey, queueEventOnly: true);
        yield return null;
        var morning = Read();
        Assert.That(morning.day, Is.EqualTo(5));
        Assert.That(morning.coast.hour, Is.InRange(8f, 8.1f));
        var opening = session.Opening;
        foreach (var control in new[] { "Main light switch", "Workbench lamp switch", "Service window lamp switch",
                     "Calibration switch", "Stock switch", "Curtain pull" })
            opening.Interact(GameObject.Find(control).GetComponent<Collider>());
        var air = Object.FindAnyObjectByType<VentilationSwitch>();
        air.Toggle();
        bool ventOn = air.IsOn;
        var body = Object.FindAnyObjectByType<PlayerController>().GetComponent<CharacterController>();
        Assert.That(opening.EntryDoor.TryToggle(body), Is.True);
        Assert.That(GameObject.Find("Sliding balcony door").GetComponent<WorkshopDoor>().TryToggle(body), Is.True);
        Time.timeScale = 0;
        double play = session.PlaySeconds;
        yield return null;
        yield return null;
        Assert.That(play, Is.GreaterThan(120));
        Assert.That(session.PlaySeconds, Is.EqualTo(play));
        Assert.That(session.TrySaveNow(out var reason, leaving: true), Is.True, reason);
        var saved = Read();
        Assert.That(saved.playSeconds, Is.EqualTo(play).Within(.001));
        Assert.That(saved.room.captured && saved.room.calibrationLight && saved.room.stockLight, Is.True);
        Assert.That(saved.room.mainLight || saved.room.windowLight || saved.room.benchLight || saved.room.curtainsOpen, Is.False);
        Time.timeScale = 1;
        yield return Reload();
        Assert.That(session.Day, Is.EqualTo(5));
        Assert.That(session.Opening.HasStartedShift && !session.Opening.MainLightOn, Is.True);
        Assert.That(session.Opening.CurtainProgress, Is.Zero);
        Assert.That(session.Opening.EntryDoor.OpenFraction, Is.EqualTo(1));
        Assert.That(GameObject.Find("Sliding balcony door").GetComponent<WorkshopDoor>().OpenFraction, Is.EqualTo(1));
        Assert.That(Object.FindAnyObjectByType<VentilationSwitch>().IsOn, Is.EqualTo(ventOn));
        Assert.That(session.TrySaveNow(out reason), Is.True, reason);
        Assert.That(Read().room, Is.EqualTo(saved.room));
    }

    [UnityTest]
    public IEnumerator LockedManualSaveCanRetryBeforeLateUpdateWithoutRevealingCoast()
    {
        yield return Reload(new WorkshopProgress
        {
            version = 2, nextOrder = "boris-introduction", activeOrder = "boris-introduction",
            activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true,
            introductionAtWorkbench = true, introductionCoverParked = true,
            room = new WorkshopOpening.SavedState { captured = true, curtainsOpen = true, balconyOpen = true }
        });
        var boris = session.ActiveRobot;
        Assert.That(session.Opening.CurtainProgress, Is.Zero);
        Assert.That(GameObject.Find("Sliding balcony door").GetComponent<WorkshopDoor>().OpenFraction, Is.Zero);
        Assert.That(boris.ToggleConnection(boris.Connector, out var reason), Is.True, reason);
        boris.Turn(boris.InstalledDrive.Screws[0], -10000f);
        using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.That(session.TrySaveNow(out _, leaving: true), Is.False);
        Assert.That(Read().introductionRepair.disconnected, Is.False);
        Assert.That(session.TrySaveNow(out reason), Is.True, reason);
        var state = Read();
        Assert.That(state.room.curtainsOpen || state.room.balconyOpen, Is.False);
        Assert.That(state.introductionRepair.disconnected, Is.True);
        Assert.That(state.introductionRepair.removed, Is.EqualTo(16));
        yield return Reload();
        Assert.That(session.ActiveRobot.InstalledDrive.Screws[0].IsRemoved, Is.True);
        Assert.That(session.ActiveRobot.ScrewTray.Count, Is.EqualTo(5));
    }

    [UnityTest]
    public IEnumerator CarryResumesAtBenchWithLiftedStickerAndSameContract()
    {
        yield return Reload(new WorkshopProgress
        {
            version = 2, nextOrder = "A-001", activeOrder = "A-001", activeReward = 100,
            activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true,
            customer = new CustomerRepair { location = CustomerLocation.Workbench }
        });
        string contract = session.ActiveOrderId;
        session.ActiveRobot.RestoreSticker(true);
        Assert.That(session.TrySaveNow(out var reason), Is.True, reason);
        Assert.That(session.Transport.TryPickUp(out reason), Is.True, reason);
        Assert.That(session.TrySaveNow(out reason, leaving: true), Is.True, reason);
        yield return Reload();
        Assert.That(session.ActiveOrderId, Is.EqualTo(contract));
        Assert.That(session.Transport.IsCarrying, Is.False);
        Assert.That(Object.FindAnyObjectByType<Workbench>().HasRobot && session.ActiveRobot.StickerLifted, Is.True);
        Assert.That(session.ActiveRobot.PressSticker(), Is.True);
        Assert.That(session.TrySaveNow(out reason), Is.True, reason);
        Assert.That(Read().customer.stickerLifted, Is.False);
    }

    [UnityTest]
    public IEnumerator UnloadRetriesTheFailedCheckpointDuringCarryWithoutAMenu()
    {
        yield return Reload(new WorkshopProgress
        {
            version = 2, nextOrder = "A-001", activeOrder = "A-001", activeReward = 100,
            activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true,
            customer = new CustomerRepair { location = CustomerLocation.Workbench }
        });
        using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            session.ActiveRobot.RestoreSticker(true);
            yield return null;
            Assert.That(session.CustomerCheckpointPending, Is.True);
        }
        Assert.That(session.Transport.TryPickUp(out var reason), Is.True, reason);
        yield return Reload();
        Assert.That(session.ActiveRobot.StickerLifted, Is.True);
        Assert.That(Object.FindAnyObjectByType<Workbench>().HasRobot, Is.True);
        Assert.That(session.Transport.IsCarrying || session.CustomerCheckpointPending, Is.False);
    }

    [UnityTest]
    public IEnumerator ImmediateManualRetryDoesNotReplayAParcelAlreadyAtTheWindow()
    {
        yield return Reload(new WorkshopProgress
        {
            version = 2, nextOrder = "B-001", activeOrder = "B-001", activeReward = 120,
            activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true,
            customer = new CustomerRepair { location = CustomerLocation.Workbench },
            spareDrive = SpareDriveLocation.Ordered, paymentDue = 45
        });
        using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            yield return new WaitUntil(() => session.Window.Phase == ServiceWindowPhase.ParcelReady,
                System.TimeSpan.FromSeconds(12), () => Assert.Fail("The parcel did not reach the window."));
            Assert.That(session.ParcelAtWindow, Is.False);
        }
        Assert.That(session.TrySaveNow(out var reason, leaving: true), Is.True, reason);
        Assert.That(Read().parcelAtWindow, Is.True);
        yield return Reload();
        Assert.That(session.Window.Phase, Is.EqualTo(ServiceWindowPhase.ParcelReady));
        Assert.That(session.PaymentDue, Is.EqualTo(45));
        Assert.That(session.SpareDriveDelivered, Is.False);
    }

    [UnityTest]
    public IEnumerator RetryCapturesOpenGearboxWithOneUnpaidParcel()
    {
        yield return Reload(new WorkshopProgress
        {
            version = 2, nextOrder = "B-001", activeOrder = "B-001", activeReward = 120,
            activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true,
            customer = new CustomerRepair { location = CustomerLocation.Workbench },
            spareDrive = SpareDriveLocation.Ordered, parcelAtWindow = true, paymentDue = 45
        });
        var bob = session.BobState;
        BobOrderTests.PutOnStand(bob);
        Assert.That(bob.Toggle(Part.DriveLid), Is.Null);
        Assert.That(bob.SwapGear(BobBenchState.GearKind.Empty), Is.Null);
        using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.That(session.SaveBob(bob), Is.False);
        Assert.That(session.TrySaveNow(out var reason, leaving: true), Is.True, reason);
        Assert.That(session.CustomerCheckpointPending, Is.False);
        yield return Reload();
        Assert.That(session.BobState.Off(Part.DriveLid) && session.BobState.Off(Part.Gear), Is.True);
        Assert.That(session.ParcelAtWindow && session.Window.HasParcel, Is.True);
        Assert.That(session.PaymentDue, Is.EqualTo(45));
        Assert.That(session.NetReward, Is.EqualTo(75));
        Assert.That(session.Balance, Is.Zero);
    }

    [UnityTest]
    public IEnumerator ClosingSceneCannotOverwriteReplacement()
    {
        yield return Reload(new WorkshopProgress { version = 2, nextOrder = "A-001", balance = 100 });
        Assert.That(session.TrySaveNow(out var reason, leaving: true), Is.True, reason);
        Assert.That(store.TryReset("boris-introduction", out reason), Is.True, reason);
        string replacement = File.ReadAllText(store.FilePath);
        yield return SceneManager.LoadSceneAsync("main_menu");
        Assert.That(File.ReadAllText(store.FilePath), Is.EqualTo(replacement));
    }
}
