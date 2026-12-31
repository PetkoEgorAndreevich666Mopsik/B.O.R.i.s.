using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class SolderingFlowTests
{
    readonly InputTestFixture fixture = new();
    Keyboard keyboard;
    Mouse mouse;
    WorkshopSession session;
    InteractionController interaction;
    RobotRepair robot;
    SolderJoint joint;
    SolderingTool tool;
    const string HoldModeKey = "BORis.Input.ToggleHold";
    int previousHoldMode;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        fixture.Setup();
        previousHoldMode = PlayerPrefs.GetInt(HoldModeKey, -1);
        PlayerPrefs.SetInt(HoldModeKey, 0);
        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/WorkshopPrototype.unity");
        session = Object.FindAnyObjectByType<WorkshopSession>();
        interaction = Object.FindAnyObjectByType<InteractionController>();
        yield return null; yield return null;
    }

    static void SetField(object target, string name, object value) => target.GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

    IEnumerator Press(Key key)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        yield return null; yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null; yield return null;
        if (key == Key.Escape) yield return new WaitForSeconds(.5f);

    }

    IEnumerator Pointer(Vector2 position, bool down = false)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState { position = position, buttons = down ? (ushort)1 : (ushort)0 });
        yield return null; yield return null;
    }

    Vector2 ScreenPosition(float position) => interaction.View.WorldToScreenPoint(joint.PointOnSeam(position));

    void AssertCold(float progress, AudioSource sound, ParticleSystem vapor)
    {
        Assert.That(tool.HasContact, Is.False);
        Assert.That(tool.IsHeating, Is.False);
        Assert.That(joint.Progress, Is.EqualTo(progress));
        Assert.That(sound.isPlaying, Is.False, "The solder loop started before the tip arrived.");
        Assert.That(vapor.isEmitting, Is.False, "Vapor started while the iron was still in the air.");
    }

    IEnumerator WaitForTip()
    {
        var sound = tool.GetComponent<AudioSource>();
        var vapor = tool.GetComponentInChildren<ParticleSystem>(true);
        float before = joint.Progress;
        float deadline = Time.realtimeSinceStartup + 3f;
        while (tool.IsActive && !tool.HasContact && Time.realtimeSinceStartup < deadline)
        {
            AssertCold(before, sound, vapor);
            yield return null;
        }
        Assert.That(tool.IsActive && tool.HasContact, Is.True, "The tip never seated. " + PointerState(mouse.position.ReadValue()));
        Assert.That(joint.Progress, Is.EqualTo(before), "First contact must only anchor the stroke.");
    }

    static List<RaycastResult> UiHits(Vector2 pointer)
    {
        var hits = new List<RaycastResult>();
        if (EventSystem.current != null)
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = pointer }, hits);
        return hits;
    }

    string PointerState(Vector2 pointer)
    {
        Physics.Raycast(interaction.View.ScreenPointToRay(pointer), out var hit, 20f,
            ~(1 << interaction.gameObject.layer), QueryTriggerInteraction.Ignore);
        var bench = Object.FindFirstObjectByType<Workbench>();
        string collider = hit.collider != null ? $"{hit.collider.name} ({hit.collider.transform.position})" : "none";
        return $"pointer {pointer}, mouse {mouse.position.ReadValue()}, screen {Screen.width}x{Screen.height}, "
            + $"cursor {Cursor.lockState}, hit {collider}, UI [{string.Join(", ", UiHits(pointer).Select(h => h.gameObject.name))}], "
            + $"camera {interaction.View.transform.position}, offset {bench.CameraOffset:F4}, "
            + $"iron selected {interaction.SolderingSelected}, active {tool != null && tool.IsActive}, contact {tool != null && tool.HasContact}";
    }

    void Face(Vector3 position)
    {
        var body = interaction.GetComponent<CharacterController>();
        body.enabled = false;
        interaction.transform.SetPositionAndRotation(position, Quaternion.identity);
        body.enabled = true;
        Physics.SyncTransforms();
    }

    IEnumerator EnterC(bool seedEconomy = true)
    {
        if (seedEconomy)
        {
            if (session.VisitorRobot != null)
            {
                Object.FindFirstObjectByType<Workbench>().ClearRobot();
                SetField(session, "visitorRobot", null);
                SetField(session, "visitorOrder", null);
            }
            SetField(session, "<Balance>k__BackingField", 180);
            Assert.That(session.TryBuySolderingStation(out _), Is.True);
            Assert.That(session.TryInstallSolderingStation(out _), Is.True);
            SetField(session, "nextOrder", 2);
        }
        Assert.That(session.OfferedOrder.OrderId, Is.EqualTo("C"));
        Assert.That(session.TryAcceptOrder(out string reason), Is.True, reason);
        Object.FindFirstObjectByType<Workbench>().PositionRobot(null);
        robot = session.ActiveRobot;
        joint = robot.SolderJoint;
        tool = Object.FindObjectsByType<SolderingTool>(FindObjectsInactive.Include).Single();
        Face(Object.FindAnyObjectByType<Workbench>().transform.TransformPoint(new Vector3(0f, 0f, -2.2f)));
        yield return null;
        yield return WorkshopTestInput.Interact();
        Assert.That(interaction.IsAtWorkbench, Is.True);
        Assert.That(joint, Is.Not.Null);
    }

    [UnityTest]
    public IEnumerator SeamExplainsDragAndShowsLiveProgressAndContactSound()
    {
        yield return EnterC();
        OpenCover();
        yield return WaitForOpenSeam();
        var label = Object.FindObjectsByType<Text>(FindObjectsInactive.Include).Single(t => t.name == "Hint");
        yield return Pointer(ScreenPosition(.25f));
        yield return new WaitForSeconds(.2f);
        Assert.That(label.text, Does.Contain("разъём"));
        Assert.That(robot.ToggleConnection(robot.Connector, out _), Is.True);
        bool hints = RepairHUD.ShowControlHints;
        try
        {
            if (!hints) RepairHUD.ShowControlHints = true;
            yield return Pointer(ScreenPosition(.02f));
            yield return new WaitForSeconds(.2f);
            Assert.That(label.text, Does.Contain("Зажмите ЛКМ"));
        }
        finally { if (!hints) RepairHUD.ShowControlHints = false; }
        yield return Pointer(ScreenPosition(.02f), true);
        yield return WaitForTip();
        yield return Pointer(ScreenPosition(.25f), true);
        Assert.That(joint.Progress, Is.GreaterThan(0f).And.LessThan(1f));
        Assert.That(tool.IsHeating, Is.True);
        Assert.That(label.text, Does.StartWith("Пайка"));
        var audio = tool.GetComponent<AudioSource>();
        Assert.That(audio.clip, Is.EqualTo(Resources.Load<AudioClip>("WorkshopSounds/SolderLoop")));
        Assert.That(audio.isPlaying, Is.True);
        var smoke = tool.GetComponentInChildren<ParticleSystem>(true);
        Assert.That(smoke, Is.Not.Null);
        Assert.That(smoke.isPlaying, Is.True);
        MainMenuFlowTests.SaveFrame(interaction.View, label, "master-soldering", true);
        yield return Pointer(ScreenPosition(.25f));
        Assert.That(audio.isPlaying, Is.False);
        Assert.That(tool.IsActive, Is.False);
    }

    [UnityTest]
    public IEnumerator SolderingAndConnectorRemainAvailableDuringInspection()
    {
        yield return EnterC();
        OpenCover();
        yield return WaitForOpenSeam();
        yield return Pointer(ScreenPosition(.5f));
        yield return Press(Key.F);
        Assert.That(interaction.IsInspecting, Is.True);
        yield return new WaitForSeconds(1.3f);
        yield return Pointer(interaction.View.WorldToScreenPoint(robot.Connector.transform.position), true);
        yield return Pointer(interaction.View.WorldToScreenPoint(robot.Connector.transform.position));
        Assert.That(robot.Connector.IsConnected, Is.False);
        Assert.That(interaction.IsInspecting, Is.True);
        yield return Pointer(ScreenPosition(.01f), true);
        Assert.That(tool.IsActive, Is.True);
        yield return WaitForTip();
        for (int i = 1; i <= 30; i++)
        {
            Vector2 pointer = ScreenPosition(.01f + .98f * i / 30);
            yield return Pointer(pointer, true);
            Physics.Raycast(interaction.View.ScreenPointToRay(pointer), out var hit, 10f, ~0, QueryTriggerInteraction.Ignore);
            Assert.That(tool.HasContact || joint.IsRepaired, Is.True,
                $"Seam sample {i}: {pointer}, hit {hit.collider?.name}, progress {joint.Progress}");
        }
        yield return Pointer(ScreenPosition(.99f));
        Assert.That(joint.IsRepaired, Is.True);
        Assert.That(interaction.IsInspecting, Is.True);
        yield return Press(Key.F);
        Assert.That(joint.IsRepaired, Is.True);
    }

    [UnityTest]
    public IEnumerator InspectionHandReachesForTheIronWithoutSwingingAboveTheBoard()
    {
        yield return EnterC();
        OpenCover();
        yield return WaitForOpenSeam();
        yield return Pointer(ScreenPosition(.5f));
        yield return Press(Key.F);
        yield return new WaitForSeconds(1.3f);
        var view = interaction.View;
        var hand = interaction.transform.Find("Master · workbench/Glove.L");
        var plug = view.WorldToScreenPoint(robot.Connector.transform.position);
        yield return Pointer(plug, true);
        yield return Pointer(plug);
        Assert.False(robot.Connector.IsConnected);
        yield return new WaitForSeconds(.45f);

        // Read the wrist after the workbench's per-camera compensation.
        // A world-space pose alone misses the jump from the brace to the rack.
        var samples = new List<Vector2>();
        void Sample(ScriptableRenderContext context, Camera camera)
        {
            if (camera == view) samples.Add(view.WorldToViewportPoint(hand.position));
        }

        var step = Time.captureDeltaTime;
        var buffer = RenderTexture.GetTemporary(480, 270, 24);
        var original = view.targetTexture;
        try
        {
            Time.captureDeltaTime = 1f / 30;
            void Capture()
            {
                view.targetTexture = buffer;
                RenderPipelineManager.beginCameraRendering += Sample;
                try { view.Render(); }
                finally
                {
                    RenderPipelineManager.beginCameraRendering -= Sample;
                    view.targetTexture = original;
                }
            }
            Capture();
            InputSystem.QueueStateEvent(mouse, new MouseState { position = ScreenPosition(.01f), buttons = 1 });
            for (int i = 0; i < 10; i++)
            {
                yield return null;
                Capture();
            }
            Assert.AreEqual(11, samples.Count);
            Assert.True(tool.IsActive && interaction.IsInspecting);
            Assert.Less(samples.Max(p => p.y) - samples[0].y, .06f, "Wrist jumped toward the face");
            Assert.Less(samples[^1].y, samples[0].y - .09f, "Hand did not descend to the rest");
            yield return Pointer(ScreenPosition(.01f));
        }
        finally
        {
            Time.captureDeltaTime = step;
            RenderTexture.ReleaseTemporary(buffer);
        }
    }

    [UnityTest]
    public IEnumerator InspectionRotatesBoardInFrontOfFixedCameraAndResetsBeforeSoldering()
    {
        yield return EnterC();
        var workbench = Object.FindFirstObjectByType<Workbench>();
        Vector3 position = joint.transform.position;
        Quaternion rotation = joint.transform.rotation;
        Vector3 cameraPosition = interaction.View.transform.position;
        Quaternion cameraRotation = interaction.View.transform.rotation;
        yield return Pointer(interaction.View.WorldToScreenPoint(robot.Cover.transform.position));
        yield return Press(Key.F);
        Assert.That(workbench.IsFocused, Is.True);
        InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(Screen.width * .5f, Screen.height * .5f),
            buttons = 2, delta = new Vector2(300, 80) });
        yield return null; yield return null;
        yield return Pointer(new Vector2(Screen.width * .5f, Screen.height * .5f));
        yield return new WaitForSeconds(.6f);
        Assert.That(Quaternion.Angle(cameraRotation, interaction.View.transform.rotation), Is.LessThan(.1f));
        Assert.That(Vector3.Distance(cameraPosition, interaction.View.transform.position), Is.LessThan(.001f));
        Assert.That(Quaternion.Angle(joint.transform.rotation, rotation), Is.GreaterThan(20f));
        Assert.That(joint.Progress, Is.Zero);
        yield return Press(Key.R);
        Assert.That(interaction.IsAtWorkbench, Is.True);
        Assert.That(interaction.IsInspecting, Is.True);
        yield return new WaitForSeconds(1f);
        Assert.That(Vector3.Distance(joint.transform.position, position), Is.LessThan(.0001f));
        Assert.That(Quaternion.Angle(joint.transform.rotation, rotation), Is.LessThan(.01f));
        Assert.That(Vector3.Distance(interaction.View.transform.position, cameraPosition), Is.LessThan(.01f));
        Assert.That(Quaternion.Angle(interaction.View.transform.rotation, cameraRotation), Is.LessThan(.1f));
        PrepareSeam();
        Assert.That(robot.CanSolder(joint, session, out string reason), Is.True, reason);
    }

    void OpenCover()
    {
        foreach (var screw in robot.Cover.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(robot.Cover, false, out _), Is.True);
        Physics.SyncTransforms();
    }

    void PrepareSeam()
    {
        OpenCover();
        Assert.That(robot.ToggleConnection(robot.Connector, out _), Is.True);
        Physics.SyncTransforms();
    }

    bool SeamIsReachable(float position) => Physics.Raycast(
        interaction.View.ScreenPointToRay(ScreenPosition(position)), out var hit,
        3f + Object.FindFirstObjectByType<Workbench>().CameraOffset,
        ~(1 << interaction.gameObject.layer), QueryTriggerInteraction.Ignore)
        && hit.collider.GetComponent<SolderJoint>() == joint;

    IEnumerator WaitForOpenSeam()
    {
        // Mouse scenarios use the same tray transfer as InteractionController.
        Assert.That(robot.Cover.StowOnTray(), Is.True);
        float deadline = Time.realtimeSinceStartup + 2f;
        while ((robot.Cover.IsStowing || !SeamIsReachable(.01f) || !SeamIsReachable(.5f) || !SeamIsReachable(.99f))
            && Time.realtimeSinceStartup < deadline)
            yield return null;
        foreach (float position in new[] { .01f, .5f, .99f })
            Assert.That(SeamIsReachable(position), Is.True,
                $"The falling cover must clear seam sample {position}. " + PointerState(ScreenPosition(position)));
    }

    IEnumerator FinishAndDeliver()
    {
        if (!robot.Connector.IsConnected) Assert.That(robot.ToggleConnection(robot.Connector, out _), Is.True);
        Assert.That(robot.TryPlace(robot.Cover, true, out _), Is.True);
        foreach (var screw in robot.Cover.Screws)
        {
            Assert.That(robot.TryInsertScrew(screw, out string insertReason), Is.True, insertReason);
            robot.Turn(screw, 10000f);
        }
        Assert.That(robot.RunTest(out _), Is.True);
        Assert.That(session.CanDeliverOrder(out _), Is.False);
        float deadline = Time.realtimeSinceStartup + 4f;
        while (robot.IsTesting && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(robot.TestResult, Is.EqualTo(RobotTestResult.Passed));
        yield return Press(Key.Escape);
        string id = session.ActiveOrderId;
        RobotTransportTestFlow.Deliver(session);
        Assert.That(session.TryDeliverOrder(id, out string reason), Is.True, reason);
        Assert.That(session.TryDeliverOrder(id, out _), Is.False);
    }

    IEnumerator CompleteBasicOrder()
    {
        Assert.That(session.TryAcceptOrder(out _), Is.True);
        Object.FindFirstObjectByType<Workbench>().PositionRobot(null);
        robot = session.ActiveRobot;
        OpenCover();
        if (robot.InstalledDrive.Faulty)
        {
            robot.ToggleConnection(robot.Connector, out _);
            var old = robot.InstalledDrive;
            foreach (var screw in old.Screws) robot.Turn(screw, -10000f);
            Assert.That(robot.TryPlace(old, false, out _), Is.True);
            var replacement = robot.GetComponentsInChildren<RepairPart>().Single(p => p.Kind == RepairPartKind.Drive && !p.Faulty);
            Assert.That(robot.TryPlace(replacement, true, out _), Is.True);
            foreach (var screw in replacement.Screws)
            {
                Assert.That(robot.TryInsertScrew(screw, out string insertReason), Is.True, insertReason);
                robot.Turn(screw, 10000f);
            }
        }
        if (session.ActiveOrder.RequiresCleaning)
            foreach (var patch in robot.DirtPatches) patch.CleanStroke(Vector2.zero, Vector2.one, 2f);
        yield return FinishAndDeliver();
        yield return null;
    }

    [UnityTest]
    public IEnumerator EarnBuySolderTestDeliverAndContinueWithoutUnlockCheats()
    {
        yield return CompleteBasicOrder();
        Assert.That(session.Balance, Is.EqualTo(100));
        yield return CompleteBasicOrder();
        Assert.That(session.Balance, Is.EqualTo(220));
        Assert.That(session.OfferedOrder.OrderId, Does.StartWith("A"), "C stays locked before the purchase.");
        EquipmentTestFlow.FaceTerminal(interaction);
        yield return WorkshopTestInput.Interact();
        Assert.That(interaction.IsAtEquipmentShop, Is.True);
        var tab = Object.FindObjectsByType<Button>().Single(b => b.name == "EquipmentTab");
        var tabRect = (RectTransform)tab.transform;
        Vector2 tabPoint = RectTransformUtility.WorldToScreenPoint(null, tabRect.TransformPoint(tabRect.rect.center));
        yield return Pointer(tabPoint, true); yield return Pointer(tabPoint);
        var buy = Object.FindObjectsByType<Button>().Single(b => b.name == "BuyStationButton");
        Vector2 point = RectTransformUtility.WorldToScreenPoint(null, buy.transform.position);
        Assert.That(buy.interactable, Is.True, session.SaveStatus);
        Assert.That(UiHits(point).FirstOrDefault().gameObject?.GetComponentInParent<Button>(), Is.SameAs(buy),
            "The purchase button must be the frontmost UI target. " + PointerState(point));
        yield return Pointer(point, true); yield return Pointer(point);
        Assert.That(session.Balance, Is.EqualTo(40), PointerState(point));
        Assert.That(session.CanOfferSolderingOrders, Is.False);
        yield return Press(Key.Escape);
        yield return EquipmentTestFlow.InstallParcel(session);
        Assert.That(session.CanOfferSolderingOrders, Is.True);
        yield return EnterC(false);
        Assert.That(robot.InstalledDrive.Faulty, Is.False);
        Assert.That(robot.IsFunctional, Is.False);
        PrepareSeam();
        yield return WaitForOpenSeam();
        yield return Pointer(ScreenPosition(.5f));
        yield return new WaitForSeconds(.65f);
        Assert.That(robot.JointFaultFound, Is.True, "An exposed seam can be diagnosed by observation.");
        Assert.That(tool.IsSelected, Is.False);
        yield return Pointer(ScreenPosition(.01f), true);
        Assert.That(tool.Target, Is.SameAs(joint), "The seam must be reachable through the real camera ray.");
        yield return WaitForTip();
        for (int i = 1; i <= 20; i++) yield return Pointer(ScreenPosition(.01f + i * .049f), true);
        yield return Pointer(ScreenPosition(.99f));
        Assert.That(joint.IsRepaired, Is.True);
        Assert.That(robot.IsFunctional, Is.True);
        yield return FinishAndDeliver();
        Assert.That(session.Balance, Is.EqualTo(220));
        Assert.That(session.CompletedOrders, Is.EqualTo(3));
        Assert.That(session.OfferedOrder.OrderId, Is.EqualTo("D-001"));
        Assert.That(session.TryAcceptOrder(out _), Is.True);
        Object.FindFirstObjectByType<Workbench>().PositionRobot(null);
    }

    [UnityTest]
    public IEnumerator ReleaseDuringApproachCancelsColdAndNextStrokeStartsAtCurrentPointer()
    {
        yield return EnterC();
        PrepareSeam();
        yield return WaitForOpenSeam();
        var sound = tool.GetComponent<AudioSource>();
        var vapor = tool.GetComponentInChildren<ParticleSystem>(true);
        Assert.That(vapor, Is.Not.Null);
        float step = Time.captureDeltaTime;
        try
        {
            // Sample the early frames even on a slow test runner.
            Time.captureDeltaTime = 1f / 30f;
            yield return Pointer(ScreenPosition(.05f), true);
            Assert.That(tool.IsActive, Is.True);
            Assert.That(tool.Target, Is.SameAs(joint));
            AssertCold(0, sound, vapor);
            yield return Pointer(ScreenPosition(.45f), true);
            AssertCold(0, sound, vapor);
            yield return Pointer(ScreenPosition(.45f));
            Assert.That(tool.IsActive, Is.False);
            Assert.That(tool.Target, Is.Null);
            AssertCold(0, sound, vapor);

            // The second press crosses most of the seam in the air. Only
            // the short movement after touchdown should leave a solder bead.
            yield return Pointer(ScreenPosition(.02f), true);
            Assert.That(tool.IsActive, Is.True);
            AssertCold(0, sound, vapor);
            yield return Pointer(ScreenPosition(.72f), true);
            AssertCold(0, sound, vapor);
            yield return WaitForTip();
            Assert.That(joint.PositionOnSeam(tool.transform.position), Is.EqualTo(.72f).Within(.035f));
            Assert.That(joint.Progress, Is.Zero);
            Assert.That(tool.IsHeating, Is.False);
            Assert.That(sound.isPlaying, Is.False);
            yield return Pointer(ScreenPosition(.93f), true);
            Assert.That(joint.Progress, Is.InRange(.15f,.35f));
            Assert.That(tool.IsHeating, Is.True);
            Assert.That(sound.isPlaying, Is.True);
            Assert.That(vapor.isEmitting, Is.True);
            yield return Pointer(ScreenPosition(.93f));
            Assert.That(tool.IsActive, Is.False);
            Assert.That(sound.isPlaying, Is.False);
            Assert.That(vapor.isEmitting, Is.False);
        }
        finally { Time.captureDeltaTime = step; }
    }

    [UnityTest]
    public IEnumerator ReachKeepsTheIronOnTargetAndRestoresManualZoom()
    {
        using var settings = new SettingsSnapshot();
        yield return EnterC();
        PrepareSeam();
        yield return WaitForOpenSeam();
        var bench = robot.GetComponentInParent<Workbench>();
        var view = interaction.View;
        yield return new WaitUntil(() => !interaction.IsViewMoving, System.TimeSpan.FromSeconds(3),
            () => Assert.Fail("Inspection did not settle."));
        var home = view.transform.position;
        var before = joint.transform.position;
        bench.UpdateView(Vector2.zero,-1);
        yield return null;
        var manual = joint.transform.position;
        Assert.That(Vector3.Distance(before,manual), Is.GreaterThan(.01f));
        foreach (int amount in new[] { 0, 100 })
        {
            GameplaySettings.BenchMotion = amount;
            var aim = ScreenPosition(.35f);
            yield return Pointer(aim,true);
            yield return WaitForTip();
            Assert.That(Vector2.Distance(aim,ScreenPosition(.35f)),Is.LessThan(.5f));
            float advance = Vector3.Dot(view.transform.position-home,view.transform.forward);
            if (amount == 0) Assert.That(advance,Is.EqualTo(0f).Within(.001f));
            else Assert.That(advance,Is.InRange(.15f,.401f));
            var settled = view.transform.position;
            yield return new WaitForSeconds(.15f);
            Assert.That(Vector3.Distance(settled,view.transform.position),Is.LessThan(.001f));
            Assert.That(joint.Progress,Is.Zero);
            yield return Pointer(aim);
            yield return new WaitForSeconds(.6f);
            Assert.That(Vector3.Distance(view.transform.position,home),Is.LessThan(.001f));
            Assert.That(Vector3.Distance(joint.transform.position,manual),Is.LessThan(.001f));
        }

        // Roll all the way in before the withdrawal begins, then immediately
        // resume. The wheel needs the full remaining range for itself.
        yield return Pointer(ScreenPosition(.5f),true);
        yield return WaitForTip();
        yield return Pointer(ScreenPosition(.5f));
        Assert.That(Vector3.Distance(view.transform.position,home),Is.GreaterThan(.1f));
        for (int i=0; i<20; i++) bench.UpdateView(Vector2.zero,1);
        Assert.That(Vector3.Distance(view.transform.position,home),Is.LessThan(.001f));
        yield return Pointer(ScreenPosition(.5f),true);
        yield return WaitForTip();
        Assert.That(Vector3.Distance(view.transform.position,home),Is.LessThan(.001f));
        Assert.That(joint.Progress,Is.Zero);
        yield return Pointer(ScreenPosition(.5f));
    }

    [UnityTest]
    public IEnumerator IronTakesAndReturnsThroughTheNearLeftRest()
    {
        yield return EnterC();
        PrepareSeam();
        yield return WaitForOpenSeam();
        var hand = interaction.transform.Find("Master · workbench/Glove.L");
        var dock = tool.transform.TransformPoint(0,.145f,0);
        var at = interaction.View.WorldToViewportPoint(dock);
        Assert.That(at.x,Is.InRange(.1f,.5f),"Iron must be on the operator's left");
        Assert.That(at.y,Is.InRange(.04f,.45f),"Use the near edge of the bench");
        float Gap() => Vector3.Distance(dock,hand.TransformPoint(0,-.034f,.08545f));
        var sleeve = hand.Find("Rolled sleeve").GetComponent<SkinnedMeshRenderer>();
        var stand = tool.GetComponentInParent<Workbench>().transform.Find("DriveTestStand").GetComponent<BoxCollider>();
        var cloth = new Mesh();
        var vertices = new List<Vector3>();
        float clearance = float.PositiveInfinity;
        void CheckStand()
        {
            sleeve.BakeMesh(cloth);
            cloth.GetVertices(vertices);
            var toBox = stand.transform.worldToLocalMatrix * sleeve.transform.localToWorldMatrix;
            var half = stand.size * .5f;
            foreach (var vertex in vertices)
            {
                var v = toBox.MultiplyPoint3x4(vertex) - stand.center;
                clearance = Mathf.Min(clearance, Mathf.Max(Mathf.Abs(v.x)-half.x,
                    Mathf.Max(Mathf.Abs(v.y)-half.y, Mathf.Abs(v.z)-half.z)));
            }
        }
        float step = Time.captureDeltaTime;
        try
        {
            Time.captureDeltaTime = 1f/30;
            yield return Pointer(ScreenPosition(.14f),true);
            float pickup = float.PositiveInfinity;
            for (int i=0; i<32 && !tool.HasContact; ++i)
            {
                pickup = Mathf.Min(pickup,Gap());
                CheckStand();
                Assert.That(interaction.View.WorldToViewportPoint(hand.position).x,Is.LessThan(.55f));
                yield return null;
            }
            Assert.That(tool.HasContact,Is.True);
            Assert.That(pickup,Is.LessThan(.006f),"Left hand missed the parked grip");
            var free = interaction.transform.Find("Master · workbench/Glove.R").GetComponent<SkinnedMeshRenderer>();
            float Support() => free.GetBlendShapeWeight(free.sharedMesh.GetBlendShapeIndex("Brace"));
            Assert.That(Support(),Is.GreaterThan(95),"No right palm on the cool rim");
            Assert.That(Vector3.Angle(hand.forward,tool.transform.up),Is.InRange(112f,118f),
                "The leading finger should be on the ribbed end of the iron.");
            yield return Pointer(ScreenPosition(.14f));
            var ironReturn = new ArmReturnProbe(interaction.View,hand);
            float seat = float.PositiveInfinity;
            for (int i=0; i<30; ++i)
            {
                seat = Mathf.Min(seat,Gap());
                Assert.That(tool.HasContact,Is.False);
                yield return null;
                ironReturn.Sample();
                CheckStand();
            }
            Assert.Greater(clearance,.002f,"Cloth crossed the drive tester on the way to or from the iron");
            Assert.That(seat,Is.LessThan(.006f),"Hand released before seating the iron");
            Assert.That(Support(),Is.Zero,"Palm did not release after soldering");
            Assert.That(Vector3.Distance(tool.transform.TransformPoint(0,.145f,0),dock),Is.LessThan(.001f));
            Assert.That(joint.Progress,Is.Zero);
        }
        finally { Object.Destroy(cloth); Time.captureDeltaTime = step; }
    }

    [UnityTest]
    public IEnumerator SleeveYieldsToAStopWithoutLiftingTheIron()
    {
        yield return EnterC();
        PrepareSeam();
        yield return WaitForOpenSeam();
        var hand = interaction.transform.Find("Master · workbench/Glove.L");
        var cuff = hand.Find("Rolled sleeve");
        float step = Time.captureDeltaTime;
        SphereCollider stop = null;
        try
        {
            Time.captureDeltaTime = 1f/30;
            yield return Pointer(ScreenPosition(.36f),true);
            yield return WaitForTip();
            yield return new WaitForSeconds(.36f);
            var tip = tool.transform.position;
            var grip = hand.position;
            var axis = -cuff.forward;
            var normal = Vector3.ProjectOnPlane(-hand.forward,axis);
            if (normal.sqrMagnitude < .001f) normal = Vector3.ProjectOnPlane(hand.up,axis);
            var centre = cuff.position + axis*.204f - normal.normalized*.076f;
            stop = new GameObject("Sleeve clearance probe").AddComponent<SphereCollider>();
            stop.radius = .028f;
            stop.transform.position = centre;
            Physics.SyncTransforms();
            float Separation() => Vector3.ProjectOnPlane(centre-cuff.position,cuff.forward).magnitude - stop.radius;
            Assert.Less(Separation(),.052f);
            var movement = new ArmReturnProbe(interaction.View,hand);
            for (int i=0;i<8;i++)
            {
                yield return null;
                movement.Sample();
                Assert.True(tool.HasContact);
                Assert.Less(Vector3.Distance(hand.position,grip),.001f);
                Assert.Less(Vector3.Distance(tool.transform.position,tip),.001f);
            }
            Assert.Greater(Separation(),.069f,"Forearm failed to clear a stop beside the seam");
            stop.enabled = false;
            for (int i=0;i<10;i++) { yield return null; movement.Sample(); }
            Assert.Less(Vector3.Angle(-cuff.forward,axis),1.5f,"Arm stayed deflected after the stop cleared");
            Assert.That(joint.Progress,Is.Zero);
            yield return Pointer(ScreenPosition(.36f));
        }
        finally
        {
            if (stop) Object.Destroy(stop.gameObject);
            Time.captureDeltaTime = step;
        }
    }

    [UnityTest]
    public IEnumerator DirectBeginWithoutHandsCanStillSolderSynchronously()
    {
        yield return EnterC();
        PrepareSeam();
        yield return WaitForOpenSeam();
        interaction.GetComponent<MasterPresence>().enabled = false;
        Assert.That(tool.Begin(joint, interaction.View, ScreenPosition(.05f)), Is.True);
        Assert.That(tool.HasContact, Is.True);
        Assert.That(joint.Progress, Is.Zero);
        tool.Drag(ScreenPosition(.35f));
        Assert.That(joint.Progress, Is.InRange(.2f,.5f));
        Assert.That(tool.IsHeating, Is.True);
        tool.End();
        Assert.That(tool.IsActive, Is.False);
    }

    [UnityTest]
    public IEnumerator StationaryHoldCannotRepairAndCancelPreservesVisiblePartialWork()
    {
        yield return EnterC(); PrepareSeam();
        yield return WaitForOpenSeam();
        Vector2 handle = interaction.View.WorldToScreenPoint(tool.transform.Find("Handle").position);
        yield return Pointer(handle, true); yield return Pointer(handle);
        Assert.That(tool.IsSelected, Is.False, "The iron works directly on the seam without selection.");
        yield return Pointer(ScreenPosition(.05f), true);
        yield return WaitForTip();
        Assert.That(tool.HasContact, Is.True, "Initial seam contact. " + PointerState(ScreenPosition(.05f)));
        yield return new WaitForSeconds(.2f);
        Assert.That(tool.HasContact, Is.True);
        Assert.That(tool.IsHeating, Is.False);
        Assert.That(tool.GetComponent<AudioSource>().isPlaying, Is.False);
        Assert.That(joint.Progress, Is.Zero);
        yield return Pointer(ScreenPosition(.35f), true);
        float progress = joint.Progress;
        Assert.That(progress, Is.InRange(.2f, .5f), PointerState(ScreenPosition(.35f)));
        var segments = joint.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("Trace")).ToArray();
        Assert.That(segments.Count(r => r.sharedMaterial.name == "SolderRestored"), Is.GreaterThan(0).And.LessThan(24));
        interaction.SendMessage("OnApplicationFocus", false);
        Assert.That(tool.IsActive, Is.False);
        Assert.That(tool.GetComponent<AudioSource>().isPlaying, Is.False);
        yield return Pointer(ScreenPosition(.35f));
        yield return Pointer(ScreenPosition(.4f), true);
        yield return WaitForTip();
        yield return Press(Key.Digit1);
        Assert.That(tool.IsActive, Is.False);
        Assert.That(joint.Progress, Is.EqualTo(progress));
        yield return Press(Key.Escape);
        yield return Pointer(Vector2.zero);
        yield return WorkshopTestInput.Interact();
        Assert.That(joint.Progress, Is.EqualTo(progress));

        Assert.That(tool.IsSelected, Is.False);
        yield return Pointer(ScreenPosition(.99f), true);
        yield return WaitForTip();
        yield return Pointer(ScreenPosition(.01f), true);
        yield return Pointer(ScreenPosition(.01f));
        Assert.That(joint.IsRepaired, Is.True, "Reverse travel can finish the seam.");
    }

    [UnityTest]
    public IEnumerator ToggleSolderingFollowsPointerOffSeamAndStopsOnPressOrEscape()
    {
        yield return EnterC();
        PlayerPrefs.SetInt(HoldModeKey, 1);
        PrepareSeam();
        yield return WaitForOpenSeam();
        yield return Pointer(ScreenPosition(.05f), true);
        yield return Pointer(ScreenPosition(.05f));
        yield return WaitForTip();
        Assert.That(tool.IsActive && tool.HasContact, Is.True);
        Assert.That(joint.Progress, Is.Zero);
        yield return Pointer(ScreenPosition(.3f));
        float progress = joint.Progress;
        Assert.That(progress, Is.InRange(.2f, .4f));
        Vector2 away = ScreenPosition(-.4f);
        yield return Pointer(away);
        Assert.That(tool.HasContact, Is.False);
        Assert.That(tool.IsActive, Is.True);
        Assert.That(tool.GetComponent<AudioSource>().isPlaying, Is.False);
        Assert.That(Vector2.Distance(interaction.View.WorldToScreenPoint(tool.transform.position), away), Is.LessThan(2f));
        yield return Pointer(ScreenPosition(.85f));
        Assert.That(tool.HasContact, Is.True);
        Assert.That(joint.Progress, Is.EqualTo(progress));
        yield return Pointer(ScreenPosition(.85f), true);
        Assert.That(tool.IsActive, Is.False);
        yield return Pointer(ScreenPosition(.85f));
        yield return Pointer(ScreenPosition(.85f), true);
        yield return Pointer(ScreenPosition(.85f));
        Assert.That(tool.IsActive, Is.True);
        yield return WaitForTip();
        yield return Press(Key.Escape);
        Assert.That(tool.IsActive, Is.False);
        Assert.That(interaction.IsAtWorkbench, Is.True);
        Assert.That(joint.Progress, Is.EqualTo(progress));
    }

    [UnityTest]
    public IEnumerator FastTravelRequiresClearSightAlongTheStroke()
    {
        yield return EnterC();
        PrepareSeam();
        yield return WaitForOpenSeam();
        var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        blocker.transform.position = Vector3.Lerp(interaction.View.transform.position, joint.PointOnSeam(.5f), .5f);
        blocker.transform.localScale = Vector3.one * .025f;
        Physics.SyncTransforms();
        Assert.That(SeamIsReachable(.5f), Is.False);
        yield return Pointer(ScreenPosition(.01f), true);
        yield return WaitForTip();
        Assert.That(tool.HasContact, Is.True);
        yield return Pointer(ScreenPosition(.99f), true);
        Assert.That(tool.HasContact, Is.True);
        Assert.That(joint.Progress, Is.Zero);
        blocker.SetActive(false);
        Object.Destroy(blocker);
        yield return Pointer(ScreenPosition(.01f), true);
        Assert.That(joint.IsRepaired, Is.True);
        Assert.That(tool.IsActive, Is.False);
        Assert.That(tool.GetComponent<AudioSource>().isPlaying, Is.False);
    }

    [UnityTest]
    public IEnumerator LostContactAndOcclusionCannotBridgeUnvisitedSegments()
    {
        yield return EnterC(); PrepareSeam();
        yield return WaitForOpenSeam();
        yield return Pointer(ScreenPosition(.05f), true);
        yield return WaitForTip();
        Assert.That(tool.HasContact, Is.True, "Initial seam contact. " + PointerState(ScreenPosition(.05f)));
        yield return Pointer(ScreenPosition(-1f), true);
        Assert.That(tool.HasContact, Is.False);
        yield return Pointer(ScreenPosition(.9f), true);
        Assert.That(tool.HasContact, Is.True, "Contact after leaving the seam. " + PointerState(ScreenPosition(.9f)));
        Assert.That(joint.Progress, Is.Zero);
        yield return Pointer(ScreenPosition(.9f));
        var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        blocker.transform.position = Vector3.Lerp(interaction.View.transform.position, joint.transform.position, .5f);
        blocker.transform.localScale = Vector3.one * .2f;
        Physics.SyncTransforms();
        yield return Pointer(ScreenPosition(.1f), true);
        yield return Pointer(ScreenPosition(.8f), true);
        Assert.That(joint.Progress, Is.Zero);
        Assert.That(tool.IsActive, Is.False);
        Object.Destroy(blocker);
    }

    [UnityTest]
    public IEnumerator DomainRulesRejectClosedConnectedForeignDisabledAndUnownedTargets()
    {
        yield return EnterC();
        Assert.That(robot.CanSolder(joint, session, out _), Is.False);
        OpenCover();
        Assert.That(robot.CanSolder(joint, session, out string reason), Is.False);
        Assert.That(reason, Does.Contain("разъём"));
        robot.ToggleConnection(robot.Connector, out _);
        Assert.That(robot.CanSolder(joint, session, out _), Is.True);
        var other = Object.Instantiate(robot.gameObject);
        Assert.That(robot.CanSolder(other.GetComponent<RobotRepair>().SolderJoint, session, out _), Is.False);
        Assert.That(other.GetComponent<RobotRepair>().CanSolder(other.GetComponent<RobotRepair>().SolderJoint, session, out _), Is.False);
        Object.Destroy(other);
        joint.enabled = false;
        Assert.That(robot.SolderStroke(joint, session, 0, 1), Is.Zero);
        joint.enabled = true;
        SetField(session, "<HasSolderingStation>k__BackingField", false);
        Assert.That(robot.CanSolder(joint, session, out _), Is.False);
        Assert.That(interaction.SolderingSelected, Is.False);
        Assert.That(tool.Begin(joint, interaction.View, ScreenPosition(.1f)), Is.False);
        Assert.That(robot.SolderStroke(joint, session, 0, 1), Is.Zero);
        SetField(session, "<HasSolderingStation>k__BackingField", true);
        session.enabled = false;
        Assert.That(robot.SolderStroke(joint, session, 0, 1), Is.Zero);
        session.enabled = true;
        Assert.That(robot.SolderStroke(joint, session, float.NaN, 1), Is.Zero);
        Assert.That(robot.SolderStroke(joint, session, -.1f, 1), Is.Zero);
        Assert.That(robot.SolderStroke(joint, session, .5f, .5f), Is.Zero);
        Assert.That(joint.Progress, Is.Zero);
    }

    [UnityTest]
    public IEnumerator CoverageDoesNotDependOnSamplingAndResetCreatesFreshJoint()
    {
        yield return EnterC(); PrepareSeam();
        Assert.That(robot.SolderStroke(joint, session, .1f, .6f), Is.GreaterThan(0));
        float expected = joint.Progress;
        Assert.That(robot.SolderStroke(joint, session, .1f, .6f), Is.Zero);
        interaction.ResetRepair();
        yield return null;
        robot = session.ActiveRobot;
        joint = robot.SolderJoint;
        Assert.That(joint.Progress, Is.Zero);
        Assert.That(robot.JointFaultFound, Is.False);
        PrepareSeam();
        for (int i = 0; i < 20; i++) robot.SolderStroke(joint, session, .1f + i * .025f, .1f + (i + 1) * .025f);
        Assert.That(joint.Progress, Is.EqualTo(expected));
        Assert.That(robot.SolderStroke(joint, session, 1f, 0f), Is.GreaterThan(0));
        Assert.That(joint.Progress, Is.EqualTo(1f));
        Assert.That(robot.SolderStroke(joint, session, 0f, 1f), Is.Zero);
    }

    [UnityTest]
    public IEnumerator GoodReplacementCannotBypassBrokenContactOrTestAndUiStopsStroke()
    {
        yield return EnterC(); PrepareSeam();
        var old = robot.InstalledDrive;
        foreach (var screw in old.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(old, false, out _), Is.True);
        Assert.That(old.StowOnTray(), Is.True);
        var replacement = robot.GetComponentsInChildren<RepairPart>().Single(p => p.Kind == RepairPartKind.Drive && !p.IsInstalled && p != old);
        Assert.That(replacement.Faulty, Is.False);
        Assert.That(robot.TryPlace(replacement, true, out _), Is.True);
        foreach (var screw in replacement.Screws)
        {
            Assert.That(robot.TryInsertScrew(screw, out string insertReason), Is.True, insertReason);
            robot.Turn(screw, 10000f);
        }
        Assert.That(robot.IsFunctional, Is.False);
        robot.ToggleConnection(robot.Connector, out _);
        robot.TryPlace(robot.Cover, true, out _);
        foreach (var screw in robot.Cover.Screws)
        {
            Assert.That(robot.TryInsertScrew(screw, out string insertReason), Is.True, insertReason);
            robot.Turn(screw, 10000f);
        }
        Assert.That(robot.RunTest(out _), Is.True);
        Assert.That(robot.CanSolder(joint, session, out _), Is.False);
        while (robot.IsTesting) yield return null;
        Assert.That(robot.TestResult, Is.EqualTo(RobotTestResult.Faulty));
        Assert.That(session.CanDeliverOrder(out _), Is.False);
        PrepareSeam();
        yield return WaitForOpenSeam();
        yield return Pointer(ScreenPosition(.1f), true);
        Assert.That(tool.IsActive, Is.True, PointerState(ScreenPosition(.1f)));
        yield return WaitForTip();
        var overlay = new GameObject("SolderBlockingUI", typeof(RectTransform), typeof(Image));
        var hud = Object.FindObjectsByType<Text>(FindObjectsInactive.Include).Single(t => t.name == "Hint").canvas;
        overlay.transform.SetParent(hud.rootCanvas.transform, false);
        var rect = overlay.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        yield return null; yield return null;
        Assert.That(interaction.IsPointerOverUI, Is.True, PointerState(ScreenPosition(.1f)));
        Assert.That(tool.IsActive, Is.False);
        Assert.That(joint.Progress, Is.Zero);
        Object.Destroy(overlay);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (previousHoldMode < 0) PlayerPrefs.DeleteKey(HoldModeKey);
        else PlayerPrefs.SetInt(HoldModeKey, previousHoldMode);
        var scene = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(SceneManager.CreateScene("SolderCleanup"));
        yield return SceneManager.UnloadSceneAsync(scene);
        yield return null;
        fixture.TearDown();
    }
}
