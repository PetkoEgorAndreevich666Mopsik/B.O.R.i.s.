#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
using System.Linq;
using Part = BORis.BobBenchState.Part;
using Gear = BORis.BobBenchState.GearKind;

public sealed partial class BobWorkshopInteractionTests
{
    IEnumerator PlaceWithMouse(Vector3 from, Vector3 to, string label)
    {
        yield return ClickWorld(from,label);
        yield return ClickWorld(to,label+" seat");
    }

    static IEnumerator SelectTerminal(string name)
    {
        var button = GameObject.Find(name)?.GetComponent<Button>();
        Assert.That(button && button.isActiveAndEnabled && button.interactable, Is.True, name);
        yield return PlayInput.Click(RectTransformUtility.WorldToScreenPoint(null,button.transform.position));
    }

    IEnumerator Approach(Vector3 from, Collider target)
    {
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = new Vector3(from.x,.035f,from.z);
        body.enabled = true;
        MainMenuFlowTests.LookAt(player,target.bounds.center);
        yield return null;
        yield return null;
    }

    IEnumerator FetchGear(BobServiceRig rig)
    {
        var wheel = rig.Wheel(Gear.New);
        Assert.That(wheel.gameObject.activeInHierarchy || rig.StockDrive.gameObject.activeInHierarchy,Is.False,
            "An empty shaft must not spawn a spare.");
        yield return BobFrame("stock-01-empty");
        yield return Press(Key.F);
        yield return Press(Key.Escape);
        yield return Approach(new Vector3(-2.85f,0,-3.51f),GameObject.Find("TerminalHousing").GetComponent<Collider>());
        yield return PlayInput.Click();
        Assert.That(interaction.IsAtEquipmentShop,Is.True);
        yield return SelectTerminal("InventoryTab");
        yield return SelectTerminal("GearProduct");
        yield return SelectTerminal("ViewDriveButton");
        var title = GameObject.Find("Terminal title").GetComponent<Text>();
        Assert.That(title.text,Does.Contain("Шестерня"));
        Assert.That(GameObject.Find("EquipmentDescription").GetComponent<Text>().text,Does.Contain("10"));
        Assert.That(GameObject.Find("DeferredDriveButton"),Is.Null);
        var render = GameObject.Find("Projection model").GetComponentsInChildren<MeshFilter>();
        Assert.That(render.Any(x => x.sharedMesh == wheel.GetComponent<MeshFilter>().sharedMesh), Is.True);
        yield return new WaitForSeconds(.28f);
        var directory = System.Environment.GetEnvironmentVariable("BORIS_BOB_CAPTURE");
        if (!string.IsNullOrEmpty(directory))
            MainMenuFlowTests.SaveFrame(player.View,title,"stock-02-shop",true,directory:directory);
        yield return SelectTerminal("BuyStationButton");
        Assert.That(session.SpareGearOrdered && !session.SpareDriveOrdered,Is.True);
        Assert.That(GameObject.Find("BuyStationButton").GetComponent<Button>().interactable,Is.False);
        yield return SelectTerminal("CloseEquipmentButton");
        yield return new WaitUntil(() => session.ParcelAtWindow, System.TimeSpan.FromSeconds(12),
            () => Assert.Fail(session.Window.ParcelStatus));
        var box = GameObject.Find("SpareGearParcel").GetComponent<Collider>();
        yield return Approach(box.bounds.center + session.Window.transform.forward*1.52f,box);
        yield return BobFrame("stock-03-parcel");
        yield return PlayInput.Click();
        Assert.That(session.SpareGearDelivered && !session.SpareGearOnBench,Is.True,interaction.Feedback);
        yield return new WaitForSeconds(1f);
        Assert.That(wheel.gameObject.activeInHierarchy,Is.False,"Unpacking delivers to A-02 only");
        var drawer = Object.FindAnyObjectByType<SpareDriveDrawer>();
        var pull = drawer.GetComponents<Collider>().Single(c => c.enabled);
        yield return SpareDriveDrawerTests.AimAt(player,pull);
        yield return PlayInput.Click();
        yield return new WaitForSeconds(.44f);
        var pocket = drawer.transform.Find("Gear pocket").GetComponent<Collider>();
        yield return SpareDriveDrawerTests.AimAt(player,pocket);
        yield return BobFrame("stock-04-drawer");
        yield return PlayInput.Click();
        yield return new WaitForSeconds(.56f);
        Assert.That(session.SpareGearOnBench && wheel.gameObject.activeInHierarchy,Is.True,interaction.Feedback);
        Assert.That(rig.StockDrive.gameObject.activeInHierarchy || session.SpareDriveDelivered,Is.False);
        Assert.That(session.NetReward,Is.EqualTo(120));
        yield return Enter();
        yield return Press(Key.E);
    }

    [UnityTest]
    public IEnumerator DriveAndGearHaveSeparateDrawerPocketsAndNeverShareTheSealedWheel()
    {
        yield return EnterWithFasteners();
        yield return Press(Key.Escape);
        var rig = session.ActiveRobot.GetComponent<BobCustomer>().Rig;
        var gear = rig.Wheel(Gear.New);
        var spare = rig.StockDrive;
        BobOrderTests.PutOnStand(session.BobState);
        Assert.That(session.SaveBob(session.BobState),Is.True);
        yield return Approach(new Vector3(-2.85f,0,-3.51f),GameObject.Find("TerminalHousing").GetComponent<Collider>());
        yield return PlayInput.Click();
        yield return SelectTerminal("EquipmentTab");
        yield return SelectTerminal("DriveProduct");
        yield return SelectTerminal("DeferredDriveButton");
        Assert.That(session.SpareDriveOrdered && !session.SpareGearOrdered, Is.True);
        yield return SelectTerminal("CloseEquipmentButton");
        yield return new WaitUntil(() => session.ParcelAtWindow, System.TimeSpan.FromSeconds(12),
            () => Assert.Fail(session.Window.ParcelStatus));
        var box = GameObject.Find("SpareDriveParcel").GetComponent<Collider>();
        yield return Approach(box.bounds.center + session.Window.transform.forward*1.52f,box);
        yield return PlayInput.Click();
        yield return new WaitForSeconds(1f);
        Assert.That(session.SpareDriveDelivered && !session.SpareDriveOnBench, Is.True);
        Assert.That(session.TryOrderSpareGear(out string reason),Is.True,reason);
        yield return new WaitUntil(() => session.ParcelAtWindow, System.TimeSpan.FromSeconds(12),
            () => Assert.Fail(session.Window.ParcelStatus));
        yield return PlayInput.Click();
        yield return new WaitForSeconds(1f);
        Assert.That(session.SpareGearDelivered && !session.SpareGearOnBench,Is.True);
        var drawer = Object.FindAnyObjectByType<SpareDriveDrawer>();
        var pull = drawer.GetComponents<Collider>().Single(c => c.enabled);
        yield return SpareDriveDrawerTests.AimAt(player,pull);
        yield return PlayInput.Click();
        yield return new WaitForSeconds(.45f);
        var left = drawer.GetComponents<Collider>().Single(c => c.enabled && c != pull);
        var right = drawer.transform.Find("Gear pocket").GetComponent<Collider>();
        yield return SpareDriveDrawerTests.AimAt(player,left);
        yield return BobFrame("stock-05-both");
        Assert.That(gear.gameObject.activeInHierarchy || spare.gameObject.activeInHierarchy,Is.False);
        yield return PlayInput.Click();
        yield return new WaitForSeconds(.6f);
        Assert.That(spare.gameObject.activeInHierarchy && !gear.gameObject.activeInHierarchy,Is.True);
        yield return SpareDriveDrawerTests.AimAt(player,right);
        yield return PlayInput.Click();
        yield return Enter();
        yield return new WaitForSeconds(.5f);
        Assert.That(spare.gameObject.activeInHierarchy && gear.gameObject.activeInHierarchy,Is.True);
        var gearAt = gear.position;
        yield return BobFrame("stock-06-bench");
        yield return PlaceWithMouse(spare.position,rig.Node("Drive").position,"fit sealed drive");
        Assert.That(session.BobState.Replacement,Is.True);
        Assert.That(gear.gameObject.activeInHierarchy,Is.True);
        Assert.That(Vector3.Distance(gear.position,gearAt),Is.LessThan(.001f));
        Assert.That(session.NetReward, Is.EqualTo(75),"The uninstalled gear is still free");
    }

    [UnityTest]
    public IEnumerator HandsCarryTheDriveAndTurnTheGearBeforeChargingOnce()
    {
        yield return EnterWithFasteners(Part.StudTop,Part.StudLow,Part.Vest,Part.StudR,Part.StudL,
            Part.Skirt,Part.Plug,Part.Tension,Part.Belt,Part.Low,Part.DriveA,Part.DriveB);
        var rig = session.ActiveRobot.GetComponent<BobCustomer>().Rig;
        var state = session.BobState;
        var drive = rig.Node("Drive");
        var seat = drive.position;
        var pad = bench.transform.TransformPoint(-.873f,1.21f,-.235f);
        yield return BobFrame("drive-01-released");
        yield return ClickWorld(drive.TransformPoint(-.06f,.028f,-.06f),"pick up disconnected drive");
        Assert.That(state.Off(Part.Drive), Is.False, "Removal is not committed while in hand");
        yield return new WaitForSeconds(.5f);
        Assert.That(Vector3.Distance(drive.position,seat), Is.GreaterThan(.11f));
        yield return BobFrame("drive-02-examine");
        yield return ClickWorld(pad,"seat on test stand");
        Assert.That(state.Off(Part.Drive) && state.table.onStand, Is.True);
        Assert.That(rig.Wheel(Gear.New).gameObject.activeInHierarchy,Is.False,"No automatic spare on stand");
        yield return BobFrame("drive-03-stand");
        yield return ClickWorld(bench.transform.TransformPoint(-.713f,1.219f,-.65f),"stand button");
        Assert.That(state.TestedDrive && !state.Fixed, Is.True);
        var lid = rig.Node("DriveLid");
        yield return ClickWorld(lid.position,"inspect stand");
        Assert.That(state.table.closeUp,Is.True);
        yield return BobFrame("drive-03b-focus");
        var lidSeat = lid.position;
        var lidRest = bench.transform.TransformPoint(-1.311f,1.112f,-.235f);
        yield return ClickWorld(lidSeat,"lid");
        yield return new WaitForSeconds(.3f);
        yield return BobFrame("drive-03c-lid");
        Assert.That(Vector3.Distance(lid.position,lidSeat),Is.GreaterThan(.04f),"detached lid should follow the hand");
        yield return ClickWorld(lidRest,"lid rest");
        Assert.That(state.Off(Part.DriveLid), Is.True);
        yield return BobFrame("drive-04-open");
        var wheel = rig.Wheel(Gear.Worn);
        var spindle = wheel.position;
        var right = bench.transform.right*.041f;
        var forward = bench.transform.forward*.041f;
        yield return PlayInput.Gesture(true,BenchPoint(spindle+right,"gear"));
        for (int i=1;i<=18;i++)
        {
            float angle = Mathf.PI*i/18;
            PlayInput.Move(Mouse.current,BenchPoint(spindle+Mathf.Cos(angle)*right+Mathf.Sin(angle)*forward,"turn"));
            yield return null;
        }
        yield return PlayInput.Gesture(false);
        Assert.That(Mathf.Abs(Mathf.DeltaAngle(0,state.table.angle)),Is.GreaterThan(40));
        var oldRest = bench.transform.TransformPoint(-.47f,1.124f,-.316f);
        yield return PlaceWithMouse(spindle,oldRest,"worn wheel");
        Assert.That(state.Installed, Is.EqualTo(Gear.Empty));
        yield return FetchGear(rig);
        yield return BobFrame("drive-05-wheels");
        var fresh = rig.Wheel(Gear.New);
        yield return ClickWorld(fresh.position,"compare new wheel");
        yield return new WaitForSeconds(.38f);
        Assert.That(session.NetReward, Is.EqualTo(120));
        yield return Press(Key.Escape);
        Assert.That(state.GearUsed, Is.False);
        yield return Press(Key.F);
        Assert.That(state.table.closeUp,Is.False);
        yield return PlaceWithMouse(fresh.position,bench.transform.TransformPoint(.81f,1.1f,-.284f),"stage free wheel");
        yield return BobFrame("drive-05b-mat");
        Assert.That(state.table.Parked(Part.Gear,Gear.New),Is.True);
        Assert.That(state.GearUsed || state.Installed != Gear.Empty,Is.False);
        Assert.That(BobBenchState.TryRestore(state.Save(),false,out var staged),Is.True);
        Assert.That(staged.table.Parked(Part.Gear,Gear.New),Is.True);
        yield return PlaceWithMouse(fresh.position,spindle,"new wheel");
        Assert.That(state.GearUsed && state.Fixed, Is.True);
        Assert.That(session.NetReward, Is.EqualTo(110));
        yield return Press(Key.E);
        Assert.That(state.table.closeUp,Is.True);
        yield return Press(Key.Space, expectMotion: false);
        Assert.That(state.Off(Part.DriveLid) && state.Off(Part.Drive) && state.table.onStand, Is.True);
        Assert.That(state.TestedDrive, Is.False);
        yield return PlaceWithMouse(lid.position,lidSeat,"replace lid");
        Assert.That(state.Off(Part.DriveLid), Is.False);
        yield return Press(Key.Space);
        Assert.That(state.TestedDrive,Is.True);
        Assert.That(state.Off(Part.Drive) && state.table.onStand, Is.True);
        yield return BobFrame("drive-06-verified");
        yield return Press(Key.F);
        yield return PlaceWithMouse(lid.position,seat,"return to body");
        Assert.That(state.Off(Part.Drive) || state.table.onStand, Is.False);
        Assert.That(Vector3.Distance(drive.position,seat),Is.LessThan(.01f));
        Assert.That(wheel.gameObject.activeInHierarchy,Is.True,"The old gear should stay on the mat");
        Assert.That(Vector3.Distance(wheel.position,oldRest),Is.LessThan(.01f));
        Assert.That(BobBenchState.TryRestore(state.Save(),false,out var loaded) && loaded.GearUsed,Is.True);
    }
}
#endif
