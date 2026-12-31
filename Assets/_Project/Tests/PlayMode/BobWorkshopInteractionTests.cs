#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Part = BORis.BobBenchState.Part;

public sealed partial class BobWorkshopInteractionTests
{
    const string HoldMode = "BORis.Input.ToggleHold";
    readonly InputTestFixture input = new();
    Keyboard keys;
    WorkshopSession session;
    Workbench bench;
    PlayerController player;
    InteractionController interaction;
    BobBench repair;
    int previousMode;

    [UnitySetUp]
    public IEnumerator StartContract()
    {
        previousMode = PlayerPrefs.GetInt(HoldMode, -1);
        PlayerPrefs.SetInt(HoldMode, 0);
        input.Setup();
        keys = InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "B-001", activeOrder = "B-001", activeReward = 120,
            activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true
        }, out string reason), Is.True, reason);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/CoastalWorkshop.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        bench = Object.FindAnyObjectByType<Workbench>();
        player = Object.FindAnyObjectByType<PlayerController>();
        interaction = player.GetComponent<InteractionController>();
        Assert.That(session.IsProgressReady && session.BobState != null, Is.True, session.SaveStatus);
        Assert.That(bench.HasRobot || session.Transport.IsAtDelivery, Is.False);
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        if (previousMode == -1) PlayerPrefs.DeleteKey(HoldMode);
        else PlayerPrefs.SetInt(HoldMode, previousMode);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/main_menu.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        input.TearDown();
    }

    [UnityTest]
    public IEnumerator TrayCannotPassThroughAnObstacleBetweenItsTwoRestPositions()
    {
        PlayerPrefs.SetInt(HoldMode, 1);
        var transport = session.Transport;
        var rig = session.ActiveRobot.GetComponent<BobCustomer>().Rig;
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = bench.transform.TransformPoint(0, .035f, -2.15f);
        body.enabled = true;
        MainMenuFlowTests.LookAt(player, bench.transform.Find("ServiceMat").GetComponent<Collider>().bounds.center);
        Assert.That(transport.TryPickUp(out string reason), Is.True, reason);
        yield return new WaitForSeconds(.95f);
        var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        blocker.transform.localScale = Vector3.one * .045f;
        blocker.transform.position = bench.transform.TransformPoint(.30f,1.8f,-.59f);
        Physics.SyncTransforms();
        yield return null;
        Assert.That(transport.IsAimingAtSupport, Is.True, "The final place is free");
        yield return PlayInput.Click();
        yield return new WaitForSeconds(.9f);
        Assert.That(bench.HasRobot || transport.IsCarrying || transport.IsAtDelivery,Is.False);
        Assert.That(Vector3.Distance(rig.Root.position,transport.Reception.position),Is.LessThan(.01f));
        Object.Destroy(blocker);
    }

    [UnityTest]
    public IEnumerator TraySeparatesAndBobTiltsContinuouslyIntoTheCradle()
    {
        PlayerPrefs.SetInt(HoldMode, 1);
        var transport = session.Transport;
        var rig = session.ActiveRobot.GetComponent<BobCustomer>().Rig;
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = bench.transform.TransformPoint(0, .035f, -2.15f);
        body.enabled = true;
        MainMenuFlowTests.LookAt(player, bench.transform.Find("ServiceMat").GetComponent<Collider>().bounds.center);
        Assert.That(transport.TryPickUp(out string reason),Is.True, reason);
        yield return new WaitForSeconds(.95f);
        Assert.That(transport.IsAimingAtSupport,Is.True);
        var label = System.Array.Find(Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include),
            t => t.name == "Hint");
        MainMenuFlowTests.SaveFrame(player.View,label,"bob-hover",true);
        yield return PlayInput.Click();
        float deadline = Time.time + 2;
        bool tilting = false;
        while (transport.IsCarrying && Time.time < deadline)
        {
            float angle = Quaternion.Angle(bench.transform.rotation,rig.Root.rotation);
            if (!tilting && angle > 26 && angle < 50)
            {
                tilting = true;
                MainMenuFlowTests.SaveFrame(player.View,label,"bob-tilt",true);
            }
            yield return null;
        }
        Assert.That(tilting && bench.HasRobot && !transport.IsCarrying, Is.True);
        yield return null;
        Assert.That(Quaternion.Angle(bench.transform.rotation,rig.Root.rotation),Is.EqualTo(60).Within(.1));
        Assert.That(Vector3.Distance(bench.transform.TransformPoint(BobServiceRig.BenchLocal),rig.Root.position),Is.LessThan(.001f));
        Assert.That(rig.Node("Tray").position.x,Is.GreaterThan(rig.Root.position.x + .7f));
        MainMenuFlowTests.SaveFrame(player.View,label,"bob-rest",true);
    }

    [UnityTest]
    public IEnumerator CancellingAtSharedPlatformDoesNotTurnReceptionIntoDelivery()
    {
        var transport = session.Transport;
        Assert.That(transport.TryPickUp(out var reason), Is.True, reason);
        transport.CancelCarry();
        Assert.That(transport.IsAtDelivery, Is.False);
        Assert.That(transport.TryPickUp(out reason), Is.True, reason);
        var ray = new Ray(transport.DeliveryZone.bounds.center + Vector3.up * .5f, Vector3.down);
        Assert.That(transport.PreviewDrop(ray, 1f), Is.Null);
        Assert.That(transport.TryDrop(ray, 1f), Is.False);
        yield return null;
        Assert.That(transport.IsAtDelivery || transport.IsCarrying || bench.HasRobot, Is.False);
    }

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
        yield return new WaitForSeconds(.05f);
        repair = Object.FindAnyObjectByType<BobBench>();
        Assert.That(repair && interaction.IsAtWorkbench && bench.IsOccupied, Is.True, interaction.Feedback);
        Assert.That(repair.State, Is.SameAs(session.BobState));
        Assert.That(interaction.IsInspecting || interaction.ShowReticle, Is.False);
        Assert.That(interaction.Screwdriver, Is.Null);
        var pointer = Object.FindAnyObjectByType<WorkbenchPointer>();
        if (pointer) Assert.That(pointer.Mode, Is.Not.EqualTo(WorkbenchPointerMode.Hidden));
    }

    IEnumerator Press(Key key, bool expectMotion = true)
    {
        PlayInput.Set(keys[key], true);
        yield return null;
        yield return null;
        if (key == Key.Space) Assert.That(repair.Busy, Is.EqualTo(expectMotion), "Unexpected motion after Space");
        PlayInput.Set(keys[key], false);
        yield return null;
        yield return new WaitUntil(() => (!repair || !repair.Busy) && !player.IsReturning,
            System.TimeSpan.FromSeconds(8), () => Assert.Fail("Interaction did not settle after " + key));
    }

    [UnityTest]
    public IEnumerator CeilingSwitchStaysInPlaceAndWorksDuringBobsOrder()
    {
        var socket = GameObject.Find("Ceiling cord socket").transform;
        var home = socket.position;
        var control = GameObject.Find("Workbench lamp switch").GetComponent<Collider>();
        var drop = control.bounds.center;
        Assert.That(session.Transport.TryPickUp(out var reason), Is.True, reason);
        var mat = bench.transform.Find("ServiceMat").GetComponent<Collider>();
        Assert.That(session.Transport.TryDrop(new Ray(mat.bounds.center + Vector3.up * .5f, Vector3.down), 1), Is.True);
        yield return Enter();
        Assert.That(socket.position, Is.EqualTo(home));
        Assert.That(Vector3.Distance(control.bounds.center, drop), Is.LessThan(.001f));
        var point = player.View.WorldToViewportPoint(drop);
        Assert.That(point.x, Is.InRange(.02f, .98f));
        Assert.That(point.y, Is.InRange(.02f, .98f));
        yield return BobFrame("lamp-bob");
        var light = GameObject.Find("TaskLight").GetComponent<Light>();
        bool wasOn = light.enabled;
        yield return LampGesture.Pull(player.View.WorldToScreenPoint(control.bounds.center));
        Assert.That(light.enabled, Is.Not.EqualTo(wasOn));
        yield return Press(Key.Escape);
        Assert.That(socket.position, Is.EqualTo(home));
    }

    [UnityTest]
    public IEnumerator ExchangeOnStandRequiresStockAndSurvivesClosingTheBench()
    {
        var bob = session.ActiveRobot.GetComponent<BobCustomer>();
        Assert.That(bob && bob.Rig.Root.gameObject.activeInHierarchy, Is.True);
        Assert.That(Vector3.Distance(bob.Rig.Root.position,session.Transport.Reception.position), Is.LessThan(.01f));
        Assert.That(session.Transport.TryPickUp(out var reason), Is.True, reason);
        var mat = bench.transform.Find("ServiceMat").GetComponent<Collider>();
        Assert.That(session.Transport.TryDrop(new Ray(mat.bounds.center + Vector3.up * .5f, Vector3.down),1f), Is.True);
        BobOrderTests.PutOnStand(session.BobState);
        Assert.That(session.SaveBob(session.BobState), Is.True);
        yield return Enter();
        Assert.That(bob.Rig.StockDrive.gameObject.activeInHierarchy, Is.False);
        Assert.That(session.BobState.Replacement, Is.False);
        yield return Press(Key.Escape);
        Assert.That(session.TryOrderSpareDrive(true,out reason), Is.True, reason);
        yield return new WaitUntil(() => session.Window.Phase == ServiceWindowPhase.ParcelReady,
            System.TimeSpan.FromSeconds(10), () => Assert.Fail(session.Window.ParcelStatus));
        var box = GameObject.Find("SpareDriveParcel").GetComponent<Collider>();
        Assert.That(session.Window.TryOpenDriveParcel(box,out reason), Is.True, reason);
        Assert.That(session.TryMoveSpareDrive(true,out reason), Is.True, reason);
        yield return Enter();
        yield return ClickWorld(bob.Rig.StockDrive.position);
        yield return ClickWorld(bob.Rig.Node("Drive").position);
        Assert.That(session.BobState.Replacement, Is.True);
        Assert.That(bob.Rig.Wheel(BobBenchState.GearKind.Worn).gameObject.activeInHierarchy, Is.False);
        Assert.That(session.NetReward, Is.EqualTo(75));
        yield return Press(Key.Escape);
        Assert.That(session.TryMoveSpareDrive(false,out _), Is.False);
        yield return Enter();
        yield return ClickWorld(bob.Rig.StockDrive.position);
        yield return ClickWorld(bob.Rig.Node("Drive").position);
        Assert.That(session.BobState.Replacement, Is.False);
        yield return Press(Key.Escape);
        Assert.That(session.TryMoveSpareDrive(false,out reason), Is.True, reason);
        Assert.That(session.NetReward, Is.EqualTo(75));
    }

    [UnityTest]
    public IEnumerator RealBenchRestoresRoomAndAllowsDeliveryOnlyAfterMeal()
    {
        var transport = session.Transport;
        Assert.That(transport.TryPickUp(out var reason), Is.True, reason);
        var mat = bench.transform.Find("ServiceMat").GetComponent<Collider>();
        Assert.That(transport.TryDrop(new Ray(mat.bounds.center + Vector3.up * .5f, Vector3.down), 1f), Is.True);
        var state = session.BobState;
        Assert.That(session.TryOrderSpareGear(out reason), Is.True, reason);
        yield return new WaitUntil(() => session.ParcelAtWindow, System.TimeSpan.FromSeconds(12),
            () => Assert.Fail(session.Window.ParcelStatus));
        var box = GameObject.Find("SpareGearParcel").GetComponent<Collider>();
        Assert.That(session.Window.TryOpenDriveParcel(box,out reason),Is.True,reason);
        Assert.That(session.TryMoveSpareGear(true,out reason),Is.True,reason);
        BobOrderTests.PutOnStand(state);
        Assert.That(state.Toggle(Part.DriveLid), Is.Null);
        Assert.That(state.SwapGear(BobBenchState.GearKind.Empty), Is.Null);
        Assert.That(state.SwapGear(BobBenchState.GearKind.New), Is.Null);
        Assert.That(state.Toggle(Part.DriveLid), Is.Null);
        BobOrderTests.Reassemble(state);
        Assert.That(session.SaveBob(state), Is.True, session.SaveStatus);
        float fov = player.View.fieldOfView;
        float near = player.View.nearClipPlane;
        yield return Enter();
        yield return Press(Key.F1);
        yield return Press(Key.Tab);
        Assert.That(player.GetComponent<RepairHUD>().IsJournalOpen, Is.True);
        yield return Press(Key.Escape);
        Assert.That(player.GetComponent<RepairHUD>().IsJournalOpen, Is.False);
        Assert.That(interaction.IsAtWorkbench, Is.True);
        var rig = session.ActiveRobot.GetComponent<BobCustomer>().Rig;
        yield return SetUpTray(rig);
        yield return MoveDish(rig,"Cup",rig.CupSeat);
        Assert.That(state.table.cup && !state.table.meal, Is.True);
        yield return TestPhysicalTray(rig,false,"support-08-repaired-cup");
        Assert.That(state.Finished, Is.False);
        yield return Press(Key.Escape);
        Assert.That(interaction.IsAtWorkbench || bench.IsOccupied || repair, Is.False);
        Assert.That(player.View.fieldOfView, Is.EqualTo(fov).Within(.001f));
        Assert.That(player.View.nearClipPlane, Is.EqualTo(near).Within(.001f));
        Assert.That(transport.TryPickUp(out _), Is.False);
        PlayerPrefs.SetInt(HoldMode, 1);
        yield return Enter();
        yield return new WaitForSeconds(.5f);
        Assert.That(state.table.raised && state.table.tray && state.table.cup, Is.True);
        Assert.That(Vector3.Distance(rig.Node("Cup").position,rig.CupSeat.position), Is.LessThan(.005f));
        yield return BobFrame("support-09-restored");
        yield return MoveDish(rig,"Meal",rig.MealSeat);
        Assert.That(state.table.cup && state.table.meal, Is.True);
        yield return TestPhysicalTray(rig,false,"support-10-success");
        Assert.That(state.Finished && session.IsRepairComplete, Is.True);
        yield return Press(Key.Escape);
        Assert.That(interaction.IsAtWorkbench || bench.IsOccupied || repair, Is.False);
        Assert.That(transport.TryPickUp(out _), Is.False, "The support is still raised");
        yield return Enter();
        yield return new WaitForSeconds(.5f);
        yield return PutAwayTray(rig);
        Assert.That(state.Finished && session.IsRepairComplete, Is.True);
        yield return Press(Key.Escape);
        RobotTransportTestFlow.Deliver(session);
        Assert.That(session.CanDeliverOrder(out reason), Is.True, reason);
    }
}
#endif
