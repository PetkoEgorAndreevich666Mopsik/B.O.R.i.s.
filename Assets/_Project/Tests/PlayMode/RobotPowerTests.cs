using System.Collections;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class RobotPowerTests
{
    [TestCase(false)]
    [TestCase(true)]
    public void MainInputCutsBothBranchesEvenWithAReadyDrive(bool service)
    {
        var power = new RobotPower(inputConnected: false, armConnected: true, driveReady: true, service: service);
        Assert.That(power.Heart, Is.False);
        Assert.That(power.HeadPowered || power.Awake, Is.False);
        Assert.That(power.ArmPowered || power.DrivePowered, Is.False);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ArmIsolationLeavesTheHeadSupplyAndServiceLockAlone(bool service)
    {
        var isolated = new RobotPower(true, false, true, service);
        Assert.That(isolated.Heart && isolated.HeadPowered, Is.True);
        Assert.That(isolated.Awake, Is.EqualTo(!service));
        Assert.That(isolated.ArmPowered || isolated.DrivePowered, Is.False);

        var restored = new RobotPower(true, true, true, service);
        Assert.That(restored.ArmPowered && restored.DrivePowered, Is.True);
        Assert.That(restored.HeadPowered, Is.True);
        Assert.That(restored.Awake, Is.EqualTo(!service));
    }

    [UnityTest]
    public IEnumerator HeartSupplyLocalLampAndSavedObservationAreDistinct()
    {
        Assert.That(WorkshopProgressStore.DefaultPath, Is.EqualTo(System.Environment.GetEnvironmentVariable("BORIS_SAVE_PATH")));
        var store = new WorkshopProgressStore(WorkshopProfiles.PathFor(1), 2);
        Assert.That(WorkshopProgressStore.CoastalPath, Is.EqualTo(store.FilePath));
        var profile = new WorkshopProgress
        {
            version = 2, nextOrder = "boris-introduction", activeOrder = "boris-introduction",
            activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true,
            introductionAtWorkbench = true, introductionCoverParked = true, introductionCleanZones = 7
        };
        Assert.That(store.TryReset(profile, out string reason), Is.True, reason);
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.ActiveOrderId, Is.EqualTo(profile.activeInstance), session.SaveStatus);
        var robot = session.ActiveRobot;
        yield return new WaitUntil(() => robot.Connector.transform.Find("Drive power") != null,
            System.TimeSpan.FromSeconds(3), () => Assert.Fail("No local power lamp on the open connector."));
        var lamp = robot.Connector.transform.Find("Drive power").GetComponent<Renderer>();
        var original = robot.InstalledDrive;
        Assert.That(original.Faulty, Is.True);
        Assert.That(robot.Power.Heart && robot.Power.ArmPowered, Is.True);
        Assert.That(robot.HasDrivePower || lamp.enabled || robot.PowerObserved, Is.False);
        Assert.That(robot.Power.HeadPowered && !robot.Power.Awake, Is.True);
        Assert.That(session.TrySaveNow(out reason), Is.True, reason);
        Assert.That(store.TryLoad(out var saved, out reason), Is.True, reason);
        Assert.That(saved.introductionRepair.powerObserved, Is.False);
        saved.introductionRepair.powerObserved = true;
        Assert.That(saved.IsValid, Is.False, "v2 allows local power history only on a replacement.");

        Assert.That(robot.ToggleConnection(robot.Connector, out reason), Is.True, reason);
        foreach (var screw in original.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(original, false, out reason), Is.True, reason);
        var spare = robot.GetComponentsInChildren<RepairPart>()
            .Single(p => p.Kind == RepairPartKind.Drive && !p.WasInitiallyInstalled);
        Assert.That(robot.TryPlace(spare, true, out reason), Is.True, reason);
        Assert.That(robot.ToggleConnection(robot.Connector, out _), Is.False);
        foreach (var screw in spare.Screws)
        {
            Assert.That(robot.TryInsertScrew(screw, out reason), Is.True, reason);
            robot.Turn(screw, 10000f);
        }
        Assert.That(robot.ToggleConnection(robot.Connector, out reason), Is.True, reason);
        yield return null;
        Assert.That(robot.HasDrivePower && lamp.enabled && robot.PowerObserved, Is.True);
        Assert.That(robot.IsFunctional || robot.Power.Awake, Is.False, "The signal trace is still broken.");
        Assert.That(robot.ToggleConnection(robot.Connector, out reason), Is.True, reason);
        yield return null;
        Assert.That(robot.Power.Heart && robot.PowerObserved, Is.True);
        Assert.That(robot.Power.ArmPowered || robot.HasDrivePower || lamp.enabled, Is.False);
        Assert.That(session.TrySaveNow(out reason, leaving: true), Is.True, reason);

        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.ActiveOrderId, Is.EqualTo(profile.activeInstance), session.SaveStatus);
        robot = session.ActiveRobot;
        Assert.That(robot.InstalledDrive.WasInitiallyInstalled, Is.False);
        Assert.That(robot.PowerObserved && robot.Power.Heart, Is.True);
        Assert.That(robot.Power.ArmPowered || robot.HasDrivePower || robot.Power.Awake, Is.False);
        Assert.That(robot.ToggleConnection(robot.Connector, out reason), Is.True, reason);
        Assert.That(robot.HasDrivePower && !robot.Power.Awake && !robot.CanTalk, Is.True);
        yield return SceneManager.LoadSceneAsync("main_menu");
    }
}
