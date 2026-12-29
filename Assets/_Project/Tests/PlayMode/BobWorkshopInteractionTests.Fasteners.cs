#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Part = BORis.BobBenchState.Part;

public sealed partial class BobWorkshopInteractionTests
{
    IEnumerator EnterWithFasteners(params Part[] removed)
    {
        Assert.That(session.Transport.TryPickUp(out var reason), Is.True, reason);
        var mat = bench.transform.Find("ServiceMat").GetComponent<Collider>();
        Assert.That(session.Transport.TryDrop(new Ray(mat.bounds.center + Vector3.up * .5f, Vector3.down), 1f), Is.True);
        foreach (var part in removed) Assert.That(session.BobState.Toggle(part), Is.Null);
        Assert.That(session.SaveBob(session.BobState), Is.True, session.SaveStatus);
        yield return Enter();
        yield return new WaitForSeconds(.5f);
    }

    ScrewFastener Head(Part part) =>
        session.ActiveRobot.GetComponent<BobCustomer>().Rig.Node(part.ToString()).GetComponent<ScrewFastener>();
    Vector2 Socket(ScrewFastener head) => player.View.WorldToScreenPoint(head.transform.position);

    [UnityTest]
    public IEnumerator ButtonResumesBothWaysAndReturnsByClickingTheEmptySocket()
    {
        yield return EnterWithFasteners();
        var tray = session.ActiveRobot.ScrewTray;
        var tool = bench.GetComponentInChildren<ScrewdriverTool>();
        var head = Head(Part.StudTop);
        yield return PlayInput.Gesture(true, Socket(head));
        yield return PlayInput.WaitForThread(tool);
        yield return new WaitForSeconds(.14f);
        Assert.That(tool.Target, Is.SameAs(head));
        yield return BobFrame("panels-00-driver");
        Assert.That(Vector3.Dot(tool.transform.up, -head.transform.forward), Is.GreaterThan(.999f));
        yield return PlayInput.Gesture(false);
        float partialDepth = head.Tightness;
        Assert.That(partialDepth, Is.InRange(.1f, .99f));
        Assert.That(session.BobState.Complete, Is.False);
        Assert.That(BobBenchState.TryRestore(session.BobState.Save(), false, out var resumed), Is.True);
        Assert.That(resumed.Complete, Is.False);
        yield return Press(Key.Escape);
        yield return Enter();
        yield return new WaitForSeconds(.5f);
        head = Head(Part.StudTop);
        Assert.That(head.Tightness, Is.EqualTo(partialDepth).Within(.001f));
        yield return PlayInput.Gesture(true, Socket(head));
        yield return new WaitUntil(() => head.IsRemoved, System.TimeSpan.FromSeconds(4),
            () => Assert.Fail("Partly released button did not continue outward"));
        yield return PlayInput.Gesture(false);
        Assert.That(tray.Count, Is.EqualTo(1));
        Assert.That(tray.GetComponentsInChildren<Rigidbody>().Single(b => b.transform != tray.transform).isKinematic, Is.False);
        yield return PlayInput.Gesture(true, Socket(head));
        yield return PlayInput.WaitForThread(tool);
        yield return new WaitForSeconds(.14f);
        yield return PlayInput.Gesture(false);
        Assert.That(head.Tightness, Is.InRange(.09f, .99f));
        Assert.That(head.IsTightening, Is.True);
        Assert.That(tray.Count, Is.Zero);
        yield return Press(Key.Escape);
        yield return Enter();
        yield return new WaitForSeconds(.5f);
        head = Head(Part.StudTop);
        PlayerPrefs.SetInt(HoldMode, 1);
        yield return PlayInput.Click(player.View.WorldToScreenPoint(tool.transform.Find("Handle").position));
        Assert.That(tool.IsSelected, Is.True, "The screwdriver must also be selectable in its rack");
        yield return PlayInput.Click(Socket(head));
        yield return new WaitUntil(() => head.IsTight, System.TimeSpan.FromSeconds(4),
            () => Assert.Fail("Toggle hold did not complete the interrupted insertion"));
        Assert.That(tool.IsTurning, Is.False);
        Assert.That(session.BobState.Complete, Is.True);
    }

    [UnityTest]
    public IEnumerator MixedTrayRestoresOnceAndReturnsTheRightHeadBeforeTheBrassButtons()
    {
        yield return EnterWithFasteners(Part.StudTop, Part.StudLow, Part.Vest, Part.StudR, Part.StudL);
        var tray = session.ActiveRobot.ScrewTray;
        Assert.That(tray.Count, Is.EqualTo(4));
        var stud = Head(Part.StudTop);
        Assert.That(stud.gameObject.activeInHierarchy, Is.False, "No sockets floating over a removed panel");
        var buttons = tray.GetComponentsInChildren<Rigidbody>()
            .Where(b => !b.isKinematic && b.mass > .02f).ToArray();
        Assert.That(buttons.Length, Is.EqualTo(2));
        yield return Press(Key.Escape);
        yield return Enter();
        yield return new WaitForSeconds(.5f);
        Assert.That(tray.Count, Is.EqualTo(4));
        var socket = Head(Part.StudR);
        yield return PlayInput.Gesture(true, Socket(socket));
        yield return new WaitUntil(() => socket.IsTight, System.TimeSpan.FromSeconds(4),
            () => Assert.Fail("Lower cover socket did not seat"));
        yield return PlayInput.Gesture(false);
        Assert.That(tray.Count, Is.EqualTo(3));
        Assert.That(buttons.All(b => b && b.gameObject.activeInHierarchy), Is.True);
        Assert.That(session.BobState.Off(Part.StudL), Is.True);
    }
}
#endif
