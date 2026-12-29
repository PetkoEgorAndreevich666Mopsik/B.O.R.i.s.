#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class BorisLifeTests
{
    sealed class JointSpan
    {
        public readonly int side;
        public readonly bool leg;
        public readonly Transform pivot, end, tip;
        readonly Transform upper;
        readonly Vector3 guideSeat, sensorSeat;
        readonly LineRenderer wire;
        readonly string label;
        float shortest = float.PositiveInfinity, longest, restBow;
        public float change;

        public JointSpan(BorisLifeTests test, int sign, string name)
        {
            side = sign;
            leg = name is "Leg harness" or "Foot return" or "Step command";
            wire = test.Trace(name,sign);
            label = name + (sign < 0 ? " left" : " right");
            var limb = test.stand.Find(sign < 0 ? "Left of frame" : "Right of frame");
            upper = leg ? limb.Find("Leg") : test.chest.Find(sign < 0 ? "Right shoulder" : "Left shoulder");
            pivot = limb.Find(leg ? "Knee" : "Elbow");
            end = limb.Find(leg ? "Foot/Ankle pivot" : "Grip/Socket");
            tip = limb.Find(leg ? "Foot/Contact" : "Grip");
            guideSeat = tip.InverseTransformPoint(wire.GetPosition(wire.positionCount-2));
            sensorSeat = tip.InverseTransformPoint(EndOf(wire));
            restBow = Sample();
        }

        public float Sample()
        {
            var p = pivot.position;
            var root = leg ? 2*upper.position-p : upper.position;
            var axis = Vector3.Cross(root-p,end.position-p).normalized;
            Assert.That(axis.sqrMagnitude,Is.GreaterThan(.99f),label);
            // The wrist adds two guides downstream of the elbow relief.
            int last = wire.positionCount-(leg ? 4 : 6);
            Assert.That(last,Is.GreaterThan(8),label);
            Assert.That(Vector3.Distance(wire.GetPosition(6),root),Is.LessThan(.03f),label);
            Assert.That(Vector3.Distance(wire.GetPosition(last+2),end.position),Is.LessThan(.03f),label);
            Assert.That(Vector3.Distance(EndOf(wire),tip.position),Is.LessThan(.12f),label);
            if (!leg)
            {
                Assert.That(Vector3.Distance(tip.TransformPoint(guideSeat),wire.GetPosition(last+4)),
                    Is.LessThan(.0001f),label+" guide moved inside the socket");
                Assert.That(Vector3.Distance(tip.TransformPoint(sensorSeat),EndOf(wire)),
                    Is.LessThan(.0001f),label+" terminal moved inside the palm");
                var outlet = wire.GetPosition(last+4)-end.position;
                Assert.That(Vector3.Dot(outlet,end.right*side),Is.EqualTo(.064f).Within(.0001f),label);
                Assert.That(Vector3.ProjectOnPlane(outlet,end.right).magnitude,Is.LessThan(.014f),label);
            }
            var start = wire.GetPosition(8)-p;
            var finish = wire.GetPosition(last)-p;
            Assert.That(Vector3.Dot(start,(root-p).normalized),Is.EqualTo(.2f).Within(.001f),label);
            Assert.That(Vector3.Dot(finish,(end.position-p).normalized),Is.EqualTo(.2f).Within(.001f),label);
            float length = 0, bow = 0, gap = float.PositiveInfinity;
            var a = start;
            for (int i=9;i<=last;i++)
            {
                var b = wire.GetPosition(i)-p;
                length += Vector3.Distance(a,b);
                // Closest point of the projected segment, including between the mesh samples.
                var u = Vector3.ProjectOnPlane(a,axis);
                var v = Vector3.ProjectOnPlane(b-a,axis);
                float fraction = Mathf.Clamp01(-Vector3.Dot(u,v)/Mathf.Max(1e-12f,v.sqrMagnitude));
                gap = Mathf.Min(gap,(u+fraction*v).magnitude);
                bow = Mathf.Max(bow,Vector3.ProjectOnPlane(b-start,finish-start).magnitude);
                a = b;
            }
            Assert.That(gap-wire.widthMultiplier*.5f,Is.GreaterThanOrEqualTo(leg ? .0515f : .018f),label);
            shortest = Mathf.Min(shortest,length);
            longest = Mathf.Max(longest,length);
            Assert.That(longest-shortest,Is.LessThanOrEqualTo(.001f),label);
            change = Mathf.Max(change,Mathf.Abs(bow-restBow));
            return bow;
        }

        public void RequireFlex()
        {
            Debug.Log($"{label} stock {shortest*1000:F2}–{longest*1000:F2} mm, bend change {change*1000:F2} mm");
            Assert.That(change,Is.GreaterThan(.004f),label);
        }
    }

    [UnityTest]
    public IEnumerator InternalWiresFlexClearOfThePinsThroughProbeGripAndStep()
    {
        yield return Tap(keys.cKey);
        var names = new[] {"Arm harness","Feedback","Grip command","Leg harness","Foot return","Step command"};
        var wires = new[] {-1,1}.SelectMany(s => names.Select(n => new JointSpan(this,s,n))).ToArray();
        var joints = wires.SelectMany(w => new[] {w.pivot,w.end,w.tip}).Distinct().ToArray();
        yield return Tap(keys.spaceKey);
        foreach (var w in wires) w.change = 0;
        for (int i=0;i<36;i++)
        {
            foreach (var w in wires) w.Sample();
            if (i == 12) Frame("joints-probe");
            yield return null;
        }
        foreach (var w in wires.Where(span => !span.leg)) w.RequireFlex();
        foreach (int sign in new[] {-1,1})
        {
            yield return Tap(sign < 0 ? keys.leftArrowKey : keys.rightArrowKey);
            yield return new WaitForSeconds(4);
            var near = stand.Find(sign < 0 ? "Left of frame" : "Right of frame");
            var foot = near.Find("Foot");
            var start = At(near.Find("Panel"));
            yield return Hold(true,start);
            PlayInput.Move(mouse,start-Vector2.right*(sign*.48f*camera.pixelHeight/(2*camera.orthographicSize)));
            yield return Hold(false);
            foreach (var w in wires) w.change = 0;
            bool lifted = false;
            for (int i=0;i<106;i++)
            {
                foreach (var w in wires) w.Sample();
                if (i == 35) // Closed on the lip, before the weight transfer.
                    foreach (var w in wires.Where(span => !span.leg && span.side == sign)) w.RequireFlex();
                if (lifted || foot.position.y < .075f) { yield return null; continue; }
                lifted = true;
                foreach (var w in wires.Where(span => span.leg && span.side == sign)) w.RequireFlex();
                Frame(sign < 0 ? "joints-step-left" : "joints-step-right");
                yield return Tap(keys.gKey);
                var pose = joints.Select(j => new Pose(j.position,j.rotation)).ToArray();
                for (int toggle=0;toggle<2;toggle++)
                {
                    yield return Tap(keys.cKey);
                    for (int j=0;j<joints.Length;j++)
                    {
                        Assert.That(joints[j].position,Is.EqualTo(pose[j].position),joints[j].name);
                        Assert.That(joints[j].rotation,Is.EqualTo(pose[j].rotation),joints[j].name);
                    }
                }
                yield return Tap(keys.gKey);
            }
            Assert.That(lifted);
            Assert.That(foot.position.y,Is.Zero.Within(.001f));
        }
    }

    [UnityTest]
    public IEnumerator JointInspectionTracksGearingAndCoolingWithOrWithoutPower()
    {
        var home = camera.transform.rotation;
        yield return Tap(keys.cKey);
        var bay = chest.Find("Behind flanges");
        var fan = chest.Find("Cooling fan");
        var vane = bay.Find("Exhaust vane");
        var right = stand.Find("Right of frame");
        var elbow = right.Find("Elbow");
        Transform OnRight(string name) => bay.Cast<Transform>().Single(x => x.name == name && x.position.x>0);
        var drive = OnRight("Elbow drive");
        var shoulder = OnRight("Shoulder drive").Find("Output shaft");
        var journal = OnRight("Shoulder trunnion");
        var sensor = OnRight("Grip sensor").Find("Grip readback").GetComponent<Renderer>();
        var live = chest.Find("Heartbeat").GetComponent<Renderer>().sharedMaterial;
        Assert.That(sensor.sharedMaterial,Is.Not.SameAs(live));
        var restAngle = journal.rotation;
        var rotor = drive.Find("Motor shaft");
        var shaft = drive.Find("Output shaft");
        float initial = shaft.localEulerAngles.z, motor = rotor.localEulerAngles.z;
        Assert.That(vane.localEulerAngles.z,Is.InRange(10f,18f));
        PlayInput.Move(mouse,At(elbow));
        yield return null;
        PlayInput.Set(keys.leftShiftKey,true);
        yield return new WaitForSeconds(.3f);
        Assert.That(camera.orthographicSize,Is.LessThan(.5f));
        Frame("joint-rest");
        yield return Tap(keys.spaceKey);
        yield return new WaitForSeconds(.42f);
        float turn = Mathf.DeltaAngle(initial,shaft.localEulerAngles.z);
        Assert.That(Mathf.Abs(turn),Is.GreaterThan(5f));
        Assert.That(Mathf.DeltaAngle(motor,rotor.localEulerAngles.z),Is.EqualTo(-2*turn).Within(.05f));
        var link = right.Find("Grip/Socket").position-elbow.position;
        Assert.That(Vector3.Angle(-shaft.up,link),Is.LessThan(.1f));
        Assert.That(Quaternion.Angle(restAngle,journal.rotation),Is.GreaterThan(2f));
        var lift = Vector3.ProjectOnPlane(elbow.position-journal.position,chest.right);
        Assert.That(Vector3.Angle(-journal.up,lift),Is.LessThan(.1f));
        Assert.That(Mathf.DeltaAngle(journal.localEulerAngles.x,shoulder.localEulerAngles.z),
            Is.EqualTo(0).Within(.05f));
        Assert.That(vane.localEulerAngles.z,Is.GreaterThan(56));
        Assert.That(sensor.sharedMaterial,Is.SameAs(live));
        Assert.That(((Vector2)camera.WorldToViewportPoint(elbow.position)-Vector2.one*.5f).magnitude,Is.LessThan(.01f));
        Frame("joint-elbow");
        yield return Tap(keys.eKey);
        Assert.That(sensor.sharedMaterial,Is.Not.SameAs(live));
        var frozen = shaft.localRotation;
        var held = journal.rotation;
        yield return new WaitForSeconds(.6f);
        Assert.That(shaft.localRotation,Is.EqualTo(frozen));
        Assert.That(journal.rotation,Is.EqualTo(held));
        Frame("joint-isolated");
        yield return Tap(keys.eKey);
        PlayInput.Set(keys.leftShiftKey,false);
        yield return new WaitForSeconds(.4f);
        Assert.That(camera.transform.rotation,Is.EqualTo(home));
        PlayInput.Move(mouse,At(chest));
        yield return null;
        PlayInput.Set(keys.leftShiftKey,true);
        yield return new WaitForSeconds(.4f);
        yield return Tap(keys.spaceKey);
        yield return new WaitForSeconds(.4f);
        Frame("joint-air");
        yield return Tap(keys.gKey);
        var stopped = fan.localRotation;
        yield return new WaitForSeconds(.35f);
        Assert.That(fan.localRotation,Is.EqualTo(stopped));
        Assert.That(vane.localRotation,Is.EqualTo(Quaternion.identity));
        Frame("joint-blackout");
        PlayInput.Set(keys.leftShiftKey,false);
        yield return Tap(keys.gKey);
        yield return new WaitForSeconds(.7f);
        PlayInput.Move(mouse,At(stand.Find("Left of frame/Knee")));
        yield return null;
        PlayInput.Set(keys.leftShiftKey,true);
        yield return new WaitForSeconds(.32f);
        Assert.That(camera.orthographicSize,Is.LessThan(.5f));
        Frame("joint-knee");
        yield return Tap(keys.cKey);
        yield return new WaitForSeconds(.3f);
        Assert.That(camera.transform.rotation,Is.EqualTo(home));
        Assert.That(camera.nearClipPlane,Is.EqualTo(.3f).Within(.001f));
    }
}
#endif
