using System;
using Part = BORis.BobBenchState.Part;
using System.Collections.Generic;
using System.Linq;

using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace BORis
{
    /// <summary>Rigid joints for the fitting room and repair bench. Distances in metres, front is -Z.</summary>
    public partial class BobServiceRig : IDisposable
    {
        public static readonly Vector3 BenchLocal = new(0, 1.249f, -.39f);
        public Transform Root { get; }
        readonly Dictionary<string, Transform> nodes;
        readonly Dictionary<string, Vector3> rest = new();
        readonly Dictionary<string, Material> surfaces = new();
        readonly List<Transform> fixtures = new();
        readonly Transform shadow;
        readonly Mesh lead;
        readonly Vector3[] cableVerts, offsets;
        readonly int[] rings;
        static readonly Vector3[] Stations =
        {
            new(-.155f,.2f,-.089f), new(-.155f,.2f,-.113f), new(-.161f,.198f,-.13f),
            new(-.179f,.187f,-.137f), new(-.197f,.17f,-.136f), new(-.212f,.142f,-.126f),
            new(-.218f,.119f,-.112f)
        };
        readonly Vector3[] path = new Vector3[Stations.Length];
        readonly Quaternion[] turns = new Quaternion[Stations.Length];
        readonly Texture2D alpha;
        Quaternion table;
        Vector3 origin;

        public Transform Node(string name) => nodes[name];

        internal void HideSupports()
        {
            foreach (var item in fixtures) item.gameObject.SetActive(false);
            nodes["Cup"].gameObject.SetActive(false);
            nodes["Meal"].gameObject.SetActive(false);
            shadow.gameObject.SetActive(false);
        }

        internal void Tilt(Vector3 position, Quaternion rotation, float t, float lift)
        {
            Root.SetPositionAndRotation(position,rotation * Quaternion.Euler(t * 60,0,0));
            nodes["Head"].localRotation = Quaternion.Euler(0,0,8*t);
            Arm("R",Vector3.Lerp(new(-.352f,.526f,0),new(-.375f,.529f,-.02f),t),
                new Vector3(-1,0,-.3f+.2f*t), Quaternion.Slerp(Quaternion.Euler(0,0,90),FaceUp,t));
            // The serving tray leaves the hand along an arc in front of the chest.
            var tray = nodes["Tray"];
            var start = Root.TransformPoint(-.39f,.526f,0);
            var end = bench.TransformPoint(.865f,1.163f+lift,.08f);
            // First pull clear of the arm, only then cross to the right.
            tray.SetPositionAndRotation(Vector3.Lerp(start,end,Step(t,.23f,.77f)) +
                (Vector3.up*.28f-bench.forward*.68f)*Mathf.Sin(t*Mathf.PI),
                Quaternion.Slerp(rotation * Quaternion.Euler(0,0,90),bench.rotation,t));
        }

        public BobServiceRig(Scene scene, GameObject source)
        {
            if (!source) throw new InvalidOperationException("Не найдена модель Боба");
            Root = ((GameObject)Object.Instantiate(source, scene)).transform;
            nodes = Root.GetComponentsInChildren<MeshRenderer>().ToDictionary(r => r.name, r => r.transform);
            foreach (var node in nodes.Values)
            {
                var renderer = node.GetComponent<Renderer>();
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m => Surface(m.name, m.color)).ToArray();
            }
            void Link(string child, string parent) => nodes[child].SetParent(nodes[parent], true);
            foreach (string side in new[] { "R", "L" })
            {
                Link("Lower"+side, "Upper"+side);
                Link("Hand"+side, "Lower"+side);
            }
            Link("Inner","HandL");
            Link("Outer","HandL");
            Link("Head","Neck");
            Link("Cup","Tray");
            Link("Meal","Tray");
            // The last ring stays in the chassis grommet when the plug is parked.
            var wire = nodes["Lead"].GetComponent<MeshFilter>();
            lead = Object.Instantiate(wire.sharedMesh);
            wire.sharedMesh = lead;
            cableVerts = lead.vertices;
            offsets = new Vector3[cableVerts.Length];
            rings = new int[cableVerts.Length];
            for (int i=0; i<cableVerts.Length; i++)
            {
                var v = cableVerts[i]+wire.transform.localPosition;
                int best = 0;
                for (int j=1; j<Stations.Length; j++)
                    if ((v-Stations[j]).sqrMagnitude < (v-Stations[best]).sqrMagnitude) best = j;
                rings[i] = best;
                offsets[i] = v-Stations[best];
            }
            Link("Sash","Skirt");
            foreach (string child in new[] { "DriveLid","Gear","Pinion" })
                Link(child, "Drive");
            foreach (var node in nodes.Values) rest.Add(node.name, node.localPosition);

            // Small soft contact under the wheels. The workshop has baked lighting.
            alpha = new Texture2D(96,96,TextureFormat.RGBA32,false) { hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < 96; y++)
            for (int x = 0; x < 96; x++)
            {
                float u = (x-47.5f)/47, v = (y-47.5f)/47;
                float ao = .72f * Mathf.Pow(Mathf.Clamp01(1-u*u-v*v),2)
                         + .57f * Mathf.Exp(-95*Mathf.Pow(Mathf.Abs(u)-.57f,2)-19*v*v);
                alpha.SetPixel(x,y,new Color(.06f,.035f,.02f,ao));
            }
            alpha.Apply(false,true);
            var shade = new Material(Shader.Find("Universal Render Pipeline/Unlit"))
                { hideFlags = HideFlags.HideAndDontSave, renderQueue = 3000 };
            surfaces.Add("Contact",shade);
            shade.SetTexture("_BaseMap",alpha);
            shade.SetFloat("_Surface",1);
            shade.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            shade.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            shade.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            shade.SetInt("_ZWrite",0);
            shade.SetShaderPassEnabled("ShadowCaster",false);
            shadow = Primitive("Тень",PrimitiveType.Quad,shade);
            shadow.localScale = new Vector3(.99f,.78f,1);
            shadow.localPosition = Vector3.up * .003f;
            shadow.localRotation = Quaternion.Euler(90,0,0);

            BuildSupport();
        }

        Transform Primitive(string name, PrimitiveType type, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Release(go.GetComponent<Collider>());
            SceneManager.MoveGameObjectToScene(go,Root.gameObject.scene);
            go.transform.SetParent(Root,false);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        Material Surface(string id, Color color)
        {
            if (surfaces.TryGetValue(id, out var result)) return result;
            result = MakeSurface(id, color);
            surfaces.Add(id,result);
            return result;
        }

        internal static Material MakeSurface(string id, Color color)
        {
            bool metal = id is "Bob_Brass" or "Bob_Steel" or "Bob_Gold" or "Bob_Bronze";
            var result = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                { name = id, hideFlags = HideFlags.HideAndDontSave, color = color };
            result.SetFloat("_Smoothness",id switch
            {
                "Bob_Glass" => .78f, "Bob_Rubber" or "Bob_Shadow" or "Support" => .22f,
                _ => metal ? .62f : .49f
            });
            result.SetFloat("_Metallic",metal ? .36f : .035f);
            if (id == "Bob_Eye")
            {
                result.EnableKeyword("_EMISSION");
                result.SetColor("_EmissionColor",color.linear*1.65f);
            }
            return result;
        }

        static float Step(float t,float lo,float hi) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(lo,hi,t));
        static readonly Quaternion FaceUp = Quaternion.Euler(90,0,0);

        public void Apply(Vector3 position, Quaternion rotation, bool bench, bool belt, float lift, int load,
                          bool fault, float open, float removal, float gearbox)
        {
            Root.SetPositionAndRotation(position,rotation);
            foreach (var node in nodes.Values)
            {
                node.localPosition = rest[node.name];
                node.localRotation = Quaternion.identity;
            }
            foreach (var item in fixtures) item.gameObject.SetActive(bench);
            shadow.gameObject.SetActive(!bench);
            nodes["Cup"].gameObject.SetActive(bench || !belt && load == 1);
            nodes["Meal"].gameObject.SetActive(bench || !belt && load == 2);
            ParkPlug(bench ? Progress(Part.Plug, Step(removal,0,.14f)) : 0);
            var tray = nodes["Tray"];
            if (!bench && !belt)
            {
                nodes["Cup"].SetParent(tray,false);
                nodes["Meal"].SetParent(tray,false);
                Serve(lift,load,fault && load == 2);
                return;
            }

            // Keep the face clear of the collar and avoid changing pulley spacing.
            nodes["Neck"].localPosition -= Vector3.up * .123f;
            nodes["Head"].localRotation = Quaternion.Euler(0,0,bench ? 8 : 0);
            Arm("L",new Vector3(.365f,.524f,-.02f),new Vector3(1,0,-.1f),Quaternion.Euler(0,0,2));
            if (belt)
            {
                tray.localPosition = new Vector3(-.39f,.526f,0);
                tray.localRotation = Quaternion.Euler(0,0,90);
                Arm("R",tray.localPosition+Vector3.right*.038f,new Vector3(-1,0,-.3f),tray.localRotation);
                return;
            }
            Arm("R",new Vector3(-.375f,.529f,-.02f),new Vector3(-1,0,-.1f),FaceUp);
            table = rotation * Quaternion.Euler(-60,0,0);
            origin = position - table*BenchLocal;
            PoseSupport(lift,load,fault);
            Service(open,removal,gearbox);
        }

        void Serve(float lift, int load, bool fault, float ready = 1, float lean = 0)
        {
            // Lost motion is visible before the second hand intervenes.
            float catchUp = fault ? Step(lift,.69f,1) : 0;
            float bow = !fault && load==2 ? Step(lift,.83f,1) : 0;
            float h = fault ? Mathf.Min(lift,.53f) - .024f*Mathf.Sin(Mathf.PI*Step(lift,.53f,.67f)) : lift;
            var wrist = new Vector3(-.392f-.046f*h, .822f+.216f*h, -.169f+.021f*h-.058f*catchUp);
            if (load == 1 && state?.Fixed == false)
            {
                // The lighter load passes over the same damaged tooth with a tremor.
                float bump = Mathf.InverseLerp(.41f,.67f,lift);
                wrist.y += .003f*Mathf.Sin(6*Mathf.PI*bump)*Mathf.Sin(Mathf.PI*bump);
            }
            var level = Quaternion.Euler(-lean,0,0);
            wrist = Vector3.Lerp(new Vector3(-.375f,.529f,-.02f),wrist,ready);
            Arm("R",wrist,Vector3.Lerp(new Vector3(-1,0,-.1f),new Vector3(-.63f,-1,.16f),ready),
                Quaternion.Slerp(FaceUp,level,ready));
            var tray = nodes["Tray"];
            tray.SetLocalPositionAndRotation(wrist+level*Vector3.up*.031f,level);

            var target = new Vector3(.078f,.60f,-.222f);
            // Even after a successful repair he's cautious until the tray clears the slip point.
            float guard = load == 2 ? Step(lift,0,.48f) : 0;
            target = Vector3.Lerp(target,new Vector3(-.043f,.812f,-.252f),guard);
            target = Vector3.Lerp(target,new Vector3(-.076f,.9905f,-.239f),catchUp);
            target = Vector3.Lerp(target,new Vector3(.137f,1.02f,-.196f),bow);
            target.z -= .067f*Mathf.Sin(Mathf.PI*(catchUp+bow));
            var hint = new Vector3(1,-.33f*catchUp-.52f*bow,-catchUp-.48f*bow);
            target = Vector3.Lerp(new Vector3(.365f,.524f,-.02f),target,ready);
            target.z -= .068f*Mathf.Sin(Mathf.PI*ready);
            Arm("L",target,Vector3.Lerp(new Vector3(1,0,-.1f),hint,ready),
                Quaternion.Euler(0,0,Mathf.Lerp(2,-78-12*catchUp-16*bow,ready)));
            nodes["Inner"].localRotation = Quaternion.Euler(0,0,-15*catchUp);
            nodes["Outer"].localRotation = Quaternion.Euler(0,0,15*catchUp);
            nodes["Head"].localRotation = Quaternion.Slerp(Quaternion.Euler(0,0,8),
                Quaternion.Euler(-lean-6*(1-h)-16*catchUp+4*bow,
                    6*(1-h)+17*catchUp,16-12*catchUp-6*bow),ready);
            nodes["High"].localRotation = Quaternion.Euler(0,0,125*h);
            float lower = h + (fault && state?.Aligned == false ? .24f*Step(lift,.53f,.69f) : 0);
            nodes["Low"].localRotation = nodes["Gear"].localRotation = Quaternion.Euler(0,0,187.5f*lower);
            nodes["Pinion"].localRotation = Quaternion.Euler(0,0,-375*lower);
        }

        // Solve both rigid links in root space. Wrist orientation is independent of elbow flexion.
        void Arm(string side, Vector3 wrist, Vector3 pole, Quaternion hand)
        {
            var upper = nodes["Upper"+side];
            var lower = nodes["Lower"+side];
            var end = nodes["Hand"+side];
            var delta = wrist-upper.localPosition;
            float a = rest[lower.name].magnitude, b = rest[end.name].magnitude;
            float d = (a*a-b*b+delta.sqrMagnitude)/(2*delta.magnitude);
            var elbow = delta.normalized*d + Vector3.ProjectOnPlane(pole,delta).normalized*
                        Mathf.Sqrt(Mathf.Max(0,a*a-d*d));
            upper.localRotation = Quaternion.FromToRotation(Vector3.down,elbow);
            var forearm = Quaternion.FromToRotation(Vector3.down,delta-elbow);
            lower.localRotation = Quaternion.Inverse(upper.localRotation)*forearm;
            end.localRotation = Quaternion.Inverse(forearm)*hand;
        }

        // Pull clear along each part's own axis, travel above the parked parts, then settle.
        void Park(string name, float t, Vector3 destination, float clearance, float turns = 0)
        {
            if (t <= 0) return;
            var node = nodes[name];
            var rot = node.rotation;
            var pulled = node.position - node.forward*clearance*Step(t,0,.34f);
            float travel = Step(t,.34f,.84f);
            var hover = origin + table*destination + Vector3.up*(.32f*(1-Step(t,.84f,1)));
            node.SetPositionAndRotation(Vector3.Lerp(pulled,hover,travel) + Vector3.up*(.42f*Mathf.Sin(Mathf.PI*travel)),
                Quaternion.Slerp(rot,table*FaceUp,travel)*Quaternion.Euler(0,0,turns*Step(t,0,.34f)));
        }

        void ParkPlug(float t)
        {
            // Pull straight out, then clip to the front of the left fender.
            float park = Step(t,.32f,1);
            var plug = nodes["Plug"];
            plug.localPosition = Vector3.Lerp(rest["Plug"]-Vector3.forward*.107f*Step(t,0,.36f),
                new Vector3(-.265f,.215f,-.199f),park);
            var begin = plug.localPosition - Vector3.forward*.024f;
            var end = Stations[^1];
            for (int i=0; i<Stations.Length; ++i)
            {
                float u = (float)i/(Stations.Length-1), v=1-u;
                var curve = v*v*v*begin + 3*u*v*v*(begin-Vector3.forward*.06f)
                          + 3*u*u*v*(end-Vector3.forward*.084f) + u*u*u*end;
                path[i] = Vector3.Lerp(Stations[i],curve,Step(t,0,.09f));
            }
            Vector3 Tangent(Vector3[] p, int i) => p[Math.Min(i+1,p.Length-1)]-p[Math.Max(0,i-1)];
            for (int i=0; i<Stations.Length; ++i)
                turns[i] = Quaternion.FromToRotation(Tangent(Stations,i),Tangent(path,i));
            for (int i=0; i<cableVerts.Length; ++i)
                cableVerts[i] = path[rings[i]] + turns[rings[i]]*offsets[i] - rest["Lead"];
            lead.vertices = cableVerts;
            lead.RecalculateBounds();
            lead.RecalculateNormals();
        }

        void Service(float open, float removal, float gearbox)
        {
            // Only the original fitting-room sliders animate dummy screw paths.
            // During repairs the shared ScrewFastener and ScrewTray own the heads.
            if (state == null)
            {
                Park("StudTop",Step(open,0,.15f),new Vector3(-.135f,1.145f,-.6f),.11f,540);
                Park("StudLow",Step(open,.1f,.25f),new Vector3(-.045f,1.145f,-.6f),.11f,540);
                Park("StudR",Step(open,.5f,.65f),new Vector3(.045f,1.145f,-.6f),.11f,540);
                Park("StudL",Step(open,.6f,.75f),new Vector3(.135f,1.145f,-.6f),.11f,540);
                Park("DriveA",Step(removal,.53f,.63f),new Vector3(-.604f,1.207f,-.362f),.25f,540);
                Park("DriveB",Step(removal,.63f,.73f),new Vector3(-.604f,1.207f,-.44f),.25f,540);
            }
            Park("Vest",Progress(Part.Vest,Step(open,.25f,.5f)),new Vector3(-1.278f,1.207f,.321f),.32f);
            Park("Skirt",Progress(Part.Skirt,Step(open,.75f,1)),new Vector3(-.821f,1.211f,.35f),.27f);


            nodes["Tension"].localRotation = Quaternion.Euler(0,0,Mathf.Lerp(state?.Aligned == false ? 10 : 0,21,
                Progress(Part.Tension,Step(removal,.14f,.21f))));
            Park("Belt",Progress(Part.Belt,Step(removal,.21f,.41f)),new Vector3(.517f,1.113f,.048f),.33f);
            Park("Low",Progress(Part.Low,Step(removal,.41f,.53f)),new Vector3(-.482f,1.117f,-.518f),.2f);
            Park("Drive",Progress(Part.Drive,Step(removal,.73f,1)),new Vector3(-.873f,1.21f,-.235f),.38f);
            Park("DriveLid",Progress(Part.DriveLid,gearbox),new Vector3(-1.311f,1.112f,-.235f),.2f);
        }

        static void Release(Object asset)
        {
            if (!asset) return;
            if (Application.isPlaying) Object.Destroy(asset);
            else Object.DestroyImmediate(asset);
        }

        public void Dispose()
        {
            Release(replacement);
            Release(cleanHousing);
            if (Root) Release(Root.gameObject);
            foreach (var mat in surfaces.Values) Release(mat);
            foreach (var mesh in supportMeshes) Release(mesh);
            Release(lead);
            Release(alpha);
        }
    }
}
