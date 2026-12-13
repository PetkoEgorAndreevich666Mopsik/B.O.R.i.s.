using System;
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class BorisReceptionSaveTests
{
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
        var store = new WorkshopProgressStore(WorkshopProgressStore.IntroductionPath, 2);
        Assert.That(store.TryReset(saved, out string reason), Is.True, reason);
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
        Object.FindAnyObjectByType<MainMenu>().ContinueIntroduction();
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "WorkshopPrototype",
            TimeSpan.FromSeconds(20), () => Assert.Fail("Workshop did not load"));
        yield return null;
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
