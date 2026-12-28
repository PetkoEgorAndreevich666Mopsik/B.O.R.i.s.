#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class BorisLifeTests
{
    // The full harness is simulated even when only its inlet can be seen.
    Vector2 OnBench(Vector3 point) => camera.transform.InverseTransformPoint(point);

    static Vector3 EndOf(LineRenderer line) => line.GetPosition(line.positionCount-1);

    LineRenderer Trace(string name, int sign = 0)
    {
        var line = chest.GetComponentsInChildren<LineRenderer>()
            .Single(l => l.name == name && (sign == 0 || sign*EndOf(l).x > 0));
        Assert.That(line.enabled && line.useWorldSpace, Is.True, name);
        Assert.That(line.positionCount, Is.GreaterThan(1), name);
        Assert.That(line.sharedMaterial, Is.Not.Null, name);
        return line;
    }

    void PassesJoint(LineRenderer line, Transform joint)
    {
        var pivot = OnBench(joint.position);
        var a = OnBench(line.GetPosition(0));
        float gap = float.PositiveInfinity;
        for (int i=1; i<line.positionCount; i++)
        {
            var b = OnBench(line.GetPosition(i));
            var ab = b-a;
            float u = Vector2.Dot(pivot-a,ab)/Mathf.Max(1e-8f,ab.sqrMagnitude);
            gap = Mathf.Min(gap,Vector2.Distance(pivot,Vector2.Lerp(a,b,u)));
            a = b;
        }
        Assert.That(gap,Is.LessThan(.08f),$"{line.name} missed {joint.name}");
    }

    void CrossesShoulder(LineRenderer line, Transform shoulder, int sign)
    {
        // Check the whole rim up to the shoulder, even if a single segment
        // spans the gap between the distributor and the shoulder.
        var origin = OnBench(chest.position);
        var a = OnBench(line.GetPosition(0));
        float level = OnBench(shoulder.position).y;
        Assert.That(sign*(a.x-origin.x),Is.LessThan(.39f),line.name);
        for (int i=1; i<line.positionCount; i++)
        {
            var b = OnBench(line.GetPosition(i));
            float from = sign*(a.x-origin.x), to = sign*(b.x-origin.x);
            if (Mathf.Max(from,to) >= .39f)
            {
                float Height(float x) => Mathf.Lerp(a.y,b.y,Mathf.InverseLerp(from,to,x));
                float entry = from < .39f ? Height(.39f) : a.y;
                float exit = to < .39f ? Height(.39f) : to > .48f ? Height(.48f) : b.y;
                Assert.That(entry,Is.EqualTo(level).Within(.10f),line.name);
                Assert.That(exit,Is.EqualTo(level).Within(.10f),line.name);
            }
            if (to >= .48f) return;
            a = b;
        }
        Assert.Fail($"{line.name} never reached the shoulder");
    }

    [UnityTest]
    public IEnumerator OpeningChestKeepsCoversUntilOneJointIsInspected()
    {
        yield return Tap(keys.cKey);
        var rails = chest.GetComponentsInChildren<Renderer>().Where(r=>r.name=="Section lip").ToArray();
        Assert.That(rails.Length,Is.EqualTo(16));
        void Check(Transform selected)
        {
            Assert.That(rails.Count(r=>r.enabled),Is.EqualTo(selected ? 4 : 0));
            foreach (int sign in new[] {-1,1})
            {
                var side = stand.Find(sign<0 ? "Left of frame" : "Right of frame");
                bool arm = selected == side.Find("Elbow"), leg = selected == side.Find("Knee");
                void Cover(string path,bool exposed) =>
                    Assert.That(side.Find(path).GetComponent<Renderer>().enabled,Is.EqualTo(!exposed),path);
                Cover("Upper arm",arm);
                Cover("Forearm",arm);
                Cover("Leg/Thigh",leg);
                Cover("Strut/Shin",leg);
                Cover("Foot/Boot",leg);
                void Wire(string name,bool exposed)
                {
                    var cable = Trace(name,sign);
                    Assert.That(cable.forceRenderingOff,Is.EqualTo(!exposed),name);
                    if (exposed) return;
                    var inlet = Trace(name+" inlet",sign);
                    Assert.That(inlet.sharedMaterial,Is.SameAs(cable.sharedMaterial));
                    Assert.That(EndOf(inlet),Is.EqualTo(cable.GetPosition(5)));
                }
                Wire("Arm harness",arm);
                Wire("Grip command",arm);
                Wire("Feedback",arm);
                Wire("Leg harness",leg);
                Wire("Step command",leg);
                Wire("Foot return",leg);
            }
        }
        Check(null);
        foreach (var joint in new[] {stand.Find("Left of frame/Elbow"),stand.Find("Right of frame/Knee")})
        {
            PlayInput.Move(mouse,At(joint));
            yield return null;
            PlayInput.Set(keys.leftShiftKey,true);
            yield return new WaitForSeconds(.32f);
            Check(joint);
            PlayInput.Set(keys.leftShiftKey,false);
            yield return new WaitForSeconds(.32f);
            Check(null);
        }
        Frame("covered-chest");
    }

    [UnityTest]
    public IEnumerator CutawayRoutesBothArmLinesAcrossTheShoulderGirdle()
    {
        yield return Tap(keys.cKey);
        foreach (int sign in new[] {-1,1})
        {
            var shoulder = chest.Find(sign < 0 ? "Right shoulder" : "Left shoulder");
            var arm = stand.Find(sign < 0 ? "Left of frame" : "Right of frame");
            foreach (string name in new[] {"Arm harness","Feedback"})
            {
                var line = Trace(name,sign);
                CrossesShoulder(line,shoulder,sign);
                PassesJoint(line,shoulder);
                PassesJoint(line,arm.Find("Elbow"));
                Assert.That(Vector2.Distance(OnBench(EndOf(line)),OnBench(arm.Find("Grip").position)),
                    Is.LessThan(.11f),name);
            }
        }
        yield return new WaitForSeconds(.25f);
        Frame("harness-shoulders");
        yield return Tap(keys.cKey);
        foreach (var line in chest.GetComponentsInChildren<LineRenderer>())
            if (line.name is "Arm harness" or "Feedback" or "Leg harness" or "Foot return" or "Head return")
                Assert.That(line.enabled,Is.False,line.name);
    }

    [UnityTest]
    public IEnumerator InspectingTheBayKeepsPlugsClickableAndRestoresTheWholeStand()
    {
        var wide = camera.orthographicSize;
        var home = camera.transform.position;
        PlayInput.Set(keys.leftShiftKey,true);
        yield return new WaitForSeconds(.25f);
        Assert.That(camera.orthographicSize,Is.EqualTo(wide));
        yield return Tap(keys.cKey);
        yield return new WaitForSeconds(.3f);
        Assert.That(camera.orthographicSize,Is.LessThan(.5f*wide));
        Frame("harness-detail");
        var plug = chest.Find("Right plug");
        var seated = plug.localPosition;
        yield return PlayInput.Click(At(plug));
        Assert.That(plug.localPosition.x-seated.x,Is.GreaterThan(.04f));
        Frame("harness-isolated");
        yield return PlayInput.Click(At(plug));
        Assert.That(plug.localPosition,Is.EqualTo(seated));
        yield return Tap(keys.gKey);
        Frame("harness-off");
        yield return Tap(keys.gKey);
        PlayInput.Set(keys.leftShiftKey,false);
        yield return new WaitForSeconds(.3f);
        Assert.That(camera.orthographicSize,Is.EqualTo(wide));
        Assert.That(camera.transform.position,Is.EqualTo(home));
        PlayInput.Set(keys.rightShiftKey,true);
        yield return new WaitForSeconds(.3f);
        Assert.That(camera.orthographicSize,Is.LessThan(.5f*wide));
        yield return Tap(keys.cKey);
        yield return new WaitForSeconds(.3f);
        Assert.That(camera.orthographicSize,Is.EqualTo(wide));
        Assert.That(chest.Find("Behind flanges").gameObject.activeSelf,Is.False);
        Frame("harness-closed");
    }

    [UnityTest]
    public IEnumerator BothNeckLeadsTwistInsideTheCollarAndStayHiddenUnderTheShield()
    {
        var feed = chest.Find("Neck flex").GetComponent<LineRenderer>();
        Assert.That(feed.enabled,Is.False);
        yield return Tap(keys.cKey);
        var back = Trace("Head return");
        Assert.That(feed.enabled,Is.True);
        Assert.That(chest.Find("Collar shield").gameObject.activeSelf,Is.False);
        Vector3 Local(LineRenderer wire, int i) => wire.useWorldSpace ?
            chest.InverseTransformPoint(wire.GetPosition(i)) : wire.GetPosition(i);
        void CheckSleeve(LineRenderer wire,int start,float expected)
        {
            float length = 0;
            int inside = 0;
            for (int j=start;j<wire.positionCount;j++)
            {
                var p = Local(wire,j);
                if (j>start) length += Vector3.Distance(p,Local(wire,j-1));
                if (p.y < .333f) continue;
                float radius = new Vector2(p.x,p.z).magnitude+wire.widthMultiplier*.5f;
                Assert.That(radius,Is.LessThan(.09f),wire.name);
                inside++;
            }
            Assert.That(inside,Is.GreaterThan(8));
            Assert.That(length,Is.EqualTo(expected).Within(.001f));
        }
        foreach (var key in new[]{keys.leftArrowKey,keys.rightArrowKey})
        {
            yield return Tap(key);
            for (int i=0;i<63;i++)
            {
                CheckSleeve(feed,0,.476f);
                CheckSleeve(back,2,.406f);
                yield return null;
            }
        }
        yield return Tap(keys.cKey);
        Assert.That(chest.Find("Collar shield").gameObject.activeSelf,Is.True);
        Assert.That(feed.enabled || back.enabled,Is.False);
    }

    [UnityTest]
    public IEnumerator HeadReportsTurningWithBothArmsIsolatedButStaysQuietInService()
    {
        yield return Tap(keys.cKey);
        var head = Trace("Head return");
        var live = chest.Find("Heartbeat").GetComponent<Renderer>().sharedMaterial;
        var armPower = Trace("Arm harness",-1).sharedMaterial;
        var legPower = Trace("Leg harness",-1).sharedMaterial;
        foreach (var trace in new[] {head,Trace("Feedback",-1),Trace("Feedback",1),
                     Trace("Foot return",-1),Trace("Foot return",1)})
        {
            var ink = trace.sharedMaterial.color;
            Assert.That(Mathf.Min(ink.g,ink.b),Is.GreaterThan(Mathf.Max(.25f,ink.r)),trace.name);
            Assert.That(trace.sharedMaterial,Is.Not.SameAs(live),trace.name);
        }
        yield return Tap(keys.qKey);
        yield return Tap(keys.eKey);
        foreach (int sign in new[] {-1,1})
        {
            Assert.That(Trace("Arm harness",sign).sharedMaterial,Is.Not.SameAs(armPower));
            Assert.That(Trace("Leg harness",sign).sharedMaterial,Is.SameAs(legPower));
        }
        yield return Tap(keys.rightArrowKey);
        yield return new WaitForSeconds(1.37f);
        Assert.That(face.forward.x,Is.LessThan(-.08f));
        Assert.That(head.sharedMaterial,Is.SameAs(live));
        var neck = chest.Find("Neck flex").GetComponent<LineRenderer>();
        var tip = neck.useWorldSpace ? EndOf(neck) : neck.transform.TransformPoint(EndOf(neck));
        Assert.That(Vector2.Distance(OnBench(EndOf(head)),OnBench(tip)),Is.LessThan(.12f));
        float bow = 0;
        for (int i=3;i<head.positionCount;i++)
            bow += Vector3.Distance(head.GetPosition(i-1),head.GetPosition(i));
        Assert.That(bow,Is.EqualTo(.406f).Within(.001f));
        Frame("harness-turn");
        yield return new WaitForSeconds(.8f);
        Assert.That(head.sharedMaterial,Is.Not.SameAs(live),"A stationary neck kept reporting");
        yield return Tap(keys.leftArrowKey);
        yield return new WaitForSeconds(1.37f);
        Assert.That(head.sharedMaterial,Is.SameAs(live));
        yield return Tap(keys.gKey);
        Assert.That(head.sharedMaterial,Is.Not.SameAs(live));
        foreach (int sign in new[] {-1,1})
        {
            Assert.That(Trace("Leg harness",sign).sharedMaterial,Is.Not.SameAs(legPower));
            Assert.That(Trace("Foot return",sign).sharedMaterial,Is.Not.SameAs(live));
        }
        yield return Tap(keys.sKey);
        yield return Tap(keys.gKey);
        yield return Tap(keys.leftArrowKey);
        yield return new WaitForSeconds(1.37f);
        Assert.That(head.sharedMaterial,Is.Not.SameAs(live));
        foreach (int sign in new[] {-1,1})
            Assert.That(Trace("Foot return",sign).sharedMaterial,Is.Not.SameAs(live));
        Frame("harness-sleep");
    }

    [UnityTest]
    public IEnumerator FootReturnFollowsTheLoadedLegOnBothSteps()
    {
        yield return Tap(keys.cKey);
        yield return Tap(keys.mKey);
        var live = chest.Find("Heartbeat").GetComponent<Renderer>().sharedMaterial;
        foreach (int sign in new[] {-1,1})
        {
            yield return Tap(sign < 0 ? keys.leftArrowKey : keys.rightArrowKey);
            var moving = stand.Find(sign < 0 ? "Left of frame" : "Right of frame");
            var boot = moving.Find("Foot");
            var start = At(moving.Find("Panel"));
            yield return Hold(true,start);
            float size = camera.orthographicSize;
            PlayInput.Set(keys.leftShiftKey,true);
            yield return new WaitForSeconds(.25f);
            Assert.That(camera.orthographicSize,Is.EqualTo(size),"Changed zoom while dragging");
            PlayInput.Set(keys.leftShiftKey,false);
            PlayInput.Move(mouse,start-Vector2.right*(sign*.48f*camera.pixelHeight/(2*camera.orthographicSize)));
            yield return Hold(false);
            yield return new WaitUntil(() => boot.TransformPoint(0,0,-.219f).y > .06f &&
                boot.TransformPoint(0,0,.121f).y > .06f, System.TimeSpan.FromSeconds(12),
                () => Assert.Fail("No unsupported swing phase"));
            Assert.That(Trace("Foot return",-sign).sharedMaterial,Is.SameAs(live));
            Assert.That(Trace("Foot return",sign).sharedMaterial,Is.Not.SameAs(live));
            foreach (string name in new[] {"Leg harness","Foot return"})
            {
                var line = Trace(name,sign);
                PassesJoint(line,moving.Find("Knee"));
                Assert.That(Vector2.Distance(OnBench(EndOf(line)),OnBench(boot.Find("Contact").position)),
                    Is.LessThan(.11f),name);
            }
            Frame(sign < 0 ? "harness-support-right" : "harness-support-left");
            yield return Tap(keys.gKey);
            Assert.That(Trace("Foot return",-sign).sharedMaterial,Is.Not.SameAs(live));
            yield return Tap(keys.gKey);
            yield return new WaitUntil(() => Trace("Foot return",sign).sharedMaterial == live,
                System.TimeSpan.FromSeconds(6),() => Assert.Fail("No response at heel strike"));
            Assert.That(boot.TransformPoint(0,0,.121f).y,Is.Zero.Within(.001f));
            yield return new WaitForSeconds(1);
            Assert.That(Trace("Foot return",sign).sharedMaterial,Is.Not.SameAs(live));
            Assert.That(boot.position.y,Is.Zero.Within(.001f));
        }
    }
}
#endif
