using System;
using System.Collections;
using System.IO;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using Part = BORis.BobBenchState.Part;
using Gear = BORis.BobBenchState.GearKind;

public sealed class WorkshopProfilesTests
{
    WorkshopSession session;

    [SetUp]
    public void RequireIsolatedFiles()
    {
        Assert.That(Environment.GetEnvironmentVariable("BORIS_SAVE_PATH"), Is.Not.Null.And.Not.Empty);
        Directory.CreateDirectory(Path.GetDirectoryName(WorkshopProfiles.LegacyPath));
    }

    static WorkshopProgressStore Slot(int number) => new(WorkshopProfiles.PathFor(number), 2);

    static WorkshopProgress Read(int number)
    {
        Assert.That(Slot(number).TryLoad(out var progress, out var reason), Is.True, reason);
        Assert.That(progress, Is.Not.Null);
        return progress;
    }

    static void Seed(int number, WorkshopProgress progress)
    {
        Assert.That(Slot(number).TryReset(progress, out var reason), Is.True, reason);
    }

    [Test]
    public void LegacyV2MigratesOnceWithoutModifyingTheSourceAndBackup()
    {
        // Optional file pair from a previous editor session. Only copies in the test directory are opened by the game.
        var fixture = Environment.GetEnvironmentVariable("BORIS_LEGACY_FIXTURE");
        var path = WorkshopProfiles.LegacyPath;
        if (string.IsNullOrEmpty(fixture))
        {
            File.WriteAllText(path, @"{""version"":2,""nextOrder"":""boris-introduction"",
                ""activeOrder"":""boris-introduction"",""activeInstance"":""ef05c16f50674a618fefc0cd9dcc9655"",
                ""introductionAtWorkbench"":true,""introductionCoverParked"":true,""introductionCleanZones"":7,
                ""introductionRepair"":{""drive"":2,""powerObserved"":true},""arrival"":{""visited"":true,""connected"":true},
                ""coast"":{""started"":true,""hour"":8.5},""hasSolderingStation"":true}");
            File.WriteAllText(path + ".bak", @"{""version"":2,""nextOrder"":""boris-introduction""}");
        }
        else
        {
            File.Copy(fixture, path);
            File.Copy(fixture + ".bak", path + ".bak");
        }
        var original = File.ReadAllBytes(path);
        var backup = File.ReadAllBytes(path + ".bak");
        var old = JsonUtility.FromJson<WorkshopProgress>(File.ReadAllText(path));
        Assert.That(WorkshopProfiles.TryMigrate(out var reason), Is.True, reason);
        Assert.That(WorkshopProgressStore.CoastalPath, Is.EqualTo(Slot(1).FilePath));
        var migrated = Read(1);
        Assert.That(migrated.activeInstance, Is.EqualTo(old.activeInstance));
        Assert.That(migrated.introductionRepair, Is.EqualTo(old.introductionRepair));
        Assert.That(migrated.introductionCoverParked, Is.EqualTo(old.introductionCoverParked));
        Assert.That(migrated.coast, Is.EqualTo(old.coast));
        Assert.That(migrated.arrival, Is.EqualTo(old.arrival));

        Seed(1, new WorkshopProgress { version = 2, nextOrder = "A-001" });
        Seed(2, new WorkshopProgress { version = 2, nextOrder = "B-001" });
        Assert.That(WorkshopProfiles.TrySelect(2, out reason), Is.True, reason);
        Assert.That(WorkshopProfiles.TryMigrate(out reason), Is.True, reason);
        Assert.That(Read(1).nextOrder, Is.EqualTo("A-001"));
        Assert.That(WorkshopProfiles.LastSlot, Is.EqualTo(2));
        Assert.That(File.Exists(Slot(3).FilePath), Is.False);
        CollectionAssert.AreEqual(original, File.ReadAllBytes(path));
        CollectionAssert.AreEqual(backup, File.ReadAllBytes(path + ".bak"));
    }

    [Test]
    public void SecondBackupRecoversOnlyTheChosenPlaythrough()
    {
        Seed(1, new WorkshopProgress { version = 2, nextOrder = "A-001", balance = 900 });
        var store = Slot(2);
        foreach (int value in new[] { 100, 120, 200 })
            Assert.That(store.TrySave(new WorkshopProgress { version = 2, nextOrder = "B-001", balance = value },
                out var failure), Is.True, failure);
        File.WriteAllText(store.FilePath, "{broken");
        File.WriteAllText(store.FilePath + ".bak", "{broken");
        Assert.That(store.TryLoad(out var previous, out var reason), Is.True, reason);
        Assert.That(reason, Is.Not.Empty);
        Assert.That(previous.balance, Is.EqualTo(100));
        Assert.That(store.TrySave(previous, out reason), Is.True, reason);
        Assert.That(Read(2).balance, Is.EqualTo(100));
        Assert.That(Read(1).balance, Is.EqualTo(900));
    }

    [Test]
    public void FailedReplacementCannotOverwriteTheOnlyRecoverableBackup()
    {
        Seed(2, new WorkshopProgress { version = 2, nextOrder = "A-001", balance = 175 });
        var target = Slot(2);
        File.WriteAllText(target.FilePath, "{broken");
        File.WriteAllText(target.FilePath + ".bak", "{broken");
        Assert.That(Read(2).balance, Is.EqualTo(175));
        var lastGood = File.ReadAllBytes(target.FilePath + ".bak2");
        using (new FileStream(target.FilePath + ".bak", FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.That(target.TryReset("boris-introduction", out _), Is.False);
        CollectionAssert.AreEqual(lastGood, File.ReadAllBytes(target.FilePath + ".bak2"));
        Assert.That(Read(2).balance, Is.EqualTo(175));

        Assert.That(target.TryReset("boris-introduction", out var reason), Is.True, reason);
        File.WriteAllText(target.FilePath, "{broken");
        File.WriteAllText(target.FilePath + ".bak", "{broken");
        Assert.That(Read(2).nextOrder, Is.EqualTo("boris-introduction"), "The old workshop must not return after a successful reset.");
    }

    [Test]
    public void UnavailableTargetPreservesTheLastSelectionAndBothSaveFiles()
    {
        Seed(1, new WorkshopProgress { version = 2, nextOrder = "A-001" });
        Seed(3, new WorkshopProgress { version = 2, nextOrder = "B-001" });
        Assert.That(WorkshopProfiles.TrySelect(1, out var reason), Is.True, reason);
        var target = Slot(3);
        var original = File.ReadAllBytes(target.FilePath);
        using (new FileStream(target.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.That(target.TryReset("boris-introduction", out _), Is.False);
            Assert.That(WorkshopProfiles.TrySelect(3, out reason), Is.False);
            Assert.That(reason, Is.Not.Empty);
        }
        CollectionAssert.AreEqual(original, File.ReadAllBytes(target.FilePath));
        File.WriteAllText(target.FilePath, @"{""version"":99,""nextOrder"":""B-001""}");
        Assert.That(WorkshopProfiles.TrySelect(3, out _), Is.False, "A newer format must not silently load its backup.");
        Assert.That(WorkshopProfiles.LastSlot, Is.EqualTo(1));
        Assert.That(WorkshopProgressStore.CoastalPath, Is.EqualTo(Slot(1).FilePath));
        Assert.That(Read(1).nextOrder, Is.EqualTo("A-001"));
    }

    IEnumerator Enter(int number, string instance)
    {
        Assert.That(WorkshopProfiles.TrySelect(number, out var reason), Is.True, reason);
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.IsProgressReady, Is.True, session.SaveStatus);
        Assert.That(session.SavePath, Is.EqualTo(Slot(number).FilePath));
        Assert.That(session.ActiveOrderId, Is.EqualTo(instance));
        Assert.That(WorkshopProfiles.LastSlot, Is.EqualTo(number));
    }

    [UnityTest]
    public IEnumerator SwitchingSlotsKeepsOpenBorisMiraStickerAndDeferredBobParcelIndependent()
    {
        var boris = Guid.NewGuid().ToString("N");
        var mira = Guid.NewGuid().ToString("N");
        var bob = Guid.NewGuid().ToString("N");
        Seed(1, new WorkshopProgress
        {
            version = 2, nextOrder = "boris-introduction", activeOrder = "boris-introduction", activeInstance = boris,
            hasSolderingStation = true, introductionAtWorkbench = true, introductionCoverParked = true,
            introductionCleanZones = 7, introductionRepair = new IntroductionRepair
                { drive = IntroductionDrive.Replacement, powerObserved = true, probe = ArmProbe.Silent }
        });
        Seed(2, new WorkshopProgress
        {
            version = 2, nextOrder = "A-001", activeOrder = "A-001", activeInstance = mira, activeReward = 100,
            hasSolderingStation = true, customer = new CustomerRepair { location = CustomerLocation.Workbench, stickerLifted = true }
        });
        Seed(3, new WorkshopProgress
        {
            version = 2, nextOrder = "B-001", activeOrder = "B-001", activeInstance = bob, activeReward = 120,
            hasSolderingStation = true, customer = new CustomerRepair { location = CustomerLocation.Workbench },
            spareDrive = SpareDriveLocation.Ordered, parcelAtWindow = true, paymentDue = WorkshopSession.DeferredDrivePrice,
            spareGear = SpareDriveLocation.Bench, gearSupplyVersion = 1,
            day = 3, playSeconds = 480, coast = new CoastalWeather.State { started = true, hour = 12 }
        });

        yield return Enter(3, bob);
        BobOrderTests.PutOnStand(session.BobState);
        Assert.That(session.BobState.Toggle(Part.DriveLid), Is.Null);
        Assert.That(session.BobState.SwapGear(Gear.Empty), Is.Null);
        Assert.That(session.SaveBob(session.BobState), Is.True, session.SaveStatus);
        Assert.That(session.TrySaveNow(out var reason, true), Is.True, reason);
        var lastBob = File.ReadAllBytes(session.SavePath);
        yield return Enter(1, boris);
        CollectionAssert.AreEqual(lastBob, File.ReadAllBytes(Slot(3).FilePath), "Scene unload must not save a second time.");
        Assert.That(session.Companion, Is.Null);
        Assert.That(session.ActiveRobot.Cover.IsInstalled, Is.False);
        Assert.That(session.ActiveRobot.LastProbe, Is.EqualTo(ArmProbe.Silent));
        Assert.That(session.ActiveRobot.ScrewTray.Count, Is.EqualTo(4));
        Assert.That(session.Opening.CurtainProgress, Is.Zero);
        Assert.That(session.TrySaveNow(out reason, true), Is.True, reason);

        yield return Enter(2, mira);
        Assert.That(session.ActiveRobot.IsMira && session.ActiveRobot.StickerLifted, Is.True);
        Assert.That(session.ParcelPending, Is.False);
        Assert.That(session.ActiveRobot.PressSticker(), Is.True);
        using (new FileStream(session.SavePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.That(session.TrySaveNow(out _, true), Is.False);
        Assert.That(Read(2).customer.stickerLifted, Is.True);
        Assert.That(session.TrySaveNow(out reason, true), Is.True, reason);
        Assert.That(Read(2).customer.stickerLifted, Is.False, "Manual retry must capture changes before LateUpdate.");

        yield return Enter(3, bob);
        Assert.That(session.BobState.Off(Part.DriveLid) && session.BobState.Off(Part.Gear), Is.True);
        Assert.That(session.PaymentDue, Is.EqualTo(45));
        Assert.That(session.ParcelAtWindow, Is.True);
        var box = GameObject.Find("SpareDriveParcel").GetComponent<Collider>();
        Assert.That(session.Window.TryOpenDriveParcel(box, out reason), Is.True, reason);
        Assert.That(session.Window.TryOpenDriveParcel(box, out _), Is.False);
        Assert.That(session.BobState.SwapGear(Gear.New), Is.Null);
        Assert.That(session.BobState.Toggle(Part.DriveLid), Is.Null);
        BobOrderTests.Reassemble(session.BobState);
        BobOrderTests.ConfirmTray(session);
        RobotTransportTestFlow.Deliver(session);
        Assert.That(session.TryDeliverOrder(bob, out reason), Is.True, reason);
        Assert.That(session.TryDeliverOrder(bob, out _), Is.False);
        yield return null;
        var receipt = Read(3);
        Assert.That(receipt.day, Is.EqualTo(3));
        Assert.That(receipt.playSeconds, Is.GreaterThan(480));
        Assert.That(receipt.savedUtcTicks, Is.Positive);
        Assert.That(receipt.balance, Is.EqualTo(65));
        Assert.That(receipt.partsCost, Is.EqualTo(55));
        Assert.That(receipt.spareDrive, Is.EqualTo(SpareDriveLocation.Drawer));
        Assert.That(receipt.paymentDue, Is.Zero);
        Assert.That(Read(1).introductionRepair.probe, Is.EqualTo(ArmProbe.Silent));
        Assert.That(Read(2).activeInstance, Is.EqualTo(mira));
        Assert.That(Read(2).balance, Is.Zero);
    }

    [UnityTearDown]
    public IEnumerator Unload()
    {
        if (session == null) yield break;
        yield return null;
        yield return SceneManager.LoadSceneAsync("main_menu");
        session = null;
    }
}
