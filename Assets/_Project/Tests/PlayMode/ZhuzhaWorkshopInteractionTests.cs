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

public sealed partial class ZhuzhaWorkshopInteractionTests
{
    readonly InputTestFixture input = new();
    System.Action restoreHoldMode;
    int previousEasyLine;
    float previousSpeed;
    Keyboard keys;
    WorkshopSession session;
    Workbench bench;
    PlayerController player;
    InteractionController interaction;
    ZhuzhaRig rig;
    ZhuzhaBench repair;
    Text hint;

    [UnitySetUp]
    public IEnumerator StartContract()
    {
        previousSpeed = Time.timeScale;
        restoreHoldMode = PlayInput.UseHoldMode();
        previousEasyLine = PlayerPrefs.GetInt("BORis.Input.EasyLine", -1);
        GameplaySettings.EasyLine = false;
        input.Setup();
        keys = InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, day = 1, nextOrder = "Z-001", activeOrder = "Z-001", activeReward = 140,
            completedOrders = 2, completedOrderIds = new[] { "A-001", "B-001" },
            activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true
        }, out string reason), Is.True, reason);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/CoastalWorkshop.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        bench = Object.FindAnyObjectByType<Workbench>();
        player = Object.FindAnyObjectByType<PlayerController>();
        interaction = player.GetComponent<InteractionController>();
        hint = System.Array.Find(Object.FindObjectsByType<Text>(FindObjectsInactive.Include), t => t.name == "Hint");
        Assert.That(session.IsProgressReady && session.ZhuzhaState != null, Is.True, session.SaveStatus);
        rig = session.ActiveRobot.GetComponent<ZhuzhaCustomer>().Rig;
        Assert.That(session.Transport.TryPickUp(out reason), Is.True, reason);
        var mat = bench.transform.Find("ServiceMat").GetComponent<Collider>();
        Assert.That(session.Transport.TryDrop(new Ray(mat.bounds.center + Vector3.up * .5f, Vector3.down), 1), Is.True);
        Time.timeScale = 2;
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        Time.timeScale = previousSpeed;
        restoreHoldMode();
        if (previousEasyLine == -1) PlayerPrefs.DeleteKey("BORis.Input.EasyLine");
        else PlayerPrefs.SetInt("BORis.Input.EasyLine", previousEasyLine);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/main_menu.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        input.TearDown();
    }

    void Capture(string phase) => MainMenuFlowTests.SaveFrame(player.View, hint, "zhuzha-" + phase, true);

    static void GameFrame(string phase)
    {
        var folder = System.Environment.GetEnvironmentVariable("BORIS_EVIDENCE");
        if (!Application.isBatchMode && !string.IsNullOrEmpty(folder))
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, "zhuzha-game-" + phase + ".png"));
    }

    IEnumerator ZoomOn(Transform subject)
    {
        for (int i=0;i<13;i++)
        {
            PlayInput.Move(Mouse.current,ScreenPoint(subject.position));
            InputSystem.QueueDeltaStateEvent(Mouse.current.scroll,new Vector2(0,120));
            yield return null;
        }
        yield return null;
        yield return null;
    }

    [UnityTest]
    public IEnumerator WorkLightAndCloseInspectionSurviveAPauseInTheJob()
    {
        if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("BORIS_EVIDENCE")))
        {
            var cameraPose = new Pose(player.View.transform.position, player.View.transform.rotation);
            try
            {
                void RoomView(string name, Vector3 from, Vector3 target)
                {
                    var eye = bench.transform.TransformPoint(from);
                    player.View.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(bench.transform.TransformPoint(target) - eye));
                    MainMenuFlowTests.SaveFrame(player.View, hint, name);
                }
                RoomView("lamp-room", new(-1.45f, 1.63f, -3.11f), new(-.54f, 2.36f, -.2f));
                var handle = bench.transform.InverseTransformPoint(GameObject.Find("Workbench lamp switch").transform.position);
                RoomView("lamp-joint", handle + new Vector3(.23f, .2f, -.55f), handle + Vector3.up * .07f);
            }
            finally { player.View.transform.SetPositionAndRotation(cameraPose.position, cameraPose.rotation); }
        }
        yield return Enter();
        if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("BORIS_EVIDENCE")))
        {
            yield return new WaitForSeconds(3.6f);
            Capture("lamp");
        }
        var lamp = GameObject.Find("TaskLight").GetComponent<Light>();
        bool before = lamp.enabled;
        var control = GameObject.Find("Workbench lamp switch").GetComponent<Collider>();
        var socket = GameObject.Find("Ceiling cord socket").GetComponent<Renderer>();
        var flex = GameObject.Find("Lamp cord").GetComponent<Renderer>();
        var guide = GameObject.Find("Cord guide").GetComponent<Renderer>();
        var gland = control.transform.parent.Find("Cable gland").GetComponent<Renderer>();
        var point = player.View.WorldToViewportPoint(control.bounds.center);
        Assert.That(point.x, Is.InRange(.02f, .98f));
        Assert.That(point.y, Is.InRange(.02f, .98f));
        Assert.That(flex.forceRenderingOff, Is.False);
        var anchor = socket.transform.position;
        yield return LampGesture.Pull(ScreenPoint(control.bounds.center));
        Assert.That(lamp.enabled, Is.Not.EqualTo(before));
        yield return new WaitForSeconds(.1f);
        Assert.That(socket.transform.position, Is.EqualTo(anchor));
        Assert.That(Quaternion.Angle(flex.transform.rotation, socket.transform.rotation), Is.GreaterThan(.1f));
        Assert.That(flex.bounds.Intersects(guide.bounds) && flex.bounds.Intersects(gland.bounds), Is.True);
        Assert.That(gland.bounds.Intersects(control.bounds), Is.True);
        yield return LampGesture.Pull(ScreenPoint(control.bounds.center));
        Assert.That(lamp.enabled, Is.EqualTo(before));
        yield return Flip();
        var camera = player.View.transform;
        var home = camera.position;
        yield return ZoomOn(rig.Node("CapL"));
        Assert.That(Vector3.Distance(home,camera.position),Is.GreaterThan(.6f));
        var working = camera.position;
        yield return PlayInput.Click(ScreenPoint(rig.Node("CapL").position));
        yield return Press(Key.Escape);
        Assert.That(repair.State.Left,Is.Zero);
        Assert.That(Vector3.Distance(working,camera.position),Is.LessThan(.001f));
        yield return Press(Key.Escape);
        yield return Enter();
        Assert.That(Vector3.Distance(working,camera.position),Is.LessThan(.001f));
        yield return Press(Key.R);
        Assert.That(Vector3.Distance(home,camera.position),Is.LessThan(.001f));
    }

    static WaitUntil Until(System.Func<bool> ready, string step) =>
        new(ready, System.TimeSpan.FromSeconds(30), () => Assert.Fail("Timed out: " + step));

    IEnumerator Enter()
    {
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = bench.transform.TransformPoint(0, .035f, -1.8f);
        body.enabled = true;
        MainMenuFlowTests.LookAt(player, bench.transform.Find("ServiceMat").GetComponent<Collider>().bounds.center);
        yield return null;
        yield return null;
        Assert.That(interaction.PointedWorkbench, Is.SameAs(bench));
        yield return PlayInput.Click();
        yield return Until(() => interaction.IsAtWorkbench && bench.IsOccupied, "opening workbench");
        repair = Object.FindAnyObjectByType<ZhuzhaBench>();
        Assert.That(repair.State, Is.SameAs(session.ZhuzhaState));
        Assert.That(interaction.ShowReticle, Is.False);
    }

    IEnumerator Press(Key key, bool settle = true)
    {
        PlayInput.Set(keys[key], true);
        yield return null;
        yield return null;
        PlayInput.Set(keys[key], false);
        yield return null;
        if (settle) yield return Until(() => (!repair || !repair.Busy) && !player.IsReturning, key.ToString());
    }

    Vector2 ScreenPoint(Vector3 world)
    {
        Vector3 p = player.View.WorldToScreenPoint(world);
        Assert.That(p.z > 0 && player.View.pixelRect.Contains(p), Is.True, "Off screen: " + p);
        return p;
    }

    IEnumerator Flip(bool blocked = false)
    {
        bool inverted = repair.State.Inverted;
        var grip = ScreenPoint(inverted ? rig.Root.TransformPoint(.22f, 0, .114f)
            : rig.Root.TransformPoint(0, .457f, -.027f));
        var initial = rig.Root.rotation;
        yield return PlayInput.Gesture(true, grip);
        PlayInput.Move(Mouse.current, grip + Vector2.right * (.12f * Screen.height));
        yield return null;
        yield return null;
        if (!blocked) Assert.That(Quaternion.Angle(initial, rig.Root.rotation), Is.InRange(60f, 120f),
            "The chassis should follow the player's hand half way over");
        PlayInput.Move(Mouse.current, grip + Vector2.right * (.25f * Screen.height));
        yield return null;
        yield return null;
        yield return PlayInput.Gesture(false);
        yield return Until(() => !repair.Busy, "return to the mat");
        Assert.That(repair.State.Inverted, Is.EqualTo(blocked ? inverted : !inverted));
    }

    IEnumerator PullWithTweezers(float length, bool capture)
    {
        var tweezers = bench.GetComponentInChildren<TweezersTool>();
        yield return PlayInput.Click(ScreenPoint(tweezers.transform.position));
        Assert.That(tweezers.IsSelected, Is.True);
        var start = rig.LineTip;
        yield return PlayInput.Gesture(true, ScreenPoint(start));
        Assert.That(tweezers.IsActive, Is.True);
        for (int i = 1; i <= 8; i++)
        {
            PlayInput.Move(Mouse.current, ScreenPoint(start + bench.transform.right * (length * i / 8f)));
            yield return null;
        }
        yield return null;
        if (capture) Capture("07-tweezers");
        yield return PlayInput.Gesture(false);
        if (tweezers.IsSelected) yield return Press(Key.Escape);
        Assert.That(tweezers.IsSelected || tweezers.IsActive, Is.False);
        Assert.That(interaction.IsAtWorkbench, Is.True);
    }

    [UnityTest]
    public IEnumerator BrushRepairUsesTrayAndTweezersAndNeedsACleanPass()
    {
        yield return ReceiveTweezers();
        float near = player.View.nearClipPlane;
        float fov = player.View.fieldOfView;
        yield return Enter();
        Capture("01-workbench");
        yield return new WaitForSeconds(3.4f);
        GameFrame("bench");
        yield return Sweep(false);
        yield return Flip();
        Assert.That(repair.State.Inverted, Is.True);
        Capture("04-underbody");
        yield return Transfer("CapL", 1);
        Capture("05-bolt");
        yield return Transfer("BoltL", 2);
        yield return Transfer("BrushL", 3);
        yield return null;
        Capture("06-line");
        yield return ZoomOn(rig.Node("SpindleL"));
        GameFrame("spindle");
        Capture("close-spindle");
        yield return null;
        yield return Press(Key.R);

        yield return PullWithTweezers(.052f, true);
        float progress = repair.State.Removed;
        Assert.That(progress, Is.InRange(.05f, .30f));
        yield return Press(Key.Escape);
        Assert.That(interaction.IsAtWorkbench || bench.IsOccupied || repair, Is.False);
        Assert.That(session.Transport.TryPickUp(out _), Is.False);
        yield return Enter();
        Assert.That(repair.State.Removed, Is.EqualTo(progress));
        Assert.That(repair.State.Left, Is.EqualTo(3));
        yield return Transfer("BrushL", 3);
        // Neither a bare hotkey nor a click at the wrong end frees a turn.
        yield return Press(Key.E);
        Assert.That(repair.State.Removed, Is.EqualTo(progress));
        yield return PullWithTweezers(.36f, false);
        Assert.That(repair.State.Fixed, Is.True);
        Assert.That(rig.Node("LineL").gameObject.activeSelf, Is.False);
        yield return null;
        Capture("08-shaft");
        Capture("09-trays");
        yield return Transfer("BrushL", 2);
        yield return Transfer("BoltL", 1);
        yield return Transfer("CapL", 0);
        yield return Flip();
        Assert.That(repair.State.Inverted || session.IsRepairComplete, Is.False);
        yield return Sweep(true);
        yield return Press(Key.Escape);
        Assert.That(interaction.IsAtWorkbench || bench.IsOccupied || repair, Is.False);
        Assert.That(player.View.nearClipPlane, Is.EqualTo(near).Within(.001f));
        Assert.That(player.View.fieldOfView, Is.EqualTo(fov).Within(.001f));
        RobotTransportTestFlow.Deliver(session);
        Assert.That(session.CanDeliverOrder(out var reason), Is.True, reason);
    }

    [UnityTest]
    public IEnumerator HandSpinReboundsOnlyOnTheSnaggedSide()
    {
        yield return Enter();
        yield return Flip();
        foreach (bool lhs in new[] { true, false })
        {
            Transform disc = rig.Node(lhs ? "BrushL" : "BrushR");
            var initial = disc.rotation;
            Vector2 Rim(float degrees) => ScreenPoint(disc.position +
                rig.Root.rotation * Quaternion.Euler(0, degrees, 0) * new Vector3(.078f, -.015f, 0));
            yield return PlayInput.Gesture(true, Rim(0));
            for (int i = 1; i <= 6; i++)
            {
                PlayInput.Move(Mouse.current, Rim(i * 14));
                yield return null;
            }
            yield return null;
            float rotation = Quaternion.Angle(initial, disc.rotation);
            Assert.That(rotation, Is.GreaterThan(4), "Grab the actual disc");
            if (lhs) Assert.That(rotation, Is.LessThan(18));
            else Assert.That(rotation, Is.GreaterThan(50));
            yield return PlayInput.Gesture(false);
            yield return new WaitForSeconds(.36f);
            if (lhs) Assert.That(Quaternion.Angle(initial, disc.rotation), Is.LessThan(2));
            else Assert.That(Quaternion.Angle(initial, disc.rotation), Is.GreaterThan(25));
        }
        Assert.That(repair.State.Complete && repair.State.SawFault, Is.True);
        yield return Press(Key.Escape);
    }

    [UnityTest]
    public IEnumerator BeltWindowsAndJournalDoNotStartTheDrive()
    {
        yield return Enter();
        yield return Flip();
        // Look past the bristles at the drive windows.
        PlayInput.Set(Mouse.current.rightButton, true);
        yield return null;
        for (int i = 0; i < 8; i++)
        {
            InputSystem.QueueDeltaStateEvent(Mouse.current.delta, new Vector2(0, -100));
            yield return null;
        }
        PlayInput.Set(Mouse.current.rightButton, false);
        yield return null;
        yield return null;
        var left = rig.Node("CoverL");
        var right = rig.Node("CoverR");
        var closed = left.position;
        var other = right.position;
        yield return PlayInput.Click(ScreenPoint(left.position));
        yield return Until(() => !repair.Busy, "opening belt cover");
        Assert.That(Vector3.Distance(closed, left.position), Is.GreaterThan(.06f));
        Assert.That(Vector3.Distance(other, right.position), Is.LessThan(.001f));
        yield return null;
        Capture("belt");
        yield return ZoomOn(rig.Node("MotorL"));
        var roller = rig.Node("TensionerL");
        var origin = roller.position;
        yield return PlayInput.Gesture(true, ScreenPoint(origin));
        yield return new WaitForSeconds(.23f);
        Assert.That(Vector3.Distance(origin,roller.position), Is.GreaterThan(.002f));
        var band = rig.Node("BeltL").GetComponent<MeshFilter>().sharedMesh;
        var pressed = band.vertices;
        yield return PlayInput.Gesture(false);
        yield return new WaitForSeconds(.24f);
        Assert.That(Vector3.Distance(origin,roller.position), Is.LessThan(.0001f));
        CollectionAssert.AreNotEqual(pressed,band.vertices);
        Capture("belt-window");
        yield return Press(Key.R);
        Transform pulley = rig.Node("MotorL");
        var initial = pulley.rotation;
        Vector2 start = ScreenPoint(pulley.position);
        yield return PlayInput.Gesture(true, start);
        PlayInput.Move(Mouse.current, start + Vector2.right * (.1f * Screen.height));
        yield return null;
        yield return null;
        Assert.That(Quaternion.Angle(initial, pulley.rotation), Is.GreaterThan(1));
        yield return PlayInput.Gesture(false);
        yield return Press(Key.Space);
        Assert.That(repair.Powered, Is.False);
        yield return Press(Key.Tab);
        Assert.That(repair.isActiveAndEnabled, Is.True);
        Capture("journal");
        yield return Press(Key.Escape);
        Assert.That(repair.isActiveAndEnabled && interaction.IsAtWorkbench, Is.True);
        yield return PlayInput.Click(ScreenPoint(left.position));
        yield return Until(() => !repair.Busy, "closing belt cover");
        Assert.That(Vector3.Distance(closed, left.position), Is.LessThan(.001f));
        yield return Flip();
        Assert.That(repair.State.Inverted, Is.False);
        yield return Press(Key.Escape);
    }

    [UnityTest]
    public IEnumerator LiveDriveBlocksDisassemblyAndTheRightSpindleIsClear()
    {
        yield return Enter();
        yield return Flip();
        yield return PlayInput.Click(ScreenPoint(bench.TestButton.bounds.center));
        Assert.That(repair.Powered, Is.True);
        yield return Transfer("CapR", 0);
        yield return Flip(blocked: true);
        Assert.That(repair.State.Inverted, Is.True);
        yield return PlayInput.Click(ScreenPoint(bench.TestButton.bounds.center));
        Assert.That(repair.Powered, Is.False);
        yield return Transfer("CapR", 1);
        yield return PlayInput.Click(ScreenPoint(rig.Node("BoltR").position));
        yield return Until(() => !repair.Busy, "releasing the driver early");
        Assert.That(repair.State.Right, Is.EqualTo(1));
        yield return Transfer("BoltR", 2);
        yield return Transfer("BrushR", 3);
        Capture("right-shaft");
        yield return Press(Key.E);
        yield return Press(Key.Space);
        Assert.That(repair.Powered, Is.False);
        Assert.That(repair.State.Removed, Is.Zero);
        Assert.That(repair.State.Left, Is.Zero);
        yield return Press(Key.F);
        yield return Transfer("BrushR", 2);
        yield return Transfer("BoltR", 1);
        yield return Transfer("CapR", 0);
        yield return Press(Key.Escape);
    }
}
#endif
