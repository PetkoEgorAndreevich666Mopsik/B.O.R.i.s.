using System.Collections;
using System.IO;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class RepairDeliveryTests
{
    WorkshopSession session;
    Workbench bench;
    WorkshopProgressStore store;
    ServiceWindow Window => session.Window;
    RobotRepair Bob => session.ActiveRobot;

    IEnumerator Reload()
    {
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        bench = Object.FindAnyObjectByType<Workbench>();
        Assert.That(session.IsProgressReady, Is.True, session.SaveStatus);
    }

    IEnumerator ReceiveBob(int cash)
    {
        store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "B-001", visitorCalled = true, balance = cash, hasSolderingStation = true
        }, out string reason), Is.True, reason);
        yield return Reload();
        Assert.That(session.TryOrderSpareDrive(true, out _), Is.False);
        Assert.That(Window.Talk(out reason), Is.True, reason);
        Assert.That(Window.TryAcceptCard(out reason), Is.True, reason);
        Assert.That(session.RequiresSpareDrive, Is.True);
    }

    void PutOnBench()
    {
        Assert.That(session.Transport.TryPickUp(out var reason), Is.True, reason);
        var mat = bench.transform.Find("ServiceMat").GetComponent<Collider>().bounds;
        Assert.That(session.Transport.TryDrop(new Ray(mat.center + Vector3.up * .5f, Vector3.down), 1), Is.True);
    }

    IEnumerator WaitForParcel()
    {
        float deadline = Time.realtimeSinceStartup + 10;
        while (Window.Phase != ServiceWindowPhase.ParcelReady && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.That(Window.Phase, Is.EqualTo(ServiceWindowPhase.ParcelReady));
        Assert.That(session.ParcelAtWindow, Is.True, session.SaveStatus);
        Assert.That(Window.CanCallVisitor, Is.False);
        Assert.That(session.TryPrepareVisitor(out _), Is.False);
        Assert.That(session.Transport.TryPickUp(out var reason), Is.False);
        Assert.That(reason, Does.Contain("коробку"));
    }

    void Remove(RepairPart part)
    {
        foreach (var screw in part.Screws) Bob.Turn(screw, -10000f);
        Assert.That(Bob.TryPlace(part, false, out var reason), Is.True, reason);
    }

    void Install(RepairPart part)
    {
        Assert.That(Bob.TryPlace(part, true, out var reason), Is.True, reason);
        foreach (var screw in part.Screws)
        {
            Assert.That(Bob.TryInsertScrew(screw, out reason), Is.True, reason);
            Bob.Turn(screw, 10000f);
        }
    }

    IEnumerator RepairAndReturn()
    {
        Assert.That(session.TryMoveSpareDrive(true, out var reason), Is.True, reason);
        yield return null;
        if (Bob.Cover.IsInstalled) Remove(Bob.Cover);
        Assert.That(Bob.ToggleConnection(Bob.Connector, out reason), Is.True, reason);
        Remove(Bob.InstalledDrive);
        Install(Bob.GetComponentsInChildren<RepairPart>().Single(p => p.Kind == RepairPartKind.Drive && !p.WasInitiallyInstalled));
        Assert.That(Bob.ToggleConnection(Bob.Connector, out reason), Is.True, reason);
        Install(Bob.Cover);
        Assert.That(Bob.RunTest(out reason), Is.True, reason);
        yield return new WaitUntil(() => !Bob.IsTesting, System.TimeSpan.FromSeconds(5), () => Assert.Fail("Test stalled"));
        RobotTransportTestFlow.Deliver(session);
        yield return null;
        yield return Reload();
        Assert.That(session.Transport.IsAtDelivery && session.IsRepairComplete, Is.True, session.SaveStatus);
    }

    [UnityTest]
    public IEnumerator ZeroFundsOneParcelOneDeductionAcrossReloadsAndFailedWrites()
    {
        yield return ReceiveBob(0);
        string contract = session.ActiveOrderId;
        Assert.That(session.TryOrderSpareDrive(false, out _), Is.False);
        using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.That(session.TryOrderSpareDrive(true, out _), Is.False);
        Assert.That(session.PaymentDue, Is.Zero);
        Assert.That(session.TryOrderSpareDrive(true, out string reason), Is.True, reason);
        Assert.That(session.TryOrderSpareDrive(true, out _), Is.False);
        Assert.That(session.NetReward, Is.EqualTo(75));
        Assert.That(Window.ParcelStatus, Does.Contain("верстак"));
        yield return Reload();
        Assert.That(Window.Phase, Is.EqualTo(ServiceWindowPhase.InRepair));
        Assert.That(session.PaymentDue, Is.EqualTo(45));
        Assert.That(session.Transport.TryPickUp(out reason), Is.True, reason);
        yield return null;
        session.Transport.CancelCarry();
        Assert.That(Window.HasParcel, Is.False);
        PutOnBench();
        yield return null;
        Remove(Bob.Cover);
        yield return WaitForParcel();
        Assert.That(Window.TrySend(out reason), Is.False);
        Assert.That(reason, Does.Contain("коробку"));
        yield return Reload();
        Assert.That(Window.Phase, Is.EqualTo(ServiceWindowPhase.ParcelReady));
        Assert.That(Window.IsBusy, Is.False);
        Assert.That(bench.HasRobot && !Bob.Cover.IsInstalled, Is.True);
        Assert.That(Bob.ScrewTray.Count, Is.EqualTo(4));
        Assert.That(session.ActiveOrderId, Is.EqualTo(contract));
        var box = GameObject.Find("SpareDriveParcel").GetComponent<Collider>();
        using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.That(Window.TryOpenDriveParcel(box, out reason), Is.False);
        Assert.That(Window.IsParcel(box) && !session.SpareDriveDelivered, Is.True);
        Assert.That(Window.TryOpenDriveParcel(box, out reason), Is.True, reason);
        Assert.That(Window.TryOpenDriveParcel(box, out _), Is.False);
        yield return Reload();
        Assert.That(GameObject.Find("SpareDriveParcel"), Is.Null);
        Assert.That(session.SpareDriveDelivered && !session.SpareDriveOnBench, Is.True);
        Assert.That(session.Balance, Is.Zero);
        yield return RepairAndReturn();
        using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.That(session.TryDeliverOrder(contract, out _), Is.False);
        Assert.That(session.PaymentDue, Is.EqualTo(45));
        Assert.That(session.PartsCost, Is.Zero);
        Assert.That(Window.TrySend(out reason), Is.True, reason);
        yield return new WaitUntil(() => !Window.IsBusy, System.TimeSpan.FromSeconds(12), () => Assert.Fail("Dispatch stalled"));
        Assert.That(session.Balance, Is.EqualTo(75));
        yield return null;
        yield return Reload();
        Assert.That(session.Balance, Is.EqualTo(75));
        Assert.That(session.GrossIncome, Is.EqualTo(120));
        Assert.That(session.PaymentDue, Is.Zero);
        Assert.That(session.PartsCost, Is.EqualTo(45));
        Assert.That(session.CompletedOrders, Is.EqualTo(1));
        Assert.That(session.SpareDriveDelivered || session.ParcelPending, Is.False);
        Assert.That(session.TryDeliverOrder(contract, out _), Is.False);
        Assert.That(Window.CanCallVisitor, Is.True);
    }

    [UnityTest]
    public IEnumerator InterruptedCheckpointRetriesTheSameShipmentAndRepair()
    {
        yield return ReceiveBob(0);
        Assert.That(session.TryOrderSpareDrive(true, out string reason), Is.True, reason);
        PutOnBench();
        using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            yield return new WaitUntil(() => Window.Phase == ServiceWindowPhase.ParcelReady,
                System.TimeSpan.FromSeconds(10), () => Assert.Fail("Parcel did not arrive"));
            Assert.That(session.ParcelAtWindow, Is.False);
            Assert.That(session.CustomerCheckpointPending, Is.True);
        }
        var original = GameObject.Find("SpareDriveParcel");
        yield return new WaitUntil(() => !session.CustomerCheckpointPending && session.ParcelAtWindow,
            System.TimeSpan.FromSeconds(9), () => Assert.Fail(session.SaveStatus));
        Assert.That(GameObject.Find("SpareDriveParcel"), Is.SameAs(original));
        Assert.That(store.TryLoad(out var saved, out reason), Is.True, reason);
        Assert.That(saved.customer.location, Is.EqualTo(CustomerLocation.Workbench));
        Assert.That(saved.parcelAtWindow, Is.True);
        Assert.That(saved.paymentDue, Is.EqualTo(45));
        Assert.That(saved.balance, Is.Zero);
    }

    [UnityTest]
    public IEnumerator PrepaymentUsesCashOnceAndReturnsTheEntireReward()
    {
        yield return ReceiveBob(100);
        Assert.That(session.TryOrderSpareDrive(false, out string reason), Is.True, reason);
        Assert.That(session.Balance, Is.EqualTo(65));
        Assert.That(session.NetReward, Is.EqualTo(120));
        PutOnBench();
        yield return WaitForParcel();
        Assert.That(Window.TryOpenDriveParcel(GameObject.Find("SpareDriveParcel").GetComponent<Collider>(), out reason),
            Is.True, reason);
        Assert.That(session.TryOrderSpareDrive(true, out _), Is.False);
        yield return RepairAndReturn();
        Assert.That(session.TryDeliverOrder(session.ActiveOrderId, out reason), Is.True, reason);
        // Allow the deferred removal of the paid robot to finish before unloading its scene.
        yield return null;
        Assert.That(bench.HasRobot || Window.HasParcel, Is.False);
        yield return Reload();
        Assert.That(session.PartsCost, Is.EqualTo(35));
        Assert.That(session.Balance, Is.EqualTo(185));
        Assert.That(session.PaymentDue, Is.Zero);
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        yield return SceneManager.LoadSceneAsync("main_menu");
    }
}
