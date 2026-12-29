using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        const float GullShin=.072f, GullTarsus=.078f;
        const int Rose=0xb16050, Coral=0xe38e72, Salmon=0xf1aa85;
        sealed class GullLeg
        {
            public Transform shin, shank, foot;
            public Mesh skin;
            public Vector3[] open, round, oak, pose;
            public float grip=-1, tuck=-1;
            public bool wood;
        }
        readonly GullLeg[] gullLegs={new(),new()};

        void BuildGullFeet()
        {
            for(int i=0;i<2;i++)
            {
                var leg=gullLegs[i];
                int side=i*2-1;
                // Sections in millimetres, running down each limb from its joint.
                void Section(float depth,float width,float radius,int paint,bool join=true)
                    => Ring(Vector3.down*(.001f*depth),Vector3.right*(.001f*width),
                        Vector3.forward*(.001f*radius),12,Tint(paint,.27f),join);
                Section(0,18,19,0xb6b1a9,false);
                Section(26,17,16,0xd8d6ce);
                Section(43,13,12,0xc6c1ba);
                Section(48,10,10,0xded9ce);
                Section(49,8,8,0x984836);
                Section(62,7.4f,6.5f,Coral);
                Section(69,9,8,Salmon);
                Section(75,8,7,Coral);
                Section(80,3,3,Rose);
                Ends(0,12);
                leg.shin=Finish(bird,"Feathered leg and hock");

                Section(-3,8,7,Rose,false);
                Section(5,8.5f,7.5f,Coral);
                Section(10,6.8f,6,Salmon);
                Section(29,5.8f,5.3f,Coral);
                Section(58,5.6f,5,Coral);
                Section(69,6.6f,6,Salmon);
                Section(77,7,7,Rose);
                Ends(0,12);
                if(side>0)
                {
                    int first=positions.Count;
                    Section(19,7,6.8f,0x585948,false);
                    Section(20,8.2f,7.8f,0x97c8b0);
                    Section(21,8.3f,7.9f,0x428d89);
                    Section(29,8.3f,7.9f,0x307173);
                    Section(30,8,7.6f,0xb0b498);
                    Section(31,7,6.7f,0x5d553f);
                    Ends(first,12);
                }
                leg.shank=Finish(bird,side>0?"Sea glass leg band":"Tarsus");
                BuildGullWeb(leg,side);
            }
        }

        // Unroll the rail along the toes. Its circumference is a 20-sided tube,
        // the wooden sleeve has a 45 degree cut limited by Box's bevel clamp.
        static Vector3 GullContact(Vector3 sole,bool wood)
        {
            float s=sole.z;
            if(wood)
            {
                float over=Max(0,Abs(s)-(.054f-.026f*.87f));
                return new(sole.x,sole.y-.707107f*over,s-Sign(s)*.292893f*over);
            }
            const float step=PI/10;
            float edge=s/(.072f*Sin(step*.5f)), k=Floor(edge);
            Vector3 Radial(float a) => new(0,Cos(a),Sin(a));
            return new Vector3(sole.x,-.036f,0)+(.036f+sole.y)*
                Vector3.Lerp(Radial(step*k),Radial(step*(k+1)),edge-k);
        }

        static Vector3 GullPad(int side) => new(.01f-side*.018f,.0065f,.017f*side);

        // Sub-centimetre contact is smaller than a directional shadow texel.
        // Conform a single patch to the same sections that support the toes.
        Material contactInk;
        Mesh pipeShadow, oakShadow;
        MeshFilter toeSurface;
        Transform toeShadow;

        void BuildToeShadow()
        {
            toeShadow=Group(habitat,"Contact at the rail");
            contactInk=new Material(Resources.Load<Shader>("GullContact"));
            toeSurface=toeShadow.gameObject.AddComponent<MeshFilter>();
            var renderer=toeShadow.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=contactInk;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            pipeShadow=Patch(false);
            oakShadow=Patch(true);

            Mesh Patch(bool wood)
            {
                float half=.054f-.026f*.87f;
                float step=.072f*Sin(PI/20);
                float[] rows=wood ? new[]{-.062f,-half,half,.062f}
                    : new[]{-5*step,-4*step,-3*step,-2*step,-step,0,step,2*step,3*step,4*step,5*step};
                var uv=new Vector2[rows.Length*2];
                for(int i=0;i<uv.Length;i++)
                {
                    uv[i]=new(i%2==0 ? -.16f : .18f,rows[i/2]);
                    positions.Add(GullContact(new(uv[i].x,.00045f,uv[i].y),wood));
                    if(i<2 || i%2==0) continue;
                    Face(i-3,i-1,i);
                    Face(i-3,i,i-2);
                }
                var patch=new Mesh {name=wood?"Oak footprint":"Pipe footprint"};
                meshes.Add(patch);
                patch.SetVertices(positions);
                patch.SetUVs(0,uv);
                patch.SetTriangles(faces,0);
                patch.UploadMeshData(true);
                positions.Clear();faces.Clear();
                return patch;
            }
        }

        void BuildGullWeb(GullLeg leg,int side)
        {
            Oval(Vector3.zero,new(.010f,.0067f,.008f),Coral,10);
            Shaft(new(-.003f,0,0),new(-.014f,-.001f,.001f*side),.0033f,Rose,8,.0025f);
            Shaft(new(-.014f,-.001f,.001f*side),new(-.019f,-.0059f,.002f*side),.0024f,0x53372e,8,.0004f);
            // Three tapered digits. The outer toe turns farther around the bar.
            Vector3 Toe(int j,float u)
            {
                float length=j==0?.059f:j>0?.048f:.045f;
                float spread=j==0?.004f:j>0?.026f:-.014f;
                return new(length*u,-.0033f+.0033f*(1-u)*(1-u)+.0006f*Sin(u*PI*3),
                    side*spread*u);
            }
            for(int j=-1;j<=1;j++)
            {
                int first=positions.Count;
                void Joint(float t,float r,int paint)
                    => Ring(Toe(j,t),Vector3.up*r,Vector3.forward*(1.08f*r),
                        8,Tint(paint,.28f),t>0);
                Joint(0,.0047f,Coral);
                Joint(.24f,.0041f,Salmon);
                Joint(.45f,.0034f,Coral);
                Joint(.61f,.0037f,Salmon);
                Joint(.77f,.0032f,Coral);
                Joint(.93f,.0035f,Salmon);
                Joint(1,.0027f,Rose);
                Ends(first,8);
                Vector3 nail=Toe(j,1);
                first=positions.Count;
                for(int k=0;k<5;k++)
                {
                    float t=.25f*k, r=.0026f-.00232f*t*t;
                    Vector3 p=nail+new Vector3(.009f*t,-.0033f*t*t*t,.002f*j*side*t);
                    Ring(p,new Vector3(r*t*t,r,0),Vector3.forward*(r*.88f),8,
                        Tint(k<2?0x684235:0x362826,.44f),k!=0);
                }
                Ends(first,8);
            }
            // Scalloped, slightly cupped membranes with a lighter leading rim.
            for(int j=-1;j<1;j++)
            for(int layer=-1;layer<=1;layer+=2)
            for(int row=0;row<=5;row++)
            for(int col=0;col<=4;col++)
            {
                float v=col*.25f, bow=4*v*(1-v);
                float t=Lerp(.1f,.95f-.19f*bow,row*.2f);
                Vector3 p=Vector3.Lerp(Toe(j,t),Toe(j+1,t),v);
                p.y+=layer*.0007f-.0011f*bow;
                positions.Add(p);
                colours.Add(Tint(row==5?Salmon:layer<0?Rose:0xcf765d,.23f));
                if(col==0 || row==0) continue;
                int a=positions.Count-1, b=a-6;
                if(layer==side) {Face(b,a-5,a);Face(b,a,a-1);}
                else {Face(b,a,a-5);Face(b,a-1,a);}
                // Close the thin outer rim between the two 6 x 5 patches.
                if(row==5 && layer==1)
                {
                    if(side>0) {Face(a-1,a,a-31);Face(a,a-30,a-31);}
                    else {Face(a-1,a-31,a);Face(a,a-31,a-30);}
                }
            }

            leg.foot=Group(bird,"Palmate toes");
            leg.skin=GullSkin(leg.foot,out leg.open,out leg.pose);
            leg.oak=new Vector3[leg.open.Length];
            leg.round=new Vector3[leg.open.Length];
            Vector3 pad=GullPad(side);
            Vector3 oakOrigin=GullContact(pad,true), railOrigin=GullContact(pad,false);
            for(int k=0;k<leg.open.Length;k++)
            {
                leg.oak[k]=GullContact(pad+leg.open[k],true)-oakOrigin;
                leg.round[k]=GullContact(pad+leg.open[k],false)-railOrigin;
            }
        }

        void PoseGullFeet(float tuck,float reach,float grip,float weight)
        {
            bool wood=weather.Progress.oakRail;
            for(int i=0;i<2;i++)
            {
                int side=2*i-1;
                var leg=gullLegs[i];
                Vector3 knee=breast.localPosition+breast.localRotation*
                    new Vector3(.018f-.006f*side,.133f,.024f*side);
                Vector3 planted=GullContact(GullPad(side),wood);
                float sweep=Lerp(reach*.54f,-1.36f,tuck);
                Vector3 loose=knee+new Vector3(.14f*Sin(sweep),-.14f*Cos(sweep),side*.004f);
                Vector3 pad=Vector3.Lerp(loose,planted,grip);
                // Solve the hock backwards from a stationary palm. The slight
                // lateral shift carries the bird's weight over the loaded foot.
                Vector3 axis=pad-knee;
                float span=axis.magnitude;
                axis/=span;
                float along=(span*span+GullShin*GullShin-GullTarsus*GullTarsus)/(2*span);
                Vector3 back=Vector3.Cross(axis,Vector3.forward).normalized;
                back=Quaternion.AngleAxis(grip*(4*side+6*weight),axis)*back;
                Vector3 hock=knee+axis*along+back*Sqrt(Max(0,GullShin*GullShin-along*along));
                void SetBone(Transform limb,Vector3 a,Vector3 b,float length)
                {
                    limb.localPosition=a;
                    limb.localRotation=Quaternion.FromToRotation(Vector3.down,b-a);
                    limb.localScale=new(1,(b-a).magnitude/length,1);
                }
                SetBone(leg.shin,knee,hock,GullShin);
                SetBone(leg.shank,hock,pad,GullTarsus);
                leg.foot.localPosition=pad;
                leg.foot.localRotation=Quaternion.Euler(0,0,(1-grip)*Lerp(
                    reach>0?10*reach:80*reach,-163,tuck));
                if(leg.grip==grip && leg.tuck==tuck && leg.wood==wood) continue;
                leg.grip=grip;
                leg.tuck=tuck;
                leg.wood=wood;
                var curved=wood?leg.oak:leg.round;
                for(int k=0;k<leg.pose.Length;k++)
                {
                    Vector3 p=leg.open[k];
                    p.z*=1-.43f*tuck;
                    leg.pose[k]=Vector3.Lerp(p,curved[k],grip);
                }
                leg.skin.SetVertices(leg.pose);
                leg.skin.RecalculateBounds();
                leg.skin.RecalculateNormals();
            }
        }
    }
}
