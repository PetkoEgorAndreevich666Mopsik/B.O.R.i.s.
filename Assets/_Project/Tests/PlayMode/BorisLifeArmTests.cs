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
    void ArmFrame(Transform arm,string name,bool wrist = false)
    {
        if (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("BORIS_EVIDENCE"))) return;
        var position = camera.transform.position;
        float size = camera.orthographicSize;
        try
        {
            var centre = Vector3.Lerp(arm.Find("Elbow").position,arm.Find("Grip/Socket").position,.42f);
            if (wrist) centre = Vector3.Lerp(arm.Find("Grip/Socket").position,arm.Find("Grip").position,.68f);
            camera.transform.position = centre-camera.transform.forward*5;
            camera.orthographicSize = wrist ? .211f : .475f;
            MainMenuFlowTests.SaveFrame(camera,hint,name);
        }
        finally
        {
            camera.transform.position = position;
            camera.orthographicSize = size;
        }
    }

    void HandFrame(Transform palm, Vector3 offset, string name, bool wrist = false)
    {
        if (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("BORIS_EVIDENCE"))) return;
        var view = camera.transform;
        var saved = new Pose(view.position,view.rotation);
        // Isolate only the two supplementary socket details. Gameplay camera
        // captures retain the full scene and the real inspection wiring.
        var excluded = System.Array.Empty<Renderer>();
        if (wrist)
        {
            var arm = palm.parent;
            var forearm = arm.Find("Forearm");
            var fork = arm.Find("Wrist fork");
            excluded = stand.GetComponentsInChildren<Renderer>().Where(r=>!r.forceRenderingOff &&
                !r.transform.IsChildOf(forearm) && !r.transform.IsChildOf(fork) &&
                !r.transform.IsChildOf(palm)).ToArray();
        }
        float near = camera.nearClipPlane, far = camera.farClipPlane;
        float size = camera.orthographicSize;
        try
        {
            foreach (var r in excluded) r.forceRenderingOff = true;
            var centre = wrist ? Vector3.Lerp(palm.Find("Socket").position,palm.position,.39f) :
                palm.TransformPoint(-.026f,-.016f,-.024f);
            var direction = palm.TransformDirection(offset.normalized);
            bool dorsal = offset==Vector3.up;
            if (dorsal) centre = palm.TransformPoint(0,0,.008f);
            view.SetPositionAndRotation(centre+direction*4,Quaternion.LookRotation(-direction,dorsal ? -palm.forward : palm.up));
            // Keep the back of the set out of a reverse inspection view.
            if (!wrist)
            {
                camera.nearClipPlane = 3.79f;
                camera.farClipPlane = 4.26f;
            }
            camera.orthographicSize = dorsal ? .221f : wrist ? .192f : .154f;
            MainMenuFlowTests.SaveFrame(camera,hint,name);
        }
        finally
        {
            foreach (var r in excluded) r.forceRenderingOff = false;
            view.SetPositionAndRotation(saved.position,saved.rotation);
            camera.nearClipPlane = near;
            camera.farClipPlane = far;
            camera.orthographicSize = size;
        }
    }

    // Same camera and pose as the stand. Isolate the right arm for a comparison
    // with the concept sheet without rotating or reparenting any mechanical part.
    void RightArmFrame(Transform limb)
    {
        if (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("BORIS_EVIDENCE"))) return;
        var view = camera.transform;
        var saved = new Pose(view.position,view.rotation);
        var size = camera.orthographicSize;
        var palm = limb.Find("Grip");
        var elbow = limb.Find("Elbow");
        var shoulder = chest.Find("Right shoulder");
        var roots = new[]{ shoulder,limb.Find("Upper arm"),elbow,limb.Find("Forearm"),limb.Find("Wrist fork"),palm };
        var excluded = stand.GetComponentsInChildren<Renderer>()
            .Where(r=>!r.forceRenderingOff && !roots.Any(t=>r.transform.IsChildOf(t))).ToArray();
        try
        {
            foreach (var r in excluded) r.forceRenderingOff = true;
            var direction = (.46f*elbow.forward-palm.up).normalized;
            var rotation = Quaternion.LookRotation(direction,Vector3.Cross(direction,limb.Find("Forearm").up));
            var toView = Quaternion.Inverse(rotation);
            var box = new Bounds(toView*elbow.position,Vector3.zero);
            foreach (var root in roots)
            foreach (var mesh in root.GetComponentsInChildren<MeshFilter>())
                foreach (var vertex in mesh.sharedMesh.vertices)
                    box.Encapsulate(toView*mesh.transform.TransformPoint(vertex));
            view.SetPositionAndRotation(rotation*box.center-direction*4,rotation);
            camera.orthographicSize = 1.09f*Mathf.Max(box.extents.y,box.extents.x*9/16);
            MainMenuFlowTests.SaveFrame(camera,hint,"right-arm");
        }
        finally
        {
            foreach (var r in excluded) r.forceRenderingOff = false;
            view.SetPositionAndRotation(saved.position,saved.rotation);
            camera.orthographicSize = size;
        }
    }

    static System.Func<Vector3,bool> Interior(Mesh mesh)
    {
        var vertices = mesh.vertices;
        var indices = mesh.triangles;
        // Intersect the vertical through a point with the two skins.
        bool Inside(Vector3 point)
        {
            float low = float.PositiveInfinity, high = float.NegativeInfinity;
            for (int i=0;i<indices.Length;i+=3)
            {
                var a = vertices[indices[i]];
                var u = vertices[indices[i+1]]-a;
                var v = vertices[indices[i+2]]-a;
                var d = point-a;
                float det = u.x*v.z-v.x*u.z;
                if (Mathf.Abs(det)<1e-10f) continue;
                float s = (d.x*v.z-v.x*d.z)/det;
                float t = (u.x*d.z-d.x*u.z)/det;
                if (s<-.00001f || t<-.00001f || s+t>1.00001f) continue;
                float h = a.y+u.y*s+v.y*t;
                low = Mathf.Min(low,h);
                high = Mathf.Max(high,h);
            }
            return point.y>low && point.y<high;
        }
        return Inside;
    }

    [UnityTest]
    public IEnumerator WristInspectionKeepsTheCoversOnAndFollowsTheGrip()
    {
        yield return Tap(keys.cKey);
        float wide = camera.orthographicSize;
        foreach (int sign in new[]{-1,1})
        {
            var arm = stand.Find(sign<0 ? "Left of frame" : "Right of frame");
            var palm = arm.Find("Grip");
            PlayInput.Move(mouse,At(palm));
            yield return null;
            PlayInput.Set(keys.leftShiftKey,true);
            yield return new WaitForSeconds(.32f);
            Assert.That(camera.orthographicSize,Is.LessThan(.34f));
            Assert.That(arm.Find("Forearm").GetComponent<Renderer>().enabled);
            Assert.That(arm.Find("Wrist fork/Wrist cover/Enamel rim").GetComponent<Renderer>().enabled);
            Frame(sign<0 ? "inspect-right" : "inspect-left");
            yield return Tap(keys.spaceKey);
            yield return new WaitForSeconds(.42f);
            var centre = camera.WorldToViewportPoint(palm.position);
            Assert.That(Vector2.Distance((Vector2)centre,new Vector2(.5f,.5f)),Is.LessThan(.01f));
            Frame(sign<0 ? "inspect-right-probe" : "inspect-left-probe");
            PlayInput.Set(keys.leftShiftKey,false);
            yield return new WaitForSeconds(.86f);
            Assert.That(camera.orthographicSize,Is.EqualTo(wide).Within(.001f));
        }
    }

    // A bounding box can touch while the round socket itself floats. Check
    // its two real section outlines in both profiles on each hand.
    [UnityTest]
    public IEnumerator SocketSeatsOnTheFlangeAndEntersThePalm()
    {
        yield return Tap(keys.cKey);
        foreach (bool slim in new[] { false,true })
        {
            yield return Tap(slim ? keys.digit2Key : keys.digit1Key);
            foreach (int sign in new[] {-1,1})
            {
                var limb = stand.Find(sign<0 ? "Left of frame" : "Right of frame");
                var grip = limb.Find("Grip");
                var flange = limb.Find("Wrist fork/Cross/Rocker/Palm flange");
                var wrist = grip.Find("Socket");
                var index = grip.Find("Index");
                var little = grip.Find("Little");
                var across = (index.localPosition+little.localPosition)*.5f;
                Assert.That(wrist.localPosition.z,Is.GreaterThan(grip.Find("Palm").GetComponent<Renderer>().localBounds.max.z));
                Assert.That(Mathf.Abs(across.x-wrist.localPosition.x),Is.LessThan(.008f));
                Assert.That(Vector3.Dot(-grip.forward,wrist.right*sign),Is.GreaterThan(.9999f));
                Assert.That((grip.Find("Opposition").localPosition.x-index.localPosition.x)*sign,Is.LessThan(0));
                var socket = grip.GetComponentsInChildren<MeshFilter>().Single(m=>m.name=="Cuff");
                var mesh = grip.Find("Palm").GetComponent<MeshFilter>().sharedMesh;
                var insidePalm = Interior(mesh);
                var insideSocket = Interior(socket.sharedMesh);
                var bounds = socket.sharedMesh.bounds;
                int seated = 0, buried = 0;
                foreach (var vertex in socket.sharedMesh.vertices)
                {
                    var world = socket.transform.TransformPoint(vertex);
                    var end = (vertex.x-bounds.center.x)*sign;
                    if (end<=-bounds.extents.x+.00001f)
                    {
                        var offset = world-flange.position;
                        Assert.That(Vector3.Dot(offset,flange.up),Is.EqualTo(.002f).Within(.0001f));
                        Assert.That(Vector3.ProjectOnPlane(offset,flange.up).magnitude,
                            Is.EqualTo(.022f).Within(.0001f));
                        seated++;
                    }
                    if (end>=bounds.extents.x-.00001f)
                    {
                        Assert.That(insidePalm(grip.InverseTransformPoint(world)),Is.True,"Exposed socket end");
                        buried++;
                    }
                }
                Assert.That(Mathf.Min(seated,buried),Is.GreaterThan(12));
                // The last span is rigid in the palm. Sample the outside of
                // each conductor along the whole run, including the housing seam.
                foreach (string name in new[] {"Arm harness","Feedback","Grip command"})
                {
                    var wire = Trace(name,sign);
                    var from = wire.GetPosition(wire.positionCount-2);
                    for (int i=0;i<=20;i++)
                    {
                        var centre = Vector3.Lerp(from,EndOf(wire),i/20f);
                        foreach (var radial in new[] {grip.up,grip.forward,grip.right})
                        foreach (int side in new[] {-1,1})
                        {
                            var p = centre+radial*(side*wire.widthMultiplier*.5f);
                            Assert.That(insidePalm(grip.InverseTransformPoint(p)) ||
                                insideSocket(socket.transform.InverseTransformPoint(p)),Is.True,name+" outside socket");
                        }
                    }
                }
                if (slim && sign<0) RightArmFrame(limb);
                if (slim)
                    HandFrame(grip,Vector3.up,sign<0 ? "right-dorsal" : "left-dorsal",true);
                if (sign>0)
                {
                    ArmFrame(limb,slim ? "fit-slim" : "fit-wide",true);
                    if (slim)
                    {
                        HandFrame(grip,new(.08f,1,-.42f),"fit-back",true);
                        HandFrame(grip,new(-.42f,.36f,-1),"fit-side",true);
                    }
                }
            }
        }
    }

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
            Transform prior = null;
            foreach (var name in new[] {"Index","Middle finger","Ring","Little"})
            {
                var digit = palm.Find(name);
                Assert.That(digit.GetComponentsInChildren<Renderer>().Count(r=>r.name=="Phalanx"),Is.EqualTo(3));
                Assert.That(digit.Find("Phalanx").localScale.x,Is.EqualTo(slim ? .022f : .024f));
                if (prior) Assert.That(Mathf.Abs(digit.localPosition.x-prior.localPosition.x),
                    Is.EqualTo(.026f).Within(.00001f));
                prior = digit;
            }
            Assert.That(palm.Find("Opposition/Thumb/Distal/Heel"),Is.Not.Null);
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
        var contact = palm.Find("Index/Middle/Distal/Tip").position-panel.position;
        yield return Tap(keys.digit1Key);
        Check(false);
        Assert.That((palm.Find("Index/Middle/Distal/Tip").position-panel.position-contact).magnitude,Is.LessThan(.0001f));
        yield return Tap(keys.rKey);
        Check(false);
        yield return PlayInput.Click(stand.Find("Bench controls/2  Кисть Б").position);
        Check(true);
    }

    // Check the actual imported primitive heights. A gap between two consecutive
    // seats can pass every collision test while leaving a limb floating.
    [UnityTest]
    public IEnumerator SleevesMeetTheirSupportsAndAllFourPadsCarryTheEdge()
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
            Meets("Forearm","Forearm/Fitting/Ferrule");
            Meets("Forearm/Fitting/Ferrule","Wrist fork/Rotary seat");
            Meets("Wrist fork/Fork base","Wrist fork/Fork ear");
            Meets("Wrist fork/Fork ear","Wrist fork/Fork bearing");
            Meets("Wrist fork/Cross/Wrist eye","Wrist fork/Cross/Cross pin");
            Meets("Wrist fork/Cross/Cross pin","Wrist fork/Cross/Rocker/Heel ear");
            Meets("Wrist fork/Cross/Rocker/Heel ear","Wrist fork/Cross/Rocker/Output journal");
            Meets("Wrist fork/Cross/Rocker/Palm flange","Grip/Open bridge/Cuff");
            Meets("Grip/Open bridge/Cuff","Grip/Palm");
            Meets("Grip/Knuckle seat","Grip/Knuckle");
            Meets("Grip/Palm","Grip/Thumb bearing");
            Meets("Grip/Thumb bearing","Grip/Opposition/Thumb saddle");
            Meets("Grip/Opposition/Thumb saddle","Grip/Opposition/Thumb bracket");
            Meets("Grip/Opposition/Thumb bracket","Grip/Opposition/Thumb/Thumb axle");
            Meets("Grip/Opposition/Thumb/Thumb base","Grip/Opposition/Thumb/Distal/Thumb axle");
            foreach (var digit in new[] {"Grip/Index/","Grip/Middle finger/","Grip/Ring/","Grip/Little/"})
            {
                Meets(digit+"Phalanx",digit+"Middle/Joint");
                Meets(digit+"Middle/Phalanx",digit+"Middle/Distal/Joint");
                Meets(digit+"Middle/Distal/Phalanx",digit+"Middle/Distal/Tip");
            }

            var panel = limb.Find("Panel");
            yield return Hold(true,At(panel));
            PlayInput.Move(mouse,At(panel)-Vector2.right*(sign*.24f*camera.pixelHeight/camera.orthographicSize));
            yield return Hold(false);
            yield return new WaitUntil(()=>chest.position.x*sign > .075f,System.TimeSpan.FromSeconds(12),
                ()=>Assert.Fail("Did not complete the step"));
            var enamel = panel.Find("Enamel").GetComponent<Renderer>().bounds;
            var tips = limb.Find("Grip").GetComponentsInChildren<Renderer>().Where(r=>r.name=="Tip").ToArray();
            Assert.That(tips.Length,Is.EqualTo(4));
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
            sphere = Name == "Ankle pivot";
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

        public float Gap(Envelope other, float cutoff = float.PositiveInfinity)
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
                // A separating axis beyond the current minimum cannot reduce it.
                if (gap>=cutoff) return gap;
            }
            for (int i=0;i<3;i++)
            {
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
        readonly Transform ferrule, socket, rocker, cuffMount;
        readonly Vector3 seat, cuffSeat;
        readonly Envelope[] joint, cuffs, baseRing, outlet;
        public float wristGap = 10, maxBend, minBend = 180;
        readonly Envelope[] thigh, shin, boot, torso, rail;
        readonly Envelope[] upper, fore, mount, gripParts, stop, rim, digits, bridge, thumb;
        public float hip = 10, knee = 10, ankle = 10, shell = 10, links = 10, disk = 10, hand = 10, brass = 10, lip = 10;

        static Envelope[] Parts(Transform root) =>
            root.GetComponentsInChildren<Renderer>().Select(r=>new Envelope(r)).ToArray();

        public ArmSweep(Transform arm,Transform bearing)
        {
            shoulder = bearing;
            torso = Parts(shoulder.parent.Find("Shell"))
                .Concat(Parts(shoulder.parent.Find("Service door/Enamel"))).ToArray();
            thigh = Parts(arm.Find("Leg/Thigh")).Concat(Parts(arm.Find("Leg/Lid mount"))).ToArray();
            shin = Parts(arm.Find("Strut/Shin")).Concat(Parts(arm.Find("Strut/Lid mount"))).ToArray();
            boot = Parts(arm.Find("Foot/Boot"));
            rail = Parts(arm.Find("Rail"));
            elbow = arm.Find("Elbow");
            tip = arm.Find("Wrist fork");
            ferrule = arm.Find("Forearm/Fitting/Ferrule");
            socket = arm.Find("Grip/Socket");
            rocker = tip.Find("Cross/Rocker");
            seat = socket.localPosition;
            var spindle = tip.Find("Wrist pin");
            float pinRadius = spindle.GetComponent<Renderer>().localBounds.extents.x*spindle.localScale.x;
            var bearings = tip.GetComponentsInChildren<MeshFilter>()
                .Where(m=>m.name is "Fork bearing" or "Wrist eye" or "Thrust washer" or "Pin seat").ToArray();
            Assert.That(bearings.Length,Is.EqualTo(7));
            foreach (var bore in bearings)
            {
                var offset = tip.InverseTransformPoint(bore.transform.position);
                Assert.That(new Vector2(offset.x,offset.y).magnitude,Is.LessThan(.0001f));
                float radius = bore.sharedMesh.vertices.Min(v=>new Vector2(v.x,v.y).magnitude)*bore.transform.localScale.x;
                Assert.That(radius-pinRadius,Is.InRange(.0002f,.001f),bore.name);
            }
            // At any angle the floating cover must fit inside the opening
            // between the fork and shroud, allowing 2 mm radial clearance.
            foreach (var mesh in elbow.GetComponentsInChildren<MeshFilter>())
            foreach (var v in mesh.sharedMesh.vertices)
            {
                var p = elbow.InverseTransformPoint(mesh.transform.TransformPoint(v));
                Assert.That(new Vector2(p.x,p.y).magnitude,Is.LessThan(.072f),mesh.name);
            }
            upper = Parts(arm.Find("Upper arm"));
            fore = Parts(arm.Find("Forearm"));
            mount = Parts(shoulder);
            gripParts = Parts(arm.Find("Grip"));
            joint = Parts(tip);
            baseRing = joint.Where(e=>e.Name is "Rotary seat" or "Fork base").ToArray();
            outlet = joint.Where(e=>e.Name is "Output journal" or "Palm flange").ToArray();
            cuffMount = socket.parent.GetComponentsInChildren<Renderer>().First(r=>r.name=="Cuff").transform.parent;
            cuffSeat = cuffMount.localPosition;
            cuffs = gripParts.Where(e=>e.Name=="Cuff").ToArray();
            Assert.That(cuffs.Length,Is.EqualTo(1));
            var casting = gripParts.Single(e=>e.Name=="Palm");
            casting.Read();
            var flange = outlet.Single(e=>e.Name=="Palm flange");
            flange.Read();
            foreach (var cuff in cuffs)
            {
                cuff.Read();
                Assert.That(cuff.Gap(flange),Is.EqualTo(0).Within(.0001f));
                Assert.That(cuff.Gap(casting),Is.LessThan(.0001f));
            }
            stop = Parts(arm.Find("Stop"));
            rim = Parts(arm.Find("Panel/Lip"));
            digits = gripParts.Where(p=>p.Name is "Phalanx" or "Tip" or "Knuckle" or
                "Knuckle core" or "Joint" or "Joint core").ToArray();
            bridge = gripParts.Except(digits).ToArray();
            thumb = gripParts.Where(p=>p.Name.StartsWith("Thumb") || p.Name=="Heel").ToArray();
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
                float distance = x.Gap(y,smallest);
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
            UpdateBounds(joint);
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
            Check(fore,gripParts,t);
            Check(joint,stop,t,.01f);
            Check(joint,rail,t,.01f);
            Check(joint,torso,t);
            Check(joint,rim,t,.005f);
            Check(joint,digits,t);
            Check(joint,thumb,t);
            Check(cuffs,thumb,t);
            Check(joint,upper,t,.002f);
            Check(joint,thigh,t);
            // The mating pin and bores intentionally overlap in projection.
            // Check the two rigid flanges against each other and both end faces.
            wristGap = Mathf.Min(wristGap,Check(baseRing,outlet,t,.002f));
            float bend = Vector3.Angle(tip.up,rocker.up);
            maxBend = Mathf.Max(bend,maxBend);
            minBend = Mathf.Min(bend,minBend);
            if (bend>65 || Vector3.Distance(tip.position,socket.position)>.0001f ||
                Vector3.Distance(tip.position,rocker.position)>.0001f ||
                Vector3.Distance(tip.forward,rocker.parent.forward)>.0001f ||
                Vector3.Distance(rocker.right,rocker.parent.right)>.0001f ||
                Vector3.Distance(rocker.right,socket.up)>.0001f ||
                Vector3.Distance(tip.up,ferrule.up)>.0001f ||
                Vector3.Distance(rocker.up,Mathf.Sign(shoulder.localPosition.x)*socket.right)>.0001f ||
                Vector3.Distance(tip.position-tip.up*.052f,ferrule.position+ferrule.up*.0075f)>.0001f ||
                Vector3.Distance(rocker.position+rocker.up*.036f,cuffMount.position)>.0001f ||
                socket.localPosition!=seat || cuffMount.localPosition!=cuffSeat || cuffMount.localScale!=Vector3.one)
                Assert.Fail($"Unseated wrist or excessive bend {bend:F2} at {t:F4}s");
            Check(digits,bridge,t);
            brass = Mathf.Min(brass,Check(gripParts,stop,t,.01f));
            lip = Mathf.Min(lip,Check(fore,rim,t,.005f));
            Check(upper,rim,t,.005f);
            Check(gripParts,rim,t); // the thumb and palm may touch
        }
    }

    [UnityTest]
    public IEnumerator BothElbowsClearAtBothExtremesOfIdleMotion()
    {
        var life = stand.GetComponent<BorisLife>();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var direction = typeof(BorisLife).GetField("side",flags);
        var feed = typeof(BorisLife).GetField("feed",flags);
        var clock = typeof(BorisLife).GetField("sway",flags);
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
                    if (sign<0 && slim && idle>1 && i<=256 && i%8==0)
                        ArmFrame(stand.Find("Left of frame"),$"reach-{i/8:D2}");
                    if (sign>0 && slim && idle>1)
                    {
                        if (i==106) HandFrame(stand.Find("Right of frame/Grip"),new(.9f,.15f,-.55f),"hand-open");
                        if (i==260) HandFrame(stand.Find("Right of frame/Grip"),new(.5f,.55f,-1),"hand-contact");
                        if (i==121) ArmFrame(stand.Find("Right of frame"),"wrist-bent",true);
                        if (i==260) ArmFrame(stand.Find("Right of frame"),"wrist-loaded",true);
                    }
                }
            }

            foreach (var arm in new[]{left,right})
                Debug.Log($"Clearance mm side={sign} slim={slim} left={arm==left} " +
                    $"links={1000*arm.links:F2} shoulder={1000*arm.disk:F2} flanges={1000*arm.wristGap:F2} bendDeg={arm.minBend:F2}..{arm.maxBend:F2} " +
                    $"grip={1000*arm.hand:F2} stop={1000*arm.brass:F2} rim={1000*arm.lip:F2} " +
                    $"hip={1000*arm.hip:F2} knee={1000*arm.knee:F2} ankle={1000*arm.ankle:F2} shell={1000*arm.shell:F2}");
        }
    }
}
#endif
