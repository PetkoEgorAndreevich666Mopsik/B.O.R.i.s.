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
        Physics.SyncTransforms();
        var destination = target.bounds.center;
        player.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(destination - player.transform.position, Vector3.up));
        float pitch = Quaternion.LookRotation(destination - player.View.transform.position).eulerAngles.x;
        typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(player, pitch > 180 ? pitch - 360 : pitch);
        Physics.SyncTransforms();
        yield return null;
        yield return null;
        Assert.That(Physics.Raycast(player.View.transform.position, player.View.transform.forward, out var hit, 3f,
            ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore), Is.True,
            $"Ray missed {target.name} at {target.bounds}, eye {player.View.transform.position}, look {player.View.transform.forward}, expected {destination}");
        Assert.That(hit.collider, Is.EqualTo(target));
    }

    IEnumerator Pocket(string name, string shot)
    {
        var item = GameObject.Find(name);
        yield return AimAt(item.GetComponent<Collider>());
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.78f);
        Assert.That(Arrival.IsPresenting, Is.True, name);
        Capture(shot);
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.4f);
        Assert.That(Arrival.IsPresenting || item.activeInHierarchy, Is.False, name);
    }

    IEnumerator TakeCase()
    {
        yield return AimAt(Case);
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.72f);
        Assert.That(Arrival.Progress.caseCarried, Is.True);
        var gates = session.Opening.CorridorStart.Find("Lift gate");
        Assert.That(gates.gameObject.activeSelf, Is.True);
        yield return AimForward();
        yield return new WaitForSeconds(1.34f);
        Capture("04a-gates");
        yield return new WaitForSeconds(1.2f);
        Assert.That(gates.gameObject.activeSelf, Is.False);
        Assert.That(Arrival.GetComponent<AudioSource>().isPlaying, Is.False);
        Capture("04b-corridor");
    }

    IEnumerator AimForward()
    {
        player.transform.rotation = Quaternion.identity;
        typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(player, 0f);
        yield return null;
        yield return null;
    }

    [UnityTest]
    public IEnumerator LiftToTabletWithEarlyOpeningAndResume()
    {
        Assert.That(Arrival.InPrelude, Is.True);
        var motor = Arrival.GetComponent<AudioSource>();
        Assert.That(motor.clip.name, Is.EqualTo("FreightLift"));
        yield return new WaitForSeconds(2);
        foreach (var label in Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
            Assert.That(label.text, Does.Not.Contain("Деньги и покупки"), label.name);
        Capture("01-cabin");
        yield return new WaitForSeconds(2.32f);
        Capture("02-case");
        yield return new WaitForSeconds(1.64f);
        Assert.That(Arrival.InPrelude, Is.False);
        Assert.That(session.RoomGoal, Is.Empty);
        Assert.That(Mathf.Abs(player.View.transform.right.y), Is.LessThan(.01f));
        Assert.That(motor.isPlaying, Is.True);
        yield return Pocket("Lease", "03a-lease");
        Assert.That(Arrival.Progress.leaseTaken, Is.True);
        Assert.That(Arrival.Progress.keyTaken || Arrival.Progress.caseCarried, Is.False);
        yield return Load();
        Assert.That(Arrival.InPrelude, Is.False);
        Assert.That(GameObject.Find("Lease"), Is.Null);
        Assert.That(Arrival.Progress.leaseTaken, Is.True);
        yield return Pocket("C-07 key", "03b-key");
        yield return Pocket("Harbour print", "03c-photo");
        Assert.That(Arrival.GetComponent<AudioSource>().isPlaying, Is.True);
        yield return TakeCase();
        yield return Load();
        Assert.That(Arrival.Progress.caseCarried && Arrival.Progress.keyTaken, Is.True);
        Assert.That(Case.enabled, Is.False);
        Assert.That(GameObject.Find("Lift gate"), Is.Null);

        var body = player.GetComponent<CharacterController>();
        float start = session.Opening.CorridorStart.position.z;
        var door = session.Opening.EntryDoor;
        float threshold = door.transform.position.z;
        yield return Approach(start + 2.5f);
        Capture("05-door");
        yield return Approach(threshold - 1.23f);
        yield return AimAt(door.GetComponent<Collider>());
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.64f);
        Capture("06-lock");
        Assert.That(door.OpenFraction, Is.Zero);
        yield return new WaitForSeconds(1.18f);
        Assert.That(Arrival.Progress.unlocked && door.OpenFraction > .95f, Is.True);
        yield return Approach(-3.62f);
        yield return AimAt(Screen);
        yield return Press(Mouse.current.leftButton);
        Assert.That(player.GetComponent<InteractionController>().IsAtEquipmentShop || Arrival.IsPresenting, Is.False);
        session.Opening.Interact(GameObject.Find("Main light switch").GetComponent<Collider>());
        yield return AimAt(session.Window.SendButton);
        yield return Press(Mouse.current.leftButton);
        Assert.That(session.VisitorRobot == null && !session.Window.IsBusy, Is.True, "Hands full");
        yield return AimAt(GameObject.Find("Suitcase stand").GetComponent<Collider>());
        Capture("07-stand");
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.7f);
        Assert.That(Arrival.Progress.casePlaced && !Arrival.Progress.caseCarried, Is.True);
        Assert.That(Arrival.Progress.buzzPending, Is.True);
        var firstLocation = Case.bounds.center;
        yield return new WaitForSeconds(.97f);
        Assert.That(GameObject.Find("Workshop audio/TabletBuzz").GetComponent<AudioSource>().isPlaying, Is.True);
        Assert.That(Arrival.Progress.buzzPending, Is.False);
        yield return Approach(start);
        Assert.That(Case.bounds.center, Is.EqualTo(firstLocation));
        yield return Approach(-3.62f);
        yield return AimAt(Case);
        Capture("08-room");
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.65f);
        Capture("08b-open");
        yield return Load();
        Assert.That(Arrival.Progress.caseOpen && Arrival.Progress.casePlaced, Is.True);
        Assert.That(Arrival.Progress.tabletTaken, Is.False);
        body = player.GetComponent<CharacterController>();
        body.enabled = false;
        body.transform.position = new(-2.85f, .03f, -3.51f);
        body.enabled = true;
        yield return AimAt(Case);
        yield return Press(Mouse.current.leftButton);
        Assert.That(Arrival.IsPresenting, Is.True);
        Capture("09-network");
        yield return Click("Confirm");
        Assert.That(Arrival.Connected && Arrival.IsPresenting, Is.True);
        yield return Load();
        Assert.That(Arrival.Connected && !Arrival.Progress.messageSeen, Is.True);
        yield return Press(Keyboard.current.tabKey);
        Assert.That(Arrival.IsPresenting, Is.True);
        Capture("10-mail");
        yield return Click("Confirm");
        Capture("11-letter");
        yield return Click("Confirm");
        Assert.That(Arrival.Progress.messageRead && !Arrival.IsPresenting, Is.True);
        Assert.That(session.VisitorRobot, Is.Null);
        yield return Load();
        Assert.That(Arrival.Connected && Arrival.Progress.messageRead, Is.True);
        Assert.That(session.Opening.HasStartedShift, Is.True);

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
    public IEnumerator ResumingBeforeTheBuzzDoesNotShakeAnEmptyCase()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/main_menu.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "boris-introduction", hasSolderingStation = true,
            arrival = new FirstArrival.State { visited = true, packedByHand = true, casePlaced = true,
                caseOpen = true, buzzPending = true },
            coast = new CoastalWeather.State { started = true, hour = 10 }
        }, out var reason), Is.True, reason);
        yield return Load();
        var lid = Case.transform.Find("Hinged lid");
        var pose = lid.localPosition;
        Arrival.Interact(Case);
        Assert.That(Arrival.Progress.tabletTaken && Arrival.IsPresenting, Is.True);
        yield return new WaitForSeconds(1.1f);
        Assert.That(Arrival.Progress.buzzPending, Is.False);
        Assert.That(lid.localPosition, Is.EqualTo(pose));
        Assert.That(GameObject.Find("Workshop audio/TabletBuzz").GetComponent<AudioSource>().spatialBlend, Is.Zero);
        yield return Press(Keyboard.current.escapeKey);
        yield return Load();
        Assert.That(Arrival.Progress.tabletTaken && !Arrival.Progress.buzzPending, Is.True);
    }

    [UnityTest]
    public IEnumerator UnpoweredTabletConnectsAfterPlacementAndMailCanBeSkipped()
    {
        yield return Press(Keyboard.current.escapeKey);
        Assert.That(Arrival.InPrelude, Is.False);
        yield return Pocket("Harbour print", "03c-photo");
        yield return Pocket("C-07 key", "03b-key");
        yield return Pocket("Lease", "03a-lease");
        yield return TakeCase();
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = new(-2.85f, .03f, -3.51f);
        body.enabled = true;
        yield return AimAt(GameObject.Find("Suitcase stand").GetComponent<Collider>());
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.65f);
        yield return AimAt(Case);
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.61f);
        yield return Press(Mouse.current.leftButton);
        Assert.That(Arrival.IsPresenting && !Arrival.Connected, Is.True);
        Capture("09-offline");
        yield return Press(Keyboard.current.enterKey);
        session.Opening.Interact(GameObject.Find("Main light switch").GetComponent<Collider>());
        yield return null;
        yield return Press(Keyboard.current.tabKey);
        yield return Press(Keyboard.current.enterKey);
        Assert.That(Arrival.Connected, Is.True);
        yield return Press(Keyboard.current.escapeKey);
        Assert.That(Arrival.Progress.messageSeen && !Arrival.Progress.messageRead, Is.True);
        yield return AimAt(Screen);
        Capture("12-terminal");
        yield return Press(Mouse.current.leftButton);
        Assert.That(Arrival.IsPresenting || player.GetComponent<InteractionController>().IsAtEquipmentShop, Is.False);
        Assert.That(session.Window.TrySend(out var reason), Is.True, reason);
        yield return new WaitUntil(() => !session.Window.IsBusy, System.TimeSpan.FromSeconds(12), () => Assert.Fail("Belt"));
        Assert.That(session.VisitorRobot, Is.Not.Null);
        Assert.That(session.ActiveOrder, Is.Null);
        yield return Load();
        Assert.That(Arrival.Connected && Arrival.Progress.messageSeen && !Arrival.Progress.messageRead, Is.True);
        Assert.That(session.VisitorRobot, Is.Not.Null);
        Assert.That(session.Window.CanCallVisitor, Is.False);
        Assert.That(session.ActiveOrder, Is.Null);
    }
}
#endif
