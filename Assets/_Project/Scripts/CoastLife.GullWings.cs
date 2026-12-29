using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        GullWing nearWing, farWing;

        void BuildGullWings()
        {
            nearWing=new GullWing(this,1);
            farWing=new GullWing(this,-1);
        }

        void PoseGullWings(float open,float flap,float flex,float brake,float roll,float ruffle)
        {
            nearWing.Pose(open,flap+roll,flex,brake,ruffle);
            farWing.Pose(open,flap-roll,flex,brake,0);
        }

        // One continuous leading edge and two overlapping fans on each side.
        // Work on +Z, then mirror both winding and positions across the bird.
        sealed class GullWing
        {
            const int Sections=17, Around=12;
            const int Secondary=13, Greater=9, Lesser=7, Primary=10, Hand=7, Lining=11;
            const int Feathers=Secondary+Greater+Lesser+Primary+Hand+Lining;
            // Stations along a curved quill. Extra rings define the terminal
            // white cap and the enclosed white mirror on the outer primaries.
            static readonly float[] length={0,.24f,.47f,.64f,.75f,.81f,.85f,.90f,.94f,.97f,.985f,1};
            static readonly float[] breadth={.24f,.85f,1,.955f,.88f,.81f,.72f,.59f,.47f,.33f,.24f,.014f};
            static readonly Vector3 joint=new(.05f,.215f,.048f);
            static readonly Vector3 wrist=new(.094f,.239f,.334f);
            readonly Mesh mesh;
            readonly int sign;
            readonly Vector3[] points=new Vector3[Around*(Sections+length.Length*Feathers)];
            readonly float[] arc=new float[Around], depth=new float[Around];
            Quaternion shoulder, hand;
            float unfold,fan,lift,spread;
            bool parked;
            int next;

            public GullWing(CoastLife owner,int side)
            {
                sign=side;
                string label=side>0 ? "Port primaries" : "Starboard primaries";
                mesh=new Mesh {name=label};
                mesh.MarkDynamic();
                owner.meshes.Add(mesh);
                var part=Group(owner.breast,label);
                part.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterial=owner.coating;

                for(int i=0;i<Around;i++)
                {
                    arc[i]=Cos(2*PI*i/Around);
                    depth[i]=Sin(2*PI*i/Around);
                }
                var pigment=new Color[points.Length];
                var faces=new System.Collections.Generic.List<int>(points.Length*6);
                int at=0;
                void Shell(int count)
                {
                    void Triangle(int a,int b,int c)
                    {
                        faces.Add(a);
                        faces.Add(sign>0 ? b : c);
                        faces.Add(sign>0 ? c : b);
                    }
                    int end=at+(count-1)*Around;
                    for(int i=at;i<end;i++)
                    {
                        int j=(i+1)%Around==0 ? i+1-Around : i+1;
                        Triangle(i,j,j+Around);
                        Triangle(i,j+Around,i+Around);
                    }
                    for(int i=1;i<Around-1;i++)
                    {
                        Triangle(at,at+i+1,at+i);
                        Triangle(end,end+i,end+i+1);
                    }
                    at=end+Around;
                }

                for(int i=0;i<Sections;i++)
                for(int j=0;j<Around;j++)
                    pigment[i*Around+j]=Color.Lerp(Tint(0xc5c9c8,.16f),Tint(0x81909e,.17f),
                        SmoothStep(0,1,.64f+depth[j]));

                Shell(Sections);
                // Vary the value along each vane, with softer pale underwings
                // and a small occlusion gradient where the next tier overlaps.
                void Paint(int count,int baseColour,bool primary=false)
                {
                    for(int i=0;i<count;i++)
                    {
                        Color baseTint=Tint(baseColour,.16f);
                        Color underside=Tint(0xd3d6d2,.12f);
                        Color ebony=Tint(0x212b37,.14f), ivory=Tint(0xf2f0e7,.17f);
                        for(int k=0;k<length.Length;k++)
                        for(int j=0;j<Around;j++)
                        {
                            float h=depth[j], t=length[k];
                            float top=SmoothStep(0,1,.6f+h);
                            Color c=Color.Lerp(underside,baseTint,top);
                            if(primary && i>=3)
                            {
                                float black=SmoothStep(0,1,(t-.68f+.053f*(i-3))/.15f);
                                c=Color.Lerp(c,ebony,black);
                                int spot=i==7 ? 6 : i==8 ? 7 : 8;
                                if(i>=7 && (k==spot || k==spot+1) && Abs(arc[j])<.91f)
                                    c=Color.Lerp(c,ivory,Abs(arc[j])<.52f ? 1 : .76f);
                                if(i>=6 && t>=.985f) c=ivory;
                            }
                            else if(primary && t>.94f) c=Color.Lerp(c,ivory,.68f);
                            float tone=.69f+.24f*t+.10f*Abs(h)+.036f*Cos(i*2.4f);
                            c.r*=tone; c.g*=tone; c.b*=tone;
                            pigment[at+k*Around+j]=c;
                        }
                        Shell(length.Length);
                    }
                }
                Paint(Secondary,0x687887);
                Paint(Greater,0x7b8998);
                Paint(Lesser,0x909eac);
                Paint(Primary,0x657381,true);
                Paint(Hand,0x748498);
                Paint(Lining,0xc5cbd0);
                mesh.vertices=points;
                mesh.colors=pigment;
                mesh.SetTriangles(faces,0);
                var uv=new Vector3[points.Length];
                Pose(1,0,0,0,0);
                Measure(uv);
                Pose(0,0,0,0,0);
                Measure(uv);
                mesh.SetUVs(0,uv);
            }

            // A fixed chart halfway between flying and resting dimensions.
            // X = feather ID + arc length in metres, Y = signed offset from
            // its shaft. Z tags feathers, leaving the leading edge unmarked.
            void Measure(Vector3[] uv)
            {
                int index=Sections*Around;
                for(int i=0;i<Feathers;i++)
                {
                    float u=i;
                    Vector3 previous=default;
                    for(int k=0;k<length.Length;k++,index+=Around)
                    {
                        Vector3 span=points[index]-points[index+Around/2];
                        Vector3 centre=points[index]-.5f*span;
                        if(k>0) u+=Vector3.Distance(previous,centre);
                        previous=centre;
                        float radius=span.magnitude*.5f;
                        for(int j=0;j<Around;j++)
                            uv[index+j]+=new Vector3(u,radius*(arc[j]+.12f),1)*.5f;
                    }
                }
            }

            // q runs from shoulder to carpus. d follows the chord, from
            // the rounded front to the tips of the secondaries. At rest
            // this surface curls around the rib cage under the scapulars.
            Vector3 Surface(float q,float d,out Vector3 normal)
            {
                float a=q*2.35f;
                float y=Cos(a), z=Sin(a);
                float q2=q*q, q4=q2*q2;
                float x=LerpUnclamped(.084f-.157f*q4,-.166f+.045f*q4,d);
                float u=(.088f-x)/.27f;
                float tuck=.023f*SmoothStep(1,0,q/.39f);
                Vector3 folded=new(x,.212f-tuck+.058f*y-(.052f+.028f*y)*u*u+lift,
                    .005f+.085f*z*(1-.55f*u*u)+lift);
                float leading=.099f-.048f*SmoothStep(0,1,q*2.6f)+.077f*SmoothStep(0,1,(q-.37f)*1.59f)
                    -.017f*SmoothStep(0,1,(q-.88f)/.12f);
                float trailing=-.112f-.041f*Sin(q*PI)+.039f*q;
                Vector3 extended=new(LerpUnclamped(leading,trailing,d),
                    .223f+.022f*q-.014f*Sin(PI*q)+.007f*Sin(PI*d)-.013f*d,
                    .026f+.311f*q+.005f*d);
                normal=Vector3.Lerp(new Vector3(.09f,y,z),Vector3.up,unfold).normalized;
                return Vector3.Lerp(folded,extended,unfold);
            }

            void Section(Vector3 centre,Vector3 width,Vector3 height)
            {
                for(int j=0;j<Around;j++)
                {
                    Vector3 p=centre+width*arc[j]+height*depth[j];
                    points[next++]=new(p.x,p.y,p.z*sign);
                }
            }

            // The shoulder drives the stroke. The hand trails it at the
            // wrist, while the elbow pitches the airfoil to brake the bird.
            Vector3 Place(Vector3 p,bool distal=false)
            {
                if(distal) p=wrist+hand*(p-wrist);
                return joint+shoulder*(p-joint);
            }

            void Blade(Vector3 a,Vector3 b,Vector3 c,Vector3 normal,float width,float thick)
            {
                // Quadratic centreline, head to tip. Bias the vanes a little
                // to one side of the shaft so the overlaps aren't symmetric.
                Vector3 axis=(c-a).normalized;
                Vector3 across=Vector3.Cross(normal,axis).normalized;
                Vector3 up=Vector3.Cross(axis,across);
                for(int k=0;k<length.Length;k++)
                {
                    float t=length[k], left=1-t;
                    Vector3 centre=a*(left*left)+b*(2*left*t)+c*(t*t);
                    float w=width*breadth[k];
                    Section(centre+across*(w*.12f),across*w,up*(thick*breadth[k]));
                }
            }

            void Arm(int count,float from,float to,float height)
            {
                float halfWidth=Lerp(.134f,.244f,unfold)/count;
                for(int i=0;i<count;i++)
                {
                    float t=(i+.5f)/count;
                    float ripple=Sin(i*2.43f+to);
                    float baseQ=Lerp(.025f+.80f*t,t,unfold);
                    float endQ=Lerp(.155f+.86f*t,.044f+.976f*t,unfold);
                    Vector3 a=Surface(baseQ,from,out _);
                    Vector3 b=Surface((baseQ+endQ)*.5f,(from+to)*.5f,out var mid);
                    Vector3 c=Surface(endQ,to+.029f*ripple,out var tip);
                    var n=(mid+tip).normalized;
                    float loft=height<0 ? -.021f : .0085f;
                    Blade(Place(a+mid*(height<0 ? -.004f : .004f)),Place(b+mid*(height+loft)),
                        Place(c+tip*(height+.0013f*ripple)),shoulder*n,halfWidth,.0035f);
                }
            }

            void Fingers(int count,bool coverts)
            {
                for(int i=0;i<count;i++)
                {
                    float t=(float)i/(count-1);
                    // P1 points back from the wrist. P9 and P10 stretch
                    // the leading edge into the gull's characteristic point.
                    Vector3 tucked=new(-.181f-.131f*t*(.42f+.58f*t),
                        .158f+.013f*t*t*t+lift,.047f-.031f*t*t*t+lift);
                    Vector3 splayed=new(-.104f-.020f*Sin(PI*t)+.084f*t*t*t,
                        .22f+.021f*t+.018f*spread,.363f+.320f*t+.021f*Sin(PI*t));
                    Vector3 a=Surface(.68f+.206f*t,.62f-.52f*t,out _);
                    Vector3 c=Vector3.Lerp(tucked,splayed,fan);
                    // The long feathers sweep aft until the wrist is clear.
                    c.x-=.158f*Sin(PI*fan);
                    c.y-=.035f*t*Sin(PI*fan);
                    Vector3 b=(a+c)*.5f+Vector3.Lerp(
                        new Vector3(0,.012f,.011f),new Vector3(.006f+.081f*t,.024f,-.034f),fan);
                    var normal=Vector3.Lerp(new Vector3(0,.48f,.88f),Vector3.up,SmoothStep(0,1,fan*3)).normalized;
                    float w=Lerp(.009f,.036f-.009f*t,fan);
                    if(coverts)
                    {
                        c=Vector3.Lerp(b,c,.31f+.03f*Sin(i*2.8f))+normal*.006f;
                        b=(a+c)*.5f+normal*.013f;
                        b.x-=.007f*fan;
                        c.x-=.008f*fan;
                        w*=1.14f;
                    }
                    Blade(Place(a),Place(b,true),Place(c,true),shoulder*(hand*normal),w,
                        coverts ? .0044f : .0027f);
                }
            }

            public void Pose(float open,float angle,float flex,float brake,float ruffle)
            {
                bool resting=open<=0 && ruffle<=0;
                if(parked && resting) return;
                parked=resting;
                unfold=SmoothStep(0,1,open*1.17f);
                fan=SmoothStep(0,1,(open-.13f)*1.15f);
                lift=.009f*ruffle;
                spread=brake*unfold;
                var twist=Quaternion.AngleAxis(25*spread,Vector3.forward);
                shoulder=Quaternion.AngleAxis(-angle*unfold,Vector3.right)*twist;
                hand=Quaternion.AngleAxis((12-22*flex-7*brake)*fan,Vector3.right);
                next=0;
                for(int j=0;j<Sections;j++)
                {
                    float q=(float)j/(Sections-1);
                    Vector3 front=Surface(q,0,out var n);
                    Vector3 back=Surface(q,.775f,out _);
                    float h=.002f+.014f*Sin(PI*q);
                    Section(Place((front+back)*.5f),shoulder*((front-back)*.5f),shoulder*(n*h));
                }
                Arm(Secondary,.16f,1.08f,.006f);
                Arm(Greater,.04f,.77f,.013f);
                Arm(Lesser,.015f,.485f,.017f);
                Fingers(Primary,false);
                Fingers(Hand,true);
                Arm(Lining,.16f,.875f,-.010f);
                mesh.SetVertices(points);
                mesh.RecalculateBounds();
                mesh.RecalculateNormals();
            }
        }
    }
}
