#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Stage = BORis.ZhuzhaSandProgress.Stage;

public sealed partial class ZhuzhaWorkshopInteractionTests
{
    IEnumerator CarryTrialItem(Vector3 from, Vector3 to, string label)
    {
        yield return PlayInput.Gesture(true, ScreenPoint(from));
        yield return PlayInput.Gesture(false, ScreenPoint(to));
        Assert.That(repair.Busy, Is.True, "Expected a placement animation for " + label);
        yield return Until(() => !repair.Busy, label);
    }

    static int VisibleLanes()
    {
        // The four sides of each collected mound collapse to its centre.
        // Inspect the rendered sand, independently of the order flags.
        var mesh = GameObject.Find("Три дорожки").GetComponent<MeshFilter>().sharedMesh;
        var vertices = mesh.vertices;
        int lanes = 0;
        for (int i=0;i<vertices.Length;i+=5)
        {
            if (vertices[i+1] == vertices[i+3]) continue;
            lanes |= vertices[i].x > .15f ? 4 : vertices[i].x < -.15f ? 1 : 2;
        }
        return lanes;
    }

    IEnumerator PrepareTrial()
    {
        yield return Press(Key.R);
        yield return CarryTrialItem(repair.TrayHome + Vector3.up*.03f, repair.TrayPlace, "unfold tray");
        Assert.That(repair.State.Sand.stage, Is.EqualTo(Stage.Placed));
        Assert.That(VisibleLanes(), Is.Zero);
        yield return PlayInput.Click(ScreenPoint(bench.TestButton.bounds.center));
        Assert.That(repair.Busy || repair.State.Finished, Is.False, "An empty deck is not a test");
        yield return CarryTrialItem(repair.TinHome + Vector3.up*.07f, repair.TrayPlace, "pour sand");
        Assert.That(repair.State.Sand.stage, Is.EqualTo(Stage.Ready));
        Assert.That(VisibleLanes(), Is.EqualTo(7), "All three lanes must be visible before the pass");
    }

    IEnumerator Sweep(bool clean)
    {
        Vector3 start = rig.Root.position;
        var pile = rig.Node("SandPile");
        float initial = pile.localScale.sqrMagnitude;
        yield return PrepareTrial();
        float Offset() => Vector3.Dot(rig.Root.position - start,rig.Root.forward);
        Assert.That(Offset(), Is.GreaterThan(.35f), "Back up to expose the deck");
        if (!clean) Capture("02-sand");
        yield return PlayInput.Click(ScreenPoint(bench.TestButton.bounds.center));
        Assert.That(repair.Busy, Is.True, "The triangle must start the test");
        yield return Until(() => Offset() < -.3f, "front edge of the deck");
        yield return Until(() => !repair.Busy, "finish test");
        yield return null;
        Assert.That(Offset(), Is.GreaterThan(.35f));
        Assert.That(repair.State.Sand.stage, Is.EqualTo(clean ? Stage.Clean : Stage.Stripe));
        Assert.That(repair.State.Finished, Is.EqualTo(clean));
        Assert.That(repair.State.Ready || session.IsRepairComplete, Is.False, "Fold the mat before delivery");
        Assert.That(pile.localScale.sqrMagnitude, Is.GreaterThan(initial));
        Vector3 stored = pile.localScale;
        Assert.That(VisibleLanes(), Is.EqualTo(clean ? 0 : 4));
        Capture(clean ? "10-clean" : "03-stripe");
        yield return CarryTrialItem(repair.TrayPlace, repair.TrayHome, "put tray away");
        Assert.That(Vector3.Distance(start,rig.Root.position), Is.LessThan(.001f));
        Assert.That(pile.localScale, Is.EqualTo(stored), "Clearing the deck must not empty the drawer");
        Assert.That(repair.State.Sand.ReadyForDispatch, Is.True);
        Assert.That(repair.State.Ready && session.IsRepairComplete, Is.EqualTo(clean));
    }

    [UnityTest]
    public IEnumerator CancellingTrialAndReturningToBenchPreservesThreeLanes()
    {
        yield return Enter();
        yield return PrepareTrial();
        yield return PlayInput.Click(ScreenPoint(bench.TestButton.bounds.center));
        yield return Until(() => Vector3.Dot(rig.Root.position - repair.TrayPlace, rig.Root.forward) < .40f,
            "partial sweep");
        yield return Press(Key.Escape);
        Assert.That(repair.State.Sand.stage, Is.EqualTo(Stage.Ready));
        Assert.That(repair.State.SawFault || repair.State.Finished, Is.False);
        Assert.That(VisibleLanes(), Is.EqualTo(7));
        yield return Press(Key.Escape);
        yield return Enter();
        Assert.That(repair.State.Sand.stage, Is.EqualTo(Stage.Ready));
        Assert.That(VisibleLanes(), Is.EqualTo(7));
        Assert.That(ZhuzhaBenchState.TryRestore(repair.State.Capture(),out var saved), Is.True);
        Assert.That(saved.Sand.stage, Is.EqualTo(Stage.Ready));
    }

    [UnityTest]
    public IEnumerator PullRearDrawerEmptyIntoTinAndCloseLatch()
    {
        yield return Enter();
        var mouse = Mouse.current;
        PlayInput.Move(mouse, player.View.pixelRect.center);
        PlayInput.Set(mouse.rightButton,true);
        yield return null;
        for (int i = 0; i < 32 && Vector3.Dot(player.View.transform.forward,bench.transform.forward) > -.44f; i++)
        {
            InputSystem.QueueDeltaStateEvent(mouse.delta,new Vector2(107,9));
            yield return null;
        }
        PlayInput.Set(mouse.rightButton,false);
        yield return null;
        yield return null;
        var latch = rig.Node("DrawerLatch");
        Vector3 closed = latch.position;
        yield return PlayInput.Click(ScreenPoint(closed));
        yield return Until(() => !repair.Busy, "slide drawer out");
        Assert.That(repair.State.Sand.drawerOpen, Is.True);
        Assert.That(Vector3.Distance(latch.position,closed), Is.GreaterThan(.26f));
        Assert.That(repair.State.TryFlip(), Is.False);
        Capture("drawer-open");
        yield return CarryTrialItem(rig.Node("Drawer").position,repair.TinHome + Vector3.up*.09f, "empty drawer");
        Assert.That(repair.State.Sand.Load, Is.Zero);
        Assert.That(rig.Node("SandPile").GetComponent<Renderer>().enabled, Is.False);
        Assert.That(rig.Node("Drawer").parent, Is.EqualTo(rig.Root));
        yield return PlayInput.Click(ScreenPoint(latch.position));
        yield return Until(() => !repair.Busy, "close latch");
        Assert.That(repair.State.Sand.ReadyForDispatch, Is.True);
        Assert.That(Vector3.Distance(latch.position,closed), Is.LessThan(.001f));
    }
}
#endif
