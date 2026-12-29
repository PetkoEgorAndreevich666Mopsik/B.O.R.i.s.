#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

public sealed partial class ZhuzhaWorkshopInteractionTests
{
    // Grip solid metal rather than the central socket or a gap in the fibres.
    Vector2 PartGrip(string name) => ScreenPoint(rig.Node(name).position +
        (name.StartsWith("Brush") ? bench.transform.right * .062f : Vector3.zero));

    IEnumerator Transfer(string part, int stage)
    {
        bool lhs = part.EndsWith("L");
        int Stage() => lhs ? repair.State.Left : repair.State.Right;
        var node = rig.Node(part);
        if (part.StartsWith("Bolt"))
        {
            var head = node.GetComponent<ScrewFastener>();
            var tool = bench.GetComponentInChildren<ScrewdriverTool>();
            yield return PlayInput.Gesture(true, ScreenPoint(node.position));
            Assert.That(tool.Target, Is.SameAs(head), part);
            if (lhs && stage == 2)
            {
                yield return new WaitForSeconds(.18f);
                Capture("05-driver");
            }
            yield return Until(() => !tool.IsTurning, part);
            if (!SettingsMenu.ToggleHoldEnabled) yield return PlayInput.Gesture(false);
            Assert.That(stage == 2 ? head.IsRemoved : head.IsTight, Is.True, part);
        }
        else
        {
            bool disc = part.StartsWith("Brush");
            bool placing = Stage() >= (disc ? 3 : 1);
            Vector3 destination = placing
                ? rig.Root.TransformPoint(lhs ? .15f : -.15f, disc ? .064f : .042f, -.21f)
                : bench.transform.TransformPoint(-1.04f + (lhs ? -.19f : .19f),
                    disc ? 1.15f : 1.141f, disc ? .41f : .17f);
            yield return PlayInput.Click(PartGrip(part));
            Assert.That(repair.Busy, Is.False, "A pickup alone must not start automatic seating");
            yield return PlayInput.Click(ScreenPoint(destination));
            yield return Until(() => !repair.Busy, part);
        }
        Assert.That(Stage(), Is.EqualTo(stage), part);
    }

    [UnityTest]
    public IEnumerator FreedDiscOnlyLiftsFromPlateEvenOnTheFirstFrame()
    {
        yield return Enter();
        yield return Flip();
        yield return Transfer("CapR", 1);
        yield return Transfer("BoltR", 2);
        var disc = rig.Node("BrushR");
        var seated = disc.position;
        bool OnShaft() => Vector3.Distance(disc.position, seated) < .005f;
        Vector2 Tufts(Vector3 axis) => ScreenPoint(disc.position - rig.Root.up * .05f + axis * .11f);
        foreach (int mode in new[] { 0, 1 })
        {
            PlayerPrefs.SetInt("BORis.Input.ToggleHold", mode);
            yield return PlayInput.Click(Tufts(bench.transform.right));
            Assert.IsTrue(OnShaft(), "A tap on the tufts must never lift the plate");
            if (mode == 0) yield return PlayInput.Gesture(true, Tufts(bench.transform.right));
            var initial = disc.rotation;
            PlayInput.Move(Mouse.current, Tufts(bench.transform.forward));
            yield return null;
            yield return null;
            Assert.Greater(Quaternion.Angle(initial, disc.rotation), 10);
            if (mode == 0) yield return PlayInput.Gesture(false);
            else yield return PlayInput.Click();
            Assert.IsTrue(OnShaft());
            yield return PlayInput.Gesture(true, PartGrip("BrushR"));
            Assert.IsFalse(OnShaft(), "Plate must lift on press without a click/turn race");
            PlayInput.Move(Mouse.current, Tufts(bench.transform.forward));
            yield return null;
            yield return Press(Key.Escape);
            if (mode == 0) yield return PlayInput.Gesture(false);
            Assert.IsTrue(OnShaft());
            Assert.AreEqual(2, repair.State.Right);
            Assert.IsTrue(repair.State.Inverted);
        }
    }

    [UnityTest]
    public IEnumerator HandleAndTuftsAdvertiseTheirGestureBeforePressInBothModes()
    {
        yield return Enter();
        var cursor = player.GetComponentInChildren<WorkbenchPointer>();
        IEnumerator Hover(Vector2 point, WorkbenchPointerMode mode)
        {
            PlayInput.Move(Mouse.current, point);
            yield return null;
            yield return null;
            Assert.AreEqual(mode, cursor.Mode);
        }
        var grip = ScreenPoint(rig.Root.TransformPoint(0, .457f, -.027f));
        var initial = rig.Root.rotation;
        yield return Hover(grip, WorkbenchPointerMode.Flip);
        yield return PlayInput.Gesture(true);
        PlayInput.Move(Mouse.current, grip + Vector2.right * (.1f * Screen.height));
        yield return null;
        yield return null;
        Assert.Greater(Quaternion.Angle(initial, rig.Root.rotation), 40);
        yield return PlayInput.Gesture(false);
        yield return Until(() => !repair.Busy, "partial roll");
        Assert.IsFalse(repair.State.Inverted);
        Assert.Less(Quaternion.Angle(initial, rig.Root.rotation), .1f);
        PlayerPrefs.SetInt("BORis.Input.ToggleHold", 1);
        yield return Flip();
        yield return Transfer("CapR", 1);
        yield return Transfer("BoltR", 2);
        var rim = rig.Node("BrushR").position - rig.Root.up * .05f + bench.transform.right * .11f;
        yield return Hover(ScreenPoint(rim), WorkbenchPointerMode.Turn);
        yield return Hover(PartGrip("BrushR"), WorkbenchPointerMode.Hand);
        yield return Hover(ScreenPoint(rig.Root.TransformPoint(.22f, 0, .114f)), WorkbenchPointerMode.Dot);
        yield return Flip(blocked: true);
        Assert.IsTrue(repair.State.Inverted);
        Assert.AreEqual(2, repair.State.Right);
    }

    [UnityTest]
    public IEnumerator HubThreadResumesInBothDirectionsAndReturnsFromThePhysicalTray()
    {
        yield return Enter();
        yield return Flip();
        yield return Transfer("CapR", 1);
        var tray = session.ActiveRobot.ScrewTray;
        var head = rig.Node("BoltR").GetComponent<ScrewFastener>();
        var driver = bench.GetComponentInChildren<ScrewdriverTool>();
        yield return PlayInput.Gesture(true, ScreenPoint(head.transform.position));
        yield return PlayInput.WaitForThread(driver);
        yield return new WaitForSeconds(.14f);
        Assert.That(driver.Target, Is.SameAs(head));
        Assert.That(Vector3.Dot(driver.transform.up, -rig.Root.up), Is.GreaterThan(.999f));
        yield return PlayInput.Gesture(false);
        float depth = head.Tightness;
        Assert.That(depth, Is.InRange(.1f, .99f));
        Assert.That(tray.Count, Is.Zero);
        var checkpoint = JsonUtility.FromJson<ZhuzhaProgress>(JsonUtility.ToJson(repair.State.Capture()));
        Assert.That(ZhuzhaBenchState.TryRestore(checkpoint, out var saved), Is.True);
        Assert.That(saved.Parts.rightThread, Is.EqualTo(1 - depth).Within(.001f));
        yield return Press(Key.Escape);
        yield return Enter();
        Assert.That(head.Tightness, Is.EqualTo(depth).Within(.001f));
        yield return Transfer("BoltR", 2);
        Assert.That(tray.Count, Is.EqualTo(1));
        Assert.That(tray.GetComponentsInChildren<Rigidbody>().Single(b => b.transform != tray.transform).isKinematic,
            Is.False);
        yield return Press(Key.Escape);
        yield return Enter();
        Assert.That(tray.Count, Is.EqualTo(1), "A return to the bench must not drop another screw");
        yield return PlayInput.Gesture(true, ScreenPoint(head.transform.position));
        yield return PlayInput.WaitForThread(driver);
        yield return new WaitForSeconds(.14f);
        yield return PlayInput.Gesture(false);
        Assert.That(tray.Count, Is.Zero);
        Assert.That(head.IsTightening, Is.True);
        Assert.That(head.Tightness, Is.InRange(.09f, .99f));
        depth = head.Tightness;
        yield return Transfer("CapR", 1);
        yield return Press(Key.Escape);
        yield return Enter();
        Assert.That(head.Tightness, Is.EqualTo(depth).Within(.001f));
        yield return Transfer("BoltR", 1);
        yield return Transfer("CapR", 0);
        Assert.That(repair.State.Complete, Is.True);
    }

    [UnityTest]
    public IEnumerator DiscStaysOnMatAcrossReentryAndCancelRestoresItsPosition()
    {
        yield return Enter();
        yield return Flip();
        yield return Transfer("CapL", 1);
        yield return Transfer("BoltL", 2);
        yield return Transfer("BrushL", 3);
        var node = rig.Node("BrushL");
        var target = bench.transform.TransformPoint(-.51f, 1.101f, -.25f);
        yield return PlayInput.Gesture(true, PartGrip("BrushL"));
        PlayInput.Move(Mouse.current, ScreenPoint(target));
        yield return new WaitForSeconds(.4f);
        yield return PlayInput.Gesture(false);
        yield return Until(() => !repair.Busy, "parking the disc on the mat");
        var parked = node.position;
        Assert.That(Vector3.Distance(parked, target), Is.LessThan(.06f));
        var checkpoint = JsonUtility.FromJson<ZhuzhaProgress>(JsonUtility.ToJson(repair.State.Capture()));
        Assert.That(ZhuzhaBenchState.TryRestore(checkpoint, out var saved), Is.True);
        Assert.That(Vector3.Distance(bench.transform.TransformPoint(saved.Parts.brushL), parked), Is.LessThan(.001f));
        yield return Press(Key.Escape);
        Assert.That(Vector3.Distance(node.position, parked), Is.LessThan(.001f));
        yield return Enter();
        Assert.That(Vector3.Distance(node.position, parked), Is.LessThan(.001f));
        var eye = player.View.transform;
        var cameraPose = new Pose(eye.position, eye.rotation);
        var initialRotation = node.rotation;
        yield return PlayInput.Click(PartGrip("BrushL"));
        yield return new WaitForSeconds(.45f);
        Assert.That(Vector3.Distance(node.position, parked), Is.GreaterThan(.12f));
        InputSystem.QueueStateEvent(Mouse.current, new MouseState
        {
            buttons = 2, delta = new Vector2(72, 28),
            position = Mouse.current.position.ReadValue() + new Vector2(72, 28)
        });
        yield return null;
        yield return null;
        PlayInput.Set(Mouse.current.rightButton, false);
        yield return null;
        Assert.That(Quaternion.Angle(initialRotation, node.rotation), Is.GreaterThan(3));
        Assert.That(Vector3.Distance(cameraPose.position, eye.position), Is.LessThan(.001f));
        Assert.That(Quaternion.Angle(cameraPose.rotation, eye.rotation), Is.LessThan(.1f));
        yield return Press(Key.R);
        Assert.That(Quaternion.Angle(initialRotation, node.rotation), Is.LessThan(.1f));
        yield return Press(Key.Escape);
        Assert.That(interaction.IsAtWorkbench, Is.True);
        Assert.That(Vector3.Distance(node.position, parked), Is.LessThan(.001f));
        yield return Transfer("BrushL", 2);
    }

    [UnityTest]
    public IEnumerator TwoClicksCanStopTheDriverAndMoveBothDiscsIndependently()
    {
        yield return Enter();
        yield return Flip();
        PlayerPrefs.SetInt("BORis.Input.ToggleHold", 1);
        yield return Transfer("CapR", 1);
        var driver = bench.GetComponentInChildren<ScrewdriverTool>();
        var head = rig.Node("BoltR").GetComponent<ScrewFastener>();
        yield return PlayInput.Click(ScreenPoint(driver.transform.Find("Handle").position));
        Assert.That(driver.IsSelected, Is.True);
        yield return PlayInput.Click(ScreenPoint(head.transform.position));
        Assert.That(driver.IsTurning, Is.True);
        yield return PlayInput.WaitForThread(driver);
        yield return PlayInput.Click();
        Assert.That(driver.IsTurning, Is.False);
        Assert.That(head.Tightness, Is.InRange(.01f, .99f));
        yield return Transfer("BoltR", 2);
        var disc = rig.Node("BrushR");
        var initial = disc.rotation;
        var center = disc.position - rig.Root.up*.05f;
        yield return PlayInput.Click(ScreenPoint(center+bench.transform.right*.11f));
        PlayInput.Move(Mouse.current,ScreenPoint(center+bench.transform.forward*.11f));
        yield return null;
        yield return null;
        Assert.That(Quaternion.Angle(disc.rotation,initial),Is.GreaterThan(10));
        yield return PlayInput.Click();
        Assert.That(repair.State.Right,Is.EqualTo(2));
        yield return Transfer("BrushR", 3);
        var right = rig.Node("BrushR").position;
        yield return Transfer("CapL", 1);
        yield return Transfer("BoltL", 2);
        yield return Transfer("BrushL", 3);
        Assert.That(Vector3.Distance(rig.Node("BrushL").position, right), Is.GreaterThan(.28f));
        Assert.That(session.ActiveRobot.ScrewTray.Count, Is.EqualTo(2));
        yield return Transfer("BrushR", 2);
        yield return Transfer("BoltR", 1);
        yield return Transfer("CapR", 0);
        Assert.That(repair.State.Left, Is.EqualTo(3));
        Assert.That(session.ActiveRobot.ScrewTray.Count, Is.EqualTo(1));
        Assert.That(repair.State.Removed, Is.Zero);
    }
}
#endif
