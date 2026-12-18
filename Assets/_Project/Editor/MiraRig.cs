using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Shared by the fit preview and the editor playtest. Rest positions are in metres, relative to the parent.</summary>
internal sealed class MiraRig : BORis.IMiraBenchRig
{
    const string Model = "Assets/_Project/Art/Models/MiraFit.fbx";
    public static readonly Vector3 BenchLocal = new(0, 1.344f, -.399f);
    public Transform Root { get; }
    readonly Dictionary<string, Transform> nodes;
    readonly Dictionary<string, Vector3> rest = new();
    readonly Dictionary<string, Material> surfaces = new();
    readonly Transform parcel;
    readonly Transform contact;
    readonly Texture2D falloff;
    readonly Transform[] supports = new Transform[4];
    readonly Cable leadL, leadR;

    public Transform Node(string key) => nodes[key];

    public MiraRig(Scene scene)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        if (!source) throw new InvalidOperationException("Не найдена модель " + Model);
        Root = Object.Instantiate(source).transform;
        SceneManager.MoveGameObjectToScene(Root.gameObject, scene);
        nodes = Root.GetComponentsInChildren<MeshRenderer>().ToDictionary(r => r.name, r => r.transform);
        foreach (var node in nodes.Values)
        {
            var renderer = node.GetComponent<Renderer>();
            renderer.sharedMaterials = renderer.sharedMaterials.Select(m => Surface(m.name, m.color)).ToArray();
        }

        // Keep the FBX pivots, with a separate degree of freedom for shoulder lift.
        foreach (var side in new[] { "L", "R" })
        {
            void Attach(string child, string parent) => nodes[child + side].SetParent(nodes[parent + side], true);
            Attach("Cap", "Shoulder");
            Attach("Jumper", "Shoulder");
            Attach("Upper", "Shoulder");
            Attach("Lower", "Upper");
            Attach("Hand", "Lower");
            Attach("Outer", "Hand");
            Attach("Inner", "Hand");
        }
        nodes["Filter"].SetParent(nodes["Cover"], true);
        foreach (var pair in nodes) rest.Add(pair.Key, pair.Value.localPosition);

        leadL = new Cable(nodes["LeadL"], 1);
        leadR = new Cable(nodes["LeadR"], -1);

        // The preview camera has no baked contact shadows for movable meshes.
        falloff = new Texture2D(96, 96, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
        for (int y = 0; y < 96; y++)
        for (int x = 0; x < 96; x++)
        {
            float u = (x - 47.5f) / 47, v = (y - 47.5f) / 47;
            float dark = .68f * Mathf.Pow(Mathf.Clamp01(1-u*u-v*v),2);
            float wheel = Mathf.Exp(-80*Mathf.Pow(Mathf.Abs(u)-.57f,2)-18*v*v);
            falloff.SetPixel(x,y,new Color(.07f,.045f,.03f, dark+.46f*wheel));
        }
        falloff.Apply(false,true);
        var shadow = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
            { hideFlags = HideFlags.HideAndDontSave, renderQueue = 3000 };
        shadow.SetTexture("_BaseMap",falloff);
        shadow.SetFloat("_Surface",1);
        shadow.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        shadow.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        shadow.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        shadow.SetInt("_ZWrite",0);
        shadow.SetShaderPassEnabled("ShadowCaster",false);
        surfaces.Add("Contact",shadow);
        contact = MakePrimitive(PrimitiveType.Quad, "Тень под колёсами");
        contact.GetComponent<Renderer>().sharedMaterial = shadow;
        contact.localPosition = Vector3.up * .004f;
        contact.localRotation = Quaternion.Euler(90,0,0);
        contact.localScale = new Vector3(1.3f,.89f,1);

        parcel = Block("Тестовая коробка", new Vector3(.420f, .300f, .300f), "Card", new Color(.73f,.5f,.31f));
        parcel.localPosition = new Vector3(0,.519f,-.444f);
        var tape = Block("Лента", new Vector3(.057f,.302f,.302f), "Tape", new Color(.88f,.7f,.46f));
        tape.SetParent(parcel, false);
        tape.localScale = new Vector3(.057f/.42f,.302f/.30f,.302f/.30f);
        for (int i = 0; i < 4; i++)
            supports[i] = Block("Опора", Vector3.one, "Support", new Color(.18f,.27f,.26f));
    }

    Material Surface(string id, Color color)
    {
        if (surfaces.TryGetValue(id, out var result)) return result;
        result = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            { name = id, hideFlags = HideFlags.HideAndDontSave, color = color };
        result.SetFloat("_Smoothness", id == "Mira_Glass" ? .70f : .27f);
        if (id == "Mira_Eye")
        {
            result.EnableKeyword("_EMISSION");
            result.SetColor("_EmissionColor", color.linear * 1.45f);
        }
        surfaces.Add(id, result);
        return result;
    }

    Transform Block(string name, Vector3 size, string mat, Color color)
    {
        var block = MakePrimitive(PrimitiveType.Cube, name);
        block.localScale = size;
        block.GetComponent<Renderer>().sharedMaterial = Surface(mat, color);
        return block;
    }

    Transform MakePrimitive(PrimitiveType type, string name)
    {
        var cube = GameObject.CreatePrimitive(type);
        cube.name = name;
        var collider = cube.GetComponent<Collider>();
        collider.enabled = false;
        Release(collider);
        SceneManager.MoveGameObjectToScene(cube, Root.gameObject.scene);
        cube.transform.SetParent(Root, false);
        return cube.transform;
    }

    public void Apply(Vector3 position, Quaternion rotation, float wave, float box, float opening,
                      float module, float shoulder, float cooling = 0)
    {
        Root.SetPositionAndRotation(position, rotation);
        bool onBench = Vector3.Dot(Root.up,Vector3.up) < .9f;
        nodes["Head"].localRotation = Quaternion.Euler(-10*box + 7*wave,
            -13*wave, -7 + 9*wave + 6*box);
        contact.gameObject.SetActive(!onBench);
        parcel.gameObject.SetActive(box >= .999f);
        PoseArm(true, wave, box);
        PoseArm(false, 0, box);
        nodes["CapL"].localPosition = rest["CapL"] + Vector3.right * (.175f * Step(shoulder,.18f,.66f))
            + new Vector3(0,.18f,.24f) * Step(shoulder,.66f,1);
        nodes["CapL"].localRotation = Quaternion.AngleAxis(6 * Step(shoulder,0,.18f),Vector3.right);
        foreach (var support in supports) support.gameObject.SetActive(onBench);
        if (onBench)
        {
            // A pair of shoes under the two back pads and vertical supports down to the mat.
            for (int i = 0; i < 2; i++)
            {
                var shoe = supports[i];
                shoe.localPosition = new Vector3(i == 0 ? -.181f : .181f,.60f,.274f);
                shoe.localScale = new Vector3(.110f,.274f,.04f);
                var post = supports[i+2];
                float height = shoe.position.y - 1.101f;
                post.rotation = Quaternion.identity;
                post.position = shoe.position - Vector3.up * (height * .5f);
                post.localScale = new Vector3(.096f,height,.098f);
            }
        }
        SetLid(Mathf.InverseLerp(.25f, 1, opening));
        MoveBolts(opening);
        SetPlug(true, module / .46f);
        SetPlug(false, 0);
        nodes["ControllerL"].localPosition = rest["ControllerL"] - Vector3.forward * (.265f * Step(module,.46f,1));
        nodes["ControllerR"].localPosition = rest["ControllerR"];
        // Exploded fit view. The filter leaves its guides before clearing the tray rim.
        nodes["Filter"].localPosition = rest["Filter"] + new Vector3(0, .045f * Step(cooling,.09f,.27f)
            + .373f * Step(cooling,.27f,.53f), .116f * Step(cooling,0,.27f));
        nodes["Duct"].localPosition = rest["Duct"] + new Vector3(.275f * Step(cooling,.78f,1),
            0,-.157f * Step(cooling,.53f,.78f));
    }

    static float Step(float x, float start, float end) =>
        Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, x));

    public void SetArms(float left, float right)
    {
        left = Mathf.Clamp01(left);
        right = Mathf.Clamp01(right);
        // Turn towards the rising hand early, then follow it with a slight chin lift.
        float lift = Mathf.Max(left, right);
        float turn = Mathf.Sign(left-right) * Step(Mathf.Abs(left-right), 0, .78f);
        nodes["Head"].localRotation = Quaternion.Euler(7 * lift,
            -13 * turn, -7 * (1 - lift) + 2 * turn);
        PoseArm(true, left, 0);
        PoseArm(false, right, 0);
    }

    void PoseArm(bool left, float wave, float box)
    {
        int sign = left ? 1 : -1;
        var pivot = nodes[left ? "ShoulderL" : "ShoulderR"];
        var arm = nodes[left ? "UpperL" : "UpperR"];
        var forearm = nodes[left ? "LowerL" : "LowerR"];
        var wrist = nodes[left ? "HandL" : "HandR"];
        var lift = Quaternion.AngleAxis(125 * wave,Vector3.right);
        var reach = Quaternion.AngleAxis(sign * (25-7*wave), Vector3.forward);
        var bend = Quaternion.AngleAxis(49*wave, Vector3.right)
                 * Quaternion.AngleAxis(sign*(5-6*wave), Vector3.forward);
        var hand = Quaternion.AngleAxis(177*wave,Vector3.right)
                 * Quaternion.AngleAxis(-sign*13*wave,Vector3.forward);
        var upper = lift * reach;
        var lower = lift * bend;
        if (box > 0)
        {
            // Analytic two-link solution keeps the forearm outboard of the body and wheels.
            var target = new Vector3(sign*.269f,.415f,-.365f);
            var delta = target - pivot.localPosition;
            var axis = delta.normalized;
            float a = rest[forearm.name].magnitude, b = rest[wrist.name].magnitude;
            float along = (a*a - b*b + delta.sqrMagnitude) / (2*delta.magnitude);
            var outwards = Vector3.ProjectOnPlane(new Vector3(sign,-.35f,0), axis).normalized;
            var elbow = along*axis + Mathf.Sqrt(Mathf.Max(0,a*a-along*along))*outwards;
            // Clear the wheel guards before bringing either wrist inwards.
            float raise = Step(box, 0, .53f), close = Step(box, .48f, 1);
            var clear = Quaternion.AngleAxis(raise * 51, Vector3.right);
            upper = Quaternion.Slerp(clear * reach, Quaternion.FromToRotation(Vector3.down, elbow), close);
            lower = Quaternion.Slerp(clear * bend, Quaternion.FromToRotation(Vector3.down,delta-elbow), close);
            hand = Quaternion.Slerp(clear, Quaternion.AngleAxis(-sign*90, Vector3.forward),close);
            lift = Quaternion.Slerp(clear,Quaternion.AngleAxis(Mathf.Atan2(-elbow.z,-elbow.y)*Mathf.Rad2Deg,Vector3.right),close);
        }
        pivot.localRotation = lift;
        arm.localRotation = Quaternion.Inverse(lift) * upper;
        forearm.localRotation = Quaternion.Inverse(upper) * lower;
        wrist.localRotation = Quaternion.Inverse(lower) * hand;
        nodes[left ? "InnerL" : "InnerR"].localRotation = Quaternion.AngleAxis(-sign*(12*wave+72.54f*box), Vector3.forward);
        nodes[left ? "OuterL" : "OuterR"].localRotation = Quaternion.AngleAxis(sign*(12*wave+23.71f*box), Vector3.forward);
    }

    public void SetLid(float travel)
    {
        // The first quarter of the old preview timeline was reserved for the screws.
        float t = Mathf.Lerp(.25f, 1, travel);
        Vector3 bench = Root.position - BenchLocal;
        Vector3 initial = Root.TransformPoint(rest["Cover"]);
        Vector3 raised = initial - Root.forward * (.340f * Step(t,.25f,.49f));
        Vector3 tray = bench + new Vector3(-1.04f,1.154f,.35f);
        Transform lid = nodes["Cover"];
        float move = Step(t,.49f,.87f);
        lid.position = Vector3.Lerp(raised, new Vector3(tray.x,raised.y,tray.z),move)
                     + Vector3.up * (.14f * Mathf.Sin(move * Mathf.PI));
        lid.position = Vector3.Lerp(lid.position,tray,Step(t,.87f,1));
        lid.rotation = Quaternion.Slerp(Root.rotation,Quaternion.Euler(-90,0,0),Step(t,.58f,.85f));
    }

    void MoveBolts(float t)
    {
        Vector3 bench = Root.position - BenchLocal;
        for (int i = 0; i < 4; i++)
        {
            var key = "Bolt"+i;
            var bolt = nodes[key];
            float u = Step(t, i*.042f, i*.042f+.12f);
            var target = bench + new Vector3((i-1.5f)*.09f,1.136f,-.6f);
            Vector3 from = Root.TransformPoint(rest[key]);
            bolt.position = Vector3.Lerp(from,target,u) + Vector3.up * (.47f*Mathf.Sin(u*Mathf.PI));
            bolt.rotation = Quaternion.Slerp(Root.rotation,Quaternion.Euler(90,0,0),u)
                          * Quaternion.AngleAxis(540*u,Vector3.forward);
        }
    }

    public void SetPlug(bool left, float t)
    {
        // Pull clear of the socket before moving sideways. The holder is above the rails.
        const float split = .16f / .46f;
        float release = Step(t, 0, split), park = Step(t, split, 1);
        var offset = new Vector3((left ? .033f : -.033f) * park, .073f * park, -.042f * (release-park));
        var key = left ? "PlugL" : "PlugR";
        nodes[key].localPosition = rest[key] + offset;
        (left ? leadL : leadR).Bend(park, offset.z);
    }

    // Each plug has its own deformable tube. The far ring stays at the frame grommet.
    internal sealed class Cable : IDisposable
    {
        readonly Mesh mesh;
        const int Last = 13;
        readonly Vector3[] start = new Vector3[Last+1], parked = new Vector3[Last+1], path = new Vector3[Last+1];
        readonly Quaternion[] turns = new Quaternion[Last+1];
        readonly Vector3[] offsets, moving;
        readonly int[] rings;
        float previousPark, previousZ;

        public Cable(Transform wire, int sign)
        {
            // The FBX has Read/Write disabled. Copy only the wire geometry for Play Mode.
            var filter = wire.GetComponent<MeshFilter>();
            using var source = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
            var data = source[0];
            using var vertices = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
            using var indices = new NativeArray<int>(data.GetSubMesh(0).indexCount, Allocator.Temp);
            data.GetVertices(vertices);
            data.GetIndices(indices, 0, true);
            offsets = vertices.ToArray();
            moving = new Vector3[offsets.Length];
            rings = new int[offsets.Length];
            mesh = new Mesh { name = wire.name, hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            mesh.vertices = offsets;
            mesh.SetIndices(indices, MeshTopology.Triangles, 0);
            mesh.RecalculateNormals();
            filter.sharedMesh = mesh;
            Bind(wire.localPosition, sign);
        }

        void Bind(Vector3 origin, int sign)
        {
            // The 14 ring centres mirror the wire curve in build_mira.py (millimetres).
            Vector3 V(float x, float y, float z) => new Vector3(sign*x,y,z)*.001f - origin;
            Vector3 Station(int i, bool stowed)
            {
                if (i == Last) return V(150,635,-160);
                float t = i/12f;
                var a = stowed ? V(129,710,-168) : V(96,637,-168);
                var b = stowed ? V(176,708,-169) : V(96,568,-169);
                var c = stowed ? V(159,645,-167) : V(150,607,-167);
                return (1-t)*(1-t)*a + 2*t*(1-t)*b + t*t*c;
            }
            for (int i = 0; i <= Last; ++i)
            {
                start[i] = Station(i, false);
                parked[i] = Station(i, true);
            }
            for (int k = 0; k < offsets.Length; ++k)
            {
                int ring = 0;
                for (int i = 1; i <= Last; ++i)
                    if ((offsets[k]-start[i]).sqrMagnitude < (offsets[k]-start[ring]).sqrMagnitude)
                        ring = i;
                rings[k] = ring;
                offsets[k] -= start[ring];
            }
        }

        static Vector3 Tangent(Vector3[] centres, int i) =>
            centres[Math.Min(i+1,Last)] - centres[Math.Max(i-1,0)];

        public void Bend(float park, float z)
        {
            if (park == previousPark && z == previousZ) return;
            previousPark = park;
            previousZ = z;
            // Bow out as the ends approach. Rotate each ring along the new tangent so
            // the tube keeps its diameter even halfway through the turn at the grommet.
            float bow = .034f * 4 * park * (1-park);
            for (int i = 0; i <= Last; ++i)
            {
                float u = (float)i / Last;
                path[i] = Vector3.Lerp(start[i], parked[i], park)
                        + Vector3.forward * (z * (1-u) - bow * Mathf.Sin(u * Mathf.PI));
            }
            for (int i = 0; i <= Last; ++i)
                turns[i] = Quaternion.FromToRotation(Tangent(start, i), Tangent(path, i));
            for (int k = 0; k < moving.Length; k++)
                moving[k] = path[rings[k]] + turns[rings[k]] * offsets[k];
            mesh.vertices = moving;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        public void Dispose() => Release(mesh);
    }

    static void Release(Object value)
    {
        if (!value) return;
        if (Application.isPlaying) Object.Destroy(value);
        else Object.DestroyImmediate(value);
    }

    public void Dispose()
    {
        if (Root) Release(Root.gameObject);
        foreach (var mat in surfaces.Values) Release(mat);
        leadL.Dispose();
        leadR.Dispose();
        Release(falloff);
    }
}

