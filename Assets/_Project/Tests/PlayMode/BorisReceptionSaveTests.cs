using System;
using System.Collections;
using System.IO;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class BorisReceptionSaveTests
{
    FileStream lockedSave;

    [TearDown]
    public void UnlockSave()
    {
        lockedSave?.Dispose();
        lockedSave = null;
    }

    static WorkshopProgress ReadyForWalk() => new()
    {
        version = 2,
        nextOrder = "boris-introduction",
        activeOrder = "boris-introduction",
        activeInstance = Guid.NewGuid().ToString("N"),
        hasSolderingStation = true,
        introductionAtWorkbench = true,
        introductionCleanZones = 7,
        introductionRepair = new IntroductionRepair
        {
            drive = IntroductionDrive.Replacement, powerObserved = true, soldered = true,
            tested = true, spoken = true, seatedLimbs = 7, weldedLimbs = 7
        }
    };

    [Test]
    public void WeldsRequireMatchingSeatsAndCompletedConversation()
    {
        var saved = ReadyForWalk();
        for (int seats = -1; seats <= 8; seats++)
        for (int welds = -1; welds <= 8; welds++)
        {
            saved.introductionRepair.seatedLimbs = seats;
            saved.introductionRepair.weldedLimbs = welds;
            bool valid = seats >= 0 && seats <= 7 && welds >= 0 && (welds & seats) == welds;
            Assert.That(saved.IsValid, Is.EqualTo(valid), $"seated {seats}, welded {welds}");
        }
        saved = ReadyForWalk();
        saved.introductionRepair.spoken = false;
        Assert.That(saved.IsValid, Is.False);
        saved.introductionRepair.spoken = true;
        saved.introductionCleanZones = 3;
        Assert.That(saved.IsValid, Is.False);
        saved = ReadyForWalk();
        saved.introductionAtWorkbench = false;
        saved.introductionCleanZones = 0;
        saved.introductionRepair = new IntroductionRepair { seatedLimbs = 1 };
        Assert.That(saved.IsValid, Is.False, "A body still on the belt cannot have attached limbs.");
    }

    static IEnumerator Continue(WorkshopProgress saved)
    {
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(saved, out string reason), Is.True, reason);
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
        Object.FindAnyObjectByType<MainMenu>().ContinueIntroduction();
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "CoastalWorkshop",
            TimeSpan.FromSeconds(20), () => Assert.Fail("Workshop did not load"));
        yield return null;
    }

    [UnityTest]
    public IEnumerator MissingAnyOneWeldPreventsLaunchAfterContinue()
    {
        for (int bit = 1; bit <= 4; bit <<= 1)
        {
            // Unload the previous session before writing the next fixture. Coastal weather
            // checkpoints the outgoing session on disable.
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
            var saved = ReadyForWalk();
            saved.introductionRepair.weldedLimbs &= ~bit;
            yield return Continue(saved);
            var session = Object.FindAnyObjectByType<WorkshopSession>();
            var robot = session.ActiveRobot;
            Assert.That(robot.SeatedLimbs, Is.EqualTo(7));
            Assert.That(robot.WeldedLimbs, Is.EqualTo(7 ^ bit));
            Assert.That(robot.NextMount.Seated && !robot.NextMount.Welded, Is.True);
            Assert.That(robot.CanRunTest(out _), Is.False);
            Assert.That(robot.RunTest(out string reason), Is.False);
            Assert.That(reason, Does.Contain(robot.NextMount.Label));
            Assert.That(robot.Walk.IsWalking || session.Window.CanCallVisitor, Is.False);
        }
    }

    [UnityTest]
    public IEnumerator ReloadMidWalkAndRetryLockedFinalSaveKeepsOneBorisAndTheSameOrder()
    {
        var saved = ReadyForWalk();
        yield return Continue(saved);
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        var robot = session.ActiveRobot;
        Vector3 seated = robot.InspectionPivot.position;
        Assert.That(robot.RunTest(out string reason), Is.True, reason);
        yield return new WaitUntil(() => robot.InspectionPivot.position.x > seated.x + .7f,
            TimeSpan.FromSeconds(10), () => Assert.Fail("Did not reach table edge"));
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
        Object.FindAnyObjectByType<MainMenu>().ContinueIntroduction();
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "CoastalWorkshop",
            TimeSpan.FromSeconds(20), () => Assert.Fail("Could not resume walk checkpoint"));
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        robot = session.ActiveRobot;
        Assert.That(session.ActiveOrderId, Is.EqualTo(saved.activeInstance));
        Assert.That(robot.InspectionPivot.position, Is.EqualTo(seated));
        Assert.That(robot.WeldedLimbs, Is.EqualTo(7));
        Assert.That(robot.Leaving || session.Window.CanCallVisitor, Is.False);
        var ramp = Object.FindAnyObjectByType<BorisRamp>();
        var player = Object.FindAnyObjectByType<PlayerController>();
        var controller = player.GetComponent<CharacterController>();
        controller.enabled = false;
        Vector3 outsidePath = player.transform.position;
        player.transform.position = ramp.Counter + Vector3.up * .05f;
        controller.enabled = true;
        Assert.That(robot.RunTest(out reason), Is.True, reason);
        yield return new WaitUntil(() => robot.Walk.WaitingForPlayer, TimeSpan.FromSeconds(32),
            () => Assert.Fail("Player at counter should stop Boris"));
        Assert.That(Vector3.Distance(robot.InspectionPivot.position, ramp.Counter), Is.LessThan(2f));
        Assert.That(session.Window.StatusText, Is.EqualTo("ПОДГОТОВКА К ОТКРЫТИЮ"));
        lockedSave = new FileStream(session.SavePath, FileMode.Open, FileAccess.Read, FileShare.None);
        controller.enabled = false;
        player.transform.position = outsidePath;
        controller.enabled = true;
        float deadline = Time.realtimeSinceStartup + 10f;
        while (session.IsBorisWalking && Time.realtimeSinceStartup < deadline) yield return null;
        UnlockSave();
        Assert.That(session.IsBorisWalking, Is.False,
            $"Blocked save never returned to bench. Boris {robot.InspectionPivot.position}, player {player.transform.position}, waiting {robot.Walk.WaitingForPlayer}, {session.SaveStatus}");
        Assert.That(session.SaveStatus, Does.Contain("Повторите"));
        Assert.That(session.ActiveOrderId, Is.EqualTo(saved.activeInstance));
        Assert.That(robot.InspectionPivot.position, Is.EqualTo(seated));
        Assert.That(session.Window.CanCallVisitor, Is.False);
        Assert.That(robot.RunTest(out reason), Is.True, reason);
        yield return new WaitUntil(() => session.Companion != null, TimeSpan.FromSeconds(32),
            () => Assert.Fail("Retry never opened reception"));
        Assert.That(session.Companion, Is.SameAs(robot));
        Assert.That(session.Window.CanCallVisitor, Is.True);
        Assert.That(Object.FindObjectsByType<RobotRepair>().Length, Is.EqualTo(1));
        var store = new WorkshopProgressStore(session.SavePath, 2);
        Assert.That(store.TryLoad(out var data, out reason), Is.True, reason);
        Assert.That(data.lastDeliveredInstance, Is.EqualTo(saved.activeInstance));
        Assert.That(data.nextOrder, Is.EqualTo("A-001"));
        Assert.That(data.activeOrder, Is.Empty);
        Assert.That(data.balance + data.completedOrders, Is.Zero);
    }

    [UnityTest]
    public IEnumerator CompleteWeldsAreNotEvidenceOfArrival()
    {
        var saved = ReadyForWalk();
        yield return Continue(saved);
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        var robot = session.ActiveRobot;
        Assert.That(robot, Is.Not.Null, session.SaveStatus);
        Assert.That(robot.SeatedLimbs, Is.EqualTo(7));
        Assert.That(robot.WeldedLimbs, Is.EqualTo(7));
        Assert.That(session.TryOpenReception(robot, out _), Is.False);
        Assert.That(session.Window.CanCallVisitor, Is.False);
        Assert.That(session.ActiveOrderId, Is.EqualTo(saved.activeInstance));
        Assert.That(session.Companion, Is.Null);
        Assert.That(session.TryDeliverOrder(saved.activeInstance, out _), Is.False);
    }

    [UnityTest]
    public IEnumerator ResumingMiraKeepsExactlyOneCompanionOutsideTheOrder()
    {
        var saved = new WorkshopProgress
        {
            version = 2, nextOrder = "A-001", activeOrder = "A-001", activeInstance = Guid.NewGuid().ToString("N"),
            activeReward = 100, hasSolderingStation = true, lastDeliveredInstance = Guid.NewGuid().ToString("N")
        };
        yield return Continue(saved);
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.ActiveOrderId, Is.EqualTo(saved.activeInstance), session.SaveStatus);
        Assert.That(session.ActiveRobot, Is.SameAs(session.Transport.Robot));
        Assert.That(session.ActiveRobot.IsIntroduction, Is.False);
        Assert.That(session.Companion, Is.Not.Null);
        Assert.That(session.Companion, Is.Not.SameAs(session.ActiveRobot));
        Assert.That(session.Companion.GetComponentInParent<Workbench>(), Is.Null);
        Assert.That(session.Companion.Walk.AtCounter, Is.True);
        Assert.That(session.TryOpenReception(session.Companion, out _), Is.False);
        Assert.That(session.TryReloadProgress(out _), Is.False);
        Assert.That(Object.FindObjectsByType<RobotRepair>().Length, Is.EqualTo(2));
        Assert.That(session.ActiveOrderId, Is.EqualTo(saved.activeInstance));
    }
}
