#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using Part = BORis.BobBenchState.Part;

public sealed partial class BobWorkshopInteractionTests
{
    IEnumerator Thread(Part part)
    {
        var head = Head(part);
        bool tightening = head.IsRemoved;
        yield return PlayInput.Gesture(true,Socket(head));
        yield return new WaitUntil(() => tightening ? head.IsTight : head.IsRemoved,
            System.TimeSpan.FromSeconds(4), () => Assert.Fail("No turn on "+part+" tightening="+tightening));
        yield return PlayInput.Gesture(false);
        Assert.That(session.BobState.Off(part),Is.EqualTo(!tightening));
    }

    IEnumerator CarryPanel(Part part, Part stud, Vector3 grab, Vector3 tray)
    {
        var rig = session.ActiveRobot.GetComponent<BobCustomer>().Rig;
        var state = session.BobState;
        var panel = rig.Node(part.ToString());
        var seat = panel.position;
        Vector2 from = BenchPoint(grab,"grip");
        Vector2 to = BenchPoint(tray,"tray");
        yield return PlayInput.Gesture(true,from);
        PlayInput.Move(Mouse.current, Vector2.Lerp(from,to,.51f));
        yield return new WaitForSeconds(.32f);
        yield return BobFrame("lift-"+part);
        Assert.That((panel.position-seat).magnitude,Is.GreaterThan(.2f),part+" must follow before reaching the highlighted socket");
        Assert.That(state.Off(part),Is.False,"Hand movement is not a saved placement");
        Assert.That(Head(stud).gameObject.activeInHierarchy,Is.False,"No empty screw ghosts over open chassis");
        yield return Press(Key.Escape);
        yield return PlayInput.Gesture(false);
        Assert.That((panel.position-seat).magnitude,Is.LessThan(.001f));
        Assert.That(Head(stud).gameObject.activeInHierarchy,Is.True);
        yield return PlayInput.Gesture(true,from);
        PlayInput.Move(Mouse.current,to);
        yield return new WaitForSeconds(.42f);
        Assert.That(Vector3.Distance(panel.position,tray),Is.LessThan(.16f),part+" over target");
        yield return PlayInput.Gesture(false);
        yield return new WaitForSeconds(.5f);
        Assert.That(state.Off(part),Is.True);
    }

    [UnityTest]
    public IEnumerator VestNeedsOnlyTwoClicksWhenTheFirstEndsInOneFrame()
    {
        yield return EnterWithFasteners(Part.StudTop, Part.StudLow);
        var vest = session.ActiveRobot.GetComponent<BobCustomer>().Rig.Node("Vest");
        var start = BenchPoint(vest.TransformPoint(-.062f, -.078f, 0), "grip");
        var mat = BenchPoint(bench.transform.TransformPoint(.51f, 1.101f, .55f), "mat");
        PlayerPrefs.SetInt(HoldMode, 1);
        PlayInput.Move(Mouse.current, start);
        yield return null;
        PlayInput.Set(Mouse.current.leftButton, true);
        PlayInput.Set(Mouse.current.leftButton, false);
        yield return null;
        PlayInput.Move(Mouse.current, mat);
        yield return new WaitForSeconds(.5f);
        Assert.IsFalse(session.BobState.Off(Part.Vest));
        yield return PlayInput.Click();
        yield return new WaitUntil(() => !repair.Busy, System.TimeSpan.FromSeconds(3),
            () => Assert.Fail("Vest did not settle"));
        Assert.IsTrue(session.BobState.table.Parked(Part.Vest));
    }

    [UnityTest]
    public IEnumerator VestSoundsAtItsSupportAndReturnsAfterInterruptedCarry()
    {
        yield return EnterWithFasteners(Part.StudTop, Part.StudLow);
        var vest = session.ActiveRobot.GetComponent<BobCustomer>().Rig.Node("Vest");
        var tray = bench.transform.TransformPoint(-1.278f,1.207f,.321f);
        Vector3 Edge() => vest.TransformPoint(-.062f,-.078f,0);
        void Heard(string cue)
        {
            var voice = GameObject.Find("Workshop audio/" + cue);
            Assert.IsNotNull(voice, cue);
            Assert.Less(Vector3.Distance(voice.transform.position, vest.position), .002f, cue);
        }
        yield return PlaceWithMouse(Edge(), tray, "metal");
        Heard("LidInTray");
        yield return PlayInput.Gesture(true, BenchPoint(Edge(), "grip"));
        // Leave clearance for the whole vest beside the forearm.
        var mat = bench.transform.TransformPoint(.51f,1.101f,.55f);
        PlayInput.Move(Mouse.current, BenchPoint(mat, "mat"));
        yield return new WaitForSeconds(.35f);
        Assert.Greater(Vector3.Distance(vest.position, tray), .2f);
        interaction.SendMessage("OnApplicationFocus", false);
        yield return PlayInput.Gesture(false);
        Assert.Less(Vector3.Distance(vest.position, tray), .002f);
        yield return PlayInput.Gesture(true, BenchPoint(Edge(), "regrip"));
        PlayInput.Move(Mouse.current, BenchPoint(mat, "mat"));
        yield return new WaitForSeconds(.35f);
        yield return PlayInput.Gesture(false);
        yield return new WaitUntil(() => !repair.Busy, System.TimeSpan.FromSeconds(3),
            () => Assert.Fail("Vest did not settle on the mat"));
        Assert.IsTrue(session.BobState.table.Parked(Part.Vest));
        Heard("ModuleOnMat");
    }

    [UnityTest]
    public IEnumerator BothPanelsLeaveTheChassisDuringDragBeforeReachingTheTray()
    {
        yield return EnterWithFasteners(Part.StudTop,Part.StudLow);
        var rig = session.ActiveRobot.GetComponent<BobCustomer>().Rig;
        yield return CarryPanel(Part.Vest,Part.StudTop,rig.Node("Vest").TransformPoint(-.062f,-.078f,0),
            bench.transform.TransformPoint(-1.278f,1.207f,.321f));
        yield return Thread(Part.StudR);
        yield return Thread(Part.StudL);
        yield return CarryPanel(Part.Skirt,Part.StudR,rig.Node("Skirt").position,
            bench.transform.TransformPoint(-.821f,1.211f,.35f));
    }

    [UnityTest]
    public IEnumerator PanelsBeltAndPulleyComeOffByHandAndGoBackIntoTheirSockets()
    {
        yield return EnterWithFasteners();
        var rig = session.ActiveRobot.GetComponent<BobCustomer>().Rig;
        var state = session.BobState;
        var vest = rig.Node("Vest");
        var skirt = rig.Node("Skirt");
        var belt = rig.Node("Belt");
        var pulley = rig.Node("Low");
        Vector3 vestSeat = vest.position, skirtSeat = skirt.position, beltSeat = belt.position, pulleySeat = pulley.position;
        yield return Thread(Part.StudTop);
        yield return Thread(Part.StudLow);
        yield return PlaceWithMouse(vest.TransformPoint(-.062f,-.078f,0),bench.transform.TransformPoint(-1.278f,1.207f,.321f),"vest");
        Assert.That(state.Off(Part.Vest), Is.True,"vest");
        yield return Thread(Part.StudR);
        yield return Thread(Part.StudL);
        yield return PlaceWithMouse(skirtSeat,bench.transform.TransformPoint(-.821f,1.211f,.35f),"lower cover");
        Assert.That(state.Off(Part.Skirt), Is.True,"lower cover");
        yield return BobFrame("panels-01-exposed");
        yield return ClickWorld(rig.Node("Plug").position,"unplug");
        Assert.That(state.Off(Part.Plug), Is.True,"plug");
        yield return ClickWorld(rig.Node("Tension").TransformPoint(-.0293f,.047f,-.063f),"loosen");
        Assert.That(state.Off(Part.Tension), Is.True,"tension");
        yield return PlaceWithMouse(belt.TransformPoint(-.054f,-.086f,0),bench.transform.TransformPoint(.517f,1.113f,.048f),"belt");
        Assert.That(state.Off(Part.Belt), Is.True,"belt");
        yield return PlaceWithMouse(pulleySeat,bench.transform.TransformPoint(-.482f,1.117f,-.518f),"pulley");
        Assert.That(state.Off(Part.Low), Is.True,"pulley");
        yield return Thread(Part.DriveA);
        yield return Thread(Part.DriveB);
        yield return BobFrame("panels-02-off");
        yield return Thread(Part.DriveB);
        yield return Thread(Part.DriveA);
        yield return PlaceWithMouse(pulley.position,pulleySeat,"return pulley");
        Assert.That(state.Off(Part.Low), Is.False,"return pulley");
        yield return PlaceWithMouse(belt.position,beltSeat,"replace belt");
        Assert.That(state.Off(Part.Belt), Is.False,"return belt");
        yield return ClickWorld(rig.Node("Tension").TransformPoint(-.0293f,.047f,-.063f),"tighten");
        Assert.That(state.Off(Part.Tension), Is.False,"return tension");
        yield return ClickWorld(rig.Node("Plug").position,"plug in");
        Assert.That(state.Off(Part.Plug), Is.False,"return plug");
        yield return PlaceWithMouse(skirt.position,skirtSeat,"return lower cover");
        Assert.That(state.Off(Part.Skirt), Is.False,"return skirt");
        yield return Thread(Part.StudL);
        yield return Thread(Part.StudR);
        yield return PlaceWithMouse(vest.position,vestSeat,"return vest");
        Assert.That(state.Off(Part.Vest), Is.False,"return vest");
        yield return Thread(Part.StudLow);
        yield return Thread(Part.StudTop);
        Assert.That(state.Complete && !state.Finished, Is.True);
        Assert.That(session.ActiveRobot.ScrewTray.Count, Is.Zero);
        yield return BobFrame("panels-03-back");
    }

    [UnityTest]
    public IEnumerator PulleyCanRestOnTheMatBetweenSessionsAndEscapeCancelsOnlyTheGrab()
    {
        yield return EnterWithFasteners(Part.StudTop,Part.StudLow,Part.Vest,Part.StudR,Part.StudL,
            Part.Skirt,Part.Plug,Part.Tension,Part.Belt);
        var state = session.BobState;
        var pulley = session.ActiveRobot.GetComponent<BobCustomer>().Rig.Node("Low");
        var seat = pulley.position;
        var mat = bench.transform.TransformPoint(.81f,1.1f,-.284f);
        yield return PlaceWithMouse(seat,mat,"park on mat");
        yield return BobFrame("loose-01-mat");
        Assert.That(state.Off(Part.Low),Is.True);
        Assert.That(state.table.loose.Exists(x => x.part == Part.Low),Is.True);
        var parked = pulley.position;
        Assert.That(Vector3.Distance(parked,mat),Is.LessThan(.095f));
        Assert.That(BobBenchState.TryRestore(state.Save(),false,out var saved),Is.True);
        Assert.That(saved.table.loose.Count,Is.EqualTo(1));
        yield return Press(Key.Escape);
        yield return Enter();
        Assert.That(Vector3.Distance(parked,pulley.position),Is.LessThan(.005f));
        yield return ClickWorld(parked,"inspect pulley");
        yield return new WaitForSeconds(.3f);
        Assert.That(Vector3.Distance(parked,pulley.position),Is.GreaterThan(.1f));
        yield return Press(Key.Escape);
        Assert.That(interaction.IsAtWorkbench,Is.True);
        Assert.That(Vector3.Distance(parked,pulley.position),Is.LessThan(.005f));
        yield return PlaceWithMouse(parked,seat,"restore pulley");
        Assert.That(state.Off(Part.Low),Is.False);
        Assert.That(state.table.loose,Is.Empty);
    }
}
#endif
