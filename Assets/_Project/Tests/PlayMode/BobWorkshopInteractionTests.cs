#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Part = BORis.BobBenchState.Part;

public sealed class BobWorkshopInteractionTests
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
        yield return WorkshopTestInput.Interact(.05f);
        repair = Object.FindAnyObjectByType<BobBench>();
        Assert.That(repair && interaction.IsAtWorkbench && bench.IsOccupied, Is.True, interaction.Feedback);
        Assert.That(repair.State, Is.SameAs(session.BobState));
        Assert.That(interaction.IsInspecting || interaction.ShowReticle, Is.False);
        Assert.That(interaction.Screwdriver, Is.Null);
        var pointer = Object.FindAnyObjectByType<WorkbenchPointer>();
        if (pointer) Assert.That(pointer.Mode, Is.EqualTo(WorkbenchPointerMode.Hidden));
    }

    IEnumerator Press(Key key)
    {
        InputSystem.QueueStateEvent(keys, new KeyboardState(key));
        yield return null;
        yield return null;
        if (key == Key.Space) Assert.That(repair.Busy, Is.True, "The tray must move on Space");
        InputSystem.QueueStateEvent(keys, new KeyboardState());
        yield return null;
        yield return new WaitUntil(() => (!repair || !repair.Busy) && !player.IsReturning,
            System.TimeSpan.FromSeconds(8), () => Assert.Fail("Interaction did not settle after " + key));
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
        yield return Press(Key.X);
        Assert.That(session.BobState.Replacement, Is.False);
        yield return Press(Key.Escape);
        Assert.That(session.TryOrderSpareDrive(true,out reason), Is.True, reason);
        yield return new WaitUntil(() => session.Window.Phase == ServiceWindowPhase.ParcelReady,
            System.TimeSpan.FromSeconds(10), () => Assert.Fail(session.Window.ParcelStatus));
        var box = GameObject.Find("SpareDriveParcel").GetComponent<Collider>();
        Assert.That(session.Window.TryOpenDriveParcel(box,out reason), Is.True, reason);
        Assert.That(session.TryMoveSpareDrive(true,out reason), Is.True, reason);
        yield return Enter();
        yield return Press(Key.X);
        Assert.That(session.BobState.Replacement, Is.True);
        Assert.That(bob.Rig.Wheel(BobBenchState.GearKind.Worn).gameObject.activeInHierarchy, Is.False);
        Assert.That(session.NetReward, Is.EqualTo(75));
        yield return Press(Key.Escape);
        Assert.That(session.TryMoveSpareDrive(false,out _), Is.False);
        yield return Enter();
        yield return Press(Key.X);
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
        yield return Press(Key.Digit2);
        yield return Press(Key.Space);
        Assert.That(state.Finished, Is.False);
        yield return Press(Key.Escape);
        Assert.That(interaction.IsAtWorkbench || bench.IsOccupied || repair, Is.False);
        Assert.That(player.View.fieldOfView, Is.EqualTo(fov).Within(.001f));
        Assert.That(player.View.nearClipPlane, Is.EqualTo(near).Within(.001f));
        Assert.That(transport.TryPickUp(out _), Is.False);
        PlayerPrefs.SetInt(HoldMode, 1);
        yield return Enter();
        yield return Press(Key.Digit3);
        yield return Press(Key.Space);
        Assert.That(state.Finished && session.IsRepairComplete, Is.True);
        yield return Press(Key.Escape);
        Assert.That(interaction.IsAtWorkbench || bench.IsOccupied || repair, Is.False);
        RobotTransportTestFlow.Deliver(session);
        Assert.That(session.CanDeliverOrder(out reason), Is.True, reason);
    }
}
#endif
