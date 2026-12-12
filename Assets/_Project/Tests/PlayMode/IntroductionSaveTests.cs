using System;
using System.Collections;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class IntroductionSaveTests
{
    RobotRepair robot;
    WorkshopSession session;
    string instance;

    [Test]
    public void EarlierV2UsesOriginalDriveAndRejectsImpossibleRepairStates()
    {
        var saved = JsonUtility.FromJson<WorkshopProgress>(
            "{\"version\":2,\"nextOrder\":\"boris-introduction\",\"activeOrder\":\"boris-introduction\"," +
            "\"activeInstance\":\"fb173054ab634b0e8e520a216f2e3532\",\"hasSolderingStation\":true," +
            "\"introductionAtWorkbench\":true,\"introductionCoverParked\":true,\"introductionCleanZones\":7}");
        Assert.That(saved.IsValid, Is.True);
        Assert.That(saved.introductionRepair.drive, Is.EqualTo(IntroductionDrive.Original));
        saved.introductionRepair.drive = IntroductionDrive.Empty;
        Assert.That(saved.IsValid, Is.False, "An empty socket cannot have a connected plug.");
        saved.introductionRepair.disconnected = true;
        Assert.That(saved.IsValid, Is.True);
        saved.introductionRepair.spoken = true;
        Assert.That(saved.IsValid, Is.False, "A conversation requires a passed arm test.");
    }

    IEnumerator Continue()
    {
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
        Object.FindAnyObjectByType<MainMenu>().ContinueIntroduction();
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "WorkshopPrototype",
            TimeSpan.FromSeconds(20), () => Assert.Fail("Workshop did not load"));
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.ActiveOrderId, Is.EqualTo(instance), session.SaveStatus);
        robot = session.ActiveRobot;
        Assert.That(robot.IsIntroduction && robot.CheckCleaning(out _), Is.True);
    }

    void Tighten(RepairPart part)
    {
        foreach (var screw in part.Screws)
        {
            if (screw.IsRemoved) Assert.That(robot.TryInsertScrew(screw, out string reason), Is.True, reason);
            robot.Turn(screw, 10000f);
            Assert.That(screw.IsTight, Is.True);
        }
    }

    IEnumerator LoadOpenRobot(IntroductionRepair repair = default)
    {
        instance = Guid.NewGuid().ToString("N");
        var store = new WorkshopProgressStore(WorkshopProgressStore.IntroductionPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "boris-introduction", activeOrder = "boris-introduction",
            activeInstance = instance, hasSolderingStation = true, introductionAtWorkbench = true,
            introductionCoverParked = true, introductionCleanZones = 7, introductionRepair = repair
        }, out string reason), Is.True, reason);
        yield return Continue();
    }

    [UnityTest]
    public IEnumerator DroppedSpareFallsAndReturnsToItsTrayWithoutDuplicatingParts()
    {
        yield return LoadOpenRobot(new IntroductionRepair { drive = IntroductionDrive.Empty, disconnected = true });
        var spare = robot.GetComponentsInChildren<RepairPart>().Single(p => p.Kind == RepairPartKind.Drive && !p.Faulty);
        Vector3 tray = spare.TrayAnchor.position;
        spare.Body.position = tray + Vector3.up * .55f;
        spare.SetDragging(true);
        spare.RestorePose();
        Assert.That(spare.Body.useGravity, Is.True);
        yield return new WaitUntil(() => spare.Body.position.y < tray.y + .4f, TimeSpan.FromSeconds(2),
            () => Assert.Fail("Released drive did not fall."));

        // Simulate crossing the recovery boundary. Let the usual physics loop recover it.
        spare.Body.position = tray + Vector3.down * 3f;
        yield return new WaitUntil(() => Vector3.Distance(spare.Body.position, tray) < .2f, TimeSpan.FromSeconds(2),
            () => Assert.Fail("Lost drive did not return to the tray."));
        Assert.That(robot.InstalledDrive, Is.Null);
        Assert.That(robot.ScrewTray.Count, Is.EqualTo(6));
        Assert.That(robot.GetComponentsInChildren<RepairPart>().Count(p => p.Kind == RepairPartKind.Drive), Is.EqualTo(2));
        Assert.That(robot.TryPlace(spare, true, out string reason), Is.True, reason);
        Assert.That(robot.InstalledDrive, Is.SameAs(spare));
    }

    [UnityTest]
    public IEnumerator ContinueRebuildsDriveTrayAndConversationAndInvalidatesTestAfterDisassembly()
    {
        yield return LoadOpenRobot();
        Assert.That(robot.InstalledDrive.Faulty, Is.True);
        Assert.That(robot.ScrewTray.Count, Is.EqualTo(4));
        Assert.That(robot.ToggleConnection(robot.Connector, out string reason), Is.True, reason);
        foreach (var screw in robot.InstalledDrive.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(robot.InstalledDrive, false, out reason), Is.True, reason);
        yield return null;
        yield return Continue();
        Assert.That(robot.InstalledDrive, Is.Null);
        Assert.That(robot.ScrewTray.Count, Is.EqualTo(6));
        var spare = robot.GetComponentsInChildren<RepairPart>().Single(p => p.Kind == RepairPartKind.Drive && !p.Faulty);
        Assert.That(robot.TryPlace(spare, true, out reason), Is.True, reason);
        Assert.That(robot.TryInsertScrew(spare.Screws[0], out reason), Is.True, reason);
        robot.Turn(spare.Screws[0], 95f);
        yield return null;
        yield return Continue();
        Assert.That(robot.InstalledDrive.Faulty, Is.False);
        Assert.That(robot.InstalledDrive.Screws[0].IsRemoved || robot.InstalledDrive.Screws[0].IsTight, Is.False);
        Assert.That(robot.ScrewTray.Count, Is.EqualTo(5));
        Assert.That(robot.ToggleConnection(robot.Connector, out _), Is.False);
        Tighten(robot.InstalledDrive);
        Assert.That(robot.ToggleConnection(robot.Connector, out reason), Is.True, reason);
        Assert.That(robot.HasDrivePower, Is.True);
        Assert.That(robot.ToggleConnection(robot.Connector, out reason), Is.True, reason);
        yield return null;
        yield return Continue();
        Assert.That(robot.PowerObserved && !robot.HasDrivePower, Is.True);
        Assert.That(robot.ScrewTray.Count, Is.EqualTo(4));
        robot.SolderStroke(robot.SolderJoint, session, 0f, 1f);
        Assert.That(robot.SolderJoint.IsRepaired, Is.True);
        Assert.That(robot.ToggleConnection(robot.Connector, out reason), Is.True, reason);
        Assert.That(robot.TryPlace(robot.Cover, true, out reason), Is.True, reason);
        Tighten(robot.Cover);
        Assert.That(robot.RunTest(out reason), Is.True, reason);
        yield return new WaitUntil(() => !robot.IsTesting, TimeSpan.FromSeconds(10), () => Assert.Fail("Arm test timed out"));
        Assert.That(robot.TryTalk(), Is.True);
        yield return new WaitUntil(() => robot.HasSpoken, TimeSpan.FromSeconds(4), () => Assert.Fail("No reply"));
        yield return null;
        yield return Continue();
        Assert.That(robot.IsFunctional && robot.HasDrivePower && robot.HasSpoken, Is.True);
        Assert.That(robot.ScrewTray.Count, Is.Zero);
        Assert.That(robot.TestResult, Is.EqualTo(RobotTestResult.Passed));
        Assert.That(robot.BorisSubtitle, Is.Empty);
        Assert.That(robot.TryTalk(), Is.True);
        robot.Turn(robot.Cover.Screws[0], -10000f);
        yield return null;
        yield return Continue();
        Assert.That(robot.SolderJoint.IsRepaired, Is.True);
        Assert.That(robot.TestResult, Is.EqualTo(RobotTestResult.NotTested));
        Assert.That(robot.CanTalk || robot.HasSpoken, Is.False);
        Assert.That(robot.ScrewTray.Count, Is.EqualTo(1));
        Assert.That(robot.Cover.Screws[0].IsRemoved, Is.True);
    }
}
