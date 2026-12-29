#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class BorisLifeTests
{
    IEnumerator ClickBranch(Transform plug, Vector3 seated, bool connect)
    {
        yield return PlayInput.Click(At(plug));
        float gap = Vector3.Distance(plug.localPosition,seated);
        if (connect) Assert.That(gap,Is.LessThan(.001f),plug.name);
        else Assert.That(gap,Is.GreaterThanOrEqualTo(.035f),plug.name);
    }

    [UnityTest]
    public IEnumerator HeadPlugStopsRecognitionButKeepsLocalHandTestsAndLegFeeds()
    {
        yield return Tap(keys.cKey);
        var plug = chest.Find("Head plug");
        var seated = plug.localPosition;
        var eye = face.Find("Eye").GetComponent<Renderer>();
        var feed = chest.Find("Neck flex").GetComponent<LineRenderer>();
        var back = Trace("Head return");
        var supply = feed.sharedMaterial;
        var signal = back.sharedMaterial;
        var legs = Trace("Leg harness",-1).sharedMaterial;
        var feet = Trace("Foot return",-1).sharedMaterial;
        yield return Tap(keys.gKey);
        Material cold = feed.sharedMaterial, quiet = back.sharedMaterial;
        Assert.That(cold,Is.Not.SameAs(supply));
        Assert.That(quiet,Is.Not.SameAs(signal));
        yield return Tap(keys.gKey);
        var left = stand.Find("Left of frame/Grip");
        var right = stand.Find("Right of frame/Grip");
        Vector3 a = left.position, b = right.position;
        yield return ClickBranch(plug,seated,false);
        Assert.That(eye.enabled,Is.False);
        Assert.That(feed.sharedMaterial,Is.SameAs(cold));
        Assert.That(back.sharedMaterial,Is.SameAs(quiet));
        foreach (int side in new[] {-1,1})
        {
            Assert.That(Trace("Leg harness",side).sharedMaterial,Is.SameAs(legs));
            Assert.That(Trace("Foot return",side).sharedMaterial,Is.SameAs(feet));
        }
        var pose = face.rotation;
        yield return Tap(keys.leftArrowKey);
        yield return new WaitForSeconds(2.1f);
        Assert.That(Quaternion.Angle(face.rotation,pose),Is.LessThan(.01f));
        Assert.That(stand.Find("BorisRecognition").GetComponent<AudioSource>().isPlaying,Is.False);
        yield return Tap(keys.spaceKey);
        yield return new WaitForSeconds(.44f);
        Assert.That(Vector3.Distance(left.position,a),Is.GreaterThan(.15f));
        Assert.That(Vector3.Distance(right.position,b),Is.GreaterThan(.15f));
        Assert.That(eye.enabled,Is.False);
        Frame("branch-head-isolated");
        yield return new WaitForSeconds(.8f);
        yield return ClickBranch(plug,seated,true);
        Assert.That(eye.enabled);
        Assert.That(feed.sharedMaterial,Is.SameAs(supply));
        Assert.That(back.sharedMaterial,Is.SameAs(signal));
    }

    [UnityTest]
    public IEnumerator EitherLegCanHoldTheStepAtContactUntilReconnected()
    {
        yield return Tap(keys.cKey);
        yield return Tap(keys.gKey);
        Material cold = Trace("Leg harness",-1).sharedMaterial, quiet = Trace("Foot return",-1).sharedMaterial;
        yield return Tap(keys.gKey);
        foreach (int sign in new[] {-1,1})
        {
            var plug = chest.Find(sign < 0 ? "Left leg plug" : "Right leg plug");
            var seated = plug.localPosition;
            var supply = Trace("Leg harness",sign).sharedMaterial;
            var signal = Trace("Foot return",sign).sharedMaterial;
            Assert.That(cold,Is.Not.SameAs(supply));
            Assert.That(quiet,Is.Not.SameAs(signal));
            yield return ClickBranch(plug,seated,false);
            Assert.That(Trace("Leg harness",sign).sharedMaterial,Is.SameAs(cold));
            Assert.That(Trace("Foot return",sign).sharedMaterial,Is.SameAs(quiet));
            Assert.That(Trace("Leg harness",-sign).sharedMaterial,Is.SameAs(supply));
            Assert.That(Trace("Foot return",-sign).sharedMaterial,Is.SameAs(signal));
            yield return Tap(sign < 0 ? keys.leftArrowKey : keys.rightArrowKey);
            yield return new WaitForSeconds(1.9f);
            Assert.That(-face.forward.x*sign,Is.GreaterThan(.45f));
            var near = stand.Find(sign < 0 ? "Left of frame" : "Right of frame");
            var boot = near.Find("Foot");
            var home = boot.position;
            var panel = near.Find("Panel");
            var start = At(panel);
            yield return Hold(true,start);
            PlayInput.Move(mouse,start-Vector2.right*(sign*.48f*camera.pixelHeight/(2*camera.orthographicSize)));
            yield return Hold(false);
            yield return new WaitForSeconds(3.2f);
            var lip = panel.Find("Lip").GetComponent<Renderer>();
            var palm = near.Find("Grip/Palm contact").GetComponent<Renderer>();
            IEnumerator RedirectWhileHeld(int direction,string frame)
            {
                var pad = near.Find("Grip/Index/Middle/Distal/Tip");
                var farBoot = stand.Find(sign < 0 ? "Right of frame/Foot" : "Left of frame/Foot");
                var anchors = new[] {panel,pad,chest,boot,farBoot};
                var poses = System.Array.ConvertAll(anchors,p => new Pose(p.position,p.rotation));
                yield return Tap(direction < 0 ? keys.leftArrowKey : keys.rightArrowKey);
                for (int j=0;j<60;j++)
                {
                    for (int k=0;k<anchors.Length;k++)
                    {
                        Assert.That(anchors[k].position,Is.EqualTo(poses[k].position),anchors[k].name);
                        Assert.That(anchors[k].rotation,Is.EqualTo(poses[k].rotation),anchors[k].name);
                    }
                    Assert.That(palm.bounds.min.y,Is.EqualTo(lip.bounds.max.y).Within(.001f));
                    yield return null;
                }
                Assert.That(-direction*face.forward.x,Is.GreaterThan(.32f));
                Frame(frame+(sign<0 ? "-left" : "-right"));
            }
            // Wait past the normal landing time. A single final snapshot can miss a lifted heel.
            for (int i=0; i<90; i++)
            {
                Assert.That(palm.bounds.min.y,Is.EqualTo(lip.bounds.max.y).Within(.001f));
                Assert.That(boot.position,Is.EqualTo(home));
                Assert.That(boot.rotation,Is.EqualTo(Quaternion.identity));
                yield return null;
            }
            Frame(sign < 0 ? "branch-left-leg" : "branch-right-leg");
            yield return RedirectWhileHeld(-sign,"held-edge");
            yield return ClickBranch(plug,seated,true);
            Assert.That(Trace("Leg harness",sign).sharedMaterial,Is.SameAs(supply));
            yield return new WaitUntil(() => boot.position.y > .06f, System.TimeSpan.FromSeconds(6),
                () => Assert.Fail("The paused step did not resume"));
            var other = chest.Find(sign < 0 ? "Right leg plug" : "Left leg plug");
            var otherSeat = other.localPosition;
            yield return ClickBranch(other,otherSeat,false);
            var held = boot.position;
            yield return new WaitForSeconds(.4f);
            Assert.That(boot.position,Is.EqualTo(held),"Transfer continued without support");
            Assert.That(Trace("Foot return",-sign).sharedMaterial,Is.SameAs(quiet));
            yield return RedirectWhileHeld(sign,"held-air");
            yield return ClickBranch(other,otherSeat,true);
            Assert.That(boot.position,Is.Not.EqualTo(held),"The caller timer blocked continuation");
            yield return new WaitForSeconds(1.6f);
            Assert.That((boot.position.x-home.x)*sign,Is.GreaterThan(.17f));
            Assert.That(boot.position.y,Is.Zero.Within(.001f));
            Assert.That(Trace("Foot return",sign).sharedMaterial,Is.SameAs(signal));
            yield return Tap(keys.rKey);
        }
    }

    [UnityTest]
    public IEnumerator ServiceRequiresAllFiveBranchesAndTheMainInputInCloseUp()
    {
        yield return Tap(keys.cKey);
        yield return Tap(keys.sKey);
        PlayInput.Set(keys.leftShiftKey,true);
        yield return new WaitForSeconds(.3f);
        var eye = face.Find("Eye").GetComponent<Renderer>();
        foreach (string name in new[] {"Head plug","Left leg plug","Right leg plug",
                     "Left plug","Right plug","Bench plug"})
        {
            var plug = chest.Find(name);
            var seated = plug.localPosition;
            yield return ClickBranch(plug,seated,false);
            yield return Tap(keys.sKey);
            yield return new WaitForSeconds(1.25f);
            Assert.That(eye.enabled,Is.False,name);
            yield return ClickBranch(plug,seated,true);
            yield return new WaitForSeconds(1.25f);
            Assert.That(eye.enabled,Is.False,name + " woke the head without a fresh check");
        }
        yield return Tap(keys.sKey);
        yield return new WaitForSeconds(.15f);
        var neckPlug = chest.Find("Head plug");
        var seatedHead = neckPlug.localPosition;
        yield return ClickBranch(neckPlug,seatedHead,false);
        yield return ClickBranch(neckPlug,seatedHead,true);
        yield return new WaitForSeconds(1.25f);
        Assert.That(eye.enabled,Is.False,"Opening a head plug must invalidate the running check");
        yield return Tap(keys.sKey);
        Assert.That(eye.enabled,Is.False);
        yield return new WaitForSeconds(1.25f);
        Assert.That(eye.enabled);
        PlayInput.Set(keys.leftShiftKey,false);
        yield return null;
    }
}
#endif
