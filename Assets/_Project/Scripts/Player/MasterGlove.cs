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
        readonly bool ownsPattern;
        readonly SkinnedMeshRenderer leather;
        readonly Transform sleeveEnd;
        readonly MaterialPropertyBlock contact = new();
        static readonly int HandleOS = Shader.PropertyToID("_HandleOS");
        float handleRadius;
        float lastGrip, lastPinch, lastBrace;

        public MasterGlove(Transform parent, bool right, MasterWardrobe materials,
            bool widePinch = false, MasterGlove pattern = null)
        {
            this.right = right;
            Root = new GameObject(right ? "Glove.R" : "Glove.L").transform;
            Root.SetParent(parent, false);
            Root.gameObject.layer = parent.gameObject.layer;
            forearm = new GameObject("Rolled sleeve").transform;
            forearm.SetParent(Root, false);
            // The skin meets the bound edge on the elbow side of the cuff.
            // Pivot here so flexing the wrist can't pull the skin off the rim.
            forearm.localPosition = new Vector3(0,0,-.017f);
            forearm.gameObject.layer = Root.gameObject.layer;
            sleeveEnd = new GameObject(pattern == null ? "Sleeve extension" : "Elbow").transform;
            sleeveEnd.gameObject.layer = Root.gameObject.layer;
            sleeveEnd.SetParent(forearm,false);

            ownsPattern = pattern == null;
            if (!ownsPattern)
            {
                // Same fingers and cloth pattern, separate elbow weights for
                // the bent work sleeve. Never change the walking rig's mesh.
                handMesh = pattern.handMesh;
                leather = Cut.Bind(handMesh, Root, null, pattern.leather.sharedMaterials);
                sleeveMesh = Arm(true).Attach(forearm, sleeveEnd,
                    pattern.forearm.GetComponent<SkinnedMeshRenderer>().sharedMaterials);
                // Both joints are posed in LateUpdate, including when an
                // inspection camera renders more than once in a frame.
                forearm.GetComponent<SkinnedMeshRenderer>().forceMatrixRecalculationPerRender = true;
                return;
            }
            var cut = Hand(0, false);
            handMesh = cut.Attach(Root, null, materials.Leather, materials.Worn,
                materials.Dark, materials.Stitch, materials.Brass);
            leather = Root.GetComponent<SkinnedMeshRenderer>();
            cut.AddPose(handMesh,"Cradle",Hand(.5f,false));
            cut.AddPose(handMesh,"Wrap",Hand(1,false));
            cut.AddPose(handMesh,"Pinch",Hand(0,true,widePinch));
            if (!right) cut.AddPose(handMesh,"Brace",Hand(0,false,brace:true));
            sleeveMesh = Arm().Attach(forearm, sleeveEnd, materials.Skin, materials.Cloth,
                materials.Hem, materials.Stitch, materials.Brass);
        }

        public void Dispose()
        {
            if (ownsPattern) Object.Destroy(handMesh);
            Object.Destroy(sleeveMesh);
        }

        // Shaft along local X. The thumb and first finger oppose each other along
        // local Y for precision work, leaving clearance for the metal of the tool.
        public Vector3 GripPoint(float grip, float pinch) => Vector3.Lerp(
            new Vector3(0, -.034f, Mathf.Lerp(.098f,.085f,grip)),
            new Vector3(right ? -.033f : .033f, -.050f,.130f), pinch);

        public void Handle(float radius)
        {
            if (radius == handleRadius) return;
            handleRadius = radius;
            if (radius <= 0) { leather.SetPropertyBlock(null); return; }
            contact.SetVector(HandleOS, new Vector4(0,-.034f,.086f,radius));
            leather.SetPropertyBlock(contact);
        }

        public void Pose(float grip, float pinch) => PoseSupported(grip,pinch,0);

        public void PoseSupported(float grip, float pinch, float brace)
        {
            grip = Mathf.Clamp01(grip);
            pinch = Mathf.Clamp01(pinch);
            if (Mathf.Abs(grip-lastGrip) < .001f && Mathf.Abs(pinch-lastPinch) < .001f && brace == lastBrace) return;
            lastGrip = grip;
            lastPinch = pinch;
            lastBrace = brace;
            // A separate intermediate bend keeps the fingertips from cutting
            // straight through a handle when going from an open hand to a fist.
            float curl = grip*2;
            float remaining = (1-pinch)*(1-brace)*100;
            leather.SetBlendShapeWeight(0,(1-Mathf.Abs(curl-1))*remaining);
            leather.SetBlendShapeWeight(1,Mathf.Max(0,curl-1)*remaining);
            leather.SetBlendShapeWeight(2,100*pinch*(1-brace));
            if (!right) leather.SetBlendShapeWeight(3,100*brace);
        }

        // The two panels pivot about the stitched elbow. Neither the cuff
        // nor the folds are scaled as the shoulder advances over the bench.
        public const float Forearm = .285f;
        public Vector3 SleeveOrigin => forearm.position;
        public void Bend(Vector3 towardElbow, Vector3 towardShoulder)
        {
            forearm.localRotation = Quaternion.FromToRotation(Vector3.back,Root.InverseTransformDirection(towardElbow));
            var joint = Vector3.back * Forearm;
            Vector3 upper = forearm.InverseTransformDirection(towardShoulder);
            Quaternion bend = Quaternion.FromToRotation(Vector3.back,upper);
            sleeveEnd.SetLocalPositionAndRotation(joint - bend*joint,bend);
        }

        public void Sleeve(Vector3 elbow)
        {
            Vector3 reach = forearm.localPosition - Root.InverseTransformPoint(elbow);
            if (reach.sqrMagnitude < .0001f) return;
            forearm.localRotation = Quaternion.FromToRotation(Vector3.forward, reach);
            // Keep the wrist, bare skin and the cuff at their actual size.
            // Only the cloth above the fold takes up the changing reach.
            float extension = Mathf.Max(-.115f,reach.magnitude-.30f);
            sleeveEnd.localPosition = new Vector3(0,0,-extension);
            float width = 1 + .10f*Mathf.Clamp(extension,-.1f,.55f);
            sleeveEnd.localScale = new Vector3(width,width,1);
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
            internal readonly List<Vector2> uv = new();
            internal readonly List<Color32> colours = new();
            readonly List<int>[] indices = {new(),new(),new(),new(),new()};
            readonly bool right;

            readonly bool articulated;
            public Cut(bool right, bool articulated = false)
            {
                this.right = right;
                this.articulated = articulated;
            }

            public void AddPose(Mesh mesh, string name, Cut pose)
            {
                if (pose.positions.Count != positions.Count)
                    throw new System.InvalidOperationException("Glove topologies differ for " + name);
                // Rebuild the tangent frame once per authored shape. A tangent
                // from the open palm points in the wrong direction in a fist.
                var original = mesh.tangents;
                mesh.SetVertices(pose.positions);
                mesh.SetNormals(pose.normals);
                mesh.RecalculateTangents();
                var bent = mesh.tangents;
                var tangentDelta = new Vector3[bent.Length];
                for (int i=0; i<bent.Length; ++i)
                {
                    pose.positions[i]-=positions[i];
                    pose.normals[i]-=normals[i];
                    tangentDelta[i]=bent[i]-original[i];
                }
                mesh.SetVertices(positions);
                mesh.SetNormals(normals);
                mesh.tangents=original;
                mesh.AddBlendShapeFrame(name,100,pose.positions.ToArray(),pose.normals.ToArray(),tangentDelta);
            }

            public Mesh Attach(Transform root, Transform extension, params Material[] materials)
            {
                var mesh = new Mesh { name = root.name, subMeshCount = indices.Length };
                var weights = new BoneWeight[positions.Count];
                var surface = new Vector2[positions.Count];
                var bake = Resources.Load<TextAsset>(extension ? "MasterSleeveAO" : "MasterHandAO");
                var visibility = bake ? bake.bytes : null;
                for (int i=0; i<weights.Length; ++i)
                {
                    // Dirt stays in the pattern as the leather flexes. The thumb,
                    // knuckle ridges and the lip of the folded sleeve polish first.
                    Vector3 p = positions[i];
                    float grain = Mathf.PerlinNoise(37*p.x + 17*p.y + (right ? 3 : 5.6f),52*p.z+9);
                    float rubbing = extension ? Bell((p.z+.122f)/.036f) :
                        .72f*Bell((p.z-.083f)/.016f) + .94f*Mathf.InverseLerp(.13f,.173f,p.z);
                    float stain = extension ? Bell((p.z+(right ? .16f : .225f))/.042f)*Bell((p.x-.037f)/.029f) :
                        Bell((p.x+.019f)/.026f)*Bell((p.z-.056f)/.03f) +
                        .75f*Bell((p.x-.03f)/.02f)*Bell((p.z-.123f)/.028f);
                    surface[i] = new Vector2(rubbing*grain*.84f,stain*Mathf.Clamp01(1.75f-grain*2.4f));
                    if (visibility != null && (visibility.Length == weights.Length || articulated && i < visibility.Length))
                    {
                        var color = colours[i];
                        color.a = visibility[i];
                        colours[i] = color;
                    }
                    float w = articulated ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(Forearm-.065f,Forearm+.065f,-p.z))
                        : extension ? Mathf.InverseLerp(.145f,.465f,-p.z) : 0;
                    weights[i] = new BoneWeight {boneIndex0=0,weight0=1-w,boneIndex1=extension?1:0,weight1=w};
                }
                mesh.SetVertices(positions);
                mesh.SetNormals(normals);
                mesh.SetColors(colours);
                mesh.SetUVs(0, uv);
                mesh.SetUVs(1, surface);
                for (int i = 0; i < indices.Length; ++i)
                    mesh.SetTriangles(indices[i], i, false);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                mesh.bindposes = extension ? new[]{Matrix4x4.identity, Matrix4x4.identity} : new[]{Matrix4x4.identity};
                mesh.boneWeights = weights;
                Bind(mesh, root, extension, materials);
                return mesh;
            }

            public static SkinnedMeshRenderer Bind(Mesh mesh, Transform root, Transform extension, Material[] materials)
            {
                var renderer = root.gameObject.AddComponent<SkinnedMeshRenderer>();
                renderer.bones = extension ? new[]{root,extension} : new[]{root};
                renderer.rootBone = root;
                renderer.sharedMesh = mesh;
                renderer.localBounds = extension ? new Bounds(new Vector3(0,0,-.76f),new Vector3(.4f,.4f,1.8f))
                    : new Bounds(new Vector3(0,-.025f,.06f),new Vector3(.26f,.24f,.31f));
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
                renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                return renderer;
            }

            internal void Triangle(int material, int a, int b, int c)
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
