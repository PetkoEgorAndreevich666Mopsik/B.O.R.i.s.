using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    // One cut of glove for both cameras. Work in millimetres around the centre of
    // the wrist: fingers +Z, back of hand +Y, right-hand thumb on the -X side.
    internal sealed partial class MasterGlove
    {
        public Transform Root { get; }
        readonly bool right;
        readonly Transform forearm;
        readonly Mesh handMesh, sleeveMesh;
        readonly Shape open, half, closed, precision;
        readonly Vector3[] points, normals;
        float lastGrip, lastPinch;

        readonly struct Shape
        {
            internal readonly Vector3[] positions, normals;
            internal Shape(Cut cut)
            {
                positions = cut.positions.ToArray();
                normals = cut.normals.ToArray();
            }
        }

        public MasterGlove(Transform parent, bool right, MasterWardrobe materials, bool widePinch = false)
        {
            this.right = right;
            Root = new GameObject(right ? "Glove.R" : "Glove.L").transform;
            Root.SetParent(parent, false);
            Root.gameObject.layer = parent.gameObject.layer;
            forearm = new GameObject("Rolled sleeve").transform;
            forearm.SetParent(Root, false);
            // The skin meets the bound edge on the elbow side of the cuff.
            // Pivot here so flexing the wrist can't pull the skin off the rim.
            forearm.localPosition = new Vector3(0,0,-.022f);
            forearm.gameObject.layer = Root.gameObject.layer;

            var cut = Hand(0, false);
            open = new Shape(cut);
            half = new Shape(Hand(.5f, false));
            closed = new Shape(Hand(1, false));
            precision = new Shape(Hand(0, true, widePinch));
            points = new Vector3[open.positions.Length];
            normals = new Vector3[points.Length];
            handMesh = cut.Attach(Root, true, materials.Leather, materials.Worn,
                materials.Dark, materials.Stitch, materials.Brass);
            sleeveMesh = Arm().Attach(forearm, false, materials.Skin, materials.Cloth,
                materials.Hem, materials.Stitch, materials.Brass);
        }

        public void Dispose()
        {
            Object.Destroy(handMesh);
            Object.Destroy(sleeveMesh);
        }

        // Shaft along local X. The thumb and first finger oppose each other along
        // local Y for precision work, leaving clearance for the metal of the tool.
        public Vector3 GripPoint(float grip, float pinch) => Vector3.Lerp(
            new Vector3(0, -.034f, Mathf.Lerp(.098f,.085f,grip)),
            new Vector3(right ? -.033f : .033f, -.050f,.130f), pinch);

        public void Pose(float grip, float pinch)
        {
            grip = Mathf.Clamp01(grip);
            pinch = Mathf.Clamp01(pinch);
            if (Mathf.Abs(grip-lastGrip) < .001f && Mathf.Abs(pinch-lastPinch) < .001f) return;
            lastGrip = grip;
            lastPinch = pinch;
            // A separate intermediate bend keeps the fingertips from cutting
            // straight through a handle when going from an open hand to a fist.
            Shape a = grip < .5f ? open : half;
            Shape b = grip < .5f ? half : closed;
            float t = grip < .5f ? grip*2 : grip*2-1;
            float w0 = (1-t)*(1-pinch), w1 = t*(1-pinch);
            for (int i = 0; i < points.Length; ++i)
            {
                points[i] = a.positions[i]*w0 + b.positions[i]*w1 + precision.positions[i]*pinch;
                normals[i] = (a.normals[i]*w0 + b.normals[i]*w1 + precision.normals[i]*pinch).normalized;
            }
            handMesh.SetVertices(points);
            handMesh.SetNormals(normals);
        }

        public void Sleeve(Vector3 elbow)
        {
            Vector3 reach = forearm.localPosition - Root.InverseTransformPoint(elbow);
            if (reach.sqrMagnitude < .0001f) return;
            forearm.localRotation = Quaternion.FromToRotation(Vector3.forward, reach);
            forearm.localScale = new Vector3(1, 1, Mathf.Max(.65f, (reach.magnitude+.175f)/.475f));
        }

        // Swept sections shared by the leather pattern, piping and canvas folds.
        readonly struct Ring
        {
            public readonly Vector3 p;
            public readonly float width, depth, shade;
            public Ring(Vector3 center, float w, float d, float shade = 1)
            {
                p = center; width = w; depth = d; this.shade = shade;
            }
            public Ring(float z, float w, float d, float shade = 1, float x = 0, float y = 0)
                : this(new Vector3(x,y,z),w,d,shade) {}
        }

        sealed class Cut
        {
            internal readonly List<Vector3> positions = new(), normals = new();
            readonly List<Vector2> uv = new();
            readonly List<Color32> colours = new();
            readonly List<int>[] indices = {new(),new(),new(),new(),new()};
            readonly bool right;

            public Cut(bool right) => this.right = right;

            public Mesh Attach(Transform root, bool dynamic, params Material[] materials)
            {
                var mesh = new Mesh { name = root.name, subMeshCount = indices.Length };
                if (dynamic) mesh.MarkDynamic();
                mesh.SetVertices(positions);
                mesh.SetNormals(normals);
                mesh.SetColors(colours);
                mesh.SetUVs(0, uv);
                for (int i = 0; i < indices.Length; ++i)
                    mesh.SetTriangles(indices[i], i, false);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = root.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                return mesh;
            }

            void Triangle(int material, int a, int b, int c)
            {
                var tris = indices[material];
                tris.Add(a); tris.Add(right ? b : c); tris.Add(right ? c : b);
            }

            static float Power(float x, float n) => Mathf.Sign(x)*Mathf.Pow(Mathf.Abs(x), n);

            public void Loft(int material, int sides, Ring[] profile, float roundness = 1,
                Vector3 across = default, System.Func<int,int,int> panel = null,
                System.Func<int,float,Vector3,Vector3> warp = null)
            {
                int start = positions.Count, stride = sides+1;
                float length = 0, circumference = 0;
                if (across == default) across = Vector3.right;
                for (int i = 0; i < profile.Length; ++i)
                {
                    Ring s = profile[i];
                    if (i > 0) length += (s.p-profile[i-1].p).magnitude;
                    Vector3 axis = (profile[Mathf.Min(i+1, profile.Length-1)].p -
                        profile[Mathf.Max(i-1,0)].p).normalized;
                    Vector3 v = Vector3.Cross(axis, across).normalized;
                    Vector3 u = Vector3.Cross(v,axis);
                    circumference = Mathf.Max(circumference, Mathf.PI*(s.width+s.depth));
                    for (int j = 0; j <= sides; ++j)
                    {
                        float theta = 2*Mathf.PI*(j%sides)/sides;
                        Vector3 p = s.p + u*(s.width*Power(Mathf.Cos(theta),roundness))
                            + v*(s.depth*Power(Mathf.Sin(theta), roundness));
                        if (warp != null) p = warp(i,theta,p);
                        if (!right) p.x *= -1;
                        positions.Add(.001f*p);
                        normals.Add(default);
                        colours.Add(new Color(s.shade,s.shade,s.shade));
                        uv.Add(.001f*new Vector2(circumference*j/sides,length));
                        if (j == sides || i == 0) continue;
                        int k = start + stride*(i-1) + j;
                        int m = panel == null ? material : panel(i-1,j);
                        Triangle(m,k,k+1,k+stride);
                        Triangle(m,k+1,k+stride+1,k+stride);
                    }
                }
                // Average across the UV split so highlights wrap continuously.
                for (int i = 0; i < profile.Length; ++i)
                {
                    int ring = start + stride*i;
                    for (int j = 0; j <= sides; ++j)
                    {
                        int k = ring+j;
                        Vector3 a = positions[ring+(j+1)%sides] - positions[ring+(j+sides-1)%sides];
                        Vector3 b = positions[i == profile.Length-1 ? k : k+stride] -
                            positions[i == 0 ? k : k-stride];
                        normals[k] = Vector3.Cross(a*1000,b*1000).normalized * (right ? 1 : -1);
                    }
                }
                int end = start + stride*(profile.Length-1);
                for (int j = 1; j < sides-1; ++j)
                {
                    Triangle(material,start,start+j+1,start+j);
                    Triangle(material,end,end+j,end+j+1);
                }
            }

            public void Seam(int material, float radius, Vector3 across, params Vector3[] path)
            {
                var profile = new Ring[path.Length];
                for (int i = 0; i < path.Length; ++i)
                    profile[i] = new Ring(path[i],radius,radius);
                Loft(material,6,profile,1,across);
            }
        }
    }
}
