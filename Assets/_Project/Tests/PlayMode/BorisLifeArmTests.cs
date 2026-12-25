#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class BorisLifeTests
{
    [UnityTest]
    public IEnumerator ProfilesKeepTheSameContactWhileMoving()
    {
        var limb = stand.Find("Left of frame");
        var palm = limb.Find("Grip");
        var panel = limb.Find("Panel");
        void Check(bool slim)
        {
            Assert.That(palm.Find("Open bridge").gameObject.activeSelf,Is.EqualTo(slim));
            Assert.That(palm.Find("Full bridge").gameObject.activeSelf,Is.EqualTo(!slim));
            var fingers = palm.Find("Finger");
            Assert.That(fingers.childCount,Is.EqualTo(2));
            var left = fingers.GetChild(0);
            var right = fingers.GetChild(1);
            float spacing = right.localPosition.x-left.localPosition.x;
            float width = left.localScale.x;
            Assert.That(right.localScale.x,Is.EqualTo(width));
            Assert.That(spacing+width,Is.EqualTo(.115f).Within(.00001f));
            Assert.That(spacing-width,Is.EqualTo(slim ? .017f : .009f).Within(.00001f));
        }

        Check(true);
        yield return Tap(keys.leftArrowKey);
        yield return Hold(true,At(panel));
        yield return Tap(keys.digit1Key);
        Check(false);
        Assert.That(hint.text,Does.Contain("ПКМ"));
        PlayInput.Move(mouse,At(panel)+Vector2.right*(camera.pixelHeight*.25f/camera.orthographicSize));
        yield return Hold(false);
        yield return new WaitUntil(()=>palm.position.y>1.01f,System.TimeSpan.FromSeconds(10),
            ()=>Assert.Fail("Missing reach"));
        yield return Tap(keys.digit2Key);
        Check(true);
        Assert.That(hint.text,Is.Empty);
        yield return new WaitUntil(()=>chest.position.x>.05f,System.TimeSpan.FromSeconds(10),
            ()=>Assert.Fail("Missing transfer"));
        var contact = palm.Find("Pad").position-panel.position;
        yield return Tap(keys.digit1Key);
        Check(false);
        Assert.That((palm.Find("Pad").position-panel.position-contact).magnitude,Is.LessThan(.0001f));
        yield return Tap(keys.rKey);
        Check(false);
        yield return PlayInput.Click(stand.Find("Bench controls/2  Кисть Б").position);
        Check(true);
    }

    // Check the actual imported primitive heights. A gap between two consecutive
    // seats can pass every collision test while leaving a limb floating.
    [UnityTest]
    public IEnumerator SleevesMeetTheirSupportsAndBothPadsCarryTheEdge()
    {
        foreach (int sign in new[] {-1,1})
        {
            yield return Tap(sign < 0 ? keys.leftArrowKey : keys.rightArrowKey);
            var limb = stand.Find(sign < 0 ? "Left of frame" : "Right of frame");
            void Meets(string first, string second)
            {
                var a = new Envelope(limb.Find(first).GetComponent<Renderer>());
                var b = new Envelope(limb.Find(second).GetComponent<Renderer>());
                a.Read();
                b.Read();
                Assert.That(a.Gap(b),Is.LessThan(.0001f),first+" to "+second);
            }
            Meets("Leg/Hip seat","Leg/Thigh");
            Meets("Strut/Bellows","Strut/Shin");
            Meets("Strut/Bellows","Foot/Ankle pivot");
            Meets("Forearm/Fitting/Wrist stem","Forearm/Fitting/Wrist ball");
            Meets("Forearm/Fitting/Wrist stem","Forearm");
            Meets("Forearm/Fitting/Wrist ball","Grip/Socket/Wrist pin");
            Meets("Grip/Finger socket","Grip/Pad/Knuckle");

            var panel = limb.Find("Panel");
            yield return Hold(true,At(panel));
            PlayInput.Move(mouse,At(panel)-Vector2.right*(sign*.24f*camera.pixelHeight/camera.orthographicSize));
            yield return Hold(false);
            yield return new WaitUntil(()=>chest.position.x*sign > .075f,System.TimeSpan.FromSeconds(12),
                ()=>Assert.Fail("Did not complete the step"));
            var enamel = panel.Find("Enamel").GetComponent<Renderer>().bounds;
            var tips = limb.Find("Grip/Pad").GetComponentsInChildren<Renderer>().Where(r=>r.name=="Tip").ToArray();
            Assert.That(tips.Length,Is.EqualTo(2));
            foreach (var tip in tips)
            {
                var b = tip.bounds;
                Assert.That(b.max.z,Is.EqualTo(enamel.min.z).Within(.0001f));
                Assert.That(Mathf.Min(b.max.x,enamel.max.x)-Mathf.Max(b.min.x,enamel.min.x),Is.GreaterThan(.02f));
                Assert.That(b.center.y,Is.InRange(enamel.min.y,enamel.max.y));
            }
        }
    }

    // A positive separation of the oriented mesh bounds also separates the solids
    // within. Use a sphere for ball joints and test the bore separately from its pin.
    sealed class Envelope
    {
        readonly Renderer renderer;
        readonly Vector3[] axes = new Vector3[3];
        readonly bool sphere;
        Vector3 centre, half;
        public string Name => renderer.name;

        public Envelope(Renderer item)
        {
            renderer = item;
            sphere = Name == "Wrist ball" || Name == "Shoulder" || Name == "Knuckle" || Name == "Ankle pivot";
        }

        public void Read()
        {
            var t = renderer.transform;
            var box = renderer.localBounds;
            centre = t.TransformPoint(box.center);
            half = Vector3.Scale(t.lossyScale,box.extents);
            axes[0] = t.right;
            axes[1] = t.up;
            axes[2] = t.forward;
        }

        float Radius(Vector3 n) => half.x*Mathf.Abs(Vector3.Dot(n,axes[0])) +
            half.y*Mathf.Abs(Vector3.Dot(n,axes[1])) + half.z*Mathf.Abs(Vector3.Dot(n,axes[2]));

        float BallGap(Envelope other)
        {
            var d = centre-other.centre;
            if (other.sphere) return d.magnitude-half.x-other.half.x;
            for (int i=0;i<3;i++)
                d -= other.axes[i]*Mathf.Clamp(Vector3.Dot(d,other.axes[i]),-other.half[i],other.half[i]);
            return d.magnitude-half.x;
        }

        public float Gap(Envelope other)
        {
            if (sphere) return BallGap(other);
            if (other.sphere) return other.BallGap(this);
            var d = centre-other.centre;
            float On(Vector3 n) => Mathf.Abs(Vector3.Dot(d,n))-Radius(n)-other.Radius(n);
            float gap = float.NegativeInfinity;
            for (int i=0;i<3;i++)
            {
                gap = Mathf.Max(gap,On(axes[i]));
                gap = Mathf.Max(gap,On(other.axes[i]));
                for (int j=0;j<3;j++)
                {
                    var n = Vector3.Cross(axes[i],other.axes[j]);
                    if (n.sqrMagnitude>1e-8f) gap = Mathf.Max(gap,On(n.normalized));
                }
            }
            return gap;
        }
    }

    sealed class ArmSweep
    {
        readonly Transform shoulder, elbow, tip;
        readonly Envelope[] thigh, shin, boot, torso, rail;
        readonly Envelope[] upper, fore, mount, gripParts, stop, rim, movingJaw, bridge;
        public float hip = 10, knee = 10, ankle = 10, shell = 10, links = 10, disk = 10, hand = 10, brass = 10, lip = 10;

        static Envelope[] Parts(Transform root) =>
            root.GetComponentsInChildren<Renderer>().Select(r=>new Envelope(r)).ToArray();

        public ArmSweep(Transform arm,Transform bearing)
        {
            shoulder = bearing;
            torso = Parts(shoulder.parent.Find("Shell"))
                .Concat(Parts(shoulder.parent.Find("Service door/Enamel"))).ToArray();
            thigh = Parts(arm.Find("Leg/Thigh"));
            shin = Parts(arm.Find("Strut/Shin"));
            boot = Parts(arm.Find("Foot/Boot"));
            rail = Parts(arm.Find("Rail"));
            elbow = arm.Find("Elbow");
            tip = arm.Find("Forearm/Fitting/Wrist ball");
            upper = Parts(arm.Find("Upper arm"));
            fore = Parts(arm.Find("Forearm"));
            mount = Parts(shoulder);
            gripParts = Parts(arm.Find("Grip"));
            stop = Parts(arm.Find("Stop"));
            rim = Parts(arm.Find("Panel/Lip"));
            movingJaw = gripParts.Where(p=>p.Name is "Jaw" or "Tip" or "Knuckle").ToArray();
            bridge = gripParts.Except(movingJaw).ToArray();
            var pivot = elbow.Find("Pivot").GetComponent<Renderer>();
            float pin = pivot.localBounds.extents.x*pivot.transform.lossyScale.x;
            var rings = arm.GetComponentsInChildren<MeshFilter>().Where(m=>m.name is "Eye" or "Bushing").ToArray();
            Assert.That(rings.Length,Is.EqualTo(3));
            foreach (var ring in rings)
            {
                var vertices = ring.sharedMesh.vertices;
                Assert.That(vertices.Min(v=>new Vector2(v.x,v.y).magnitude),Is.GreaterThan(pin+.002f));
            }
        }

        static void UpdateBounds(Envelope[] items)
        {
            foreach (var e in items) e.Read();
        }

        static float Check(Envelope[] a,Envelope[] b,float t,float min=0)
        {
            float smallest = 10;
            foreach (var x in a)
            foreach (var y in b)
            {
                float distance = x.Gap(y);
                if (!(distance>=min-.00002f))
                    Assert.Fail($"{x.Name} / {y.Name} at {t:F4}s: {1000*distance:F3} mm, required {1000*min:F1}");
                smallest = Mathf.Min(smallest,distance);
            }
            return smallest;
        }

        public void Sample(float t)
        {
            if (Mathf.Abs(Vector3.Distance(elbow.position,shoulder.position)-.313f)>.0001f ||
                Mathf.Abs(Vector3.Distance(elbow.position,tip.position)-.313f)>.0001f)
                Assert.Fail($"Arm extended at {t}s");
            UpdateBounds(thigh);
            UpdateBounds(shin);
            UpdateBounds(boot);
            UpdateBounds(torso);
            UpdateBounds(rail);
            UpdateBounds(upper);
            UpdateBounds(fore);
            UpdateBounds(mount);
            UpdateBounds(gripParts);
            UpdateBounds(stop);
            UpdateBounds(rim);
            hip = Mathf.Min(hip,Check(thigh,torso,t));
            knee = Mathf.Min(knee,Check(thigh,shin,t));
            ankle = Mathf.Min(ankle,Check(shin,boot,t));
            shell = Mathf.Min(shell,Check(upper,torso,t),Check(fore,torso,t),Check(gripParts,torso,t));
            Check(gripParts,thigh,t);
            Check(shin,torso,t);
            Check(fore,rail,t);
            Check(gripParts,rail,t,.01f);
            Check(fore,stop,t,.01f);
            links = Mathf.Min(links,Check(upper,fore,t,.002f));
            disk = Mathf.Min(disk,Check(fore,mount,t,.002f));
            hand = Mathf.Min(hand,Check(upper,gripParts,t,.002f),Check(mount,gripParts,t,.002f));
            Check(fore,gripParts,t); // the wrist ball seats against the back of the bridge
            Check(movingJaw,bridge,t);
            brass = Mathf.Min(brass,Check(gripParts,stop,t,.01f));
            lip = Mathf.Min(lip,Check(fore,rim,t,.005f));
            Check(upper,rim,t,.005f);
            Check(gripParts,rim,t); // the heel and bridge may touch
        }
    }

    [UnityTest]
    public IEnumerator BothElbowsClearAtBothExtremesOfIdleMotion()
    {
        var life = stand.GetComponent<BorisLife>();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var direction = typeof(BorisLife).GetField("side",flags);
        var feed = typeof(BorisLife).GetField("feed",flags);
        var clock = typeof(BorisLife).GetField("time",flags);
        var phase = typeof(BorisLife).GetField("grip",flags);
        var pose = typeof(BorisLife).GetMethod("Pose",flags);
        foreach (int sign in new[]{-1,1})
        foreach (bool slim in new[]{false,true})
        {
            yield return Tap(keys.rKey);
            yield return Tap(slim ? keys.digit2Key : keys.digit1Key);
            direction.SetValue(life,sign);
            feed.SetValue(life,1f);
            var left = new ArmSweep(stand.Find("Left of frame"),chest.Find("Right shoulder"));
            var right = new ArmSweep(stand.Find("Right of frame"),chest.Find("Left shoulder"));
            foreach (float idle in new[]{.5f,1.5f})
            {
                clock.SetValue(life,(idle+4)*Mathf.PI/2.8f);
                for (int i=0;i<=807;i++)
                {
                    float t = i/240f;
                    phase.SetValue(life,t);
                    pose.Invoke(life,null);
                    left.Sample(t);
                    right.Sample(t);
                }
            }
            foreach (var arm in new[]{left,right})
                Debug.Log($"Clearance mm side={sign} slim={slim} left={arm==left} " +
                    $"links={1000*arm.links:F2} shoulder={1000*arm.disk:F2} " +
                    $"grip={1000*arm.hand:F2} stop={1000*arm.brass:F2} rim={1000*arm.lip:F2} " +
                    $"hip={1000*arm.hip:F2} knee={1000*arm.knee:F2} ankle={1000*arm.ankle:F2} shell={1000*arm.shell:F2}");
        }
    }
}
#endif
