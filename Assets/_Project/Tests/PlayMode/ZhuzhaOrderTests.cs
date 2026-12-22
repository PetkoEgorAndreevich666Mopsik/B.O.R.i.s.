using System.Collections;
using System.IO;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class ZhuzhaOrderTests
{
    readonly InputTestFixture input = new();
    WorkshopProgressStore store;
    WorkshopSession session;

    [SetUp]
    public void SetUp()
    {
        input.Setup();
        InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
    }

    [UnityTearDown]
    public IEnumerator Close()
    {
        if (session != null) yield return SceneManager.LoadSceneAsync("main_menu");
        input.TearDown();
    }

    IEnumerator Reload(WorkshopProgress start = null)
    {
        if (start != null) Assert.That(store.TryReset(start, out var reason), Is.True, reason);
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.IsProgressReady, Is.True, session.SaveStatus);
    }

    static WorkshopProgress AfterBob(string nextOrder) => new WorkshopProgress
    {
        version = 2, day = 1, nextOrder = nextOrder, visitorCalled = true,
        hasSolderingStation = true, balance = 210, partsCost = 10,
        completedOrders = 2, completedOrderIds = new[] { "A-001", "B-001" }
    };

    [UnityTest]
    public IEnumerator PartialPullSurvivesRetryAndPaymentRequiresCleanPass() => RepairAndDeliver(false);

    [UnityTest]
    public IEnumerator DemoStopsOnlyAfterPaymentAndKeepsTheWindowClosedOnReload() => RepairAndDeliver(true);

    IEnumerator RepairAndDeliver(bool demo)
    {
        var afterBob = AfterBob("Z-001");
        int startingBalance = afterBob.balance = demo ? 0 : 210;
        int cost = WorkshopSession.TweezersPrice;
        afterBob.firstShiftDemo = demo;
        afterBob.visitorCalled = false;
        yield return Reload(afterBob);
        Assert.That(session.Orders[1].OrderId, Is.EqualTo("B-001"));
        Assert.That(session.Orders[2], Is.SameAs(session.OfferedOrder));
        Assert.That(session.OfferedOrder.ClientName, Is.EqualTo("Жужа"));
        Assert.That(session.OfferedOrder.Symptom, Does.Contain("полоса песка"));
        Assert.That(session.OfferedOrder.Requirements, Does.Not.Contain("леск").And.Not.Contain("рук"));
        Assert.That(session.Window.CanCallVisitor && session.Window.TrySend(out _), Is.True);
        yield return new WaitUntil(() => session.Window.CardAvailable, System.TimeSpan.FromSeconds(12),
            () => Assert.Fail("Жужа не доехала до окна"));
        var customer = session.VisitorRobot.GetComponent<ZhuzhaCustomer>();
        Assert.That(customer && customer.Rig.Root.gameObject.activeSelf, Is.True);
        yield return WindowFrame(customer, "00-arrival");
        Assert.That(session.Window.Talk(out var reason), Is.True, reason);
        Assert.That(session.Window.TryAcceptCard(out reason), Is.True, reason);
        Assert.That(session.BobState, Is.Null);
        Assert.That(session.Transport.TryPickUp(out reason), Is.True, reason);
        var mat = Object.FindAnyObjectByType<Workbench>().transform.Find("ServiceMat").GetComponent<Collider>();
        Assert.That(session.Transport.TryDrop(new Ray(mat.bounds.center + Vector3.up * .5f, Vector3.down), 1), Is.True);
        var state = session.ZhuzhaState;
        Assert.That(state.TrySweep(), Is.False);
        Assert.That(state.TryFlip(), Is.True);
        for (int i = 0; i < 3; i++) Assert.That(state.TryRemove(true), Is.True);
        state.ObserveLine();
        session.CommitZhuzha();
        Assert.That(state.Pull(.375f), Is.False);
        using (new FileStream(store.FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.That(session.TryOrderTweezers(out _), Is.False);
        Assert.That(session.TweezersOrdered || session.TweezersOnBench, Is.False);
        Assert.That(session.Balance, Is.EqualTo(startingBalance));
        Assert.That(session.TryOrderTweezers(out reason), Is.True, reason);
        Assert.That(session.TryOrderTweezers(out _), Is.False);
        Assert.That(session.TryOrderSpareDrive(false, out _), Is.False);
        Assert.That(session.Balance, Is.EqualTo(demo ? 0 : startingBalance - cost));
        Assert.That(session.PaymentDue, Is.EqualTo(demo ? cost : 0));
        yield return new WaitUntil(() => session.ParcelAtWindow, System.TimeSpan.FromSeconds(12),
            () => Assert.Fail("Пинцет не доехал до окна"));
        yield return Reload();
        state = session.ZhuzhaState;
        Assert.That(state.Inverted && state.Left == 3 && state.LineSeen, Is.True);
        Assert.That(session.TweezersOrdered && session.ParcelAtWindow, Is.True);
        Assert.That(state.Pull(.25f), Is.False);
        var box = GameObject.Find("TweezersParcel").GetComponent<Collider>();
        Assert.That(session.Window.TryTakeParcel(box), Is.False);
        using (new FileStream(store.FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Assert.That(session.Window.TryOpenSupplyParcel(box, out _), Is.False);
        Assert.That(session.TweezersOnBench, Is.False);
        Assert.That(session.Window.TryOpenSupplyParcel(box, out reason), Is.True, reason);
        Assert.That(session.Window.TryOpenSupplyParcel(box, out _), Is.False);
        Assert.That(session.TweezersOnBench && !session.ParcelPending, Is.True);
        Assert.That(session.TryOrderTweezers(out _), Is.False);
        Assert.That(session.EquipmentCost, Is.EqualTo(demo ? 0 : cost));
        Assert.That(session.NetReward, Is.EqualTo(session.ActiveOrderReward - (demo ? cost : 0)));
        Assert.That(state.Pull(.375f), Is.True);
        using (new FileStream(store.FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            session.CommitZhuzha();
        Assert.That(session.CustomerCheckpointPending, Is.True);
        Assert.That(session.TrySaveNow(out reason, leaving: true), Is.True, reason);

        yield return Reload();
        state = session.ZhuzhaState;
        Assert.That(state.Removed, Is.EqualTo(.375f));
        Assert.That(session.TweezersOnBench, Is.True);
        Assert.That(state.Inverted && state.Left == 3 && state.SawFault, Is.True);
        Assert.That(session.Transport.TryPickUp(out _), Is.False);
        Assert.That(state.Pull(.625f), Is.True);
        for (int i = 0; i < 3; i++) Assert.That(state.TryInstall(true), Is.True);
        Assert.That(state.TryFlip(), Is.True);
        Assert.That(session.IsRepairComplete || session.Transport.TryPickUp(out _), Is.False);
        Assert.That(state.TrySweep(), Is.True);
        session.CommitZhuzha();
        RobotTransportTestFlow.Deliver(session);
        Assert.That(session.TrySaveNow(out reason, leaving: true), Is.True, reason);

        yield return Reload();
        Assert.That(session.Transport.IsAtDelivery && session.IsRepairComplete, Is.True);
        string id = session.ActiveOrderId;
        int fee = session.ActiveOrderReward;
        Assert.That(session.Window.TrySend(out reason), Is.True, reason);
        yield return new WaitForSeconds(.72f);
        yield return WindowFrame(session.ActiveRobot.GetComponent<ZhuzhaCustomer>(), "11-farewell");
        yield return new WaitUntil(() => !session.Window.IsBusy, System.TimeSpan.FromSeconds(12),
            () => Assert.Fail("Выдача Жужи не завершилась"));
        Assert.That(session.Window.Phase, Is.EqualTo(ServiceWindowPhase.WaitingForNext));
        Assert.That(session.TryDeliverOrder(id, out _), Is.False);
        Assert.That(session.ZhuzhaState, Is.Null);
        Assert.That(session.Balance, Is.EqualTo(startingBalance + fee - cost));
        Assert.That(session.EquipmentCost, Is.EqualTo(cost));
        Assert.That(session.PaymentDue, Is.Zero);
        Assert.That(session.PartsCost, Is.EqualTo(10));
        Assert.That(store.TryLoad(out var saved, out reason), Is.True, reason);
        Assert.That(saved.completedOrderIds, Is.EqualTo(new[] { "A-001", "B-001", "Z-001" }));
        Assert.That(saved.customer.zhuzha, Is.EqualTo(default(ZhuzhaProgress)));
        Assert.That(saved.hasTweezers && !saved.tweezersOrdered, Is.True);
        Assert.That(saved.tweezersPaymentDue, Is.Zero);
        Assert.That(saved.nextOrder, Is.EqualTo("D-001"));
        if (demo)
        {
            Assert.That(saved.ending, Is.EqualTo(ShiftEnding.Close));
            Assert.That(session.OfferedOrder, Is.Null);
            yield return Reload();
            Assert.That(session.Window.CanCallVisitor, Is.False);
            Assert.That(session.WaitingOrder, Is.Null);
            Assert.That(session.TryDeliverOrder(id, out _), Is.False);
            Assert.That(session.Balance, Is.EqualTo(startingBalance + fee - cost));
            Assert.That(session.TweezersOnBench, Is.True);
            PlayInput.Set(Keyboard.current.nKey, true);
            yield return new WaitForSeconds(1.5f);
            PlayInput.Set(Keyboard.current.nKey, false);
            Assert.That(session.Day, Is.EqualTo(1));
            yield break;
        }
        yield return null;
        yield return NextMorning();
        Assert.That(session.OfferedOrder.OrderId, Is.EqualTo("C"));
    }

    [UnityTest]
    public IEnumerator OldPartialPullKeepsTheToolWithoutAnExtraCharge()
    {
        var data = AfterBob("Z-001");
        data.visitorCalled = false;
        data.activeOrder = data.nextOrder;
        data.activeInstance = System.Guid.NewGuid().ToString("N");
        data.activeReward = 140;
        data.customer.location = CustomerLocation.Workbench;
        data.customer.zhuzha = new ZhuzhaProgress { version = 2, inverted = true, left = 3, sawFault = true, removed = .5f };
        yield return Reload(data);
        Assert.That(session.TweezersOnBench, Is.True);
        Assert.That(session.TryOrderTweezers(out _), Is.False);
        Assert.That(session.ZhuzhaState.Pull(.5f), Is.True);
        session.CommitZhuzha();
        Assert.That(store.TryLoad(out var saved, out var reason), Is.True, reason);
        Assert.That(saved.hasTweezers, Is.True);
        Assert.That(saved.balance, Is.EqualTo(data.balance));
        Assert.That(saved.equipmentCost, Is.Zero);
        saved.hasTweezers = false;
        Assert.That(saved.IsValid, Is.False);
    }

    IEnumerator WindowFrame(ZhuzhaCustomer customer, string name)
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        var at = customer.Rig.Root.position;
        var from = at + session.Window.transform.forward * 1.45f;
        player.transform.position = new Vector3(from.x, .05f, from.z);
        body.enabled = true;
        MainMenuFlowTests.LookAt(player, at + Vector3.up * .2f);
        yield return null;
        var hint = System.Array.Find(Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include), t => t.name == "Hint");
        MainMenuFlowTests.SaveFrame(player.View, hint, "zhuzha-" + name, true);
    }

    IEnumerator NextMorning()
    {
        PlayInput.Set(Keyboard.current.nKey, true);
        yield return new WaitUntil(() => session.Day == 2, System.TimeSpan.FromSeconds(6),
            () => Assert.Fail("Next shift did not start"));
        PlayInput.Set(Keyboard.current.nKey, false);
    }

    [UnityTest]
    public IEnumerator DayChangeKeepsVisitorAlreadyOnBeltAheadOfMira()
    {
        var data = AfterBob("D-001");
        data.completedOrders = 3;
        data.completedOrderIds = new[] { "A-001", "B-001", "Z-001" };
        yield return Reload(data);
        yield return NextMorning();
        yield return Reload();
        Assert.That(session.OfferedOrder.OrderId, Is.EqualTo("D-001"));
        Assert.That(session.Window.Talk(out var reason), Is.True, reason);
        Assert.That(session.Window.TryAcceptCard(out reason), Is.True, reason);
        Assert.That(session.WaitingOrder.OrderId, Is.EqualTo("C"));
    }

    [UnityTest]
    public IEnumerator OlderProfileBetweenBobAndNextCallOffersThirdOrder()
    {
        var old = AfterBob("C");
        old.visitorCalled = false;
        yield return Reload(old);
        Assert.That(session.Window.CanCallVisitor, Is.True);
        Assert.That(session.OfferedOrder.OrderId, Is.EqualTo("Z-001"));
        Assert.That(session.Balance, Is.EqualTo(old.balance));
        Assert.That(session.TrySaveNow(out var reason, leaving: true), Is.True, reason);
        yield return Reload();
        Assert.That(session.OfferedOrder.OrderId, Is.EqualTo("Z-001"));
    }

    [UnityTest]
    public IEnumerator OlderProfileKeepsMiraAlreadyCalledToTheWindow()
    {
        yield return Reload(AfterBob("C"));
        Assert.That(session.Window.Talk(out var reason), Is.True, reason);
        Assert.That(session.Window.TryAcceptCard(out reason), Is.True, reason);
        yield return Reload();
        Assert.That(session.ActiveOrder.OrderId, Is.EqualTo("C"));
        Assert.That(session.ZhuzhaState, Is.Null);
        Assert.That(session.WaitingOrder.OrderId, Is.EqualTo("D-001"));
    }

    [Test]
    public void RejectMisplacedOrPrematureCheckpoints()
    {
        var data = AfterBob("Z-001");
        data.visitorCalled = false;
        data.activeOrder = data.nextOrder;
        data.activeInstance = System.Guid.NewGuid().ToString("N");
        data.activeReward = 140;
        data.customer.zhuzha = new ZhuzhaProgress { version = 1, inverted = true, left = 3, sawFault = true };
        Assert.That(data.IsValid, Is.False);
        data.customer.location = CustomerLocation.Return;
        Assert.That(data.IsValid, Is.False);
        data.customer.location = CustomerLocation.Workbench;
        Assert.That(data.IsValid, Is.True);
        data.customer.assembly.tested = true;
        Assert.That(data.IsValid, Is.False);
        data.customer.assembly = default;
        data.activeOrder = data.nextOrder = "C";
        Assert.That(data.IsValid, Is.False);
    }
}
