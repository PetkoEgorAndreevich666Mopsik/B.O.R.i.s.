#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed partial class ZhuzhaWorkshopInteractionTests
{
    IEnumerator ReceiveTweezers()
    {
        Assert.That(session.TryOrderTweezers(out string reason), Is.True, reason);
        yield return Until(() => session.ParcelAtWindow, "tweezers parcel");
        var box = GameObject.Find("TweezersParcel").GetComponent<Collider>();
        Assert.That(session.Window.TryOpenSupplyParcel(box, out reason), Is.True, reason);
        yield return new WaitForSeconds(1);
        Assert.That(session.TweezersOnBench, Is.True);
    }

    [UnityTest]
    public IEnumerator BrushStaysAndTweezersJoinTheDockOnlyAfterUnpacking()
    {
        yield return EnterWithDiscOnTray();
        var brush = GameObject.Find("ToolSlot3").GetComponent<Button>();
        Assert.That(brush.interactable, Is.True);
        Assert.That(brush.transform.Find("Icon").GetComponent<Image>().sprite, Is.Not.Null);
        Assert.That(GameObject.Find("TweezersSlot"), Is.Null);
        Assert.That(bench.GetComponentInChildren<TweezersTool>(), Is.Null);
        yield return Press(Key.Digit3);
        yield return PlayInput.Click(ScreenPoint(rig.LineTip));
        Assert.That(repair.State.LineSeen, Is.True);
        Assert.That(repair.State.Removed, Is.Zero);
        Assert.That(repair.State.Goal, Does.Contain("пинцет"));
        yield return new WaitForSeconds(.4f);
        Capture("brush-only");
        GameFrame("brush-only");
        yield return PlayInput.Click(RectTransformUtility.WorldToScreenPoint(null, brush.transform.position));
        Assert.That(bench.GetComponentInChildren<BrushTool>().IsSelected, Is.True);
        yield return Press(Key.Digit1);
        yield return Press(Key.Escape);
        yield return ReceiveTweezers();
        yield return Enter();
        yield return null;
        Assert.That(repair.State.Left, Is.EqualTo(3));
        var slot = GameObject.Find("TweezersSlot").GetComponent<Button>();
        var icon = slot.transform.Find("Icon").GetComponent<Image>();
        Assert.That(icon.sprite, Is.Not.Null);
        Assert.That(icon.sprite, Is.Not.EqualTo(brush.transform.Find("Icon").GetComponent<Image>().sprite));
        var tweezers = bench.GetComponentInChildren<TweezersTool>();
        yield return PlayInput.Click(RectTransformUtility.WorldToScreenPoint(null, slot.transform.position));
        Assert.That(tweezers.IsSelected, Is.True);
        PlayInput.Move(Mouse.current, ScreenPoint(rig.LineTip));
        yield return null;
        yield return null;
        Capture("both-tools");
        GameFrame("both-tools");
        yield return PlayInput.Click(RectTransformUtility.WorldToScreenPoint(null, brush.transform.position));
        Assert.That(tweezers.IsSelected, Is.False);
        Assert.That(bench.GetComponentInChildren<BrushTool>().IsSelected, Is.True);
        yield return Press(Key.Digit3);
        Assert.That(tweezers.IsSelected, Is.True);
        yield return Press(Key.Digit3);
        Assert.That(tweezers.IsSelected, Is.False);
    }

    IEnumerator EnterWithDiscOnTray()
    {
        var state = session.ZhuzhaState;
        Assert.That(state.TryFlip(), Is.True);
        for (int i = 0; i < 3; i++) Assert.That(state.TryRemove(true), Is.True);
        session.CommitZhuzha();
        yield return Enter();
        yield return null;
    }

    [UnityTest]
    public IEnumerator BristlesCanBeSweptWithTheWorkshopBrushAndRetainIndividualCleanedSpots()
    {
        yield return EnterWithDiscOnTray();
        DirtPatch Patch() => bench.Robot.transform.Find("TuftsL").GetComponent<DirtPatch>();
        DirtPatch dirt = Patch();
        var brush = bench.GetComponentInChildren<BrushTool>();
        yield return Press(Key.Digit1);
        Assert.That(brush.IsSelected, Is.True);
        var box = dirt.GetComponent<BoxCollider>();
        var pixels = dirt.Mask.GetPixels32();
        int width = dirt.Mask.width;
        // Brush through an actual clump with room either side of the stroke.
        int cell = System.Array.FindIndex(pixels, pixel => pixel.a > 0);
        Assert.That(cell, Is.GreaterThanOrEqualTo(0));
        Vector3 sample = new(((cell % width + .5f) / width - .5f) * box.size.x,
            ((cell / width + .5f) / width - .5f) * box.size.y, -box.size.z / 2);
        Vector3 at = dirt.transform.TransformPoint(sample);
        var span = dirt.transform.right * .028f;
        yield return PlayInput.Gesture(true, ScreenPoint(at - span));
        Assert.That(brush.Target, Is.SameAs(dirt));
        PlayInput.Move(Mouse.current, ScreenPoint(at + span));
        yield return null;
        yield return null;
        Capture("tool-brush");
        yield return PlayInput.Gesture(false);
        Assert.That(dirt.Cleanliness, Is.InRange(.001f,.9f));
        Assert.That(dirt.Mask.GetPixels32()[cell].a, Is.Zero);
        var cleaned = dirt.Mask.GetPixels32();
        Assert.That(repair.State.Capture().cleanL, Is.Not.Null.And.Not.Empty);
        Assert.That(repair.State.Capture().cleanR, Is.Null.Or.Empty);
        yield return Press(Key.Digit1);
        yield return Press(Key.Escape);
        yield return Enter();
        CollectionAssert.AreEqual(cleaned, Patch().Mask.GetPixels32());
    }

    [UnityTest]
    public IEnumerator TweezersFollowTheSpringBetweenTheFingerPads()
    {
        yield return ReceiveTweezers();
        yield return EnterWithDiscOnTray();
        var tool = bench.GetComponentInChildren<TweezersTool>();
        var hand = player.transform.Find("Master · workbench/Glove.L");
        var leather = hand.GetComponent<SkinnedMeshRenderer>();
        var mesh = new Mesh();
        var speed = Time.timeScale;
        var step = Time.captureDeltaTime;
        // Measure the two opposing surfaces at the brass ribs, in tool
        // space, independently of the animated weights or vertex ordering.
        float Opening()
        {
            leather.BakeMesh(mesh);
            float near = 1, far = 1;
            var intoTool = tool.transform.worldToLocalMatrix * hand.localToWorldMatrix;
            foreach (var v in mesh.vertices)
            {
                var p = intoTool.MultiplyPoint3x4(v);
                if (p.x < .014f || p.x > .038f || Mathf.Abs(p.y) > .005f) continue;
                if (p.z > 0) far = Mathf.Min(far,p.z);
                else near = Mathf.Min(near,-p.z);
            }
            return near+far;
        }
        try
        {
            Time.timeScale = 1;
            Time.captureDeltaTime = 1f/30;
            PlayerPrefs.SetInt("BORis.Input.ToggleHold", 1);
            yield return PlayInput.Click(ScreenPoint(tool.transform.position));
            PlayInput.Move(Mouse.current, ScreenPoint(rig.LineTip));
            yield return new WaitForSeconds(.95f);
            var open = Opening();
            Assert.That(open,Is.InRange(.014f,.021f),"Missed the outer faces of the open spring");
            // Leaving a wire used to move the wrist almost two metres
            // towards the lens, even with the pointer still beside it.
            var eye = player.View.transform;
            float depth = eye.InverseTransformPoint(hand.position).z;
            var beside = ScreenPoint(rig.LineTip) + Vector2.left * (.08f*player.View.pixelHeight);
            PlayInput.Move(Mouse.current,beside);
            yield return null;
            yield return null;
            Assert.That(eye.InverseTransformPoint(hand.position).z,Is.EqualTo(depth).Within(.04f));
            var tips = tool.transform.TransformPoint(-.083f,0,0);
            Assert.That(Vector2.Distance(ScreenPoint(tips),beside),Is.LessThan(1f));
            Assert.That(tool.IsActive,Is.False);
            PlayInput.Move(Mouse.current,ScreenPoint(rig.LineTip));
            yield return null;
            yield return null;
            Assert.That(eye.InverseTransformPoint(hand.position).z,Is.EqualTo(depth).Within(.002f));
            yield return PlayInput.Click(ScreenPoint(rig.LineTip));
            yield return new WaitForSeconds(.16f);
            Assert.That(tool.IsActive,Is.True);
            float pressed = Opening();
            Assert.That(pressed,Is.InRange(.011f,.018f),"Pinched through the closed spring");
            Assert.That(open-pressed,Is.InRange(.002f,.0045f),"The pads must move with the jaws");
            yield return PlayInput.Click();
            yield return new WaitForSeconds(.16f);
            Assert.That(tool.IsActive,Is.False);
            Assert.That(Opening(),Is.EqualTo(open).Within(.0006f),"The fingers stayed pinched");
        }
        finally
        {
            Object.Destroy(mesh);
            Time.captureDeltaTime = step;
            Time.timeScale = speed;
        }
    }

    [UnityTest]
    public IEnumerator ThePostCatchesTheLineAndEscReleasesItWithoutRewinding()
    {
        yield return ReceiveTweezers();
        yield return EnterWithDiscOnTray();
        bool previous = GameplaySettings.EasyLine;
        try
        {
            GameplaySettings.EasyLine = false;
            PlayerPrefs.SetInt("BORis.Input.ToggleHold", 1);
            var tool = bench.GetComponentInChildren<TweezersTool>();
            yield return PlayInput.Click(ScreenPoint(tool.transform.position));
            Assert.That(tool.IsSelected, Is.True);
            Vector3 tip = rig.LineTip;
            yield return PlayInput.Click(ScreenPoint(tip));
            Assert.That(tool.IsActive && repair.State.LineSeen, Is.True);
            Vector3 post = Vector3.ProjectOnPlane(rig.Node("SpindleL").position - tip, rig.Root.up);
            PlayInput.Move(Mouse.current, ScreenPoint(tip + 2 * post));
            yield return null;
            yield return null;
            Assert.That(repair.State.Removed, Is.Zero);
            PlayInput.Move(Mouse.current, ScreenPoint(tip + bench.transform.right * .052f));
            yield return null;
            yield return null;
            float before = repair.State.Removed;
            Assert.That(before, Is.InRange(.12f,.25f));
            yield return Press(Key.Escape);
            Assert.That(tool.IsActive, Is.False);
            Assert.That(interaction.IsAtWorkbench, Is.True);
            Assert.That(repair.State.Removed, Is.EqualTo(before));
            if (!tool.IsSelected) yield return PlayInput.Click(ScreenPoint(tool.transform.position));
            yield return PlayInput.Click(ScreenPoint(rig.LineTip));
            Assert.That(tool.IsActive, Is.True);
            PlayInput.Move(Mouse.current, ScreenPoint(rig.LineTip + bench.transform.right * .037f));
            yield return null;
            yield return null;
            yield return PlayInput.Click();
            Assert.That(tool.IsActive, Is.False);
            Assert.That(repair.State.Removed, Is.GreaterThan(before));
        }
        finally { GameplaySettings.EasyLine = previous; }
    }

    [UnityTest]
    public IEnumerator AccessibleTurnRequiresTheToolAndAVisibleEnd()
    {
        yield return ReceiveTweezers();
        yield return EnterWithDiscOnTray();
        bool previous = GameplaySettings.EasyLine;
        try
        {
            GameplaySettings.EasyLine = true;
            PlayInput.Move(Mouse.current, ScreenPoint(rig.LineTip));
            yield return Press(Key.E);
            Assert.That(repair.State.Removed, Is.Zero);
            var tool = bench.GetComponentInChildren<TweezersTool>();
            yield return PlayInput.Click(ScreenPoint(tool.transform.position));
            Assert.That(tool.IsSelected, Is.True);
            yield return Press(Key.E);
            Assert.That(repair.State.Removed, Is.Zero);
            for (int i = 1; i <= 3; i++)
            {
                PlayInput.Move(Mouse.current, ScreenPoint(rig.LineTip));
                yield return null;
                if (i == 1) yield return Press(Key.E);
                else yield return PlayInput.Click();
                yield return Until(() => !tool.IsActive, "one turn");
                Assert.That(repair.State.Removed, Is.EqualTo(i / 3f).Within(.0001f));
            }
            Assert.That(repair.State.Fixed && !tool.IsSelected, Is.True);
        }
        finally { GameplaySettings.EasyLine = previous; }
    }
}
#endif
