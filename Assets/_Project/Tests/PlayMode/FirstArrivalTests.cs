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
    static readonly Vector3 AtStand = new(-3.85f, .03f, -4.24f);
    static readonly Vector3 AtTerminal = new(4.26f, .03f, -4.15f);
    static readonly Vector3 AtPhotoMount = new(-.47f, .03f, -4.78f);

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
        PlayInput.Set(control, true);
        yield return null;
        yield return null;
        PlayInput.Set(control, false);
        yield return null;
        yield return null;
    }

    void MoveNear(Vector3 position)
    {
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = position;
        body.enabled = true;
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
        yield return new WaitForSeconds(.61f);
        Assert.That(Arrival.IsPresenting, Is.True, name);
        var speech = Arrival.transform.Find("Arrival/Fade/Dialogue");
        Assert.That(speech.gameObject.activeInHierarchy, Is.True);
        Assert.That(speech.GetComponent<CanvasRenderer>(), Is.Not.Null);
        if (name == "Harbour print") Capture("03c-voice");
        yield return new WaitForSeconds(.86f);
        Assert.That(speech.GetChild(3).GetComponent<Text>().color.a, Is.GreaterThan(.95f));
        Capture(shot);
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.4f);
        Assert.That(Arrival.IsPresenting || item.activeInHierarchy, Is.False, name);
    }

    IEnumerator TakeCase()
    {
        yield return AimAt(Case);
        float taken = Time.time;
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.72f);
        Assert.That(Arrival.Progress.caseCarried, Is.True);
        var palm = player.transform.Find("Master · walking/Glove.R").TransformPoint(0, -.034f, .08617f);
        var handle = Case.transform.TransformPoint(0, .082f, -.254f);
        Assert.That(Vector3.Distance(palm, handle), Is.LessThan(.003f));
        var gates = session.Opening.CorridorStart.Find("Lift gate");
        Assert.That(gates.gameObject.activeSelf, Is.True);
        var pocket = GameObject.Find("Lift jamb").GetComponent<BoxCollider>().bounds;
        var leaf = gates.GetComponentInChildren<MeshRenderer>().bounds;
        Assert.That(leaf.min.z, Is.GreaterThan(pocket.min.z));
        Assert.That(leaf.max.z, Is.LessThan(pocket.max.z));
        yield return AimForward();
        while (Time.time < taken + 2) yield return null;
        Capture("04a-gates");
        while (Time.time < taken + 2.32f) yield return null;
        Capture("04a-mid");
        var eye = player.View.transform;
        var old = new Pose(eye.position, eye.rotation);
        var cabin = session.Opening.CorridorStart;
        var carried = Case.gameObject;
        carried.SetActive(false);
        // Keep the observer between the master and the opening. The rider
        // now stands farther back than the old side camera assumed.
        float gateZ = gates.localPosition.z;
        eye.position = cabin.TransformPoint(-.94f, 1.38f, gateZ-1.36f);
        eye.LookAt(cabin.TransformPoint(1.17f, .94f, gateZ));
        Capture("04a-side");
        eye.SetPositionAndRotation(old.position, old.rotation);
        carried.SetActive(true);
        while (Time.time < taken + 2.72f) yield return null;
        Capture("04a-pocket");
        while (Time.time < taken + 3.2f) yield return null;
        Assert.That(gates.gameObject.activeSelf, Is.False);
        Assert.That(Arrival.GetComponent<AudioSource>().isPlaying, Is.False);
        Capture("04b-corridor");
        // From the landing the first-person torso and hands would be visible
        // without their carried case. Hide them only for this exterior still.
        var master = player.transform.Find("Master · walking");
        bool visible = master && master.gameObject.activeSelf;
        try
        {
            carried.SetActive(false);
            if (visible) master.gameObject.SetActive(false);
            eye.position = cabin.TransformPoint(.32f, 1.42f, gateZ+2.77f);
            eye.LookAt(cabin.TransformPoint(0, 1.24f, gateZ));
            Capture("04c-back");
        }
        finally
        {
            eye.SetPositionAndRotation(old.position, old.rotation);
            if (visible) master.gameObject.SetActive(true);
            carried.SetActive(true);
        }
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
    public IEnumerator MasterReturnsAfterLiftDial() => CheckMasterAtArrival(false);

    [UnityTest]
    public IEnumerator MasterReturnsAfterLiftSkip() => CheckMasterAtArrival(true);

    IEnumerator CheckMasterAtArrival(bool skip)
    {
        var body = player.transform.Find("Master · walking").gameObject;
        var hands = player.transform.Find("Master · workbench").gameObject;
        yield return new WaitForSeconds(skip ? .3f : 2.8f);
        Assert.That(Arrival.InPrelude, Is.True);
        Assert.That(body.activeInHierarchy || hands.activeInHierarchy, Is.False);
        if (skip) yield return Press(Keyboard.current.spaceKey);
        else
        {
            Capture("master-dial");
            yield return new WaitUntil(() => !Arrival.InPrelude, System.TimeSpan.FromSeconds(6),
                () => Assert.Fail("The lift camera did not return to the player."));
        }
        Assert.That(Arrival.InPrelude, Is.False);
        MainMenuFlowTests.LookAt(player, player.View.transform.position + player.transform.forward * .18f - Vector3.up);
        yield return null;
        yield return null;
        Assert.That(body.activeInHierarchy, Is.True);
        Assert.That(hands.activeInHierarchy, Is.False);
        Capture(skip ? "master-skip" : "master-arrival");
    }

    [UnityTest]
    public IEnumerator LiftToTabletWithEarlyOpeningAndResume()
    {
        Assert.That(Arrival.InPrelude, Is.True);
        var motor = Arrival.GetComponent<AudioSource>();
        Assert.That(motor.clip.name, Is.EqualTo("FreightLift"));
        var dial = session.Opening.CorridorStart.Find("Needle");
        var startAngle = dial.rotation;
        yield return new WaitForSeconds(.42f);
        Assert.That(Arrival.transform.Find("Arrival/Fade/Waking up").GetComponent<CanvasRenderer>(), Is.Not.Null);
        Capture("00-waking");
        yield return new WaitForSeconds(.28f);
        Capture("00b-light");
        yield return new WaitForSeconds(.73f);
        foreach (var label in Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
            Assert.That(label.text, Does.Not.Contain("Деньги и покупки"), label.name);
        Capture("01-cabin");
        yield return new WaitForSeconds(1.32f);
        Assert.That(Quaternion.Angle(startAngle, dial.rotation), Is.GreaterThan(12));
        Assert.That(player.View.fieldOfView, Is.LessThan(36));
        Capture("01b-dial");
        yield return new WaitUntil(() => !Arrival.InPrelude, System.TimeSpan.FromSeconds(6), () => Assert.Fail("Return to player"));
        var photo = player.View.WorldToViewportPoint(GameObject.Find("Harbour print").transform.position);
        Assert.That(photo.x, Is.InRange(0f, 1f));
        Assert.That(photo.y, Is.InRange(.08f, 1f));
        Capture("02-player");
        Assert.That(Arrival.InPrelude, Is.False);
        Assert.That(session.RoomGoal, Is.Empty);
        Assert.That(Mathf.Abs(player.View.transform.right.y), Is.LessThan(.01f));
        Assert.That(motor.isPlaying, Is.True);
        // SkipPrelude consumes the final frame so its input cannot also pick something up.
        yield return null;
        Assert.That(Arrival.BlocksInput, Is.False);
        Arrival.Interact(Case);
        yield return new WaitForSeconds(1.1f);
        var hint = player.GetComponentInChildren<ContextHintView>(true).GetComponentInChildren<Text>(true);
        MainMenuFlowTests.AssertDialogue(hint, "Мастер · Сначала уберу вещи в карман.");
        MainMenuFlowTests.SaveFrame(player.View, hint, "entry-02b-master", true);
        yield return Pocket("Lease", "03a-lease");
        Assert.That(hint.canvas.rootCanvas.transform.Find("Dialogue").gameObject.activeSelf, Is.False);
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
        // Clear the swinging door before crossing the aisle to the terminal.
        float corridorX = session.Opening.CorridorStart.position.x;
        yield return Approach(AtTerminal.z);
        yield return Approach(AtTerminal.z, AtTerminal.x);
        yield return AimAt(Screen);
        yield return Press(Mouse.current.leftButton);
        Assert.That(player.GetComponent<InteractionController>().IsAtEquipmentShop || Arrival.IsPresenting, Is.False);
        session.Opening.Interact(GameObject.Find("Main light switch").GetComponent<Collider>());
        yield return AimAt(session.Window.SendButton);
        yield return Press(Mouse.current.leftButton);
        Assert.That(session.VisitorRobot == null && !session.Window.IsBusy, Is.True, "Hands full");
        yield return Approach(AtStand.z, AtStand.x);
        yield return AimAt(GameObject.Find("Suitcase stand").GetComponent<Collider>());
        Capture("07-stand");
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.7f);
        Assert.That(Arrival.Progress.casePlaced && !Arrival.Progress.caseCarried, Is.True);
        Assert.That(Arrival.Progress.buzzPending, Is.True);
        var firstLocation = Case.bounds.center;
        var buzzer = Case.GetComponentInChildren<AudioSource>();
        Assert.That(buzzer.isPlaying, Is.False);
        yield return new WaitUntil(() => buzzer.isPlaying && (Case.bounds.center - firstLocation).magnitude > .001f,
            System.TimeSpan.FromSeconds(2), () => Assert.Fail("No case movement during the first buzz"));
        Assert.That(buzzer.spatialBlend, Is.GreaterThan(.5f));
        Assert.That(Arrival.Progress.buzzPending, Is.False);
        yield return new WaitForSeconds(.85f);
        Assert.That(buzzer.isPlaying, Is.False);
        yield return Approach(AtStand.z, corridorX);
        yield return Approach(start);
        Assert.That(Case.bounds.center, Is.EqualTo(firstLocation));
        yield return Approach(AtStand.z);
        yield return Approach(AtStand.z, AtStand.x);
        yield return AimAt(Case);
        Capture("08-room");
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.65f);
        Capture("08b-open");
        yield return Load();
        Assert.That(Arrival.Progress.caseOpen && Arrival.Progress.casePlaced, Is.True);
        Assert.That(Arrival.Progress.tabletTaken, Is.False);
        MoveNear(AtStand);
        yield return AimAt(Case);
        buzzer = Case.GetComponentInChildren<AudioSource>();
        yield return new WaitUntil(() => buzzer.isPlaying, System.TimeSpan.FromSeconds(2), () => Assert.Fail("Buzz on resume"));
        yield return new WaitForSeconds(3.5f);
        Assert.That(buzzer.isPlaying, Is.False);
        var tablet = buzzer.transform;
        var rest = tablet.localPosition;
        yield return new WaitUntil(() => buzzer.isPlaying && (tablet.localPosition - rest).magnitude > .001f,
            System.TimeSpan.FromSeconds(3), () => Assert.Fail("Waiting for a second buzz"));
        yield return Press(Mouse.current.leftButton);
        Assert.That(buzzer.isPlaying, Is.False);
        Assert.That(tablet.localPosition, Is.EqualTo(rest));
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

        IEnumerator Approach(float z, float? x = null)
        {
            // Keep each CharacterController sweep short as it crosses the sill.
            var target = new Vector3(x ?? body.transform.position.x, 0, z);
            Vector3 Remaining() => Vector3.ProjectOnPlane(target - body.transform.position, Vector3.up);
            for (int i = 0; i < 80 && Remaining().magnitude > .025f; i++)
            {
                body.Move(Vector3.ClampMagnitude(Remaining(), .17f));
                yield return null;
            }
            yield return null;
            Physics.SyncTransforms();
            Assert.That(Remaining().magnitude, Is.LessThan(.1f), $"Stopped at {body.transform.position}, heading to {target}");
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
        MoveNear(AtTerminal);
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
        var buzzer = Case.GetComponentInChildren<AudioSource>();
        var pose = lid.localPosition;
        Arrival.Interact(Case);
        Assert.That(Arrival.Progress.tabletTaken && Arrival.IsPresenting, Is.True);
        yield return new WaitForSeconds(1.1f);
        Assert.That(Arrival.Progress.buzzPending, Is.False);
        Assert.That(lid.localPosition, Is.EqualTo(pose));
        Assert.That(buzzer.isPlaying, Is.False);
        Assert.That(buzzer.gameObject.activeInHierarchy, Is.False);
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
        MoveNear(AtStand);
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
        MoveNear(AtTerminal);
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

    [UnityTest]
    public IEnumerator OneHarbourPrintCanBeHungAndReturnedWithoutTakingAnOrder()
    {
        yield return SceneManager.LoadSceneAsync("main_menu");
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "A-001", hasSolderingStation = true,
            arrival = new FirstArrival.State { visited = true, packedByHand = true, casePlaced = true,
                caseOpen = true, tabletTaken = true, connected = true }
        }, out var reason), Is.True, reason);
        yield return Load();
        var vent = Object.FindAnyObjectByType<VentilationSwitch>().GetComponentInChildren<Collider>();
        MoveNear(new Vector3(5.12f, .03f, -3.72f));
        yield return AimAt(vent);
        MoveNear(AtStand);
        var print = GameObject.Find("Harbour print");
        yield return AimAt(print.GetComponent<Collider>());
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.4f);
        Assert.That(print.transform.parent, Is.EqualTo(Arrival.transform));
        Assert.That(Arrival.Progress.photoHanging, Is.False);
        Capture("master-print");
        MoveNear(AtPhotoMount);
        var mount = GameObject.Find("Faded photograph mark");
        yield return AimAt(mount.GetComponent<Collider>());
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.56f);
        Assert.That(Arrival.Progress.photoHanging, Is.True);
        Assert.That(print.transform.parent, Is.EqualTo(mount.transform));
        yield return Load();
        Assert.That(Arrival.Progress.photoHanging, Is.True);
        MoveNear(AtPhotoMount);
        yield return AimAt(GameObject.Find("Faded photograph mark").GetComponent<Collider>());
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.4f);
        MoveNear(AtStand);
        yield return AimAt(Case);
        yield return Press(Mouse.current.leftButton);
        yield return new WaitForSeconds(.56f);
        Assert.That(Arrival.Progress.photoHanging, Is.False);
        Assert.That(GameObject.Find("Harbour print").transform.parent.name, Is.EqualTo("Hinged lid"));
        Assert.That(session.ActiveOrder, Is.Null);
        Assert.That(session.Window.CanCallVisitor, Is.True);
    }
}
#endif
