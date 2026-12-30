using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    internal sealed partial class MasterGlove
    {
        const int Hide = 0, Suede = 1, Welt = 2, Thread = 3, Metal = 4;

        // Each digit continues the palm's boundary loops. The only duplicated
        // edges in the shell are UV seams, with averaged normals on both sides.
        sealed class LeatherShell
        {
            readonly Cut cut;
            readonly bool right;
            readonly bool brace, panel;
            readonly Dictionary<Vector3, Vector3> normals = new(5200);

            public LeatherShell(Cut cut, bool right, bool brace, bool panel)
            {
                this.cut = cut;
                this.right = right;
                this.brace = brace;
                this.panel = panel;
            }

            static readonly Vector3 PalmNormal = new Vector3(-.13f,1,-.063f).normalized;
            static readonly Vector3 PanelNormal = new(-.8660254f,0,-.5f);

            // In millimetres, before mirroring the sewn pattern. Ease the last
            // half millimetre into the surface without collapsing parallel rows.
            static Vector3 Compress(Vector3 point, Vector3 normal, float gap)
            {
                if (gap >= .5f) return point;
                float roll = .5f-gap;
                return point + normal*(roll*roll/(1-gap));
            }

            Vector3 Contact(Vector3 point)
            {
                if (brace)
                {
                    float gap = 31.5f + Vector3.Dot(point,PalmNormal);
                    float press = 1.6f*Mathf.SmoothStep(0,1,1-gap/12);
                    return Compress(point-PalmNormal*press,PalmNormal,gap-press);
                }
                if (panel)
                {
                    // Thumb on the enamel, four pads on the perpendicular
                    // wall. Keep the leather clear of the corner between them.
                    float face = 32 + Vector3.Dot(point,PanelNormal);
                    float wall = 26 + point.y;
                    return face > wall ? Compress(point,PanelNormal,face)
                        : Compress(point,Vector3.up,wall);
                }
                return point;
            }

            public void Sew(Vector3[,] grid, float width, float length,
                System.Func<int,int,int> material, System.Func<int,int,float> occlusion, bool palm = false)
            {
                int rows = grid.GetLength(0), sides = grid.GetLength(1);
                int[,] index = new int[rows, sides+1];
                void Face(int slot, int a, int b, int c)
                {
                    cut.Triangle(slot, a, b, c);
                    var p = cut.positions[a];
                    var q = cut.positions[b];
                    var r = cut.positions[c];
                    var n = Vector3.Cross((q-p)*1000, (r-p)*1000).normalized * (right ? 1 : -1);
                    normals[p] += n;
                    normals[q] += n;
                    normals[r] += n;
                }
                for (int i = 0; i < rows; i++)
                for (int j = 0; j <= sides; j++)
                {
                    if (palm && i > ThumbStart && i < ThumbEnd && j > Radial && j < Pad) continue;
                    int k = j % sides;
                    Vector3 p = Contact(grid[i,k]) * .001f;
                    if (!right) p.x = -p.x;
                    index[i,j] = cut.positions.Count;
                    cut.positions.Add(p);
                    cut.normals.Add(default);
                    normals.TryAdd(p, default);
                    float shade = Mathf.Clamp01(occlusion(i,k));
                    cut.colours.Add(new Color(shade, shade, shade));
                    cut.uv.Add(.001f * new Vector2(width*j/sides, length*i/(rows-1)));
                    if (i == 0 || j == 0) continue;
                    if (palm && i > ThumbStart && i <= ThumbEnd && j > Radial && j <= Pad) continue;
                    int slot = material(i-1,j-1);
                    int a = index[i-1,j-1], b = index[i-1,j], c = index[i,j-1], d = index[i,j];
                    if (((i+j) & 1) == 0) { Face(slot,a,b,c); Face(slot,c,b,d); }
                    else { Face(slot,a,b,d); Face(slot,a,d,c); }
                }

                int cap = palm ? 0 : rows-1;
                for (int j = 1; j < sides-1; j++)
                {
                    if (palm) Face(Hide,index[cap,0],index[cap,j+1],index[cap,j]);
                    else Face(Hide,index[cap,0],index[cap,j],index[cap,j+1]);
                }
            }

            public void Finish()
            {
                for (int i = 0; i < cut.positions.Count; i++)
                    cut.normals[i] = normals[cut.positions[i]].normalized;
            }
        }

        const int ThumbStart = 3, ThumbEnd = 11, Radial = 30, Pad = 42;
        static float Bell(float x) => Mathf.Exp(-x*x);
        static float Rounded(float x, float n) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), n);

        // The tool passes diagonally from the leading index to the heel
        // of the hand. Cut the channel in the same frame as the wrist pose.
        static readonly Vector3 GuideAxis = Quaternion.Euler(0,GuideAngle,0) * Vector3.right;
        static readonly Vector3 GuideCentre = new(0,-34,86);

        // These cuts use the same sewn boundary and UVs. Only the joints
        // inside it change, so the webs stay closed between finger poses.
        enum Detail { Plain, Hook, Sweep, Regrip, Aim, Spring, Press, BrushHold, Edge, Panel }

        // Profile along the grip, in millimetres from the palm centre.
        static float Barrel(float guide, float along)
        {
            if (guide == 20)
            {
                // Turned brush grip, measured from the swell at y=104 mm.
                if (along < 0) return Mathf.Lerp(15,20.5f,Mathf.InverseLerp(-42,-6,along));
                return Mathf.Lerp(20.5f,16,Mathf.InverseLerp(6,48,along));
            }
            if (guide == 27.5f)
            {
                // The driver's neck tapers under the thumb and index.
                if (along < -30) return Mathf.Lerp(21,22,Mathf.InverseLerp(-47,-30,along));
                if (along < -12) return Mathf.Lerp(22,28,(along+30)/18);
                if (along < 37) return Mathf.Lerp(28,27,(along+12)/49);
                return Mathf.Lerp(27,24,Mathf.InverseLerp(37,43,along));
            }
            if (guide == 21)
                return 22 - 2*Mathf.InverseLerp(-34,22,along) - 3*Mathf.InverseLerp(22,43,along);
            return guide;
        }

        Cut Hand(float curl, bool pinch, bool widePinch = false, bool brace = false, float guide = 0,
            Detail detail = Detail.Plain)
        {
            var cut = new Cut(right);
            var shell = new LeatherShell(cut,right,brace,detail == Detail.Panel);
            var palm = Palm(shell, curl, pinch, guide);
            for (int finger=0; finger<4; finger++)
                Finger(shell, palm, finger, curl, pinch, widePinch, brace, guide, detail);
            Thumb(shell, palm, curl, pinch, widePinch, brace, guide, detail);
            shell.Finish();
            Saddle(cut,palm);
            Band(cut);
            return cut;
        }

        // Four back and four palm strips, connected across the radial and
        // ulnar edges. The hollow on the gripping side clears a 44 mm shaft.
        static Vector3[,] Palm(LeatherShell shell, float curl, bool pinch, float guide)
        {
            float close = pinch ? .46f : curl;
            float[] z = { -16,-3,5,10,15,20,25,31,38,45,52,58,63,67,71,75,79,84,89 };
            float[] width = { 29,34,35,36,37,38,39,40,41,42,44,45,46,47,48,48,48,48,48 };
            float[] depth = { 20,24,24,23,22,22,21,22,23,23,23,22,21,20,19,18,16,15,13 };
            var p = new Vector3[z.Length,72];
            for (int i=0; i<z.Length; i++)
            for (int j=0; j<72; j++)
            {
                float x, y;
                if (j <= 32 || j >= 36 && j <= 68)
                {
                    x = j <= 32 ? 1-j/16f : (j-36)/16f-1;
                    float edge = Mathf.Pow(Mathf.Abs(x),4);
                    y = (j <= 32 ? 1 : -1) * (1-.45f*edge);
                    x *= .936f;
                }
                else
                {
                    float t = ((j-32)%36 - 2) * .5f;
                    int s = j < 36 ? -1 : 1;
                    x = s * (1-.064f*t*t);
                    y = s * t * .55f;
                }
                float distal = Mathf.SmoothStep(0,1,Mathf.InverseLerp(33,90,z[i]));
                float arch = Mathf.Pow(Mathf.Abs(x),2);
                float ulnar = Mathf.Max(0,x);
                float vx = x*width[i] - 2.7f*Bell((z[i]-38)/24);
                float vy = y*depth[i] - distal*(4*arch + 4.5f*ulnar*close);
                float vz = z[i] - distal*(2*arch + 11*ulnar*ulnar)*(1-.68f*close);
                float lane = Mathf.Cos((x/.936f + 1)*Mathf.PI*4);
                float knuckle = Bell((z[i]-84)/12);
                float heel = Bell((z[i]-40)/24);
                if (y > 0)
                {
                    // The four metacarpals fan out under the hide.
                    vy += y * (1.6f*heel - (.4f*heel + (2.3f + 1.2f*close)*knuckle)*lane);
                    vy += 3.1f*Bell((vx+11)/11)*knuckle;
                    vy += y * (1+close*3) * knuckle;
                    vy += .85f * Mathf.Sin(z[i]*.7f + x*3) * Bell((z[i]-18)/8);
                }
                else
                {
                    // Thenar and hypothenar pads with a channel between them.
                    float pads = 12*Bell((x+.61f)/.43f) + 5.6f*Bell((x-.63f)/.34f);
                    vy += y * (heel * (pads-2.2f) - 1.7f*lane*knuckle);
                    vy += y * 2.5f*Bell((vz-56-6*x)/6);
                    float centre = guide > 0 ? GuideCentre.z + vx*GuideAxis.z/GuideAxis.x : 87;
                    float seat = Bell((vz-centre)/23);
                    vy = Mathf.Lerp(vy, -11.8f + y*.45f, close*seat);
                    if (guide > 0)
                    {
                        float across = (vz-centre)*GuideAxis.x;
                        float r = Barrel(guide,vx*GuideAxis.x+(vz-GuideCentre.z)*GuideAxis.z);
                        if (Mathf.Abs(across)<r)
                            vy = Mathf.Max(vy,GuideCentre.y + Mathf.Sqrt(r*r-across*across));
                    }
                }
                p[i,j] = new Vector3(vx,vy,vz);
            }
            shell.Sew(p,222,107,(i,j) =>
                j >= 38 && j <= 64 && i >= 7 && i <= 14 ? Suede :
                (j == 34 || j == 70) && i < 17 ? Welt : Hide,
                (i,j) => i < 4 ? .61f + .075f*i :
                .96f - .18f*Bell((i-17)/2f)*Mathf.Max(0,Mathf.Cos((j<36 ? j : j-36)*Mathf.PI*.25f))
                - (j>=36 && j<=68 ? .09f : 0), true);
            return p;
        }

        static void Finger(LeatherShell shell, Vector3[,] p, int f, float curl, bool pinch, bool widePinch, bool brace, float guide, Detail detail)
        {
            // Each web is shared with its neighbour, including both end vertices.
            int row = p.GetLength(0)-1;
            var root = new Vector3[24];
            int top = 24-f*8, bottom = 36+f*8;
            for (int j=0; j<=8; j++)
            {
                root[j] = p[row,top+j];
                root[12+j] = p[row,bottom+j];
            }
            for (int j=1; j<4; j++)
            {
                root[8+j] = f==0 ? p[row,32+j] : Web(root[8],root[12],j);
                root[24-j] = f==3 ? p[row,72-j] : Web(root[0],root[20],j);
            }
            static Vector3 Web(Vector3 a, Vector3 b, int j) =>
                Vector3.Lerp(a,b,j*.25f) - Vector3.forward * (j==2 ? 2f : 1.35f);

            float x = (f-1.5f)*22.5f;
            float width = f switch { 0 => 11.1f, 1 => 11.3f, 2 => 10.8f, _ => 9.15f };
            float length = f switch { 0 => 0, 1 => 6, 2 => -1, _ => -13 };
            Vector3 start = (root[4]+root[16])*.5f;
            Vector3 first, second, end;
            if (brace)
            {
                // Uncurl from the knuckles. The pads share the plane through
                // both heels of the palm, with a slight arch under each digit.
                float fan = (f-1.4f)*3.8f;
                first = new(x+fan*.45f,-2.5f-.6f*f,128+length*.54f);
                second = new(x+fan,-6-.5f*f,153+length*.85f);
                float pad = f switch { 0 => -14.7f, 1 => -10.7f, 2 => -8f, _ => -7f };
                end = new(x+fan*1.22f,pad,174+length*1.15f-2*f);
            }
            else if (detail == Detail.Panel)
            {
                // Roll the last two fingers in earlier. The little finger
                // stays on the wall, clear of the chassis behind the panel.
                first = new(x,-7-f*2.5f,125+length*.54f);
                second = new(x-(f == 3 ? 1 : 0),-13-f*1.3f,151+length*.85f);
                float pad = f switch { 2 => -16.8f, 3 => -18, _ => -16 };
                end = new(x-(f == 3 ? 1.5f : 0),pad,171+length*1.15f-3.5f*f);
            }
            else if (detail == Detail.Edge)
            {
                // The thumb bears on the enamel. The fingers close around the
                // outside wall, with the index pad highest on the bevel.
                first = new(x+1,-13-f*2,125+length*.46f);
                second = new(x+2-f,-39-f*3,132+length*.62f-3*f);
                end = new(x-2-f*2,-65-f*2,121+length*.8f-5*f);
            }
            else if (detail == Detail.Hook)
            {
                // Hook the middle and ring fingers while the index still
                // clears the collar. The little finger follows the ring.
                (first,second,end) = f switch
                {
                    0 => (new Vector3(-36,-3,128), new Vector3(-38,-15,151), new Vector3(-38,-36,164)),
                    1 => (new Vector3(-11,-9,130), new Vector3(-11,-38,139), new Vector3(-11,-65,120)),
                    2 => (new Vector3(11,-17,121), new Vector3(11,-45,126), new Vector3(10,-66,106)),
                    _ => (new Vector3(36,-16,116), new Vector3(37,-37,122), new Vector3(36,-56,112))
                };
            }
            else if (detail is Detail.Sweep or Detail.BrushHold)
            {
                // Lay the index along the ferrule. The last fingers hook
                // under the wood and hold it while the bristles reverse.
                (first,second,end) = f switch
                {
                    0 => (new Vector3(-35,-5,125), new Vector3(-37,-31,131), new Vector3(-37,-54,116)),
                    1 => (new Vector3(-11,-13,125), new Vector3(-11,-43,123), new Vector3(-11,-64,101)),
                    2 => (new Vector3(11,-20,116), new Vector3(11,-48,111), new Vector3(10,-65,89)),
                    _ => (new Vector3(33,-24,104), new Vector3(32,-46,99), new Vector3(29,-58,80))
                };
                if (detail == Detail.BrushHold)
                {
                    float release = f switch { 0 => 1, 1 => .12f, 2 => .2f, _ => .68f };
                    first += new Vector3(0,3,1)*release;
                    second += new Vector3(0,5,6)*release;
                    end += new Vector3(1,1,13)*release;
                }
            }
            else if (guide > 0)
            {
                // The index guides near the collar. The middle finger
                // supports the shaft, the last two curl progressively sooner.
                (first,second,end) = f switch
                {
                    0 => (new Vector3(-34,-1,126), new Vector3(-34,-26,139), new Vector3(-33,-53,129)),
                    1 => (new Vector3(-11,-14,125), new Vector3(-11,-43,128), new Vector3(-11,-66,106)),
                    2 => (new Vector3(11,-21,116), new Vector3(11,-49,114), new Vector3(10,-68,91)),
                    _ => (new Vector3(34,-25,107), new Vector3(33,-47,104), new Vector3(31,-63,90))
                };
                float spread = Barrel(guide,Vector3.Dot(end-GuideCentre,GuideAxis))-23.5f;
                first += new Vector3(0,spread*.65f,spread*.8f);
                second += new Vector3(0,spread*.3f,spread);
                end += new Vector3(0,-spread,spread*1.4f);
                if (detail == Detail.Regrip)
                {
                    // The thumb and index carry the driver while the other
                    // pads walk back around it on the unloaded half-turn.
                    float give = f switch { 0 => 0, 1 => .52f, 2 => 1, _ => .8f };
                    first += new Vector3(0,5,4)*give;
                    second += new Vector3(1,8,10)*give;
                    end += new Vector3(2,4,21)*give;
                }
            }
            else if (pinch && f==0 && detail != Detail.Plain)
            {
                float gap = detail switch
                {
                    Detail.Aim => 20, Detail.Spring => 6.1f, _ => 4.48f
                };
                first = new(-35,-3,118);
                second = new(-34,-15+gap*.36f,131);
                end = new(-33,-37.3f+gap,131);
            }
            else if (pinch && f==0)
            {
                first = widePinch ? new(-35,-1,125) : new(-35,-4,117);
                second = widePinch ? new(-34,-5,146) : new(-34,-15,130);
                // The closed pads meet on opposite faces of a 5 mm print.
                end = widePinch ? new(-33,-14,157) : new(-33,-37.3f,131);
            }
            else if (pinch)
            {
                first = new(x+.5f*f,-21-3*f,122-5*f);
                second = new(x+.8f-1.4f*f,-48-2*f,110-8*f);
                end = new(x-f*2,-62+2*f,91-8*f);
            }
            else if (curl < .25f)
            {
                float fan = (f-1.4f)*3.8f;
                first = new(x+fan*.45f,-3-4*f,128+length*.54f);
                second = new(x+fan,-12-6*f,150+length*.8f);
                end = new(x+fan*1.22f,-27-7*f,164+length-3*f);
            }
            else if (curl < .75f)
            {
                first = new(x, -8-3*f,125+length*.52f);
                second = new(x+1-f*.55f,-38-4*f,136+length*.63f);
                end = new(x+2-f,-66-2*f,121+length*.87f-f*3);
            }
            else
            {
                first = new(x,-17-2*f+length*.51f,116+length*.32f);
                second = new(x+1-f*.5f,-45-1.4f*f+length*.43f,112+length*.37f);
                end = new(x+2-1.45f*f,-65+f,93-length*.62f-1.5f*f);
            }
            Digit(shell,root,start,first,second,end,width,false,curl,pinch,f,guide);
        }

        static void Thumb(LeatherShell shell, Vector3[,] p, float curl, bool pinch, bool widePinch, bool brace, float guide, Detail detail)
        {
            // Cut a keystone-shaped opening in the radial side. Carry its edge
            // directly into the slanted muscle at the base of the thumb.
            var root = new Vector3[2*(Pad-Radial+ThumbEnd-ThumbStart)];
            int k=0;
            for (int j=Radial; j<Pad; j++) root[k++]=p[ThumbStart,j];
            for (int i=ThumbStart; i<ThumbEnd; i++) root[k++]=p[i,Pad];
            for (int j=Pad; j>Radial; j--) root[k++]=p[ThumbEnd,j];
            for (int i=ThumbEnd; i>ThumbStart; i--) root[k++]=p[i,Radial];

            Vector3 start = new(-35,-13,34), first, second, end;
            if (brace)
            {
                first = new(-64,-18,49);
                second = new(-78,-20,79);
                end = new(-81,-23.8f,103);
            }
            else if (detail == Detail.Panel)
            {
                first = new(-50,-31,46);
                second = new(-48,-46,78);
                end = new(-37,-54,108);
            }
            else if (detail == Detail.Edge)
            {
                first = new(-58,-15,49);
                second = new(-71,-18,76);
                end = new(-73,-20,102);
            }
            else if (detail == Detail.Hook)
            {
                first = new(-58,-32,53);
                second = new(-65,-57,77);
                end = new(-59,-73,101);
            }
            else if (detail is Detail.Sweep or Detail.BrushHold)
            {
                first = new(-50,-38,54);
                second = new(-43,-61,78);
                end = detail == Detail.Sweep ? new(-29,-64,100) : new(-34,-64,99);
            }
            else if (guide > 0)
            {
                float spread = Barrel(guide,-37)-23.5f;
                first = new(-51,-38,53);
                second = new(-44,-63-spread,78);
                end = new(-34,-69-spread,100-spread);
            }
            else if (pinch && detail != Detail.Plain)
            {
                float gap = detail switch
                {
                    Detail.Aim => 21, Detail.Spring => 5.9f, _ => 4.28f
                };
                first = new(-54,-44,58);
                second = new(-47,-66-gap*.62f,96);
                end = new(-34,-61.5f-gap,125);
            }
            else if (pinch)
            {
                first = new(-54,-44,58);
                second = widePinch ? new(-49,-85,99) : new(-47,-66,96);
                end = widePinch ? new(-34,-87,136) : new(-34,-61.5f,125);
            }
            else if (curl < .25f)
            {
                first = new(-58,-28,50);
                second = new(-69,-38,81);
                end = new(-70,-50,104);
            }
            else if (curl < .75f)
            {
                first = new(-53,-38,47);
                second = new(-57,-64,70);
                end = new(-46,-71,94);
            }
            else
            {
                first = new(-47,-40,40);
                second = new(-40,-63,59);
                end = new(-15,-68,67);
            }
            Digit(shell,root,start,first,second,end,13.65f,true,curl,pinch,4,guide,
                clearSpring:detail is Detail.Aim or Detail.Spring or Detail.Press);
        }

        static void Digit(LeatherShell shell, Vector3[] root, Vector3 start, Vector3 first,
            Vector3 second, Vector3 end, float radius, bool thumb, float curl, bool pinch, int finger, float guide,
            bool clearSpring = false)
        {
            int sides = root.Length;
            var p = new Vector3[26,sides];
            var joints = new[] {start,first,second,end};
            Vector3 Centre(float t)
            {
                int i = Mathf.Clamp(Mathf.FloorToInt(t),0,2);
                var a = joints[Mathf.Max(i-1,0)];
                var b = joints[i];
                var c = joints[i+1];
                var d = joints[Mathf.Min(i+2,3)];
                if (i==0) a = b - (thumb ? first-start : Vector3.forward*32);
                if (i==2) d = c + (c-b);
                t -= i;
                return b + .5f*t*(c-a + t*(2*a-5*b+4*c-d + t*(3*(b-c)+d-a)));
            }
            Vector3 prev = (first-start).normalized;
            Vector3 u = thumb ? new Vector3(1,-1,0) : Vector3.right;
            for (int j=0; j<sides; j++) p[0,j] = root[j];
            for (int i=1; i<26; ++i)
            {
                float t = i <= 8 ? i/8f : i <= 15 ? 1+(i-8)/7f : 2+(i-15)/6f;
                t = Mathf.Min(t,3);
                Vector3 axis = (Centre(t+.025f)-Centre(t-.025f)).normalized;
                Vector3 centre = Centre(t);
                u = Vector3.ProjectOnPlane(Quaternion.FromToRotation(prev,axis)*u,axis).normalized;
                Vector3 v = Vector3.Cross(axis,u);
                prev = axis;
                float cap = Mathf.Max(0, i-21) * .366f;
                centre += axis*(Mathf.Sin(cap)*radius*.93f);
                float bend = Bell((t-1)*5.2f) + .67f*Bell((t-2)*6);
                float groove = Bell((t-1.26f)*9) + .87f*Bell((t-2.18f)*10);
                float size = 1.04f - .076f*t + .069f*bend - .05f*groove + .072f*Bell((t-2.8f)*3);
                if (thumb) size += .54f*Bell(t*.87f);
                for (int j=0; j<sides; j++)
                {
                    float theta = (thumb ? 1.2f : 1f/6f)*Mathf.PI + j*2*Mathf.PI/sides;
                    float x = Rounded(Mathf.Cos(theta),.80f);
                    float y = Rounded(Mathf.Sin(theta),.82f);
                    float palm = Mathf.Max(0,-y);
                    float nail = Mathf.Max(0,y);
                    float bulk = .90f + .23f*bend*nail + .18f*palm;
                    // Extra leather rolls above the hinge, underside compresses.
                    float crease = (.38f+.62f*curl)*Mathf.Sin(t*24+1.85f*x)*bend;
                    float width = radius*size*Mathf.Cos(cap);
                    if (thumb) bulk *= 1-.19f*Bell((t-3)/.47f);
                    float ridge = .055f*crease + .078f*Bell((Mathf.Abs(y)-.38f)/.13f);
                    float patch = Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.93f,2.4f,t));
                    float height = width * (bulk + ridge + .105f*patch*palm + .10f*Bell((t-.25f)*4));
                    Vector3 point = centre + u*(x*width) + v*(y*height);
                    float join = Mathf.SmoothStep(0,1,Mathf.Min(1,i/(thumb ? 8f : 4f)));
                    point = Vector3.Lerp(root[j]+(centre-start)*(thumb ? 1 : .81f),point,join);
                    if (thumb && i<8)
                        point += new Vector3(root[j].x,root[j].y*3,0).normalized*(Mathf.Sin(Mathf.PI*i/8)*6);
                    if (!thumb && i < 16)
                    {
                        float lane = (finger-1.5f)*22.5f;
                        point.x = Mathf.Clamp(point.x,lane-11.17f,lane+11.17f);
                    }

                    // Push the inner pads to the cylindrical grip. Only the
                    // leather in contact flattens, keeping the knuckles round.
                    if (!pinch && curl >= .5f)
                    {
                        var hub = new Vector3(point.x,-34,98-13*curl);
                        if (guide > 0) hub = GuideCentre + Vector3.Project(point-GuideCentre,GuideAxis);
                        var direction = point-hub;
                        float clearance = guide > 0 ? Barrel(guide,Vector3.Dot(point-GuideCentre,GuideAxis))
                            : curl > .75f ? 19.9f : thumb ? 27 : finger switch
                        {
                            0 => 32, 3 => 27, _ => 38
                        };
                        float settle = thumb ? 1 : Mathf.SmoothStep(0,1,Mathf.Min(1,i/5f));
                        float pad = .86f*Mathf.Clamp01((clearance + 12-direction.magnitude)/12f);
                        if (guide > 0 && direction.sqrMagnitude < clearance*clearance) pad = 1;
                        if (direction.sqrMagnitude < (clearance+12)*(clearance+12))
                            point = Vector3.Lerp(point, hub + direction.normalized*clearance,settle*pad);
                    }
                    p[i,j] = point;
                }
            }
            if (thumb)
            {
                // Relax the transition from the rectangular cutout into the
                // oval thumb, while pinning the stitches and the first joint.
                var temp = new Vector3[8,sides];
                for (int pass=0; pass<20; pass++)
                {
                    for (int i=1; i<8; i++)
                    for (int j=0; j<sides; j++)
                        temp[i,j] = .25f*(p[i-1,j]+p[i+1,j]+p[i,(j+1)%sides]+p[i,(j+sides-1)%sides]);
                    for (int i=1; i<8; i++)
                    for (int j=0; j<sides; j++) p[i,j] = temp[i,j];
                }
                for (int i=1; i<8; i++)
                for (int j=0; j<sides; j++)
                {
                    float bulge = Mathf.Sin(Mathf.PI*i/8);
                    p[i,j].z -= 5*Bell((j-31)/4f)*bulge;
                    p[i,j].x -= (pinch ? 7 : curl*4)*Bell((j-28)/7f)*bulge;
                }
                // Retract the base of the thumb around the spring hinge.
                // Leave both the sewn web and the pad on the brass ribs fixed.
                if (clearSpring)
                {
                    for (int i=1; i<18; i++)
                    {
                        float lift = Mathf.SmoothStep(0,1,1-Mathf.Abs(i-9)/9f);
                        for (int j=0; j<sides; j++)
                            p[i,j] += new Vector3(0,-11,-7)*lift;
                    }
                }
            }
            shell.Sew(p,2*Mathf.PI*radius,thumb ? 110 : 98,
                (i,j) => thumb ? (i<=3 ? Welt : i<11 ? Suede : Hide)
                    : j>=11 && j<21 && i>=4 ? Suede :
                    (j==10 || j==21) && i>=2 && i<=21 ? Welt : Hide,
                (i,j) => {
                    float side = Mathf.Cos(j*2*Mathf.PI/sides + Mathf.PI/6);
                    float web = Mathf.Pow(Mathf.Abs(side),4) * Mathf.Clamp01(1-i/17f);
                    float seam = i==10 || i==16 ? .11f : 0;
                    return .99f - (thumb ? .055f : .29f)*web - seam -
                        (i<3 ? .035f : 0) - (i>19 && finger==0 ? .025f : 0);
                });
        }

        static void Saddle(Cut cut, Vector3[,] palm)
        {
            // Soft darts taper into the skin. Each is locked with a short
            // transverse stitch before the leather flexes over the knuckles.
            for (int k=-1; k<=1; ++k)
            {
                int lane = 16+k*7;
                var ridge = new Ring[10];
                for (int r=0; r<10; ++r)
                {
                    float u = r/9f;
                    Vector3 p = palm[5+r,lane];
                    p.x -= (1-u)*k*2;
                    p.y -= .5f;
                    float w = Mathf.Sin(Mathf.PI*u);
                    ridge[r] = new Ring(p,.65f+2.05f*w, .43f+1.34f*w);
                }
                cut.Loft(Hide,10,ridge);
                for (int r=1; r<=8; r+=7)
                {
                    Ring s = ridge[r];
                    var run = new Vector3(s.width+.74f,0,.24f*k);
                    cut.Seam(Thread,.39f,Vector3.forward,
                        s.p-run, s.p+Vector3.up*(s.depth+.4f), s.p+run);
                }
            }
            // Topstitch along the curved edge of the thumb saddle.
            for (int k=1; k<10; k++)
            {
                int j = Radial-2;
                Vector3 a = palm[k+1,j], b = palm[k+2,j];
                var bias = new Vector3(-.33f,.4f,0);
                cut.Seam(Thread,.48f,Vector3.right, a+bias, Vector3.Lerp(a,b,.63f)+bias);
            }
        }

        static void Band(Cut cut)
        {
            // Bound leather wrist with a second folded edge and a press stud.
            cut.Loft(Hide,40,new Ring[]
            {
                new(-28,32,23,.50f),new(-28.4f,36,26,.7f), new(-26,39,29,.74f), new(-24.5f,41,31,.93f),
                new(-23,41.4f,31.4f), new(-21,41,31), new(-20,40,30,.85f),
                new(-18.8f,40.6f,30.6f), new(3,38.8f,27),
                new(5.2f,38,26,.74f), new(6,39.4f,27.2f), new(8,39.5f,27.2f),
                new(9,38.2f,26.3f,.9f), new(10,35.8f,22.5f,.53f)
            },.85f, panel:(i,j) => i is 0 or 1 or 2 or 5 or 8 or 12 ? Welt :
                i is 3 or 4 or 9 or 10 ? Suede : Hide);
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
            // An overlapping pull tab and a rolled brass snap above the wrist.
            cut.Loft(Suede,20,new Ring[]
            {
                new(new Vector3(-14,25,-6),10,1.7f),new(new Vector3(-6,27,-6),10.7f,1.9f),
                new(new Vector3(4,27.5f,-6),10.7f,2.1f),new(new Vector3(16,26,-6),10,2.35f),
                new(new Vector3(22,24,-6),9.6f,2.4f),new(new Vector3(26,22,-6),7.4f,2.15f),
                new(new Vector3(29,19,-6),4.8f,1.35f),new(new Vector3(30,17,-6),1.8f,1.25f)
            },.55f,Vector3.back,(i,j)=> j is 1 or 10 ? Welt : Suede);
            Stud(cut, new(19,27,-6), new(.36f,1,.14f),5.9f);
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

    }
}
