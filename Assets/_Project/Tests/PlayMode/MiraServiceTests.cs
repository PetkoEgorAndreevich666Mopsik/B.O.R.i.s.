using System;
using System.Collections;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed partial class MiraServiceTests
{
    readonly InputTestFixture input = new();
    const string HoldModeKey = "BORis.Input.ToggleHold";
    int previousMode;
    WorkshopSession session;
    RobotRepair mira;
    Workbench bench;
    WorkshopProgressStore store;

    IEnumerator Load()
    {
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/CoastalWorkshop.unity");
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.IsProgressReady, Is.True, session.SaveStatus);
        bench = Object.FindAnyObjectByType<Workbench>();
        mira = session.ActiveRobot;
    }

    [UnitySetUp]
    public IEnumerator ReceiveMira()
    {
        input.Setup();
        InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        previousMode = PlayerPrefs.GetInt(HoldModeKey, -1);
        store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "A-001", visitorCalled = true, hasSolderingStation = true
        }, out string reason), Is.True, reason);
        yield return Load();
        Assert.That(session.VisitorRobot.IsMira, Is.True);
        Assert.That(session.VisitorRobot.GetComponentInChildren<MiraSticker>().transform.parent.name,
            Is.EqualTo("StickerMount"));
        Assert.That(session.ActiveOrder, Is.Null);
        Assert.That(session.Window.Talk(out reason), Is.True, reason);
        Assert.That(session.Window.TryAcceptCard(out reason), Is.True, reason);
        Assert.That(session.Transport.TryPickUp(out reason), Is.True, reason);
        var mat = bench.transform.Find("ServiceMat").GetComponent<Collider>().bounds;
        Assert.That(session.Transport.TryDrop(new Ray(mat.center + Vector3.up * .5f, Vector3.down), 1), Is.True);
        mira = session.ActiveRobot;
        Assert.That(mira.DirtPatches, Has.Length.EqualTo(6));
        Assert.That(mira.RunTest(out reason), Is.False, "A dirty shoulder cannot pass inspection.");
        Assert.That(reason, Does.Contain("очистку"));
        yield return null;
    }

    IEnumerator EnterBenchWithClick(PlayerController player)
    {
        PlayerPrefs.SetInt(HoldModeKey, 1);
        var interaction = player.GetComponent<InteractionController>();
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = bench.transform.TransformPoint(0, .035f, -2.15f);
        body.enabled = true;
        MainMenuFlowTests.LookAt(player, mira.InspectionPivot.position);
        yield return null;
        var eye = player.View.transform;
        Assert.That(Physics.Raycast(eye.position, eye.forward, out var hit, 3f,
            ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(hit.collider.GetComponentInParent<RobotRepair>(), Is.SameAs(mira), hit.collider.name);
        yield return PlayInput.Click();
        yield return new WaitForSeconds(1.4f);
        Assert.That(interaction.IsAtWorkbench, Is.True);
        Assert.That(session.Transport.IsCarrying, Is.False);
    }

    [UnityTest]
    public IEnumerator CloseInspectionKeepsLightClearAndReturnsItToThePendant()
    {
        var lamp = GameObject.Find("TaskLight").GetComponent<Light>();
        var handle = GameObject.Find("Workbench lamp switch").GetComponent<Collider>();
        var housings = GameObject.Find("Врезные плафоны • 56/01");
        var lenses = GameObject.Find("Рассеиватели • 56/01");
        var aisle = GameObject.Find("Main ceiling light").GetComponent<Light>();
        var threshold = GameObject.Find("Свет порога").GetComponent<Light>();
        Assert.IsNotNull(lenses);
        var home = new Pose(lamp.transform.position, lamp.transform.rotation);
        var settings = (lamp.intensity, lamp.range, lamp.spotAngle, lamp.innerSpotAngle);
        var player = Object.FindAnyObjectByType<PlayerController>();
        yield return EnterBenchWithClick(player);
        Assert.IsFalse(housings.activeInHierarchy || lenses.activeInHierarchy);
        Assert.IsTrue(aisle.isActiveAndEnabled && threshold.isActiveAndEnabled);
        var source = lamp.transform.position;
        var point = player.View.WorldToViewportPoint(handle.bounds.center);
        Assert.That(point.x, Is.InRange(.02f, .98f));
        Assert.That(point.y, Is.InRange(.02f, .98f));
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BORIS_EVIDENCE")))
        {
            var hint = Array.Find(Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include), t => t.name == "Hint");
            MainMenuFlowTests.SaveFrame(player.View, hint, "lamp-mira", true);
        }
        Assert.That(lamp.enabled, Is.True);
        var homeHandle = handle.bounds.center;
        Vector2 grip = player.View.WorldToScreenPoint(homeHandle);
        yield return PlayInput.Gesture(true,grip);
        PlayInput.Move(Mouse.current,grip - Vector2.up * (.016f * Screen.height));
        yield return null;
        yield return null;
        Assert.Less(handle.transform.position.y,homeHandle.y);
        yield return PlayInput.Gesture(false);
        yield return new WaitForSeconds(1.05f);
        Assert.IsTrue(lamp.enabled, "Releasing before the click must not toggle the lamp");
        Assert.Less(Vector3.Distance(homeHandle,handle.transform.position),.001f);
        for (int i = 0; i < 12; ++i) bench.UpdateView(Vector2.zero, 1);
        Assert.That(Vector3.Distance(source, mira.InspectionPivot.position), Is.GreaterThan(1.5f));
        bench.AlignInspection();
        CleanOpenMira(mira);
        Assert.That(mira.Cover.StowOnTray(), Is.True);
        yield return new WaitForSeconds(.8f);
        bench.Focus(mira.Cover);
        for (int i = 0; i < 6; ++i) bench.UpdateView(Vector2.zero, 1);
        yield return new WaitForSeconds(.9f);
        Assert.That(bench.FocusedPart, Is.SameAs(mira.Cover));
        Assert.That(Vector3.Distance(player.View.transform.position, mira.Cover.transform.position), Is.LessThan(.65f));
        Assert.That(Vector3.Distance(source, mira.Cover.transform.position), Is.GreaterThan(1.5f));
        Assert.That(lamp.transform.position, Is.EqualTo(source));
        session.Opening.Interact(handle);
        Assert.That(lamp.enabled, Is.False);
        player.GetComponent<InteractionController>().ExitWorkbench();
        Assert.That(lamp.enabled, Is.False);
        Assert.That(Vector3.Distance(lamp.transform.position, home.position), Is.LessThan(.001f));
        Assert.That(Quaternion.Angle(lamp.transform.rotation, home.rotation), Is.LessThan(.1f));
        Assert.That((lamp.intensity, lamp.range, lamp.spotAngle, lamp.innerSpotAngle), Is.EqualTo(settings));
        yield return new WaitUntil(() => housings.activeInHierarchy && lenses.activeInHierarchy,
            TimeSpan.FromSeconds(4), () => Assert.Fail("The ceiling did not return with the room"));
    }

    [UnityTest]
    public IEnumerator ToggleModeClickReturnsToBenchAndPressesCornerByHand()
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        var interaction = player.GetComponent<InteractionController>();
        yield return EnterBenchWithClick(player);
        mira.RestoreSticker(true);
        var mouse = Mouse.current;
        var point = player.View.WorldToScreenPoint(mira.ShoulderDirt.transform.position);
        PlayInput.Move(mouse, point);
        yield return null;
        yield return null;
        Assert.That(interaction.PointedDirt, Is.SameAs(mira.ShoulderDirt));
        yield return PlayInput.Click();
        yield return new WaitForSeconds(.2f);
        Assert.That(mira.StickerKept && !mira.IsTesting, Is.True);
        var press = GameObject.Find("Workshop audio").transform.Find("StickerPress");
        Assert.That(press.GetComponent<AudioSource>().clip.length, Is.EqualTo(.21f).Within(.01f));
        interaction.ExitWorkbench();
    }

    [UnityTest]
    public IEnumerator BrushCatchesCornerAndHandCanFlattenItAfterReload()
    {
        var shoulder = mira.ShoulderDirt.transform;
        var brush = Object.FindAnyObjectByType<BrushTool>();
        var view = new GameObject("Mira brush view").AddComponent<Camera>();
        view.enabled = false;
        view.transform.SetPositionAndRotation(shoulder.position - shoulder.forward * .6f, shoulder.rotation);
        Vector3 start = shoulder.TransformPoint(.054f, .054f, 0);
        Physics.SyncTransforms();
        Assert.That(brush.Begin(mira, view, view.WorldToScreenPoint(start)), Is.True);
        Assert.That(brush.Target, Is.SameAs(mira.ShoulderDirt));
        brush.Drag(view.WorldToScreenPoint(start));
        Assert.That(mira.StickerLifted, Is.False);
        brush.Drag(view.WorldToScreenPoint(shoulder.position));
        brush.End();
        Object.Destroy(view.gameObject);
        Assert.That(mira.StickerLifted, Is.True);
        var lift = GameObject.Find("Workshop audio").transform.Find("StickerLift");
        Assert.That(lift, Is.Not.Null, "The brush should catch the adhesive corner");
        Assert.That(lift.GetComponent<AudioSource>().clip.name, Is.EqualTo("StickerLift"));
        Assert.That(mira.MiraFarewell, Does.Contain("уголок"));
        yield return null;
        Assert.That(store.TryLoad(out var saved, out string reason), Is.True, reason);
        Assert.That(saved.customer.stickerLifted, Is.True);
        yield return Load();
        Assert.That(bench.RobotOnTable && mira.StickerLifted, Is.True);
        Assert.That(mira.PressSticker(), Is.True);
        Assert.That(mira.PressSticker(), Is.False);
        Assert.That(mira.StickerKept, Is.True);
        yield return null;
        Assert.That(store.TryLoad(out saved, out reason), Is.True, reason);
        Assert.That(saved.customer.stickerLifted, Is.False);
    }

    [UnityTest]
    public IEnumerator TwoClickBrushReturnsToTheSamePanelWithoutStartingAnotherDrag()
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        yield return EnterBenchWithClick(player);
        var controls = player.GetComponent<InteractionController>();
        var cover = mira.Cover;
        foreach (var screw in cover.Screws) mira.Turn(screw, -10000f);
        Assert.That(mira.TryPlace(cover, false, out var reason), Is.True, reason);
        Assert.That(cover.StowOnTray(), Is.True);
        yield return new WaitForSeconds(.9f);

        Vector2 Screen(Vector3 position) => player.View.WorldToScreenPoint(position);
        var home = cover.transform.position;
        var mat = Screen(bench.transform.TransformPoint(-.51f, 1.105f, -.25f));
        yield return PlayInput.Click(Screen(home));
        yield return new WaitForSeconds(.6f);
        PlayInput.Move(Mouse.current, mat);
        yield return null;
        Assert.That(controls.IsPlacingPart, Is.True);
        var slot = GameObject.Find("ToolSlot3").transform;
        yield return PlayInput.Click(RectTransformUtility.WorldToScreenPoint(null, slot.position));
        Assert.That(controls.BrushSelected, Is.True);
        Assert.That(controls.HeldPart, Is.SameAs(cover));
        Assert.That(controls.IsInspecting, Is.True);
        yield return new WaitForSeconds(.8f);

        PlayInput.Move(Mouse.current, Screen(mira.FilterDirt.transform.position));
        yield return null;
        PlayInput.Set(Keyboard.current.digit1Key, true);
        yield return null;
        PlayInput.Set(Keyboard.current.digit1Key, false);
        yield return null;
        Assert.That(controls.BrushSelected || controls.IsPlacingPart, Is.False);
        Assert.That(controls.HeldPart, Is.SameAs(cover));
        var rotation = cover.transform.rotation;
        bench.UpdateView(new Vector2(38, 0), 0);
        Assert.That(Quaternion.Angle(rotation, cover.transform.rotation), Is.GreaterThan(1));
        PlayInput.Move(Mouse.current, mat);
        yield return null;
        Assert.That(controls.IsPlacingPart, Is.True);
        PlayInput.Set(Keyboard.current.digit1Key, true);
        yield return null;
        PlayInput.Set(Keyboard.current.digit1Key, false);
        yield return null;
        Assert.That(controls.HeldPart, Is.Null);
        Assert.That(Vector3.Distance(home, cover.transform.position), Is.LessThan(.002f));
        Assert.That(mira.GetComponentsInChildren<RepairPart>().Count(p => p.Kind == RepairPartKind.Cover), Is.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator MiraPanelKeepsTheSameEdgeOnTheWayBackInBothInputModes()
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        yield return EnterBenchWithClick(player);
        var input = player.GetComponent<InteractionController>();
        var cover = mira.Cover;
        foreach (var screw in cover.Screws) mira.Turn(screw, -10000f);
        Assert.That(mira.TryPlace(cover, false, out var reason), Is.True, reason);
        Assert.That(cover.StowOnTray(), Is.True);
        yield return new WaitForSeconds(.9f);
        Assert.That(mira.ToggleConnection(mira.Connector, out reason), Is.True, reason);
        Assert.That(mira.CanPlace(cover, true, out _), Is.False);

        var view = player.View;
        Vector2 Screen(Vector3 world) => view.WorldToScreenPoint(world);
        Vector3 parked = cover.transform.position;
        foreach (int toggle in new[] { 0, 1 })
        {
            PlayerPrefs.SetInt(HoldModeKey, toggle);
            var grab = Screen(parked + bench.transform.right * .23f);
            Assert.That(Physics.Raycast(view.ScreenPointToRay(grab), out var hit, 10f,
                ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore), Is.True);
            Assert.That(hit.collider.GetComponentInParent<RepairPart>(), Is.SameAs(cover));
            var local = cover.transform.InverseTransformPoint(hit.point);
            var mat = Screen(bench.transform.TransformPoint(-.51f, 1.105f, -.25f));
            // Four frames from the tray can wedge the lid between wrist and forearm.
            var previousRate = Time.captureFramerate;
            try
            {
                Time.captureFramerate = 30;
                yield return PlayInput.Gesture(true, grab);
                for (int i = 1; i <= 4; i++)
                {
                    PlayInput.Move(Mouse.current, Vector2.Lerp(grab, mat, i / 4f));
                    yield return null;
                }
                yield return new WaitForSeconds(.5f);
                Assert.That(Vector2.Distance(Screen(cover.transform.TransformPoint(local)), mat), Is.LessThan(1f));
            }
            finally { Time.captureFramerate = previousRate; }
            var brushSlot = RectTransformUtility.WorldToScreenPoint(null, GameObject.Find("ToolSlot3").transform.position);
            foreach (var pointer in new[] { grab, mat, Screen(cover.InstallationAnchor.position), mat, brushSlot, mat })
            {
                PlayInput.Move(Mouse.current, pointer);
                yield return new WaitForSeconds(.6f);
                Assert.That(input.HeldPart, Is.SameAs(cover));
                Assert.That(input.IsPlacingPart && !input.BrushSelected, Is.True);
                Assert.That(input.DropAnchor, Is.Null);
                Assert.That(Vector2.Distance(Screen(cover.transform.TransformPoint(local)), pointer),
                    Is.LessThan(1f), $"Toggle {toggle}, pointer {pointer}");
            }
            input.SendMessage("OnApplicationFocus", false);
            if (toggle == 0) yield return PlayInput.Gesture(false);
            Assert.That(input.HeldPart, Is.Null);
            Assert.That(Vector3.Distance(cover.transform.position, parked), Is.LessThan(.002f));
        }
    }

    [UnityTest]
    public IEnumerator PanelReachesSocketWhenMotionAndReleaseShareAFrame()
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        yield return EnterBenchWithClick(player);
        PlayerPrefs.SetInt(HoldModeKey, 0);
        var cover = mira.Cover;
        foreach (var screw in cover.Screws) mira.Turn(screw, -10000f);
        Assert.IsTrue(mira.TryPlace(cover, false, out var reason), reason);
        Assert.IsTrue(cover.StowOnTray());
        yield return new WaitForSeconds(.9f);
        yield return PlayInput.Gesture(true, player.View.WorldToScreenPoint(cover.transform.position));
        PlayInput.Move(Mouse.current, player.View.WorldToScreenPoint(cover.InstallationAnchor.position));
        PlayInput.Set(Mouse.current.leftButton, false);
        yield return null;
        var controls = player.GetComponent<InteractionController>();
        yield return PlayInput.WaitForPlacement(controls);
        Assert.IsTrue(cover.IsInstalled, controls.Feedback);
        Assert.IsNull(controls.HeldPart);
    }

    [UnityTest]
    public IEnumerator CoverCanCrossBeneathBothArmsOnScreenAndReturnWithoutAnotherPickup()
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        yield return EnterBenchWithClick(player);
        PlayerPrefs.SetInt(HoldModeKey, 0);
        var input = player.GetComponent<InteractionController>();
        var cover = mira.Cover;
        foreach (var screw in cover.Screws) mira.Turn(screw, -10000f);
        Assert.That(mira.TryPlace(cover, false, out string reason), Is.True, reason);
        Assert.That(cover.StowOnTray(), Is.True);
        yield return new WaitForSeconds(.9f);
        var view = player.View;
        var socket = cover.InstallationAnchor;
        var target = view.WorldToScreenPoint(socket.position);
        yield return PlayInput.Gesture(true, view.WorldToScreenPoint(cover.transform.position));
        Assert.That(input.HeldPart, Is.SameAs(cover));
        foreach (float x in new[] { .31f, .69f, .5f })
        {
            PlayInput.Move(Mouse.current, view.ViewportToScreenPoint(new Vector3(x, .26f, 0)));
            yield return new WaitForSeconds(.5f);
            Assert.That(input.DropAnchor, Is.Null);
            Assert.That(cover.transform.position.y, Is.GreaterThan(socket.position.y),
                "The lid must clear the chassis before crossing the front of the mat");
            PlayInput.Move(Mouse.current, target);
            yield return new WaitForSeconds(.8f);
            Assert.That(input.HeldPart, Is.SameAs(cover));
            Assert.That(input.DropAnchor, Is.SameAs(socket));
            Assert.That(Vector3.Distance(socket.position, cover.transform.position), Is.InRange(.075f, .095f));
        }
        yield return PlayInput.Gesture(false);
        yield return PlayInput.WaitForPlacement(input);
        Assert.That(cover.IsInstalled, Is.True, input.Feedback);
    }

    [UnityTest]
    public IEnumerator OpenMiraKeepsRemovedDriveScrewWithConnectorStillAttached()
    {
        string contract = session.ActiveOrderId;
        foreach (var screw in mira.Cover.Screws) mira.Turn(screw, -10000f);
        Assert.That(mira.TryPlace(mira.Cover, false, out string reason), Is.True, reason);
        Assert.That(mira.Connector.IsConnected, Is.True);
        var fastener = mira.InstalledDrive.Screws[0];
        var tool = Object.FindAnyObjectByType<ScrewdriverTool>();
        var view = Object.FindAnyObjectByType<PlayerController>().View;
        Assert.That(tool.Begin(fastener, view, view.WorldToScreenPoint(fastener.transform.position)), Is.True);
        tool.Hold(2f);
        Assert.That(fastener.IsRemoved, Is.True);
        Assert.That(mira.ScrewTray.Count, Is.EqualTo(5));
        Assert.That(session.TrySaveNow(out reason, leaving: true), Is.True, reason);

        yield return Load();
        Assert.That(session.ActiveOrderId, Is.EqualTo(contract));
        Assert.That(bench.HasRobot && mira.IsMira && !mira.Cover.IsInstalled, Is.True);
        Assert.That(mira.Connector.IsConnected, Is.True);
        fastener = mira.InstalledDrive.Screws[0];
        Assert.That(fastener.IsRemoved, Is.True);
        Assert.That(mira.ScrewTray.Count, Is.EqualTo(5));
        Assert.That(mira.TryInsertScrew(fastener, out reason), Is.True, reason);
        mira.Turn(fastener, 10000f);
        Assert.That(fastener.IsTight, Is.True);
        Assert.That(mira.ScrewTray.Count, Is.EqualTo(4));
    }

    static void CleanOpenMira(RobotRepair mira, bool liftCorner = false)
    {
        var patch = mira.ShoulderDirt;
        var endpoint = patch.transform.TransformPoint(.055f, .055f, 0);
        var center = patch.transform.position;
        Assert.That(liftCorner ? patch.CleanStroke(endpoint, center, .035f)
            : patch.CleanStroke(center, endpoint, .035f), Is.Positive);
        Assert.That(mira.StickerLifted, Is.EqualTo(liftCorner));
        foreach (var screw in mira.Cover.Screws) mira.Turn(screw, -10000f);
        Assert.That(mira.TryPlace(mira.Cover, false, out string reason), Is.True, reason);
        foreach (var surface in mira.DirtPatches)
        {
            Assert.That(mira.CanClean(surface, out reason), Is.True, reason);
            surface.CleanStroke(Vector2.zero, Vector2.one, 2);
        }
    }

    internal static IEnumerator FinishAtBench(RobotRepair mira, Camera view)
    {
        CleanOpenMira(mira);
        Assert.That(mira.Cover.StowOnTray(), Is.True);
        yield return new WaitForSeconds(.6f);
        yield return RefitAndInspect(mira, view);
    }

    static IEnumerator RefitAndInspect(RobotRepair mira, Camera view)
    {
        var cover = mira.Cover;
        Vector2 Screen(Vector3 world) => view.WorldToScreenPoint(world);
        yield return PlayInput.Gesture(true, Screen(cover.transform.position));
        var input = Object.FindAnyObjectByType<InteractionController>();
        Assert.That(input.HeldPart, Is.SameAs(cover));
        yield return new WaitForSeconds(.5f);
        yield return PlayInput.Gesture(false, Screen(cover.InstallationAnchor.position));
        yield return PlayInput.WaitForPlacement(input);
        Assert.That(cover.IsInstalled, Is.True, input.Feedback);
        yield return new WaitForSeconds(.5f);
        foreach (var screw in cover.Screws)
        {
            yield return PlayInput.Gesture(true, Screen(screw.transform.position));
            yield return new WaitForSeconds(1.2f);
            if (!SettingsMenu.ToggleHoldEnabled) yield return PlayInput.Gesture(false);
            Assert.That(screw.IsTight, Is.True, input.Feedback);
        }
        Assert.That(mira.StickerKept, Is.True);
        yield return PlayInput.Click(Screen(mira.ShoulderDirt.transform.position));
        Assert.That(mira.IsTesting, Is.True, input.Feedback);
        yield return new WaitForSeconds(.84f);
        var label = Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include);
        MainMenuFlowTests.SaveFrame(view, Array.Find(label, t => t.name == "Hint"),
            SettingsMenu.ToggleHoldEnabled ? "click-04-inspection" : "hold-04-inspection", true);
        yield return new WaitUntil(() => !mira.IsTesting, TimeSpan.FromSeconds(5), () => Assert.Fail("Inspection stalled"));
        Assert.That(mira.TestResult, Is.EqualTo(RobotTestResult.Passed));
    }

    void ReassembleMira()
    {
        Assert.That(mira.TryPlace(mira.Cover, true, out string reason), Is.True, reason);
        foreach (var screw in mira.Cover.Screws)
        {
            Assert.That(mira.TryInsertScrew(screw, out reason), Is.True, reason);
            mira.Turn(screw, 10000f);
        }
    }

    [UnityTest]
    public IEnumerator TriangleInspectsWithoutFlatteningCornerAndHistoryKeepsOnePayment()
    {
        string id = session.ActiveOrderId;
        CleanOpenMira(mira, liftCorner: true);
        ReassembleMira();
        var player = Object.FindAnyObjectByType<PlayerController>();
        yield return EnterBenchWithClick(player);
        var interaction = player.GetComponent<InteractionController>();
        yield return PlayInput.Click(player.View.WorldToScreenPoint(bench.TestButton.bounds.center));
        Assert.That(mira.IsTesting, Is.True, interaction.Feedback);
        yield return new WaitUntil(() => !mira.IsTesting, TimeSpan.FromSeconds(5), () => Assert.Fail("Inspection stalled"));
        Assert.That(session.IsRepairComplete && mira.StickerLifted, Is.True);
        interaction.ExitWorkbench();
        yield return new WaitForSeconds(.75f);
        RobotTransportTestFlow.Deliver(session);
        Assert.That(session.TrySaveNow(out string reason, leaving: true), Is.True, reason);

        yield return Load();
        Assert.That(session.ActiveOrderId, Is.EqualTo(id));
        Assert.That(session.Transport.IsAtDelivery && session.IsRepairComplete && mira.StickerLifted, Is.True);
        Assert.That(session.Balance, Is.Zero);
        Assert.That(session.Window.TrySend(out reason), Is.True, reason);
        Assert.That(session.Window.SpeechText, Does.Contain("уголок"));
        yield return new WaitUntil(() => !session.Window.IsBusy, TimeSpan.FromSeconds(12), () => Assert.Fail("Conveyor stalled"));
        Assert.That(session.Balance, Is.EqualTo(100));
        yield return null;

        yield return Load();
        Assert.That(session.TryDeliverOrder(id, out _), Is.False);
        Assert.That(session.Balance, Is.EqualTo(100));
        Assert.That(session.MiraServiced, Is.True);
        Assert.That(session.MiraStickerKept, Is.False);
        Assert.That(session.CompletedOrderIds, Is.EqualTo(new[] { "A-001" }));
        Assert.That(session.CompletedOrders, Is.EqualTo(1));
        Assert.That(session.OfferedOrder.OrderId, Is.EqualTo("B-001"));
        PlayInput.Set(Keyboard.current.tabKey, true);
        yield return null;
        PlayInput.Set(Keyboard.current.tabKey, false);
        yield return null;
        var journal = Object.FindAnyObjectByType<RepairChecklistView>();
        Assert.That(journal, Is.Not.Null);
        journal.transform.Find("JournalTab2").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        var history = journal.transform.Find("JournalScroll/JournalContent/JournalObservations").GetComponent<UnityEngine.UI.Text>();
        Assert.That(history.text, Does.Contain("уголок"));
    }

    [UnityTest]
    public IEnumerator CarefulCleaningInspectionAndSinglePaymentSurviveReload()
    {
        CleanOpenMira(mira);
        var patch = mira.ShoulderDirt;
        ReassembleMira();
        Assert.That(session.CanDeliverOrder(out string reason), Is.False);
        Assert.That(reason, Does.Contain("плечо"));
        var bearing = mira.InspectionPivot.Find("Mira/ShoulderL");
        Assert.That(bearing, Is.Not.Null);
        Quaternion rest = bearing.rotation;
        var boat = patch.transform.position;
        Assert.That(mira.RunTest(out reason), Is.True, reason);
        yield return new WaitUntil(() => Quaternion.Angle(bearing.rotation, rest) >= 10,
            TimeSpan.FromSeconds(4), () => Assert.Fail("Shoulder never turned"));
        Assert.That(Quaternion.Angle(bearing.rotation, rest), Is.InRange(10f, 21f));
        Assert.That(Vector3.Distance(boat, patch.transform.position), Is.LessThan(.0001f));
        mira.CancelTest();
        Assert.That(Quaternion.Angle(bearing.rotation, rest), Is.LessThan(.1f));
        Assert.That(session.IsRepairComplete, Is.False);
        Assert.That(mira.RunTest(out reason), Is.True, reason);
        yield return new WaitUntil(() => !mira.IsTesting, TimeSpan.FromSeconds(5), () => Assert.Fail("Inspection stalled"));
        yield return null;
        Assert.That(session.IsRepairComplete, Is.True);
        yield return Load();
        Assert.That(mira.LastArmObservation, Is.EqualTo(ArmObservation.NotTested));
        Assert.That(mira.Findings, Does.Contain("Плечо осмотрено"));
        Assert.That(session.IsRepairComplete && mira.StickerKept, Is.True);
        string id = session.ActiveOrderId;
        RobotTransportTestFlow.Deliver(session);
        Assert.That(session.Window.TrySend(out reason), Is.True, reason);
        Assert.That(session.Window.SpeechText, Does.Contain("кораблик"));
        yield return new WaitUntil(() => !session.Window.IsBusy, TimeSpan.FromSeconds(12), () => Assert.Fail("Conveyor stalled"));
        Assert.That(session.Balance, Is.EqualTo(100));
        yield return null; // Let Unity finish destroying the departing customer before loading the workshop.
        yield return Load();
        Assert.That(session.TryDeliverOrder(id, out _), Is.False);
        Assert.That(session.MiraServiced && session.MiraStickerKept, Is.True);
        Assert.That(session.CompletedOrders, Is.EqualTo(1));
        Assert.That(session.Balance, Is.EqualTo(100));
        Assert.That(session.OfferedOrder.OrderId, Is.EqualTo("B-001"));
    }

    [UnityTearDown]
    public IEnumerator Unload()
    {
        if (previousMode < 0) PlayerPrefs.DeleteKey(HoldModeKey);
        else PlayerPrefs.SetInt(HoldModeKey, previousMode);
        var scene = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(SceneManager.CreateScene("Mira cleanup"));
        yield return SceneManager.UnloadSceneAsync(scene);
        input.TearDown();
    }
}
