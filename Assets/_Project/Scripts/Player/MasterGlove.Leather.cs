using UnityEngine;

namespace BORis
{
    internal sealed partial class MasterGlove
    {
        const int Hide = 0, Suede = 1, Welt = 2, Thread = 3, Metal = 4;

        Cut Hand(float curl, bool pinch, bool widePinch = false)
        {
            var cut = new Cut(right);
            Palm(cut);
            Band(cut);
            Finger(cut, -33, 11.5f, 0,  3, curl, pinch, widePinch);
            Finger(cut, -10, 11.9f, 6,  2, curl, pinch);
            Finger(cut,  13, 11.4f,-1, .5f,curl, pinch);
            Finger(cut,  34, 10.4f,-18,-1, curl, pinch);
            Thumb(cut,curl,pinch,widePinch);
            return cut;
        }

        static void Palm(Cut cut)
        {
            // The ulnar side ends earlier than the index metacarpal. The slight
            // transverse vault leaves an arch for the handle under the palm.
            static Vector3 ShapePalm(int i, float angle, Vector3 p)
            {
                float outward = p.x / 46;
                float distal = Mathf.SmoothStep(0,1,(p.z-24)/60);
                float ulnar = Mathf.Max(0,outward);
                p.y -= distal*6*outward*outward;
                p.z -= distal*(12*ulnar*ulnar + 3*outward*outward);
                if (p.y > 0)
                {
                    float ridge = Mathf.Cos((p.x + 10)*Mathf.PI/11.25f);
                    p.y += ridge*distal*1.1f*Mathf.Sin(angle);
                }
                else p.y -= 3.2f*Mathf.Exp(-Mathf.Pow((p.x+21)/19,2)-Mathf.Pow((p.z-41)/24,2));
                return p;
            }
            cut.Loft(Hide,48,new Ring[]
            {
                new(-13,27,19,.58f), new(0,34,24,.74f), new(8,36,24,.72f),
                new(17,36,22,.68f), new(21,37,22.5f,.86f), new(24,37,21.4f,.86f),
                new(29,38.8f,21.7f), new(40,41.7f,21.2f), new(57,45,20),
                new(69,46.8f,19), new(77,46.5f,17), new(84,45.8f,16),
                new(92,43.8f,14.8f,.95f), new(97,40,10,.84f),
                new(99,36,6,.72f), new(100,32,1.5f,.6f)
            },.75f, panel: (i,j) => j >= 27 && j < 45 && i >= 6 && i < 11 ? Suede :
                (j == 25 || j == 46) && i < 12 ? Welt : Hide, warp: ShapePalm);

            // Three raised darts shape the leather over the metacarpals.
            for (int k = -1; k <= 1; ++k)
            {
                float side = k*k;
                cut.Loft(Hide, 10, new Ring[]
                {
                    new(28, .35f, .5f,.8f,k*14,21.2f-side),
                    new(35, 2.8f, 1.6f,.99f,k*16,21.4f-side*2.1f),
                    new(53, 3.1f, 2f,1,k*19.5f,20-side*2.2f),
                    new(68, 2.6f, 1.85f,1,k*21.5f,18-side*2.6f),
                    new(78, 1.2f, 1.3f,.91f,k*22,16-side*2.6f),
                    new(81, .4f, .4f,.88f,k*22.3f,15.8f-side*3)
                });
            }
        }

        static void Band(Cut cut)
        {
            // Bound leather wrist with a second folded edge and a press stud.
            cut.Loft(Hide,40,new Ring[]
            {
                new(-28,33,24,.5f), new(-26,39,29,.7f), new(-24.5f,41,31,.93f),
                new(-23,41.4f,31.4f), new(-21,41,31), new(-20,40,30,.85f),
                new(-18.8f,40.6f,30.6f), new(3,38.8f,27),
                new(5.2f,38,26,.74f), new(6,39.4f,27.2f), new(8,39.5f,27.2f),
                new(9,38.2f,26.3f,.9f), new(10,35.8f,22.5f,.53f)
            },.85f, panel:(i,j) => i is 0 or 1 or 4 or 7 or 11 ? Welt :
                i is 2 or 3 or 8 or 9 ? Suede : Hide);
            static Vector3 Edge(float angle)
            {
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                return new(40.7f*Mathf.Sign(c)*Mathf.Pow(Mathf.Abs(c),.85f),
                    30.5f*Mathf.Sign(s)*Mathf.Pow(Mathf.Abs(s),.85f), -16);
            }
            for (int i = 0; i < 38; ++i)
            {
                float a = i * (2*Mathf.PI/38);
                cut.Seam(Thread,.5f,Vector3.forward, Edge(a),Edge(a+.053f),Edge(a+.106f));
            }
            Stud(cut, new(21,25,-6), new(.36f,1,.14f),5.6f);
        }

        static void Stud(Cut cut, Vector3 origin, Vector3 normal, float radius)
        {
            normal.Normalize();
            Ring At(float t,float f,float shade = 1) => new(origin+normal*t,radius*f,radius*f,shade);
            cut.Loft(Metal,20,new[]
            {
                At(-4,1,.58f), At(1,1,.7f), At(1.6f,.93f), At(2,.82f),
                At(2.3f,.7f,.73f), At(2.55f,.58f), At(2.85f,.18f)
            },panel:(i,j) => i == 0 ? 2 : Metal);
        }

        static void Finger(Cut cut, float x, float radius, float length, float splay,
            float curl, bool pinch, bool widePinch = false)
        {
            float shift = Mathf.Min(0, length*.58f);
            float arch = -Mathf.Pow(x/35,2)*4;
            Vector3 basePoint = new(x*.88f, arch, 71+shift);
            // A gripping little finger rotates up with the hypothenar pad.
            Vector3 knuckle = new(x, arch, 97+shift*(curl > 0 ? .45f : 1));
            Vector3 first, second, tip;
            if (pinch && x < -20)
            {
                first = new(-33, -2, 135);
                second = new(-33,widePinch ? -6 : -16, 147);
                tip = widePinch ? new(-33,-14,157) : new(-33,-32,136);
            }
            else if (pinch)
            {
                first = new(x,arch-25-x*.12f,114+length*.42f);
                second = new(x,-48-x*.12f,102+length*.52f);
                tip = new(x*.92f,-58-x*.05f,82+length*.4f);
            }
            else if (curl < .25f)
            {
                // A relaxed hand closes progressively from index to little
                // finger, with the tips converging towards the scaphoid.
                first = new(x+splay*.45f, arch-10-x*.13f, 134+length*.7f);
                second = new(x+splay, arch-22-x*.22f,154+length*.92f);
                tip = new(x+splay*1.35f,arch-40-x*.29f,166+length);
            }
            else if (curl < .75f)
            {
                first = new(x+splay*.15f, -22+arch, 127+length*.59f);
                second = new(x+splay*.33f, -44+arch-length*.16f,134+length*.65f);
                tip = new(x+splay*.5f,-64+arch-length*.22f,127+length*.7f);
            }
            else
            {
                first = new(x, -32+arch, 115+length*.12f);
                second = new(x,-57+shift*.2f,102+length*.22f);
                tip = new(x*.96f,-63,80-length*.19f);
            }
            Digit(cut, new[] {basePoint,knuckle,first,second,tip}, radius, false);
        }

        static void Thumb(Cut cut, float curl, bool pinch, bool widePinch)
        {
            Vector3 a = new(-18,-6,19), b = new(-33,-14,39);
            Vector3 c, d, e;
            if (pinch)
            {
                c = new(-48,-44,66); d = new(-46,-67,94); e = new(-35,-68,121);
                if (widePinch) { d = new(-46,-86,99); e = new(-35,-86,136); }
            }
            else if (curl < .25f)
            {
                c = new(-47,-23,64); d = new(-54,-35,88); e = new(-53,-46,112);
            }
            else if (curl < .75f)
            {
                c = new(-51,-35,54); d = new(-60,-55,73); e = new(-53,-70,93);
            }
            else
            {
                c = new(-44,-41,45); d = new(-42,-69,55); e = new(-22,-78,73);
            }
            Digit(cut, new[] {a,b,c,d,e}, 13.7f, true);
        }

        static void Digit(Cut cut, Vector3[] joints, float radius, bool thumb)
        {
            // Cubic curves bridge the bones with concentric folds at the joints.
            Vector3 Center(float t)
            {
                int i = Mathf.Min(3, (int)t);
                Vector3 a = joints[Mathf.Max(0,i-1)], b = joints[i],
                    c = joints[i+1], d = joints[Mathf.Min(4,i+2)];
                t -= i;
                return b + .5f*t*(c-a + t*(2*a-5*b+4*c-d + t*(3*(b-c)+d-a)));
            }
            Ring At(float t, float size, float shade = 1)
            {
                float w = radius*size;
                if (thumb) w *= Mathf.Lerp(1.52f,1,t*.52f);
                return new Ring(Center(t),w,w*1.08f,shade);
            }
            Vector3 end = joints[4], axis = (end-joints[3]).normalized;
            cut.Loft(Hide, 16, new[]
            {
                At(0,1.03f,.56f), At(.53f,1.09f,.73f),At(.85f,1.08f),
                At(1,1.07f),At(1.17f,1.015f),At(1.43f,.986f),
                At(1.72f,.973f),At(1.88f,.98f),At(2,1),At(2.105f,.96f,.94f),
                At(2.2f,.916f,.83f),At(2.3f,.945f),At(2.58f,.92f),
                At(2.89f,.91f),At(3,.92f),At(3.1f,.89f,.86f),
                At(3.25f,.87f),At(3.6f,.89f),At(4,.87f),
                new Ring(end+axis*(radius*.44f),radius*.79f,radius*.84f),
                new Ring(end+axis*(radius*.78f),radius*.55f,radius*.58f),
                new Ring(end+axis*(radius*.92f),radius*.30f,radius*.31f),
                new Ring(end+axis*(radius*.97f),radius*.11f,radius*.12f)
            },.86f,thumb ? new Vector3(-1,1,0) : Vector3.right,
                (i,j) => j >= 9 && j <= 14 && i >= 4 ? Suede :
                    i < 19 && (j == 8 || j == 15) ? Welt : Hide);
        }
    }
}
