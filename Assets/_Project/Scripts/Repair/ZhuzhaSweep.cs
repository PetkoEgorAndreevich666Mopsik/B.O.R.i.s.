using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Finish = BORis.MiraMesh.Finish;
using Object = UnityEngine.Object;

namespace BORis
{
    // The two halves fold face to face. The flush rear edge lets the wheels
    // roll straight onto the test strip from the service mat.
    internal sealed class ZhuzhaSweep : IDisposable
    {
        public const float Park = .38f, Front = -.594f;
        const float Stop = -.41f, Lane = .218f;
        const int PerLane = 420;

        public readonly Transform Tray, Tin;
        public readonly Vector3 TrayHome, TinHome, TrayPlace;
        readonly Quaternion benchRotation;
        readonly Transform flap, pile, pour;
        readonly BoxCollider frontHit, rearHit, tinHit;
        readonly List<Material> materials = new();
        readonly List<Mesh> meshes = new();
        readonly Material[] paints = new Material[(int)Finish.Brass + 1];
        readonly Mesh sand;
        readonly Vector3[] points = new Vector3[PerLane * 3 * 5];
        readonly Grain[] grains = new Grain[PerLane * 3];
        readonly int heightAxis;
        readonly float fullHeight;
        readonly Renderer fill, grainsRenderer;

        struct Grain
        {
            public float x, z, radius, height, contact, drop;
        }

        public ZhuzhaSweep(Transform root, Transform bench, Vector3 center)
        {
            Transform Prop(string name)
            {
                var go = new GameObject(name);
                SceneManager.MoveGameObjectToScene(go, root.gameObject.scene);
                return go.transform;
            }

            benchRotation = bench.rotation;
            TrayHome = center + benchRotation * new Vector3(.65f,.002f,.32f);
            TinHome = center + benchRotation * new Vector3(.53f,.002f,.04f);
            TrayPlace = center + benchRotation * new Vector3(0,.002f,Front);
            Tray = Prop("Поддон для проверки уборки");
            Tray.SetParent(bench,false);
            flap = Prop("Откидная секция");
            flap.SetParent(Tray, false);
            Tin = Prop("Банка с песком");
            Tin.SetParent(bench,false);
            pour = Prop("Струйка песка");
            pour.gameObject.SetActive(false);
            paints[(int)Finish.Rubber] = Paint(0x302d29);
            paints[(int)Finish.Case] = Paint(0x785442);
            paints[(int)Finish.Edge] = Paint(0x96644b);
            paints[(int)Finish.Steel] = Paint(0x246260,.23f);
            paints[(int)Finish.Brass] = Paint(0xc89146,.57f);
            paints[(int)Finish.Ink] = Paint(0xffe2ac);
            paints[(int)Finish.Ceramic] = Paint(0xf2bf74);
            frontHit = Panel(Tray, true);
            rearHit = Panel(flap, false);
            tinHit = BuildTin();
            sand = BuildSand(out grainsRenderer);
            meshes.Add(sand);

            pile = root.Find("SandPile");
            fill = pile.GetComponent<Renderer>();
            Vector3 up = pile.InverseTransformDirection(root.up);
            heightAxis = Mathf.Abs(up.x) > .7f ? 0 : Mathf.Abs(up.y) > .7f ? 1 : 2;
            // Keep the imported units and pivot at the bottom of the bin.
            float span = pile.GetComponent<MeshFilter>().sharedMesh.bounds.size[heightAxis];
            fullHeight = Mathf.Sign(pile.localScale[heightAxis]) * .066f / span;
        }

        public void Show(bool visible)
        {
            if (Tray) Tray.gameObject.SetActive(visible);
            if (Tin) Tin.gameObject.SetActive(visible);
            if (pour) pour.gameObject.SetActive(false);
        }

        public void Restore(ZhuzhaSandProgress progress)
        {
            bool packed = progress.stage == ZhuzhaSandProgress.Stage.Packed;
            Tin.SetPositionAndRotation(TinHome,benchRotation);
            Tray.SetPositionAndRotation(packed ? TrayHome : TrayPlace,benchRotation);
            Fold(packed ? 0 : 1);
            if (progress.stage == ZhuzhaSandProgress.Stage.Ready) Draw(1,Park,false);
            else if (progress.stage == ZhuzhaSandProgress.Stage.Stripe) Draw(1,Stop,true);
            else Clear();
            Load(progress.Load);
        }

        Material Paint(int rgb, float metal = 0)
        {
            var paint = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                hideFlags = HideFlags.HideAndDontSave,
                color = new Color32((byte)(rgb >> 16),(byte)(rgb >> 8),(byte)rgb,255)
            };
            paint.SetFloat("_Metallic",metal);
            paint.SetFloat("_Smoothness",metal > 0 ? .47f : .18f);
            materials.Add(paint);
            return paint;
        }

        BoxCollider Panel(Transform root, bool front)
        {
            var mat = new MiraMesh();
            mat.Box(Finish.Rubber,0,0,710,395,0,.5f);
            for (int i = 0; i < 4; i++)
            {
                float z = (i - 1.5f) * 99;
                mat.Box(i == 1 ? Finish.Edge : Finish.Case,0,z,658,97,.5f,1.3f,.65f);
                for (int side = -1; side <= 1; side += 2)
                {
                    mat.Turn(Finish.Brass,side*308,z,10,(4,1.3f),(3,2),(0,2));
                    mat.Print(Finish.Ink,side*342,z,14,4,13.3f);
                }
            }
            for (int sign = -1; sign <= 1; sign += 2)
            {
                mat.Box(Finish.Steel,sign*342,0,26,395,0,13,3);
                mat.Box(Finish.Brass,sign*342,front ? 181 : -181,28,32,0,15,2);
            }
            if (front)
            {
                mat.Box(Finish.Steel,0,-190,658,15,0,10,2);
                for (int lane = -1; lane <= 1; lane++)
                    mat.Print(Finish.Ink,lane*Lane*1000,-190,57,9,10.3f);
            }
            else
            {
                // A flush recess on the underside doubles as a grip when folded.
                for (int i = 0; i < 4; i++)
                    mat.Box(Finish.Case,0,(i-1.5f)*99,656,96,-1,0);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    mat.Box(Finish.Steel,sign*255,0,33,395,-1.6f,0);
                    mat.Box(Finish.Brass,sign*85,0,20,28,-1.6f,0);
                }
                mat.Box(Finish.Rubber,0,0,150,62,-1.4f,0);
                mat.Box(Finish.Brass,0,0,150,20,-1.8f,-1.5f);
            }
            meshes.Add(mat.Build(root,front ? "Настил" : "Мостик",paints));
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(.71f,.018f,.396f);
            box.center = Vector3.up * .006f;
            return box;
        }

        BoxCollider BuildTin()
        {
            var can = new MiraMesh();
            can.Turn(Finish.Steel,0,0,32,(0,0),(57,0),(63,4),(68,135),(68,142),(64,142),(58,10),(0,10));
            can.Turn(Finish.Brass,0,0,32,(62,4),(65,5),(65,11),(62,13));
            can.Turn(Finish.Brass,0,0,32,(67,135),(71,136),(71,141),(67,144),(63,144),(63,140));
            can.Turn(Finish.Ink,0,0,32,(64,38),(66,38),(68,96),(65,96));
            for (int i = 0; i < 3; i++)
                can.Box(Finish.Case, (i-1)*17, -67, 7, 4, 48, 81 + i * 4, 1);
            can.Box(Finish.Brass,82,0,41,18,103,117,3);
            can.Box(Finish.Brass,82,0,41,18,21,35,3);
            can.Box(Finish.Edge,101,0,18,23,20,118,4);
            can.Turn(Finish.Ceramic,0,0,24,(64,118),(46,120),(26,126),(0,129));
            var random = new System.Random(213);
            for (int i = 0; i < 82; i++)
            {
                var p = MiraMesh.Radial(random.Next(60),60)*random.Next(9,57);
                can.Turn(i%3 == 0 ? Finish.Ink : Finish.Ceramic,p.x,p.z,4,
                    (2,115),(2.6f,129-p.magnitude*.16f),(0,132-p.magnitude*.16f));
            }
            meshes.Add(can.Build(Tin,"Мерка",paints));
            var stream = new MiraMesh();
            for (int i = 0; i < 65; i++)
            {
                float y = -random.Next(90);
                stream.Turn(i%5 == 0 ? Finish.Ink : Finish.Ceramic,random.Next(-10,11),random.Next(-8,9),4,
                    (0,y-4),(3,y),(0,y+5));
            }
            meshes.Add(stream.Build(pour,"Песчинки",paints));
            var box = Tin.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(.169f,.144f,.14f);
            box.center = new Vector3(.013f,.072f,0);
            return box;
        }

        public string Pick(Ray ray, float limit)
        {
            bool tin = tinHit.Raycast(ray,out var contact,limit);
            if (tin) limit = contact.distance;
            if (frontHit.Raycast(ray,out _,limit) || rearHit.Raycast(ray,out _,limit)) return "TrialTray";
            return tin ? "SandTin" : null;
        }

        public void Fold(float open)
        {
            var turn = Quaternion.Euler(-180 * (1-open),0,0);
            var hinge = new Vector3(0,.015f,.198f);
            flap.SetLocalPositionAndRotation(hinge - turn * new Vector3(0,.015f,-.198f),turn);
        }

        Mesh BuildSand(out Renderer visible)
        {
            // One reusable mesh. Each small mound has a high spot and four sloping faces.
            var mesh = new Mesh { name = "Песок с причала", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            var rng = new System.Random(702);
            float Roll() => (float)rng.NextDouble();
            var normals = new Vector3[points.Length];
            var faces = new[] { new List<int>(), new List<int>(), new List<int>() };
            for (int i = 0; i < grains.Length; i++)
            {
                int lane = i/PerLane-1;
                float u = Roll();
                float x = lane*Lane + (Roll()+Roll()-1)*.054f + .005f*Mathf.Sin(u*16+lane);
                float radial = Mathf.Abs(x)-.15f;
                grains[i] = new Grain
                {
                    x = x, z = -.37f+u*.345f, radius = .003f+.006f*Roll(), height = .002f+.006f*Roll(),
                    contact = .21f+Mathf.Sqrt(Mathf.Max(0,.135f*.135f-radial*radial)),
                    drop = (lane+1+(lane == 0 ? 1-u : u)*.72f)/3f
                };
                int p = 5*i;
                normals[p] = Vector3.up;
                var triangles = faces[rng.Next(faces.Length)];
                for (int j = 0; j < 4; j++)
                {
                    normals[p+1+j] = (Vector3.up+MiraMesh.Radial(j,4)*.7f).normalized;
                    triangles.Add(p);
                    triangles.Add(p+1+(j+1)%4);
                    triangles.Add(p+1+j);
                }
            }
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.subMeshCount = faces.Length;
            for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i],i,false);
            mesh.bounds = new Bounds(new Vector3(0,.08f,-.21f),new Vector3(.7f,.26f,.62f));
            var dust = new GameObject("Три дорожки");
            dust.transform.SetParent(flap,false);
            dust.transform.localPosition = Vector3.forward * .198f;
            dust.AddComponent<MeshFilter>().sharedMesh = mesh;
            visible = dust.AddComponent<MeshRenderer>();
            visible.sharedMaterials = new[] { Paint(0xffdc9e), Paint(0xe6b473), Paint(0xe4a358) };
            return mesh;
        }

        public void Load(float amount)
        {
            fill.enabled = amount > 0;
            Vector3 size = pile.localScale;
            size[heightAxis] = Mathf.Max(.001f,amount)*fullHeight;
            pile.localScale = size;
        }

        public void Empty(float t)
        {
            pour.gameObject.SetActive(t > 0 && t < 1);
            pour.position = Tin.position + Vector3.up * (.24f + .01f * Mathf.Sin(t*74));
            pour.rotation = Quaternion.Euler(0, t*580, 0);
        }

        // One serpentine stroke traverses the three lanes; the grains follow
        // the moving lip of the tin, then fall onto the slats.
        public Pose PourPose(float t)
        {
            int lane = Mathf.Min(2,(int)(3*t));
            float f = 3*t-lane;
            float x = (lane-1 + (lane < 2 ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,1,f)) : 0))*Lane;
            float u = Mathf.Clamp01(f/.72f);
            float z = -.37f + .345f * (lane == 1 ? 1-u : u);
            Quaternion turn = Tray.rotation * Quaternion.Euler(115,0,0);
            Vector3 spout = Tray.TransformPoint(x,.153f,z-Front);
            return new Pose(spout - turn * new Vector3(0,.141f,.062f),turn);
        }

        public void Sprinkle(float t)
        {
            var pose = PourPose(t);
            Tin.SetPositionAndRotation(pose.position,pose.rotation);
            Draw(t,Park,false);
        }

        public void Clear() => Draw(0,Park,false);

        public float Pass(float t, bool jam, float initial)
        {
            float travel = Mathf.SmoothStep(Park,Stop,Mathf.InverseLerp(0,.56f,t));
            // Reversing reveals the result without respawning any collected sand.
            Load(Mathf.Min(1,initial+.48f*Draw(1,travel,jam)));
            return Mathf.SmoothStep(travel,Park,Mathf.InverseLerp(.6f,1,t));
        }

        float Draw(float t, float travel, bool jam)
        {
            // Exclude the empty emitter's tall bounds from the hand volume.
            grainsRenderer.enabled = t > 0;
            float caught = 0;
            for (int i = 0; i < grains.Length; i++)
            {
                Grain g = grains[i];
                float fall = Mathf.InverseLerp(g.drop,g.drop+.071f,t);
                float x = Mathf.Lerp((i/PerLane-1)*Lane,g.x,fall), z = g.z, y = .0014f+.151f*(1-fall*fall);
                float depth = travel-g.z;
                float pickup = 0;
                if (!jam || x < .15f)
                {
                    // The 300 mm roller only reaches the middle track. Bristles bend
                    // the two outer tracks inward at first contact with each disc.
                    if (Mathf.Abs(x) > .15f)
                    {
                        float sweep = Mathf.InverseLerp(g.contact,.07f,depth);
                        float arc = Mathf.Sin(sweep*Mathf.PI);
                        x = Mathf.SmoothStep(x,x*.24f,sweep);
                        z += .024f*sweep-.038f*arc;
                    }
                    pickup = Mathf.InverseLerp(.07f,.018f,travel-z);
                    y += .025f*pickup;
                    caught += pickup;
                }
                float scale = Mathf.Min(1,fall*5)*(1-pickup);
                float r = g.radius*scale;
                int p = 5*i;
                points[p] = new Vector3(x,y+g.height*scale,z);
                points[p+1] = new Vector3(x+r,y,z);
                points[p+2] = new Vector3(x,y,z+r);
                points[p+3] = new Vector3(x-r,y,z);
                points[p+4] = new Vector3(x,y,z-r);
            }
            sand.SetVertices(points);
            return caught/grains.Length;
        }

        public void Dispose()
        {
            if (Tray) Release(Tray.gameObject);
            if (Tin) Release(Tin.gameObject);
            if (pour) Release(pour.gameObject);
            foreach (var mesh in meshes) Release(mesh);
            foreach (var mat in materials) Release(mat);
        }

        static void Release(Object asset)
        {
            if (!asset) return;
            if (Application.isPlaying) Object.Destroy(asset);
            else Object.DestroyImmediate(asset);
        }
    }
}
