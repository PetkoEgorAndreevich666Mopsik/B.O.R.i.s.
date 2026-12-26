using System;
using System.Collections;
using System.Linq;
using System.Reflection;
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
        saved.introductionRepair.removed = 1 << 4;
        Assert.That(saved.IsValid, Is.False, "Boris requires disconnection before removing drive screws.");
        saved.introductionRepair.removed = 0;
        saved.introductionRepair.drive = IntroductionDrive.Empty;
        Assert.That(saved.IsValid, Is.False, "An empty socket cannot have a connected plug.");
        saved.introductionRepair.disconnected = true;
        Assert.That(saved.IsValid, Is.True);
        saved.introductionRepair.probe = ArmProbe.Response;
        Assert.That(saved.IsValid, Is.False);
        saved.introductionRepair.probe = (ArmProbe)999;
        Assert.That(saved.IsValid, Is.False);
        saved.introductionRepair.probe = ArmProbe.None;
        saved.introductionRepair.spoken = true;
        Assert.That(saved.IsValid, Is.False, "A conversation requires a passed arm test.");
    }

    IEnumerator Continue()
    {
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
        Object.FindAnyObjectByType<MainMenu>().ContinueIntroduction();
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "CoastalWorkshop",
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

    IEnumerator LoadOpenRobot(IntroductionRepair repair = default) => LoadAtBench(repair, coverParked: true);

    static WorkshopProgress AtBench(IntroductionRepair repair, bool coverParked = false) => new()
    {
        version = 2, nextOrder = "boris-introduction", activeOrder = "boris-introduction",
        activeInstance = Guid.NewGuid().ToString("N"), hasSolderingStation = true, introductionAtWorkbench = true,
        introductionCoverParked = coverParked, introductionCleanZones = 7, introductionRepair = repair
    };

    IEnumerator LoadAtBench(IntroductionRepair repair, bool coverParked)
    {
        var snapshot = AtBench(repair, coverParked);
        instance = snapshot.activeInstance;
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(snapshot, out string reason), Is.True, reason);
        yield return Continue();
    }

    [Test]
    public void GuideRequiresFourRemovedScrewsAndOnlyAcceptsStableBorisPositions()
    {
        var legacy = JsonUtility.FromJson<IntroductionRepair>("{\"removed\":15}");
        var seated = legacy;
        seated.coverGuideVersion = 1;
        var released = seated;
        released.coverReleased = true;
        var sliding = released;
        sliding.coverGuideDepth = .42f;
        var compare = typeof(IntroductionRepair).GetMethod("Matches", BindingFlags.Instance | BindingFlags.NonPublic);
        bool Matches(IntroductionRepair a, IntroductionRepair b) => (bool)compare.Invoke(a, new object[] { b });
        Assert.That(Matches(legacy, seated), Is.False);
        Assert.That(Matches(seated, released), Is.False);
        Assert.That(Matches(released, sliding), Is.False);
        Assert.That(Matches(sliding, JsonUtility.FromJson<IntroductionRepair>(JsonUtility.ToJson(sliding))), Is.True);
        Assert.That(AtBench(sliding).IsValid, Is.True);
        Assert.That(AtBench(sliding, coverParked: true).IsValid, Is.False);
        var mira = AtBench(default);
        mira.introductionAtWorkbench = false;
        mira.introductionCleanZones = 0;
        mira.activeOrder = mira.nextOrder = "A-001";
        mira.customer.location = CustomerLocation.Workbench;
        mira.customer.assembly = legacy;
        Assert.That(mira.IsValid, Is.True);
        mira.customer.assembly = sliding;
        Assert.That(mira.IsValid, Is.False);
        foreach (float invalid in new[] { -.01f, 1f, float.NaN, float.PositiveInfinity })
        {
            released.coverGuideDepth = invalid;
            Assert.That(AtBench(released).IsValid, Is.False);
        }
        seated.coverGuideDepth = .1f;
        Assert.That(AtBench(seated).IsValid, Is.False);
        legacy.coverReleased = true;
        Assert.That(AtBench(legacy).IsValid, Is.False);
        sliding.coverGuideVersion = 2;
        Assert.That(AtBench(sliding).IsValid, Is.False);
        sliding.coverGuideVersion = 1;
        sliding.removed = 7;
        Assert.That(AtBench(sliding).IsValid, Is.False);
        sliding.inserted = 8;
        Assert.That(AtBench(sliding).IsValid, Is.False);
    }

    [UnityTest]
    public IEnumerator ContinueRestoresLegacyReleasePartialTravelAndSeatingBeforeTheFirstScrew()
    {
        yield return LoadAtBench(new IntroductionRepair { removed = 15 }, coverParked: false);
        Assert.That(robot.Cover.IsReleased, Is.True);
        var restore = typeof(RepairPart).GetMethod("RestoreGuide", BindingFlags.Instance | BindingFlags.NonPublic);
        restore.Invoke(robot.Cover, new object[] { .42f, true });
        yield return null;
        var anchor = robot.Cover.InstallationAnchor;
        var position = anchor.InverseTransformPoint(robot.Cover.transform.position);
        Assert.That(session.TrySaveNow(out string reason), Is.True, reason);
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryLoad(out var saved, out reason), Is.True, reason);
        Assert.That(saved.introductionRepair.coverGuideDepth, Is.EqualTo(.42f).Within(.0001f));
        yield return Continue();
        var cover = robot.Cover;
        Assert.That(cover.IsInstalled && cover.IsReleased, Is.True);
        Assert.That(Vector3.Distance(cover.InstallationAnchor.InverseTransformPoint(cover.transform.position), position),
            Is.LessThan(.001f));
        Assert.That(robot.ScrewTray.Count, Is.EqualTo(4));
        Assert.That(robot.CanInsertScrew(cover.Screws[0], out _), Is.False);
        Assert.That(robot.CanToggleConnection(robot.Connector, out _), Is.False);
        Assert.That(robot.CanRunTest(out _), Is.False);

        restore.Invoke(cover, new object[] { 0f, false });
        yield return null;
        yield return Continue();
        cover = robot.Cover;
        Assert.That(cover.IsInstalled && !cover.IsReleased, Is.True);
        Assert.That(Vector3.Distance(cover.transform.position, cover.InstallationAnchor.position), Is.LessThan(.001f));
        Assert.That(robot.ScrewTray.Count, Is.EqualTo(4));
        Assert.That(robot.TryInsertScrew(cover.Screws[0], out reason), Is.True, reason);
        Assert.That(robot.ScrewTray.Count, Is.EqualTo(3));
        Assert.That(robot.CanRunTest(out _), Is.False);
    }

    [UnityTest]
    public IEnumerator StandReadingsAndAnEarlyRepairSurviveSwappingBackToTheOriginalDrive()
    {
        yield return LoadOpenRobot();
        var bench = robot.GetComponentInParent<Workbench>();
        Assert.That(bench.Enter(Object.FindAnyObjectByType<PlayerController>().View), Is.True);
        var original = robot.InstalledDrive;
        var spare = robot.GetComponentsInChildren<RepairPart>().Single(p => p.Kind == RepairPartKind.Drive && !p.WasInitiallyInstalled);
        Assert.That(robot.InspectDrive(original), Is.True);
        Assert.That(robot.ToggleConnection(robot.Connector, out string reason), Is.True, reason);
        Assert.That(robot.SolderStroke(robot.SolderJoint, session, 0, 1), Is.GreaterThan(0));
        foreach (var screw in original.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(original, false, out reason), Is.True, reason);
        foreach (var part in new[] { original, spare })
        {
            Assert.That(bench.DriveStand.TryLoad(robot, part, out reason), Is.True, reason);
            Assert.That(bench.DriveStand.RunTest(out reason), Is.True, reason);
            yield return new WaitUntil(() => !robot.IsOnDriveStand, TimeSpan.FromSeconds(6), () => Assert.Fail("Stand busy"));
        }
        Assert.That(robot.TryPlace(original, true, out reason), Is.True, reason);
        Tighten(original);
        Assert.That(robot.ToggleConnection(robot.Connector, out reason), Is.True, reason);
        Assert.That(robot.RunTest(out reason), Is.True, reason);
        yield return new WaitUntil(() => !robot.IsTesting, TimeSpan.FromSeconds(5), () => Assert.Fail("No reading"));
        Assert.That(robot.LastProbe, Is.EqualTo(ArmProbe.NoPower));
        Assert.That(RepairHintTarget.Resolve(robot, session.ActiveOrder, null, bench.DriveStand, bench.TestButton.transform),
            Is.SameAs(robot.Connector.transform), "Do not keep suggesting a test that already showed no power.");
        bench.Exit();
        yield return null;
        yield return Continue();
        Assert.That(robot.InspectedDrive, Is.SameAs(robot.InstalledDrive));
        Assert.That(robot.Findings, Does.Contain("вал заедает").And.Contain("вал вращается равномерно"));
        Assert.That(robot.LastProbe, Is.EqualTo(ArmProbe.NoPower));
        Assert.That(robot.SolderJoint.IsRepaired, Is.True);
        Assert.That(robot.ScrewTray.Count, Is.EqualTo(4));
    }

    [UnityTest]
    public IEnumerator OpenProbePersistsOnlyFinishedObservationsAndNeverWakesBoris()
    {
        yield return LoadOpenRobot(new IntroductionRepair { drive = IntroductionDrive.Replacement });
        Transform Shoulder() => robot.GetComponentsInChildren<Transform>().Single(t => t.name == "ShoulderPivot");
        var rest = Shoulder().localRotation;
        Assert.That(robot.Findings, Is.EqualTo("Питание есть"));
        Assert.That(robot.CanTransport(out _), Is.False);
        Assert.That(robot.RunTest(out string reason), Is.True, reason);
        Assert.That(robot.ToggleConnection(robot.Connector, out _), Is.False);
        robot.CancelTest();
        Assert.That(robot.LastProbe, Is.EqualTo(ArmProbe.None));
        Assert.That(robot.RunTest(out reason), Is.True, reason);
        yield return new WaitForSecondsRealtime(.75f);
        Assert.That(Quaternion.Angle(rest, Shoulder().localRotation), Is.LessThan(.1f));
        yield return new WaitUntil(() => !robot.IsTesting, TimeSpan.FromSeconds(5), () => Assert.Fail("No reading"));
        Assert.That(robot.LastProbe, Is.EqualTo(ArmProbe.Silent));
        Assert.That(robot.DiagnosisHelp(1), Does.Not.Contain("дорожк"));
        Assert.That(robot.DiagnosisHelp(2), Does.Contain("путь сигнала").And.Not.Contain("паяльник"));
        Assert.That(robot.DiagnosisHelp(3), Does.Contain("паяльник"));
        Assert.That(robot.JointFaultFound, Is.False);
        Assert.That(robot.SolderJoint.Progress, Is.Zero);
        Assert.That(robot.InspectJoint(robot.SolderJoint), Is.True);
        Assert.That(robot.ToggleConnection(robot.Connector, out reason), Is.True, reason);
        Assert.That(robot.CanRunTest(out reason), Is.False);
        Assert.That(reason, Does.Contain("разъём"));
        yield return null;
        yield return Continue();
        Assert.That(robot.Findings, Does.Contain("рука не отвечает").And.Contain("виден разрыв"));
        Assert.That(robot.HasDrivePower, Is.False);
        var spare = robot.InstalledDrive;
        foreach (var screw in spare.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(spare, false, out reason), Is.True, reason);
        Assert.That(robot.TryPlace(spare, true, out reason), Is.True, reason);
        Tighten(spare);
        Assert.That(robot.ScrewTray.Count, Is.EqualTo(4));
        Assert.That(robot.SolderStroke(robot.SolderJoint, session, 0, 1), Is.GreaterThan(0));
        Assert.That(robot.ToggleConnection(robot.Connector, out reason), Is.True, reason);
        var shoulder = Shoulder();
        var arm = shoulder.Find("Arm/ArmModel/BlenderMesh").GetComponent<MeshFilter>();
        Mesh original = arm.sharedMesh;
        Assert.That(robot.RunTest(out reason), Is.True, reason);
        yield return new WaitForSecondsRealtime(.80f);
        Assert.That(Quaternion.Angle(rest, Shoulder().localRotation), Is.GreaterThan(25f));
        Vector3 stroke = Quaternion.Inverse(rest) * Shoulder().localRotation * Vector3.right;
        Assert.That(stroke.y, Is.LessThan(-.4f), "The short probe should sweep away from the soldering station.");
        var wrist = shoulder.Find("ProbeWrist");
        Assert.That(wrist != null && wrist.gameObject.activeInHierarchy, Is.True);
        Assert.That(Quaternion.Angle(Quaternion.identity, wrist.localRotation), Is.LessThan(.1f),
            "The hand must wait until the shoulder has finished moving.");
        var hand = wrist.GetComponent<MeshFilter>().sharedMesh;
        ulong Count(Mesh mesh) => Enumerable.Range(0, mesh.subMeshCount)
            .Aggregate(0UL, (n, i) => n + mesh.GetIndexCount(i));
        Assert.That(Count(hand), Is.GreaterThan(0UL).And.LessThan(Count(original)));
        Assert.That(Count(hand) + Count(arm.sharedMesh), Is.EqualTo(Count(original)));
        yield return new WaitForSecondsRealtime(.33f);
        Assert.That(Quaternion.Angle(rest, shoulder.localRotation), Is.EqualTo(36f).Within(1f));
        Assert.That(Quaternion.Angle(Quaternion.identity, wrist.localRotation), Is.GreaterThan(25f));
        robot.CancelTest();
        Assert.That(wrist.gameObject.activeSelf, Is.False);
        Assert.That(arm.sharedMesh, Is.SameAs(original));
        Assert.That(Quaternion.Angle(rest, Shoulder().localRotation), Is.LessThan(.1f));
        Assert.That(robot.CompletedProbes, Is.Zero);
        Assert.That(robot.LastProbe, Is.EqualTo(ArmProbe.Silent));
        Assert.That(robot.RunTest(out reason), Is.True, reason);
        yield return new WaitUntil(() => !robot.IsTesting, TimeSpan.FromSeconds(5), () => Assert.Fail("No response"));
        Assert.That(arm.sharedMesh, Is.SameAs(original));
        Assert.That(wrist.gameObject.activeSelf, Is.False);
        yield return null;
        yield return Continue();
        Assert.That(robot.LastProbe, Is.EqualTo(ArmProbe.Response));
        Assert.That(robot.TestResult, Is.EqualTo(RobotTestResult.NotTested));
        Assert.That(robot.CanTalk || robot.HasSpoken || session.IsRepairComplete, Is.False);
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
