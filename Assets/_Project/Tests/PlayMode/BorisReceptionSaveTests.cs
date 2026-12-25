using System;
using System.Collections;
using System.IO;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class BorisReceptionSaveTests
{
    FileStream lockedSave;
    InputTestFixture input;

    [UnityTearDown]
    public IEnumerator LeaveBench()
    {
        if (input == null) yield break;
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
        input.TearDown();
        input = null;
    }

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
    public IEnumerator CompletedLegsDoNotTriggerTheRequestAgainOrDelayTheWalk()
    {
        yield return Continue(ReadyForWalk());
        var robot = Object.FindAnyObjectByType<WorkshopSession>().ActiveRobot;
        Assert.That(robot.HasSpoken && robot.CanTalk, Is.True);
        Assert.That(robot.BorisSubtitle, Is.Empty);
        Assert.That(robot.TryTalk(), Is.True);
        yield return new WaitForSecondsRealtime(.42f);
        var voice = robot.TalkAnchor.GetComponent<AudioSource>();
        Assert.That(voice.clip.name, Is.EqualTo("BorisFirstLine"));
        yield return new WaitUntil(() => robot.CanTalk || voice.clip.name == "BorisLegs",
            TimeSpan.FromSeconds(7), () => Assert.Fail("Replay never ended"));
        Assert.That(voice.clip.name, Is.EqualTo("BorisRecognition"));
        Assert.That(robot.BorisSubtitle, Is.Empty);
        Assert.That(robot.TryTalk(), Is.True);
        yield return new WaitForSecondsRealtime(.42f);
        Assert.That(voice.isPlaying, Is.True);
        Assert.That(robot.RunTest(out string reason), Is.True, reason);
        Assert.That(voice.isPlaying, Is.False);
        Assert.That(robot.BorisSubtitle, Is.Empty);
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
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
    public IEnumerator FirstPanoramaBelongsToTheRepairedHandBeforeReceptionOpens()
    {
        input = new InputTestFixture();
        input.Setup();
        InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        var ready = ReadyForWalk();
        ready.arrival = new FirstArrival.State { visited = true, packedByHand = true, casePlaced = true };
        yield return Continue(ready);
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        var player = Object.FindAnyObjectByType<PlayerController>();
        var robot = session.ActiveRobot;
        var view = player.View;
        var fov = view.fieldOfView;
        var eyes = view.transform.localPosition;
        var control = session.Opening.GetComponent<CoastReveal>();
        var label = Array.Find(Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include),
            text => text.name == "Hint");
        void Capture(string name) => MainMenuFlowTests.SaveFrame(view, label, "coast-" + name, true);
        session.Opening.Interact(control.Pendant);
        var bench = Object.FindAnyObjectByType<Workbench>();
        var controller = player.GetComponent<CharacterController>();
        controller.enabled = false;
        player.transform.SetPositionAndRotation(bench.transform.position + new Vector3(0, .04f, -1.7f), Quaternion.identity);
        controller.enabled = true;
        Physics.SyncTransforms();
        yield return null;
        yield return WorkshopTestInput.Interact(1.5f);
        Assert.That(bench.IsOccupied, Is.True);
        var buzzer = GameObject.Find("Personal tablet").GetComponent<AudioSource>();
        var roof = GameObject.Find("Roof").GetComponent<Renderer>();
        var housing = GameObject.Find("TaskPendant").GetComponentInChildren<Renderer>();
        var diffuser = GameObject.Find("Work light").GetComponent<Renderer>();
        Assert.That(diffuser.forceRenderingOff, Is.True);
        Assert.That(robot.RunTest(out string reason), Is.True, reason);
        Assert.That(roof.forceRenderingOff || housing.forceRenderingOff || diffuser.forceRenderingOff, Is.False);
        yield return new WaitForSeconds(.22f);
        Capture("first-look");
        yield return new WaitForSeconds(.63f);
        Capture("rise");
        yield return new WaitForSeconds(2.1f);
        Capture("standing");
        var face = robot.TalkAnchor.position;
        var sightline = new Ray(view.transform.position, face - view.transform.position);
        Assert.That(housing.bounds.IntersectRay(sightline, out float distance) &&
            distance < Vector3.Distance(view.transform.position, face), Is.False, "Lamp covers Boris");
        yield return new WaitForSeconds(2.5f);
        Capture("ramp");
        yield return new WaitForSeconds(1.45f);
        Capture("descent");
        Assert.That(roof.forceRenderingOff || housing.forceRenderingOff || diffuser.forceRenderingOff, Is.False);
        Assert.That(buzzer.isPlaying, Is.False);
        yield return new WaitUntil(() => robot.Walk.ShowingCoast, TimeSpan.FromSeconds(30),
            () => Assert.Fail($"Did not reach curtains at {robot.InspectionPivot.position}"));
        Assert.That(bench.IsOccupied, Is.True);
        Capture("00-approach");
        Assert.That(session.Opening.CurtainProgress, Is.Zero);
        yield return new WaitUntil(() => session.Opening.CurtainProgress > 0, TimeSpan.FromSeconds(5),
            () => Assert.Fail("No motor movement"));
        yield return new WaitForSeconds(.09f);
        Assert.That(control.Pendant.GetComponent<AudioSource>().isPlaying, Is.True);
        var theme = control.GetComponent<AudioSource>();
        Assert.That(theme.isPlaying, Is.True);
        Assert.That(theme.clip.length, Is.EqualTo(14.8f).Within(.05f));
        Assert.That(GameObject.Find("Old harbour light"), Is.Not.Null);
        var jaws = robot.InspectionPivot.Find("ShoulderPivot/Arm");
        Assert.That(Vector3.Distance(jaws.TransformPoint(1.03f, 0, 0), control.Button), Is.LessThan(.039f));
        Capture("01-button");
        Assert.That(session.Window.CanCallVisitor, Is.False);
        yield return new WaitForSeconds(1.33f);
        Capture("02-motor");
        yield return new WaitForSeconds(1.28f);
        Capture("03-window");
        yield return new WaitForSeconds(2.35f);
        Capture("04-title");
        var title = GameObject.Find("Coast title").GetComponent<UnityEngine.UI.Text>();
        var credit = GameObject.Find("Coast credit").GetComponent<UnityEngine.UI.Text>();
        Assert.That(title.text, Is.EqualTo("B.O.R.i.S."));
        Assert.That(title.color.a, Is.GreaterThan(.8f));
        Assert.That(credit.color.a, Is.Zero);
        Assert.That(session.Opening.CurtainProgress, Is.EqualTo(1f));
        Assert.That(session.IsIntroductionPending && session.Companion == null, Is.True);
        Assert.That(view.transform.position.z, Is.GreaterThan(3.4f));
        var start = robot.InspectionPivot.position;
        yield return new WaitUntil(() => credit.color.a > .99f,
            TimeSpan.FromSeconds(6), () => Assert.Fail("Missing team credit"));
        Assert.That(title.text, Is.EqualTo("B.O.R.i.S."));
        Assert.That(title.color.a, Is.EqualTo(1f));
        Assert.That(credit.text, Is.EqualTo("created by THE BOIZ"));
        Assert.That(credit.rectTransform.position.x, Is.EqualTo(title.rectTransform.position.x).Within(1f));
        Assert.That(credit.rectTransform.position.y, Is.LessThan(title.rectTransform.position.y));
        Assert.That(credit.resizeTextMaxSize, Is.LessThan(title.resizeTextMaxSize));
        Capture("04b-team");
        Assert.That(buzzer.isPlaying, Is.False);
        yield return new WaitUntil(() => credit.color.a < .5f,
            TimeSpan.FromSeconds(6), () => Assert.Fail("Credits stayed on screen"));
        Assert.That(title.color.a, Is.EqualTo(credit.color.a).Within(.01f));
        yield return new WaitForSeconds(1.15f);
        Assert.That(title.color.a, Is.Zero);
        Assert.That(credit.color.a, Is.Zero);
        Assert.That(view.transform.position.z, Is.GreaterThan(3.4f));
        Capture("04c-sea");
        Assert.That(session.Window.CanCallVisitor, Is.False);
        Assert.That(robot.InspectionPivot.position, Is.EqualTo(start));
        yield return new WaitUntil(() => robot.InspectionPivot.position.x < start.x - 1.75f,
            TimeSpan.FromSeconds(8), () => Assert.Fail("Did not leave switch"));
        Capture("05-return");
        yield return new WaitForSeconds(2.3f);
        Capture("05b-aisle");
        Assert.That(title.gameObject.activeSelf, Is.False);
        Assert.That(credit.gameObject.activeSelf, Is.False);
        yield return new WaitUntil(() => robot.Walk.RepairingTerminal, TimeSpan.FromSeconds(12),
            () => Assert.Fail("Boris missed the terminal"));
        yield return new WaitForSeconds(1.28f);
        Capture("05c-plug");
        Assert.That(Vector3.Distance(jaws.TransformPoint(1.03f, 0, 0), robot.Walk.TerminalContact), Is.LessThan(.04f));
        Assert.That(session.Window.TerminalReady, Is.False);
        yield return new WaitUntil(() => session.Companion != null && !player.IsReturning, TimeSpan.FromSeconds(14),
            () => Assert.Fail("Did not open reception"));
        Assert.That(session.Window.TerminalReady, Is.True);
        Assert.That(bench.IsOccupied, Is.False);
        Assert.That(view.fieldOfView, Is.EqualTo(fov).Within(.01f));
        Assert.That(view.transform.localPosition, Is.EqualTo(eyes));
        Assert.That(session.Companion, Is.SameAs(robot));
        Assert.That(control.Pendant.GetComponent<AudioSource>().isPlaying, Is.False);
        Assert.That(control.GetComponent<AudioSource>().isPlaying, Is.False);
        Assert.That(session.Window.CanCallVisitor, Is.True);
        Assert.That(session.OfferedOrder.OrderId, Is.EqualTo("A-001"));
        yield return new WaitUntil(() => buzzer.isPlaying, TimeSpan.FromSeconds(4), () => Assert.Fail("Reminder did not resume"));
        yield return new WaitForSeconds(1.68f);
        MainMenuFlowTests.AssertDialogue(label, robot.BorisSubtitle);
        Capture("06-counter");
        Assert.That(robot.BorisSubtitle, Does.Contain("Мира"));
    }

    [UnityTest]
    public IEnumerator ReloadMidWalkAndRetryLockedFinalSaveKeepsOneBorisAndTheSameOrder()
    {
        var saved = ReadyForWalk();
        saved.coast = new CoastalWeather.State { started = true, hour = 21.4f };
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
        Assert.That(session.Opening.AwaitingBoris, Is.True);
        Assert.That(session.Opening.CurtainProgress, Is.Zero);
        var ramp = Object.FindAnyObjectByType<BorisRamp>();
        var player = Object.FindAnyObjectByType<PlayerController>();
        var controller = player.GetComponent<CharacterController>();
        controller.enabled = false;
        Vector3 outsidePath = player.transform.position;
        player.transform.position = ramp.Counter + Vector3.up * .05f;
        controller.enabled = true;
        Assert.That(robot.RunTest(out reason), Is.True, reason);
        yield return new WaitUntil(() => robot.Walk.WaitingForPlayer, TimeSpan.FromSeconds(55),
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
        Assert.That(session.Opening.AwaitingBoris, Is.True);
        Assert.That(session.Opening.CurtainProgress, Is.Zero);
        Assert.That(session.ActiveOrderId, Is.EqualTo(saved.activeInstance));
        Assert.That(robot.InspectionPivot.position, Is.EqualTo(seated));
        Assert.That(session.Window.CanCallVisitor, Is.False);
        // Step out to the lift before repeating. The view must still return to
        // the same eyes, and this must not move the player through the door.
        controller.enabled = false;
        player.transform.position = session.Opening.CorridorStart.position;
        controller.enabled = true;
        Vector3 corridorEye = player.View.transform.localPosition;
        Assert.That(robot.RunTest(out reason), Is.True, reason);
        yield return new WaitUntil(() => session.Opening.CurtainProgress > 0, TimeSpan.FromSeconds(35),
            () => Assert.Fail("Retry never reached curtains"));
        yield return new WaitForSeconds(5.08f);
        var night = GameObject.Find("Coast title").GetComponent<UnityEngine.UI.Text>();
        var credit = GameObject.Find("Coast credit").GetComponent<UnityEngine.UI.Text>();
        Assert.That(night.text, Is.EqualTo("B.O.R.i.S."));
        Assert.That(night.color.r, Is.GreaterThan(.9f));
        Assert.That(credit.color.a, Is.Zero, "Credit remained visible on retry");
        MainMenuFlowTests.SaveFrame(player.View, night, "coast-07-night", true);
        yield return new WaitUntil(() => credit.color.a >= 1f, TimeSpan.FromSeconds(6),
            () => Assert.Fail("Missing team credit on retry"));
        Assert.That(credit.color, Is.EqualTo(night.color));
        MainMenuFlowTests.SaveFrame(player.View, night, "coast-07b-team-night", true);
        yield return new WaitUntil(() => session.Companion != null, TimeSpan.FromSeconds(55),
            () => Assert.Fail("Retry never opened reception"));
        Assert.That(credit.gameObject.activeSelf || night.gameObject.activeSelf, Is.False);
        Assert.That(player.transform.position.z, Is.EqualTo(session.Opening.CorridorStart.position.z).Within(.05f));
        Assert.That(player.View.transform.localPosition, Is.EqualTo(corridorEye));
        Assert.That(session.Companion, Is.SameAs(robot));
        Assert.That(session.Opening.AwaitingBoris, Is.False);
        Assert.That(session.Opening.CurtainProgress, Is.EqualTo(1));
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
        Assert.That(session.Opening.AwaitingBoris, Is.False);
        Assert.That(session.Opening.CurtainProgress, Is.EqualTo(1));
        Assert.That(session.TryOpenReception(session.Companion, out _), Is.False);
        Assert.That(session.TryReloadProgress(out _), Is.False);
        Assert.That(Object.FindObjectsByType<RobotRepair>().Length, Is.EqualTo(2));
        Assert.That(session.ActiveOrderId, Is.EqualTo(saved.activeInstance));
    }
}
