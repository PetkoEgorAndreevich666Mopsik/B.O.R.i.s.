using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    internal sealed partial class MasterBody
    {
        // Garment-pattern coordinates are metres in the player's bind pose. The
        // same surface functions place each panel, its piping and its topstitching.
        sealed class Tailor
        {
            readonly MasterWardrobe m;
            readonly List<Vector3> vertices = new();
            readonly List<Vector2> uv = new();
            readonly List<Color32> colors = new();
            readonly List<BoneWeight> weights = new();
            readonly Dictionary<Material,List<int>> panels = new();
            readonly List<(int,int)> seams = new();
            int joint;
            bool trouser;
            const float Tau = PI*2;

            public Tailor(MasterWardrobe materials) => m = materials;

            public Mesh Sew(SkinnedMeshRenderer renderer, Matrix4x4[] bind)
            {
                Jacket();
                for (int i = 0; i < 2; i++)
                {
                    int side = i == 0 ? -1 : 1;
                    joint = 1 + i*3;
                    trouser = true;
                    Denim(side);
                    joint += 2;
                    trouser = false;
                    Boot(side);
                }
                var mesh = new Mesh { name = "Master · tailored workwear", subMeshCount = panels.Count };
                if (vertices.Count >= 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                var wear = new Vector2[vertices.Count];
                for (int i=0; i<vertices.Count; ++i)
                {
                    Vector3 p=vertices[i];
                    float fleck = PerlinNoise(35*p.x+8,29*p.y+11*p.z);
                    float knee = Clamp01(1-Abs(p.y-Knee)*11)*InverseLerp(.035f,.10f,p.z);
                    float toe = InverseLerp(.12f,.225f,p.z)*InverseLerp(.14f,.062f,p.y);
                    float pocket = Clamp01(1-Abs(p.x-.13f)*18)*Clamp01(1-Abs(p.y-1.12f)*9);
                    wear[i] = new Vector2((knee*.62f+toe)*fleck, pocket*Clamp01(1.4f-2*fleck));
                }
                mesh.SetUVs(1, wear);
                mesh.SetColors(colors);
                mesh.boneWeights = weights.ToArray();
                mesh.bindposes = bind;
                var palette = new Material[panels.Count];
                int slot = 0;
                foreach (var pair in panels)
                {
                    palette[slot] = pair.Key;
                    mesh.SetTriangles(pair.Value, slot++);
                }
                renderer.sharedMaterials = palette;
                mesh.RecalculateNormals();
                var normals = mesh.normals;
                foreach ((int a, int b) in seams)
                    normals[a] = normals[b] = (normals[a]+normals[b]).normalized;
                mesh.SetNormals(normals);
                mesh.RecalculateTangents();
                return mesh;
            }

            void Patch(Material material, int width, int height, Func<float,float,Vector3> cut,
                bool closed = false, float shade = 1f)
            {
                if (!panels.TryGetValue(material, out var indices))
                    panels.Add(material, indices = new List<int>());
                int row = width + 1;
                float y = 0;
                for (int j = 0; j <= height; j++)
                {
                    int start = vertices.Count;
                    float x = 0;
                    for (int i = 0; i <= width; i++)
                    {
                        var p = cut((float)i/width, (float)j/height);
                        int n = vertices.Count;
                        if (j > 0 && i == 0) y += (p - vertices[n-row]).magnitude;
                        if (i > 0) x += (p - vertices[n-1]).magnitude;
                        vertices.Add(p);
                        uv.Add(new Vector2(x, y));
                        float knee = trouser ? SmoothStep(1, 0, InverseLerp(Knee-.084f, Knee+.087f, p.y)) : 0;
                        weights.Add(new BoneWeight {
                            boneIndex0 = joint, weight0 = 1-knee,
                            boneIndex1 = trouser ? joint+1 : 0, weight1 = knee });
                        float light = shade * (.92f + .08f*Clamp01((p.z+.055f)*9));
                        if (trouser) light *= Lerp(.6f, 1, InverseLerp(.03f, .109f, Abs(p.x)));
                        colors.Add(new Color(light,light,light,1));
                        if (i == 0 || j == 0) continue;
                        indices.Add(n-row-1); indices.Add(n-row); indices.Add(n);
                        indices.Add(n-row-1); indices.Add(n); indices.Add(n-1);
                    }
                    if (closed) seams.Add((start, start + width));
                }
            }

            // Sweep a circular piping section along a panel edge. A parallel-
            // transported normal keeps the seam from twisting around tight bends.
            void Cord(Material material, float radius, int steps, Func<float,Vector3> path, int sides = 6)
            {
                Vector3 center = default, x = default, z = default;
                Patch(material, sides, steps, (u,v) =>
                {
                    if (u == 0f)
                    {
                        center = path(v);
                        var axis = (path(Min(1f,v+.002f)) - path(Max(0f,v-.002f))).normalized;
                        if (v == 0f) z = Abs(axis.z) < .89f ? Vector3.forward : Vector3.up;
                        x = Vector3.Cross(axis, z).normalized;
                        z = Vector3.Cross(x, axis);
                    }
                    return center + radius*(x*Sin(Tau*u) + z*Cos(Tau*u));
                }, true);
            }

            void Stitches(int count, Func<float,Vector3> line, float r = .00105f)
            {
                for (int i = 0; i < count; i++)
                    Cord(m.Stitch, r, 1, t => line((i+.68f*t)/count), 4);
            }

            void Stud(Vector3 center, float diameter)
            {
                Patch(m.Brass, 12, 6, (u,v) =>
                {
                    float a = u*Tau, b = (v-.5f)*PI;
                    return center + diameter * new Vector3(.5f*Sin(a)*Cos(b), .5f*Sin(b), .24f*Cos(a)*Cos(b));
                }, true);
            }

            static float Bump(float x, float width)
            {
                float v = Clamp01(1f - Abs(x/width));
                return v*v*(3-2*v);
            }

            static Vector3 Coat(float a, float y, float extra = 0)
            {
                float chest = InverseLerp(1.05f,1.41f,y);
                float front = Cos(a);
                float w = .186f + .043f*chest;
                float d = .133f + .026f*chest;
                float taper = Bump(y-.907f, .137f)*.018f;
                float dart = .005f*Sin(9*a + y*4) + .003f*Sin(17*a-y*7);
                float waist = Bump(y-1.025f,.062f);
                float ripples = .011f*Bump(y-1.085f + .93f*dart,.028f) +
                    .007f * Bump(y-1.13f+.027f*Sin(4*a), .035f);
                float f = extra + taper + (1-waist)*(dart+ripples) - .009f*waist;
                return new Vector3((w+f)*Sin(a), y, (d+f)*front - .026f - .071f*chest);
            }

            void Jacket()
            {
                Patch(m.Cloth, 72, 56, (u,v) => Coat(Tau*u,.862f+.67f*v), true);
                Cord(m.Hem,.006f,80,t => Coat(Tau*t,.866f));
                Stitches(64,t => Coat(Tau*t,.88f,.0015f));
                // Covered centre placket, aged press studs and twin breast pockets.
                Patch(m.Hem,8,54,(u,v) => Coat(-.118f+.216f*u,.867f+.663f*v,.003f+.002f*Sin(PI*u)));
                foreach (float side in new[] {-1f,1f})
                {
                    Cord(m.Cloth,.0024f,40,t => Coat(side*.106f,.873f+.649f*t,.004f));
                    Stitches(48,t => Coat(side*.075f,.875f+.61f*t,.006f));
                    Vector3 Pocket(float u,float v,float extra = 0)
                    {
                        float a = .345f+.708f*u;
                        float y = 1.127f + .159f*v + .008f*u + .022f*Pow(Abs(2*u-1),5)*(1-v);
                        return Coat(side*a,y,.004f+extra+.005f*Sin(PI*u));
                    }
                    Patch(m.Cloth,16,14,(u,v) => Pocket(side < 0 ? 1-u : u,v), false,.93f);
                    Patch(m.Hem,16,7,(u,v) => Pocket(side < 0 ? 1-u : u, .78f+.22f*v,.006f),false,.96f);
                    // Fold each flap back into the pocket, so there is no open
                    // cut edge when the player looks directly down the jacket.
                    Patch(m.Hem,16,2,(u,v) => Pocket(side < 0 ? 1-u : u, 1f,.006f-.019f*v),false,.69f);
                    foreach (float edge in new[] {0f,1f})
                    {
                        float sign = (edge*2-1)*side;
                        Patch(m.Hem,14,2,(u,v) => Pocket(edge,sign>0?1-u:u,.001f-.014f*v),false,.73f);
                        Patch(m.Hem,6,2,(u,v) => Pocket(edge,sign>0?1-.22f*u:.78f+.22f*u,.006f-.008f*v),false,.71f);
                    }
                    Cord(m.Hem,.0033f,18,t => Pocket(t,.015f));
                    Stitches(13,t => Pocket(t,.05f,.002f));
                    Stitches(12,t => Pocket(t,.817f,.0075f));
                    foreach (float u in new[] { .035f, .965f })
                        Cord(m.Hem,.0026f,14,t => Pocket(u,t));
                    Stud(Pocket(.5f,.89f,.009f),.012f);
                    if (side < 0)
                    {
                        // Twin service chevrons, cut from the same buff hide
                        // as the glove pads and caught under a stitched edge.
                        Patch(m.Hem, 9, 5, (u,v) => Pocket(.82f-.53f*u,.28f+.29f*v,.003f));
                        for (int i=0;i<2;++i)
                        {
                            float a=.39f+.19f*i;
                            Patch(m.Worn,4,4,(u,v) => Pocket(a+.126f*(1-u)+.061f*v,.32f+.20f*v,.004f));
                        }
                        Stitches(8, t=>Pocket(.31f+.49f*t,.55f,.004f),.00072f);
                    }
                }
                for (int i = 0; i < 6; ++i)
                    Stud(Coat(-.009f,.93f+.094f*i,.008f),.012f);
                Belt();
            }

            void Belt()
            {
                Vector3 At(float a, float y, float e = 0) =>
                    new((.195f+e)*Sin(a), 1.018f+y, (.142f+e)*Cos(a)-.026f);
                Patch(m.Dark,64,5,(u,v) => At(u*Tau, (v-.5f)*.052f),true);
                foreach (float side in new[] { -1f,1f })
                {
                    Cord(m.Leather, .0028f, 68, t => At(t*Tau, side*.026f));
                    Stitches(62,t => At(t*Tau,side*.019f,.0015f));
                    // Rolled belt loops emerge from the coat on either side.
                    foreach (float a in new[] {.48f,1.23f})
                    {
                        Patch(m.Hem, 6, 12, (u,v) => At(side*a+(u-.5f)*.105f,
                            (v-.5f)*.094f, .006f-.023f*Pow(Abs(2*v-1),5)));
                        Stud(At(side*a,.029f,.004f), .007f);
                    }
                }
                Patch(m.Leather, 17, 4, (u,v) => At(-.29f+.99f*u,(v-.5f)*.041f,.004f));
                // Rounded brass frame and a single tongue.
                Cord(m.Brass,.0045f,48,t =>
                {
                    float x = Sin(t*Tau), y = Cos(t*Tau);
                    return At(.206f*Sign(x)*Pow(Abs(x), .36f),
                        .026f*Sign(y)*Pow(Abs(y), .36f), .011f);
                },8);
                Cord(m.Brass, .0033f, 6,t => At(-.213f+.265f*t,0,.012f-.006f*t));
                Stud(At(.061f,0,.007f), .011f);
            }

            static Vector3 Leg(int side, float a, float y, float extra = 0)
            {
                float hip = InverseLerp(.509f,.894f,y);
                float cuff = InverseLerp(.319f,.19f,y);
                float folds = .0028f*Sin(a*7 + side*7*y) + .002f*Sin(a*4-13*y);
                float gather = .014f*Bump(y-.222f + .009f*Sin(3*a),.028f)
                    + .009f*Bump(y-.267f+.015f*Cos(2*a),.027f)
                    + .007f*Bump(y-.439f+.02f*Sin(2*a),.027f)
                    + .007f*Bump(y-.645f-.026f*Sin(2*a),.028f)
                    + .006f*Bump(y-.713f+.025f*Cos(3*a),.031f);
                float r = .079f+.027f*hip - .014f*cuff + folds + gather + extra;
                return new Vector3(side*HalfHip+r*Sin(a), y,
                    Cos(a)*(r+.018f*hip + .007f*Bump(y-Knee,.114f)));
            }

            void Denim(int side)
            {
                Patch(m.Pants, 40, 64, (u,v) => Leg(side, u*Tau, .179f+.764f*v), true);
                // The waist sometimes sees straight past the jacket when the
                // thigh flexes. Close the upper yoke against the hip joint.
                Patch(m.Pants,40,7,(u,v) => Vector3.Lerp(Leg(side,u*Tau,.943f),
                    new Vector3(side*HalfHip,.974f,0), 1-Cos(v*PI*.5f)),true);
                Cord(m.Hem,.0048f,40,t => Leg(side,t*Tau,.182f));
                Stitches(30,t => Leg(side,t*Tau,.197f,.001f));
                Cord(m.Hem,.003f,62,t => Leg(side,side*1.39f,.18f+.744f*t));
                Stitches(53,t => Leg(side,side*1.31f,.193f+.707f*t,.002f));
                // Double knee, curved across the patella and gathered at the sides.
                Vector3 Reinforcement(float u, float v, float extra = 0)
                {
                    float across = 2*u-1;
                    float y = Knee + .201f*(v-.5f)*(1-.17f*Pow(Abs(across),4));
                    return Leg(side, across*1.07f,y,.004f+.006f*Sin(v*PI)*Sin(u*PI)+extra);
                }
                Patch(m.Hem,18,18,(u,v) => Reinforcement(u,v));
                foreach (float edge in new[] {0f,1f})
                {
                    Cord(m.Cloth,.0027f,20,t => Reinforcement(t,edge));
                    Cord(m.Cloth,.0026f,20,t => Reinforcement(edge,t));
                    Stitches(14,t => Reinforcement(t,.038f + .924f*edge,.0015f));
                }
            }

            static Vector3 Shoe(float centerX, float a, float y, float width, float heel, float toe)
            {
                float c = Cos(a), s = Sin(a);
                return new Vector3(centerX + width*(1+.085f*c)*Sign(s)*Pow(Abs(s),.69f),
                    y, Lerp(heel, toe, .5f+.5f*c));
            }

            void Boot(int side)
            {
                float x = side*HalfHip;
                Vector3 Sole(float a,float y,float e = 0) => Shoe(x,a,y,.061f+e,-.081f-e,.219f+e);
                Patch(m.Sole,40,6,(u,v) => Sole(u*Tau,.002f+.031f*v,.003f*Sin(v*PI)),true);
                Cord(m.Worn,.0055f,48,t => Sole(t*Tau,.035f));
                Cord(m.Dark,.0028f,48,t => Sole(t*Tau,.042f,-.0025f));
                Stitches(46,t => Sole(t*Tau,.04f),.0011f);
                // Vamped leather upper with a bent toe box and a padded collar.
                (float y,float width,float heel,float toe)[] pattern = {
                    (.034f,.060f,-.079f,.215f), (.057f,.061f,-.079f,.214f),
                    (.078f,.060f,-.078f,.209f), (.093f,.059f,-.077f,.197f),
                    (.103f,.058f,-.075f,.174f), (.11f,.057f,-.074f,.129f),
                    (.124f,.056f,-.072f,.103f), (.15f,.055f,-.07f,.081f),
                    (.17f,.055f,-.065f,.069f), (.204f,.059f,-.060f,.062f)
                };
                Vector3 Upper(float a, int i, float e = 0)
                {
                    var p = pattern[i];
                    return Shoe(x,a,p.y,p.width+e,p.heel-e,p.toe+e);
                }
                Patch(m.Leather,40,9,(u,v) => Upper(u*Tau,RoundToInt(9*v)),true);
                Cord(m.Dark,.007f,36,t => Upper(t*Tau,9));
                Patch(m.Dark,40,2,(u,v) => Vector3.Lerp(Upper(u*Tau,9),
                    new Vector3(x,.194f,0),v),true);
                Patch(m.Worn,22,5,(u,v) => Upper((u-.5f)*2.65f,RoundToInt(5*v),.002f),false,.78f);
                Cord(m.Dark,.0026f,22,t => Upper((t-.5f)*2.65f,5,.002f));
                Stitches(16,t => Upper((t-.5f)*2.52f,4,.004f),.0011f);
                foreach (float sign in new[] {-1f,1f})
                {
                    Cord(m.Dark,.003f,8,t => Vector3.Lerp(Upper(sign*1.32f,0),Upper(sign*1.32f,5,.002f),t));
                    Cord(m.Worn,.004f,10,t =>
                    {
                        float f = 5+t*4;
                        return Vector3.Lerp(Upper(.48f*sign,FloorToInt(f),.003f),
                            Upper(.48f*sign,CeilToInt(f),.003f), f%1);
                    });
                    for (int i=5; i<9; ++i)
                    {
                        var a = Upper(.43f*sign,i,.006f);
                        Stud(a,.011f);
                        if (i == 8) break;
                        var b = Upper(-.43f*sign,i+1,.006f);
                        Cord(m.Stitch,.0025f,8,t =>
                            Vector3.Lerp(a,b,t)+Vector3.forward*(.002f+(.008f+.002f*sign)*Sin(t*PI)));
                    }
                }
            }
        }
    }
}
