#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class FirstArrivalTests
{
    readonly InputTestFixture input = new();
    WorkshopSession session;
    PlayerController player;
    FirstArrival Arrival => session.Arrival;
    Collider Case => GameObject.Find("Master's case").GetComponent<Collider>();
    Collider Screen => GameObject.Find("TerminalHousing").GetComponent<Collider>();

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        input.Setup();
        InputSystem.AddDevice<Mouse>();
        InputSystem.AddDevice<Keyboard>();
        yield return Load();
    }

    IEnumerator Load()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/CoastalWorkshop.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        player = Object.FindAnyObjectByType<PlayerController>();
        Assert.That(session.IsProgressReady, Is.True, session.SaveStatus);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/main_menu.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        input.TearDown();
    }

    void Capture(string name)
    {
        var title = Arrival.transform.Find("Arrival").GetComponentInChildren<Text>(true);
        MainMenuFlowTests.SaveFrame(player.View, title, "entry-" + name, true);
    }

    IEnumerator Press(UnityEngine.InputSystem.Controls.ButtonControl control)
    {
        input.Press(control, queueEventOnly: true);
        yield return null;
        yield return null;
        input.Release(control, queueEventOnly: true);
        yield return null;
        yield return null;
    }

    IEnumerator AimAt(Collider target)
    {
        var destination = target.bounds.center;
        player.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(destination - player.transform.position, Vector3.up));
        float pitch = Quaternion.LookRotation(destination - player.View.transform.position).eulerAngles.x;
        typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(player, pitch > 180 ? pitch - 360 : pitch);
        Physics.SyncTransforms();
        yield return null;
        yield return null;
        Assert.That(Physics.Raycast(player.View.transform.position, player.View.transform.forward, out var hit, 3f,
            ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(hit.collider, Is.EqualTo(target));
    }

    [UnityTest]
    public IEnumerator LiftToTabletWithEarlyOpeningAndResume()
    {
        Assert.That(Arrival.InPrelude, Is.True);
        var audio = Arrival.GetComponent<AudioSource>();
        Assert.That(audio.clip.name, Is.EqualTo("Freight lift"));
        yield return new WaitForSeconds(2);
        Capture("01-dial");
        yield return new WaitForSeconds(4);
        Capture("02-case");
        yield return new WaitForSeconds(3.55f);
        Capture("02b-doors");
        Assert.That(Mathf.Abs(player.View.transform.right.y), Is.LessThan(.01f), "The lift pan tilted the horizon");
        yield return new WaitForSeconds(1.65f);
        Assert.That(Arrival.InPrelude, Is.False);
        Assert.That(audio == null, Is.True);
        Assert.That(player.View.transform.localRotation, Is.EqualTo(Quaternion.identity));
        yield return AimAt(Case);
        yield return Press(Mouse.current.leftButton);
        Assert.That(Arrival.Progress.caseOpen, Is.True);
        yield return new WaitForSeconds(.6f);
        Capture("03-tools");
        yield return Load();
        Assert.That(Arrival.InPrelude, Is.False);
        Assert.That(Arrival.Progress.caseOpen, Is.True);
        Assert.That(Arrival.Progress.tabletTaken, Is.False);
        yield return AimAt(Case);
        yield return Press(Mouse.current.leftButton);
        Assert.That(Arrival.Progress.tabletTaken, Is.True);
        Capture("04-offline");
        yield return Press(Keyboard.current.enterKey);
        Assert.That(Arrival.IsPresenting || Arrival.Connected, Is.False);
        session.Opening.Interact(GameObject.Find("Main light switch").GetComponent<Collider>());
        yield return null;
        yield return Press(Keyboard.current.tabKey);
        Assert.That(Arrival.IsPresenting, Is.True);
        Capture("05-network");
        yield return Press(Keyboard.current.enterKey);
        Assert.That(Arrival.Connected, Is.True);
        Assert.That(session.VisitorRobot, Is.Null);
        yield return Load();
        Assert.That(Arrival.Connected, Is.True);
        Assert.That(session.Opening.HasStartedShift, Is.True);
        Assert.That(Arrival.Progress.messageSeen, Is.False);
    }

    [UnityTest]
    public IEnumerator ReturnToLiftLeavesOneCaseWithinReachInWorkshop()
    {
        yield return Press(Keyboard.current.spaceKey);
        yield return Load();
        Assert.That(Arrival.InPrelude || session.Opening.HasStartedShift || Arrival.Progress.caseOpen, Is.False);
        var body = player.GetComponent<CharacterController>();
        float start = session.Opening.CorridorStart.position.z;
        float threshold = session.Opening.EntryDoor.transform.position.z;
        yield return Approach(threshold - 1.3f);
        Assert.That(session.Opening.EntryDoor.TryToggle(body), Is.True);
        yield return new WaitForSeconds(.65f);
        Assert.That(session.Opening.EntryDoor.OpenFraction, Is.GreaterThan(.95f));
        yield return Approach(-3.62f);
        var firstLocation = Case.bounds.center;
        Assert.That(firstLocation.z, Is.GreaterThan(-6));
        yield return Approach(start);
        Assert.That(Case.bounds.center, Is.EqualTo(firstLocation));
        yield return Press(Keyboard.current.tabKey);
        Assert.That(Arrival.Connected || Arrival.IsPresenting, Is.False);
        yield return Approach(-3.62f);
        yield return AimAt(Screen);
        yield return Press(Mouse.current.leftButton);
        Assert.That(player.GetComponent<InteractionController>().IsAtEquipmentShop || Arrival.IsPresenting, Is.False);
        session.Opening.Interact(GameObject.Find("Main light switch").GetComponent<Collider>());
        yield return AimAt(Case);
        Capture("08-room");
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.55f);
        yield return Press(Mouse.current.leftButton);
        Assert.That(Arrival.IsPresenting, Is.True);
        yield return Click("Confirm");
        Assert.That(Arrival.Connected, Is.True);
        Assert.That(Arrival.IsPresenting, Is.False);
        yield return AimAt(Screen);
        yield return Press(Mouse.current.leftButton);
        Capture("09-mail");
        yield return Click("Confirm");
        Assert.That(Arrival.IsPresenting, Is.True);
        yield return Click("Confirm");
        Assert.That(Arrival.Progress.messageRead, Is.True);
        Assert.That(session.VisitorRobot, Is.Null);

        IEnumerator Approach(float z)
        {
            // Keep each CharacterController sweep short as it crosses the sill.
            for (int i = 0; i < 80 && Mathf.Abs(body.transform.position.z - z) > .025f; i++)
            {
                body.Move(Vector3.forward * Mathf.Clamp(z - body.transform.position.z, -.17f, .17f));
                yield return null;
            }
            yield return null;
            Physics.SyncTransforms();
            Assert.That(body.transform.position.z, Is.EqualTo(z).Within(.1f), $"Stopped at {body.transform.position}");
        }
    }

    IEnumerator Click(string name)
    {
        var target = Arrival.transform.Find("Arrival/Modal/Reader/" + name);
        var mouse = Mouse.current;
        var point = RectTransformUtility.WorldToScreenPoint(null, target.position);
        InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState
            { position = point, delta = point - mouse.position.ReadValue() });
        yield return null;
        yield return null;
        yield return Press(mouse.leftButton);
    }

    [UnityTest]
    public IEnumerator AfterOpeningMailRemainsSeparateFromTerminalAndCallButton()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/main_menu.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
            { version = 2, nextOrder = "A-001", hasSolderingStation = true }, out var reason), Is.True, reason);
        yield return Load();
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = new(-2.85f, .03f, -3.51f);
        body.enabled = true;
        var mail = GameObject.Find("Incoming mail").GetComponent<Collider>();
        yield return AimAt(mail);
        Assert.That(Arrival.ActionFor(mail), Does.Contain("Архив"));
        yield return Press(Mouse.current.leftButton);
        Assert.That(Arrival.IsPresenting, Is.True);
        Assert.That(Arrival.transform.Find("Arrival/Modal/Reader/Close").gameObject.activeSelf, Is.False);
        yield return Press(Keyboard.current.escapeKey);
        Assert.That(Arrival.Progress.messageRead, Is.True);
        yield return AimAt(Screen);
        Assert.That(Arrival.ActionFor(Screen), Is.Empty);
        yield return Press(Mouse.current.leftButton);
        Assert.That(player.GetComponent<InteractionController>().IsAtEquipmentShop, Is.True);
        yield return Press(Keyboard.current.escapeKey);
        Assert.That(session.Window.CanCallVisitor, Is.True);
        Assert.That(session.VisitorRobot, Is.Null);
        Assert.That(Arrival.ActionFor(session.Window.SendButton), Is.Empty);
    }

    [UnityTest]
    public IEnumerator MessageSkipReadAndConnectAfterCall()
    {
        yield return Press(Keyboard.current.escapeKey);
        Assert.That(Arrival.InPrelude, Is.False);
        session.Opening.Interact(GameObject.Find("Main light switch").GetComponent<Collider>());
        yield return null;
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = new(-2.85f, .03f, -3.51f);
        body.enabled = true;
        yield return AimAt(Screen);
        Capture("06-terminal");
        yield return Press(Mouse.current.leftButton);
        Assert.That(Arrival.IsPresenting, Is.True);
        yield return Press(Keyboard.current.escapeKey);
        Assert.That(Arrival.Progress.messageSeen && !Arrival.Progress.messageRead, Is.True);
        yield return Press(Mouse.current.leftButton);
        Capture("07-mira");
        yield return Press(Keyboard.current.enterKey);
        Assert.That(Arrival.Progress.messageRead, Is.True);
        Assert.That(session.Window.TrySend(out var reason), Is.True, reason);
        yield return new WaitUntil(() => !session.Window.IsBusy, System.TimeSpan.FromSeconds(12), () => Assert.Fail("Belt"));
        var robot = session.VisitorRobot;
        Assert.That(robot, Is.Not.Null);
        yield return AimAt(Case);
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.61f);
        yield return Press(Mouse.current.leftButton);
        yield return Press(Keyboard.current.enterKey);
        Assert.That(Arrival.Connected, Is.True);
        Assert.That(session.VisitorRobot, Is.SameAs(robot));
        Assert.That(session.ActiveOrder, Is.Null);
        yield return Load();
        Assert.That(Arrival.Connected && Arrival.Progress.messageRead, Is.True);
        Assert.That(session.VisitorRobot, Is.Not.Null);
        Assert.That(session.Window.CanCallVisitor, Is.False);
        Assert.That(session.ActiveOrder, Is.Null);
    }
}
#endif
