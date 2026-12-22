using System.Collections;
using System.IO;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Gear = BORis.BobBenchState.GearKind;
using Load = BORis.BobBenchState.Load;
using Part = BORis.BobBenchState.Part;

public sealed class BobOrderTests
{
    static readonly Part[] ToStand =
    {
        Part.StudLow, Part.StudTop, Part.Vest, Part.StudL, Part.StudR, Part.Skirt, Part.Plug,
        Part.Tension, Part.Belt, Part.Low, Part.DriveB, Part.DriveA, Part.Drive
    };

    WorkshopSession session;
    BobBenchState Bob => session.BobState;

    static WorkshopProgress Contract(SpareDriveLocation spare = SpareDriveLocation.None, int due = 0) =>
        new WorkshopProgress
        {
            version = 2, nextOrder = "B-001", activeOrder = "B-001", activeReward = 120,
            activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true,
            customer = new CustomerRepair { location = CustomerLocation.Workbench },
            spareDrive = spare, paymentDue = due
        };

    IEnumerator Open(WorkshopProgress initial = null)
    {
        if (initial != null)
        {
            var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
            Assert.That(store.TryReset(initial, out var reason), Is.True, reason);
        }
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.IsProgressReady && Bob != null, Is.True, session.SaveStatus);
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        // TryDeliverOrder schedules Destroy for the end of the frame. Do not
        // unload the workshop until Unity has released the customer and rig.
        yield return null;
        if (session != null) yield return SceneManager.LoadSceneAsync("main_menu");
    }

    internal static void PutOnStand(BobBenchState bob, Part through = Part.Drive)
    {
        foreach (Part part in ToStand)
        {
            if (!bob.Off(part)) Assert.That(bob.Toggle(part), Is.Null, part.ToString());
            if (part == through) break;
        }
    }

    internal static void Reassemble(BobBenchState bob)
    {
        for (int i = ToStand.Length - 1; i >= 0; --i)
            Assert.That(bob.Toggle(ToStand[i]), Is.Null, ToStand[i].ToString());
    }

    internal static void ConfirmTray(WorkshopSession workshop)
    {
        var bob = workshop.BobState;
        Assert.That(bob.Test(Load.Cup), Is.Null);
        Assert.That(workshop.IsRepairComplete || workshop.CanDeliverOrder(out _), Is.False);
        Assert.That(workshop.Transport.TryPickUp(out _), Is.False);
        Assert.That(bob.Test(Load.Meal), Is.Null);
        Assert.That(bob.Finished, Is.True);
        Assert.That(workshop.SaveBob(bob), Is.True, workshop.SaveStatus);
    }

    static WorkshopProgress WithGear(WorkshopProgress contract)
    {
        contract.spareGear = SpareDriveLocation.Bench;
        contract.gearSupplyVersion = 1;
        return contract;
    }

    void FitGear()
    {
        PutOnStand(Bob);
        Assert.That(Bob.Toggle(Part.DriveLid), Is.Null);
        Assert.That(Bob.SwapGear(Gear.Empty), Is.Null);
        Assert.That(Bob.SwapGear(Gear.New), Is.Null);
        Assert.That(Bob.Toggle(Part.DriveLid), Is.Null);
    }

    void Settle(int cost, bool stock)
    {
        string id = session.ActiveOrderId;
        Assert.That(session.PaymentDue, Is.EqualTo(cost));
        RobotTransportTestFlow.Deliver(session);
        Assert.That(session.TryDeliverOrder(id, out var reason), Is.True, reason);
        Assert.That(session.TryDeliverOrder(id, out _), Is.False);
        Assert.That(session.BobState, Is.Null);
        Assert.That(session.PaymentDue, Is.Zero);
        Assert.That(session.PartsCost, Is.EqualTo(cost));
        Assert.That(session.Balance, Is.EqualTo(120 - cost));
        Assert.That(session.GrossIncome, Is.EqualTo(120));
        var store = new WorkshopProgressStore(session.SavePath, 2);
        Assert.That(store.TryLoad(out var saved, out reason), Is.True, reason);
        Assert.That(saved.spareDrive, Is.EqualTo(stock ? SpareDriveLocation.Drawer : SpareDriveLocation.None));
        Assert.That(saved.customer.bob, Is.Null.Or.Empty);
        Assert.That(saved.nextOrder, Is.EqualTo("Z-001"));
        Assert.That(session.OfferedOrder.OrderId, Is.EqualTo(saved.nextOrder));
        Assert.That(saved.balance, Is.EqualTo(session.Balance));
    }

    [UnityTest]
    public IEnumerator GearSurvivesLockedCheckpointAndPaysOnceWithoutANewDrive()
    {
        yield return Open(WithGear(Contract()));
        FitGear();
        using (new FileStream(session.SavePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.That(session.SaveBob(Bob), Is.False);
        Assert.That(session.CustomerCheckpointPending, Is.True);
        yield return new WaitUntil(() => !session.CustomerCheckpointPending,
            System.TimeSpan.FromSeconds(6), () => Assert.Fail(session.SaveStatus));
        yield return Open();
        Assert.That(Bob.Off(Part.Drive) && Bob.GearUsed && !Bob.Replacement, Is.True);
        Assert.That(session.GearPaymentDue, Is.EqualTo(10));
        Assert.That(session.Balance + session.PartsCost, Is.Zero);
        Reassemble(Bob);
        ConfirmTray(session);
        yield return Open();
        Assert.That(Bob.Finished, Is.True);
        Settle(10, false);
    }

    [UnityTest]
    public IEnumerator UnpackedDeferredSpareStaysPaidInDrawerAfterOriginalRepair()
    {
        var order = Contract(SpareDriveLocation.Ordered, 45);
        order.parcelAtWindow = true;
        yield return Open(WithGear(order));
        FitGear();
        Reassemble(Bob);
        ConfirmTray(session);
        Assert.That(session.CanDeliverOrder(out var reason), Is.False);
        Assert.That(reason, Does.Contain("коробку"));
        var box = GameObject.Find("SpareDriveParcel").GetComponent<Collider>();
        Assert.That(session.Window.TryOpenDriveParcel(box, out reason), Is.True, reason);
        Assert.That(session.TryMoveSpareDrive(true, out reason), Is.True, reason);
        yield return Open();
        Assert.That(session.DrivePaymentDue, Is.EqualTo(45));
        Assert.That(session.SpareDriveOnBench && !Bob.Replacement, Is.True);
        Settle(55, true);
    }

    [UnityTest]
    public IEnumerator SwitchingToNewDriveStillPaysForTheFittedGear()
    {
        yield return Open(WithGear(Contract(SpareDriveLocation.Bench, 45)));
        FitGear();
        Assert.That(Bob.ExchangeDrive(), Is.Null);
        Assert.That(session.SaveBob(Bob), Is.True, session.SaveStatus);
        yield return Open();
        Assert.That(Bob.Replacement && Bob.GearUsed, Is.True);
        Assert.That(session.TryMoveSpareDrive(false, out _), Is.False);
        Reassemble(Bob);
        ConfirmTray(session);
        Settle(55, false);
    }

    [UnityTest]
    public IEnumerator LegacyPassingArmWithInstalledDriveStillNeedsMeal()
    {
        var order = Contract(SpareDriveLocation.Bench, 45);
        order.customer.assembly.drive = IntroductionDrive.Replacement;
        order.customer.assembly.tested = true;
        yield return Open(order);
        Assert.That(Bob.Replacement && Bob.Fixed, Is.True);
        Assert.That(Bob.Finished || Bob.GearUsed, Is.False);
        Assert.That(session.TryMoveSpareDrive(false, out _), Is.False);
        ConfirmTray(session);
        Settle(45, false);
    }

    [Test]
    public void RejectUnpaidReplacementAndInvalidOrMisplacedState()
    {
        var order = Contract();
        var bob = new BobBenchState();
        PutOnStand(bob);
        Assert.That(bob.ExchangeDrive(), Is.Null);
        order.customer.bob = bob.Save();
        Assert.That(order.IsValid, Is.False);
        order.spareDrive = SpareDriveLocation.Bench;
        Assert.That(order.IsValid, Is.True);
        order.customer.bob = "broken";
        Assert.That(order.IsValid, Is.False);
        order.customer.bob = new BobBenchState().Save();
        order.spareDrive = SpareDriveLocation.None;
        order.activeOrder = "A-001";
        Assert.That(order.IsValid, Is.False);
    }
}
