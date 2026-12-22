using System.Collections;
using System.IO;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Gear = BORis.BobBenchState.GearKind;
using Part = BORis.BobBenchState.Part;
using Stock = BORis.SpareDriveLocation;

public sealed class BobGearSupplyTests
{
    WorkshopSession session;
    BobBenchState Bob => session.BobState;

    static WorkshopProgress Contract() => new()
    {
        version = 2, nextOrder = "B-001", activeOrder = "B-001", activeReward = 120,
        activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true,
        gearSupplyVersion = 1, customer = new CustomerRepair { location = CustomerLocation.Workbench }
    };

    static BobBenchState EmptyAxle()
    {
        var bob = new BobBenchState();
        BobOrderTests.PutOnStand(bob);
        Assert.That(bob.Toggle(Part.DriveLid), Is.Null);
        Assert.That(bob.SwapGear(Gear.Empty), Is.Null);
        bob.table.closeUp = true;
        bob.table.angle = 115;
        return bob;
    }

    IEnumerator Open(WorkshopProgress initial = null)
    {
        if (initial != null)
        {
            var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
            Assert.That(store.TryReset(initial, out string reason), Is.True, reason);
        }
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.IsProgressReady && Bob != null, Is.True, session.SaveStatus);
    }

    [UnityTearDown]
    public IEnumerator Unload()
    {
        if (session == null) yield break;
        yield return null;
        yield return SceneManager.LoadSceneAsync("main_menu");
        session = null;
    }

    [Test]
    public void OneBeltAndOneCustomerOwnTheShipment()
    {
        var order = Contract();
        order.spareGear = Stock.Ordered;
        order.parcelAtWindow = true;
        Assert.That(order.IsValid, Is.True);
        order.spareDrive = Stock.Ordered;
        Assert.That(order.IsValid, Is.False);
        order.spareDrive = Stock.Drawer;
        Assert.That(order.IsValid, Is.True);
        order.spareGear = Stock.Drawer;
        Assert.That(order.IsValid, Is.False);
        order.parcelAtWindow = false;
        Assert.That(order.IsValid, Is.True);
        order.activeOrder = "A-001";
        Assert.That(order.IsValid, Is.False);
    }

    [Test]
    public void NewProfilesRequireTheLooseOrFittedWheelToComeFromStock()
    {
        var order = Contract();
        var bob = EmptyAxle();
        bob.table.loose.Add(new BobBenchState.Placement
        {
            part = Part.Gear, wheel = Gear.New, point = new Vector3(.81f,1.14f,-.28f), rotation = Quaternion.identity
        });
        order.customer.bob = bob.Save();
        Assert.That(order.IsValid, Is.False);
        order.gearSupplyVersion = 0;
        Assert.That(order.IsValid, Is.True, "An old save may already have a loose wheel.");
        Assert.That(bob.SwapGear(Gear.New), Is.Null);
        order.customer.bob = bob.Save();
        Assert.That(order.IsValid, Is.True);
        order.gearSupplyVersion = 1;
        Assert.That(order.IsValid, Is.False);
        order.spareGear = Stock.Drawer;
        Assert.That(order.IsValid, Is.False);
        order.spareGear = Stock.Bench;
        Assert.That(order.IsValid, Is.True);
    }

    [UnityTest]
    public IEnumerator ShipmentRestoresTheOpenDriveAndChargesOnlyOnceOnFitting()
    {
        var order = Contract();
        order.gearSupplyVersion = 0;
        order.customer.bob = EmptyAxle().Save();
        yield return Open(order);
        Assert.That(session.SpareGearDelivered, Is.False, "An empty old axle does not mean the new wheel was taken.");
        Assert.That(session.TryMoveSpareGear(true, out _), Is.False);
        Assert.That(session.TryOrderSpareGear(out string reason), Is.True, reason);
        Assert.That(session.TryOrderSpareGear(out _), Is.False);
        Assert.That(session.TryOrderSpareDrive(true, out _), Is.False);
        Assert.That(session.NetReward, Is.EqualTo(120));
        yield return new WaitUntil(() => session.ParcelAtWindow, System.TimeSpan.FromSeconds(12),
            () => Assert.Fail(session.Window.ParcelStatus));
        yield return Open();
        Assert.That(session.SpareGearOrdered && session.ParcelAtWindow, Is.True);
        var box = GameObject.Find("SpareGearParcel").GetComponent<Collider>();
        Assert.That(session.Window.TryTakeParcel(box), Is.False);
        Assert.That(session.Window.TryOpenDriveParcel(box, out reason), Is.True, reason);
        Assert.That(session.SpareGearDelivered && !session.SpareGearOnBench, Is.True);
        Assert.That(session.SpareDriveDelivered || session.ParcelPending, Is.False);
        yield return Open();
        Assert.That(session.CanOrderSpareGear(out _), Is.False);
        Assert.That(session.TryMoveSpareGear(true, out reason), Is.True, reason);
        yield return Open();
        Assert.That(session.NetReward, Is.EqualTo(120));
        Assert.That(session.SpareGearOnBench && Bob.table.onStand && Bob.table.closeUp, Is.True);
        Assert.That(Bob.table.angle, Is.EqualTo(115));
        Assert.That(Bob.Installed, Is.EqualTo(Gear.Empty));
        Assert.That(Bob.SwapGear(Gear.New), Is.Null);
        Assert.That(session.SaveBob(Bob), Is.True, session.SaveStatus);
        Assert.That(session.TryMoveSpareGear(false, out _), Is.False);
        yield return Open();
        Assert.That(Bob.SwapGear(Gear.Empty), Is.Null);
        Assert.That(Bob.SwapGear(Gear.New), Is.Null);
        Assert.That(session.NetReward, Is.EqualTo(110));
        Assert.That(Bob.Toggle(Part.DriveLid), Is.Null);
        BobOrderTests.Reassemble(Bob);
        BobOrderTests.ConfirmTray(session);
        RobotTransportTestFlow.Deliver(session);
        Assert.That(session.TryDeliverOrder(session.ActiveOrderId, out reason), Is.True, reason);
        Assert.That(session.SpareGearDelivered || session.SpareGearOrdered, Is.False);
        Assert.That(session.PartsCost, Is.EqualTo(10));
        Assert.That(session.Balance, Is.EqualTo(110));
    }

    [UnityTest]
    public IEnumerator LegacyPaidWheelStaysChargedEvenAfterRemovingItFromTheAxle()
    {
        var order = Contract();
        order.gearSupplyVersion = 0;
        var previous = EmptyAxle();
        Assert.That(previous.SwapGear(Gear.New), Is.Null);
        order.customer.bob = previous.Save();
        yield return Open(order);
        Assert.That(session.SpareGearOnBench && Bob.GearUsed, Is.True);
        Assert.That(session.NetReward, Is.EqualTo(110));
        Assert.That(Bob.SwapGear(Gear.Empty), Is.Null);
        Assert.That(session.SaveBob(Bob), Is.True, session.SaveStatus);
        yield return Open();
        Assert.That(session.SpareGearOnBench && Bob.GearUsed && Bob.Off(Part.Gear), Is.True);
        Assert.That(session.NetReward, Is.EqualTo(110));
        Assert.That(session.CanOrderSpareGear(out _), Is.False);
    }

    [UnityTest]
    public IEnumerator LegacyLooseWheelReturnsToDrawerAtomicallyAndUnusedWheelIsReturnedAfterDelivery()
    {
        var order = Contract();
        order.gearSupplyVersion = 0;
        order.spareDrive = Stock.Bench;
        var before = EmptyAxle();
        before.table.loose.Add(new BobBenchState.Placement
        {
            part = Part.Gear, wheel = Gear.New, point = new Vector3(.81f,1.14f,-.28f), rotation = Quaternion.identity
        });
        order.customer.bob = before.Save();
        yield return Open(order);
        Assert.That(session.SpareGearOnBench, Is.True);
        using (new FileStream(session.SavePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.That(session.TryMoveSpareGear(false, out _), Is.False);
        Assert.That(session.SpareGearOnBench && Bob.table.Parked(Part.Gear, Gear.New), Is.True);
        Assert.That(session.TryMoveSpareGear(false, out string reason), Is.True, reason);
        Assert.That(Bob.table.Parked(Part.Gear, Gear.New), Is.False);
        yield return Open();
        Assert.That(session.SpareGearDelivered && !session.SpareGearOnBench, Is.True);
        Assert.That(Bob.table.Parked(Part.Gear, Gear.New), Is.False);
        Assert.That(Bob.SwapGear(Gear.Worn), Is.Null);
        Assert.That(Bob.Toggle(Part.DriveLid), Is.Null);
        Assert.That(Bob.ExchangeDrive(), Is.Null);
        BobOrderTests.Reassemble(Bob);
        BobOrderTests.ConfirmTray(session);
        RobotTransportTestFlow.Deliver(session);
        Assert.That(session.TryDeliverOrder(session.ActiveOrderId, out reason), Is.True, reason);
        Assert.That(session.Balance, Is.EqualTo(120));
        Assert.That(session.SpareGearOrdered || session.SpareGearDelivered, Is.False);
    }
}
