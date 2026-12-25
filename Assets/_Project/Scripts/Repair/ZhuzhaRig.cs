using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BORis
{
    /// <summary>Reversible poses for the private instance of ZhuzhaFit. Front is -Z, robot left is +X.</summary>
    public sealed partial class ZhuzhaRig : IDisposable
    {
        // The FBX contains flat, independent parts. Keep the hierarchy intact for picking.
        sealed class Part
        {
            public readonly Transform node;
            public readonly Vector3 origin;
            public readonly Quaternion rotation;

            public Part(Transform node)
            {
                this.node = node;
                origin = node.localPosition;
                rotation = node.localRotation;
            }

            public void Move(Vector3 offset) => node.localPosition = origin + offset;
            public void Turn(float degrees) => node.localRotation = Quaternion.Euler(0, degrees, 0) * rotation;
            public void Tilt(float degrees) => node.localRotation = Quaternion.Euler(degrees, 0, 0) * rotation;
            public void Swing(Vector3 pivot, Quaternion q) =>
                node.SetLocalPositionAndRotation(pivot + q * (origin - pivot), q * rotation);
        }

        readonly Dictionary<string, Part> parts = new();
        readonly Shape[] belts = new Shape[2];
        readonly float[] deflection = new float[2];

        internal void PressBelt(int side, float dt)
        {
            for (int i=0;i<2;i++)
            {
                float pressure = Mathf.MoveTowards(deflection[i],side == (i==0 ? 1 : -1) ? 1 : 0,dt*9);
                if (pressure == deflection[i]) continue;
                deflection[i] = pressure;
                var shape = belts[i] ??= new Shape(parts[i==0 ? "BeltL" : "BeltR"],belt:true);
                float sign = i == 0 ? 1 : -1;
                parts[i==0 ? "TensionerL" : "TensionerR"].Move(Vector3.right * (-sign*.004f*pressure));
                for (int j=0;j<shape.rest.Length;j++)
                {
                    var point = shape.rest[j];
                    // The two pulley contacts stay fixed. Press the exposed span between them.
                    float bend = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.02f,.13f,point.z))
                               * Mathf.SmoothStep(0,1,Mathf.InverseLerp(.142f,.13f,point.z));
                    float outside = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.019f,.03f,point.x*sign));
                    point.x -= sign * .004f * bend * pressure * outside;
                    point.y += .006f * bend * pressure;
                    shape.Set(j,point);
                }
                shape.Upload();
            }
        }

        internal void Grip(float amount) => parts["Handle"].Tilt(42 * amount);

        readonly Shape eyeL, eyeR, line;
        Shape touchedBrush;
        Part touchedDisc;
        readonly List<(int vertex, float weight)> flex = new();
        Vector3 inward;
        readonly float[] wirePosition;
        Vector3 expression;
        float left, right, unwound, cap, bolt, disc;
        float parkedCap, parkedBolt, parkedDisc;

        public Transform Root { get; }
        public Transform Node(string name) => parts[name].node;

        public ZhuzhaRig(Transform root)
        {
            Root = root;
            foreach (var mesh in root.GetComponentsInChildren<MeshFilter>(true))
                parts.Add(mesh.name, new Part(mesh.transform));
            try
            {
                eyeL = new Shape(parts["EyeL"]);
                eyeR = new Shape(parts["EyeR"]);
                line = new Shape(parts["LineL"]);

                // unwrap_line in build_zhuzha.py maps 96 wound segments + 6 loose ones
                // onto [0.02, 0.98]. UVs survive FBX vertex welding and reordering.
                var uv = line.mesh.uv;
                wirePosition = new float[line.rest.Length];
                for (int i = 0; i < wirePosition.Length; ++i)
                    wirePosition[i] = uv[i].y < .2f ? (uv[i].x < .1f ? 0 : 1)
                        : Mathf.Clamp01(Mathf.Round((uv[i].x - .02f) * 102 / .96f) / 96);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        static float Step(float value, float from, float to) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, value));

        // Dimensions and joint order follow service_poses.py. Each slider can
        // return to an earlier position without accumulating displacement.
        public void Pose(float brush, float belt, float hood, float drawer, float roller, bool inverted)
        {
            screws = discs = null;
            float stage = 3 * brush;
            cap = Step(stage, .4f, 1);
            bolt = Step(stage, 1, 1.55f);
            disc = Step(stage, 2.5f, 3);
            parts["CapL"].Move(Vector3.down * (.096f * Step(stage, 0, .4f)) +
                               new Vector3(-.104f, -.087f, -.074f) * cap);
            parts["BoltL"].Move(Vector3.down * (.044f * bolt + .168f * Step(stage, 1.55f, 2)));
            parts["BrushL"].Move(Vector3.down * (.106f * Step(stage, 2, 2.5f)) + Vector3.right * (.193f * disc));
            Drive();

            Belt(parts["CoverL"], parts["TensionerL"], belt, 1);
            Belt(parts["CoverR"], parts["TensionerR"], belt, -1);

            OpenHood(hood);
            PullDrawer(Mathf.Max(drawer, Step(roller, 0, .45f)), inverted);
            float unscrew = Step(roller, .15f, .5f);
            Vector3 cassette = Vector3.down * (.158f * Step(roller, .5f, 1));
            parts["RollerCaddy"].Move(cassette);
            parts["Roller"].Move(cassette);
            Vector3 rollerScrews = cassette + Vector3.down * (.047f * unscrew);
            parts["RollerBoltL"].Move(rollerScrews);
            parts["RollerBoltR"].Move(rollerScrews);
            parts["RollerBoltL"].Turn(-540 * unscrew);
            parts["RollerBoltR"].Turn(-540 * unscrew);
        }

        static void Belt(Part cover, Part tensioner, float progress, float side)
        {
            float lift = Step(progress, 0, .4f), slide = Step(progress, .4f, 1);
            cover.Move(new Vector3(side * .105f * slide, -.041f * lift - .027f * slide, 0));
            tensioner.Move(Vector3.right * (side * .0045f * Step(progress, .6f, 1)));
        }

        Transform screws, discs;
        float leftStage, rightStage;

        internal void Service(Transform screwTray, Transform brushTray, float leftStep, float rightStep,
                              bool inverted, float leftBelt, float rightBelt)
        {
            screws = screwTray;
            discs = brushTray;
            leftStage = leftStep;
            rightStage = rightStep;
            ServiceLid(parts["CoverL"],leftBelt,1);
            ServiceLid(parts["CoverR"],rightBelt,-1);
            PullDrawer(0, inverted);
            Drive();
        }

        static void ServiceLid(Part cover,float t,float sign)
        {
            // Keep the inspection window captive on its outer edge.
            var hinge = cover.origin + new Vector3(sign*.035f,0,0);
            cover.Swing(hinge,Quaternion.AngleAxis(128 * t * sign,Vector3.forward));
        }

        internal void PullDrawer(float drawer, bool inverted)
        {
            float release = Step(drawer, 0, .15f);
            Vector3 travel = Vector3.forward * (.27f * Step(drawer, .15f, 1));
            parts["Drawer"].Move(travel);
            parts["SandPile"].Move(travel);
            parts["DrawerLatch"].Move(travel + Vector3.down * (.004f * release));
            parts["InletFlap"].Move(travel);
            parts["InletFlap"].Tilt(90 * (inverted ? 1 : release));
            parts["OutletFront"].Move(travel + Vector3.back * (inverted ? .146f : 0));
            parts["OutletRear"].Move(travel + Vector3.back * (inverted ? .073f : 0));
        }

        void OpenHood(float hood)
        {
            var latch = Quaternion.Euler(0, 0, -96 * Step(hood, 0, .1f));
            parts["LatchL"].Swing(parts["LatchL"].origin, latch);
            parts["LatchR"].Swing(parts["LatchR"].origin, Quaternion.Inverse(latch));
            var pivot = parts["Hood"].origin;
            var swing = Quaternion.Euler(102 * Step(hood, .1f, .46f), 0, 0);
            parts["Hood"].Swing(pivot, swing);
            parts["Handle"].Swing(pivot, swing);
            parts["Knuckle"].Swing(pivot, swing);
            parts["Plug"].Move(Vector3.up * (.042f * Step(hood, .46f, .52f)) +
                               new Vector3(.15f, .064f, .01f) * Step(hood, .52f, .61f));
            Vector3 fan = Vector3.up * (.128f * Step(hood, .61f, .75f));
            parts["Fan"].Move(fan);
            parts["Impeller"].Move(fan);
            float tabs = 90 * Step(hood, .75f, .85f);
            parts["TabL"].Turn(tabs);
            parts["TabR"].Turn(-tabs);
            parts["Filter"].Move(Vector3.up * (.138f * Step(hood, .85f, 1)));
        }

        // Absolute angles, in degrees. Turning a brush by hand does not engage
        // the two independent motors for the transverse roller and suction fan.
        public void Spin(float leftDegrees, float rightDegrees)
        {
            left = leftDegrees;
            right = rightDegrees;
            Drive();
        }

        public void Run(float rollerDegrees, float fanDegrees)
        {
            parts["Roller"].Tilt(-rollerDegrees);
            parts["Impeller"].Turn(fanDegrees);
        }

        public void Roll(float localZ)
        {
            float degrees = localZ * Mathf.Rad2Deg;
            parts["WheelL"].Tilt(degrees / .14f);
            parts["WheelR"].Tilt(degrees / .14f);
            parts["CasterWheel"].Tilt(degrees / .021f);
        }

        // Only the fibres below the metal backing can bend. Cache a small
        // patch in disc space so the held bunch follows the hub as it turns.
        public void Touch(string name, Vector3 worldPoint)
        {
            Bend(0, 0);
            var part = parts[name];
            var hit = part.rotation * Vector3.Scale(part.node.localScale, part.node.InverseTransformPoint(worldPoint));
            hit.y = 0;
            if (hit.magnitude < .071f) return;
            if (part != touchedDisc)
            {
                touchedBrush?.Dispose();
                touchedDisc = part;
                touchedBrush = new Shape(part);
            }
            inward = -hit.normalized;
            for (int i = 0; i < touchedBrush.rest.Length; i++)
            {
                var p = touchedBrush.rest[i];
                float tip = Mathf.Clamp01((-p.y-.012f)/.052f);
                if (tip <= 0 || p.x*p.x+p.z*p.z < .065f*.065f) continue;
                p.y = 0;
                float span = (p.normalized + inward).sqrMagnitude / .23f;
                if (span < 1) flex.Add((i,tip*tip*(1-span)*(1-span)));
            }
        }

        public void Bend(float pressure, float stroke)
        {
            if (flex.Count == 0) return;
            var push = (inward*.007f + Vector3.up*.004f)*pressure
                     + Vector3.Cross(inward,Vector3.up)*(.017f*stroke);
            foreach (var (index, weight) in flex)
                touchedBrush.Set(index, touchedBrush.rest[index] + push*weight);
            touchedBrush.Upload(false);
            if (pressure == 0 && stroke == 0) flex.Clear();
        }

        void Drive()
        {
            const float ratio = 28f / 9.3f;
            float shaft = left - 1080 * unwound;
            parts["SpindleL"].Turn(shaft);
            parts["LineL"].Turn(shaft);
            parts["MotorL"].Turn(shaft * ratio);
            parts["SpindleR"].Turn(right);
            parts["MotorR"].Turn(right * ratio);
            if (screws)
            {
                // Loose parts are posed by the hand, mat or fastener tray.
                void Mounted(string name, float angle)
                {
                    parts[name].Move(Vector3.zero);
                    parts[name].Turn(angle);
                }
                if (leftStage < 1) Mounted("CapL",shaft);
                if (rightStage < 1) Mounted("CapR",right);
                if (leftStage < 3) Mounted("BrushL",shaft);
                if (rightStage < 3) Mounted("BrushR",right);
                return;
            }
            parts["BrushR"].Turn(right);

            // Leave removed items at their release angle. On the way back align
            // the keyway before the disc reaches the shaft.
            if (cap == 0) parkedCap = shaft;
            if (bolt == 0) parkedBolt = shaft;
            if (disc == 0) parkedDisc = shaft;
            parts["CapL"].Turn(Mathf.LerpAngle(shaft, parkedCap, cap));
            parts["BoltL"].Turn(Mathf.LerpAngle(shaft, parkedBolt, bolt) + 720 * bolt);
            parts["BrushL"].Turn(Mathf.LerpAngle(shaft, parkedDisc, disc));
        }

        const float WireLength = 6 * Mathf.PI * .0162f;
        internal const float LineReach = WireLength * .89f;
        internal Vector3 LineLead => Root.TransformPoint(parts["LineL"].origin +
            Quaternion.Euler(0,left,0)*new Vector3(-.012f,-.0063f,.026f));

        internal Quaternion DiscRotation(bool lhs)
        {
            var p = parts[lhs ? "BrushL" : "BrushR"];
            return p.node.rotation * Quaternion.Inverse(p.rotation);
        }
        static readonly Vector3 Draw = new Vector3(.81f, -.46f, .36f) * WireLength + Vector3.up * .0078f;

        Vector3 wireDraw = Draw;
        // Same loose end and pull direction as the last ring of the line mesh.
        public Vector3 LineTip => Root.TransformPoint(parts["LineL"].origin +
            Quaternion.Euler(0, left, 0) * (new Vector3(-.012f, -.0063f, .026f) + wireDraw * unwound));

        public void SetLine(float removed, Vector3? towards = null)
        {
            removed = Mathf.Clamp01(removed);
            if (removed == unwound) return;
            if (removed == 0) wireDraw = Draw;
            else if (towards.HasValue)
            {
                // Steer the slack away from the seal in the plane of the disc. Lift it
                // clear of the housing as the tweezers draw it through the last turn.
                Vector3 direction = Quaternion.Euler(0, -left, 0) * Root.InverseTransformDirection(towards.Value);
                direction.y = 0;
                if (direction.sqrMagnitude > 1e-7f)
                    wireDraw = direction.normalized * (WireLength * .89f) + Vector3.down * (WireLength * .45f);
            }
            unwound = removed;
            Drive();
            parts["LineL"].node.gameObject.SetActive(removed < 1);
            if (removed == 1) return;

            // The free end stays on the same side as the shaft turns beneath it.
            // Keep only the length between the shaft and the tweezers in view.
            Vector3 pull = Quaternion.Euler(0, 1080 * removed, 0) * wireDraw;
            // Draw the freed turns past the edge of the close-up instead of
            // shortening the line as it comes off. Three turns of radius 16.2 mm.
            for (int i = 0; i < wirePosition.Length; ++i)
            {
                float free = Mathf.Max(0, wirePosition[i] - (1 - removed));
                Vector3 p = line.rest[i];
                if (free > 0)
                    p = Quaternion.Euler(0, 1080 * free, 0) * p +
                        pull * free;
                line.Set(i, p);
            }
            line.Upload();
        }

        public void SetEyes(float blink, float lookDown, float smile)
        {
            var next = new Vector3(Mathf.Clamp01(blink), Mathf.Clamp01(lookDown), Mathf.Clamp01(smile));
            if (expression == next) return;
            expression = next;
            Pupil(eyeL);
            Pupil(eyeR);
        }

        // The Blender shape keys are not exported in the rigid FBX. Bend the
        // pupils over the glass using the same parabolic smile in metres.
        void Pupil(Shape eye)
        {
            float blink = expression.x, down = expression.y, smile = expression.z;
            float curve = 3.2f * Mathf.Max(smile, Mathf.Max(blink, down));
            for (int i = 0; i < eye.rest.Length; i++)
            {
                Vector3 p = eye.rest[i];
                p.x *= 1 + .36f * smile;
                p.y = Mathf.Lerp(p.y * (1 - .43f * down) - .025f * down,
                                 .215f * p.y + .01f - 32 * p.x * p.x, smile) * (1 - .86f * blink);
                p.z += curve * (p.x * p.x + p.y * p.y);
                eye.Set(i, p);
            }
            eye.Upload();
        }

        // Work on private copies, even if several previews use the same imported asset.
        sealed class Shape : IDisposable
        {
            public readonly Mesh mesh;
            public readonly Vector3[] rest;
            readonly Vector3[] vertices;
            readonly Matrix4x4 toMesh;
            readonly MeshFilter filter;
            readonly Mesh original;

            public Shape(Part part, bool belt = false)
            {
                var node = part.node;
                filter = node.GetComponent<MeshFilter>();
                original = filter.sharedMesh;
                mesh = Object.Instantiate(original);
                if (belt) SplitBeltSpans(mesh, node);
                rest = mesh.vertices;
                vertices = new Vector3[rest.Length];
                Array.Copy(rest, vertices, rest.Length);
                var toRobot = Matrix4x4.TRS(Vector3.zero, part.rotation, node.localScale);
                toMesh = toRobot.inverse;
                for (int i = 0; i < rest.Length; ++i) rest[i] = toRobot.MultiplyVector(rest[i]);
                mesh.hideFlags = HideFlags.HideAndDontSave;
                mesh.MarkDynamic();
                filter.sharedMesh = mesh;
            }

            // The imported rubber loop has one long quad between the pulley arcs.
            // Split just those faces on the instance so a finger can deflect the
            // straight span through the service window without moving the pulleys.
            static void SplitBeltSpans(Mesh mesh, Transform node)
            {
                var points = new List<Vector3>(mesh.vertices);
                var tri = mesh.triangles;
                var split = new List<int>(tri.Length * 2);
                bool Long(int i, int j) => node.TransformVector(points[i]-points[j]).sqrMagnitude > .08f*.08f;
                void Face(int a,int b,int c) { split.Add(a); split.Add(b); split.Add(c); }
                for (int k=0;k<tri.Length;k+=3)
                {
                    int a=tri[k], b=tri[k+1], c=tri[k+2];
                    if (Long(b,c) && Long(b,a)) (a,b,c)=(b,c,a);
                    else if (Long(c,a) && Long(c,b)) (a,b,c)=(c,a,b);
                    if (!Long(a,b) || !Long(a,c)) { Face(a,b,c); continue; }
                    int p=a,q=a;
                    const int steps=24;
                    for (int j=1;j<=steps;j++)
                    {
                        int r=b,s=c;
                        if (j!=steps)
                        {
                            r=points.Count;
                            s=r+1;
                            points.Add(Vector3.Lerp(points[a],points[b],(float)j/steps));
                            points.Add(Vector3.Lerp(points[a],points[c],(float)j/steps));
                        }
                        Face(p,r,s);
                        if (p!=q) Face(p,s,q);
                        p=r; q=s;
                    }
                }
                mesh.Clear(false);
                mesh.SetVertices(points);
                mesh.SetTriangles(split,0);
            }

            public void Set(int index, Vector3 point) => vertices[index] = toMesh.MultiplyVector(point);

            public void Upload(bool normals = true)
            {
                mesh.vertices = vertices;
                if (normals) mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }

            public void Dispose()
            {
                if (!mesh) return;
                if (filter) filter.sharedMesh = original;
                ZhuzhaDisplay.Release(mesh);
            }
        }

        public void Dispose()
        {
            foreach (var belt in belts) belt?.Dispose();
            eyeL?.Dispose();
            eyeR?.Dispose();
            line?.Dispose();
            touchedBrush?.Dispose();
        }
    }
}
