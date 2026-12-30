using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        // Model dimensions and joint solves use millimetres. The route, ground
        // probe, mesh and the shader's rest coordinates all use local metres.
        const float CrabStep=32;
        Transform crab;
        Mesh crabMesh;
        System.Func<Vector3,float> crabGroundY;
        Vector3[] crabRest, crabNormals, crabPose, crabBentNormals;

        // Contiguous rigid ranges share one material and one dynamic mesh.
        struct CrabPart
        {
            public int start, end;
            public Vector3 pivot, axis;
        }
        CrabPart shell;
        readonly CrabPart[] crabLegs=new CrabPart[24], claws=new CrabPart[2],
            pincers=new CrabPart[2], feelers=new CrabPart[2], eyeStalks=new CrabPart[2];

        CrabPart CrabRange(int start,Vector3 pivot=default,Vector3 axis=default)
            =>new(){start=start,end=positions.Count,pivot=pivot,axis=axis};

        void BuildCrab(Transform root,Material coating)
        {
            crab=Group(root,"Shore crab");
            BuildCarapace();
            shell=CrabRange(0);
            for(int side=0;side<2;side++) BuildChela(side);
            for(int i=0;i<8;i++)
            {
                CrabStride(i,0,0,Vector3.zero,Quaternion.identity,out var hip,out var elbow,out var ankle,out var tip);
                float size=i%4==3 ? .84f : 1;
                crabLegs[3*i]=CrabLimb(hip,elbow,4.6f*size,0);
                crabLegs[3*i+1]=CrabLimb(elbow,ankle,3.5f*size,1);
                crabLegs[3*i+2]=CrabLimb(ankle,tip,2.36f*size,2);
            }

            crabMesh=new Mesh{name="Shore crab • carapace, chelae and walking legs"};
            crabMesh.MarkDynamic();
            meshes.Add(crabMesh);
            crabRest=positions.ToArray();
            crabPose=new Vector3[crabRest.Length];
            crabBentNormals=new Vector3[crabRest.Length];
            // Calculate normals once, before scaling down the small teeth.
            crabMesh.SetVertices(crabRest);
            crabMesh.SetTriangles(faces,0,false);
            crabMesh.SetColors(colours);
            crabMesh.RecalculateNormals();
            crabNormals=crabMesh.normals;
            for(int i=0;i<crabRest.Length;i++) crabPose[i]=crabRest[i]*.001f;
            crabMesh.SetUVs(0,crabPose);
            positions.Clear();
            colours.Clear();
            faces.Clear();
            PoseCrab(0,0,0,0);
            crabMesh.bounds=new Bounds(new(0,.030f,.010f),new(.240f,.100f,.182f));
            crab.gameObject.AddComponent<MeshFilter>().sharedMesh=crabMesh;
            crab.gameObject.AddComponent<MeshRenderer>().sharedMaterial=coating;
        }

        void BuildCarapace()
        {
            // A pale, tucked-under belly, a dark seam below the lip, then the
            // paired branchial lobes. The five marginal teeth face forward.
            const int steps=96;
            Color umber=Tint(0x382e24,.30f), russet=Tint(0x6b4831,.43f);
            Color honey=Tint(0x84704b,.42f), sand=Tint(0xa48b62,.38f);
            void Row(float radius,float y,Color baseColour)
            {
                int first=positions.Count;
                Ring(new(0,y,-2),Vector3.right*(47*radius),Vector3.back*(33*radius),
                    steps,baseColour,first>0);
                for(int i=first;i<positions.Count;i++)
                {
                    Vector3 p=positions[i];
                    float a=(i-first)*(2*PI/steps);
                    float f=-Sin(a), margin=SmoothStep(0,1,(radius-.71f)*3.5f);
                    float rake=Repeat(Abs(Atan2(Sin(a),Abs(Cos(a))))*5.1f+.28f,1);
                    float teeth=margin*SmoothStep(0,1,(f+.11f)*7)*SmoothStep(1,0,(f-.76f)*5)
                        *(rake-.38f);
                    p.x*=1+.135f*f-.125f*Max(0,-f)+.061f*teeth;
                    float socket=Abs(p.x)-15;
                    p.z+=1.25f*teeth+radius*Max(0,f)*(.96f*Cos(9*a)-3.1f*Exp(-.105f*socket*socket));
                    float x=Abs(p.x), z=p.z;
                    float mottling=.61f*PerlinNoise(p.x*.121f+14,z*.11f+6)
                                  +.39f*PerlinNoise(p.x*.32f+9,z*.32f+8);
                    Color c=baseColour;
                    if(y>=27)
                    {
                        float crown=SmoothStep(1,0,(radius-.67f)*3.3f);
                        float crease=x-12-.29f*z-.015f*z*z;
                        float groove=Exp(-.26f*crease*crease)*SmoothStep(1,0,(-z-12)*.09f);
                        float lobe=Exp(-.007f*((x-24)*(x-24)+.54f*z*z));
                        float mark=z+7+.016f*x*x;
                        groove+=.66f*Exp(-.18f*mark*mark)*SmoothStep(1,0,(x-8)*.076f);
                        p.y+=crown*(1.64f*lobe-1.18f*groove)+.63f*(mottling-.5f)+.72f*teeth;
                        float blotch=SmoothStep(0,1,(mottling-.52f)*6.3f);
                        c=Color.Lerp(c,umber,.76f*blotch+.31f*groove);
                        float fleck=SmoothStep(1,0,(mottling-.28f)*10);
                        c=Color.Lerp(c,honey,.61f*fleck+.38f*lobe);
                        // Paired ocelli behind the eyes. The uneven rim breaks
                        // up into small pale flecks along the growing edge.
                        float patch=x-21+.17f*z;
                        float spot=.047f*patch*patch+.081f*(z-9)*(z-9)+1.67f*(mottling-.5f);
                        c=Color.Lerp(c,umber,.86f*SmoothStep(1,0,spot-.26f));
                        c=Color.Lerp(c,honey,.48f*SmoothStep(1,0,Abs(spot-1.38f)*1.34f));
                        c=Color.Lerp(c,sand,margin*Max(0,teeth)*1.32f);
                    }
                    positions[i]=p;
                    colours[i]=c;
                }
            }
            Row(.16f,11.7f,umber);
            Row(.59f,12.3f,sand);
            Row(.84f,17.3f,Tint(0x765136,.33f));
            Row(.93f,23.5f,umber);
            Row(.984f,25.2f,Tint(0x422b29,.36f));
            Row(1,26.6f,honey);
            Row(.98f,28.3f,Tint(0x795737,.42f));
            for(int j=0;j<13;j++)
            {
                float r=.935f-j*.075f;
                Row(r,30.8f+9.1f*(1-r*r),Color.Lerp(russet,umber,.45f*r));
            }
            Ends(0,steps);
            for(int s=-1;s<=1;s+=2)
            {
                Oval(new(4*s,21,27),new(4.2f,5.1f,2.9f),0x85432c,8,.31f);
                Oval(new(14*s,26,25),new(5.8f,3.3f,3.5f),0x452c26,9,.35f);
                Shaft(new(1.7f*s,23,29),new(3.1f*s,24,33),.99f,0xc58c5d,6,.43f);
            }
        }

        void BuildChela(int side)
        {
            int s=side*2-1;
            Vector3 socket=new(14*s,26,25), eye=new(15.8f*s,32,29);
            int first=positions.Count;
            Shaft(socket,eye,2.64f,0xb87541,10,2.28f,.51f);
            Oval(eye,new(3.16f,3.27f,3.17f),0x211a16,12,.92f);
            eyeStalks[side]=CrabRange(first,socket);
            first=positions.Count;
            Vector3 root=new(6*s,26.5f,28.5f), joint=new(8*s,30,34);
            Shaft(root,joint,.96f,0xb37145,7,.64f);
            Shaft(joint,new(11*s,31.5f,47),.68f,0xc59560,6,.19f);
            feelers[side]=CrabRange(first,root);

            // The larger right hand crushes, the narrower left hand picks.
            // The fixed finger grows out of the palm. Only its opposite pivots.
            first=positions.Count;
            float k=side==1 ? 1 : .86f;
            Vector3 shoulder=new(29*s,20,16), wrist=new(51*s,21,31);
            CrabLimb(shoulder,new(50*s,21,21),6.45f*k,0);
            Oval(new(50*s,21,25),new Vector3(7.3f,6.9f,8.7f)*k,0x995035,10,.46f);
            Vector3 axis=new Vector3(-.76f*s,.08f,.65f).normalized;
            Vector3 u=(Vector3.up-Vector3.Cross(axis,Vector3.up)*(.96f*s)).normalized;
            Vector3 v=Vector3.Cross(axis,u).normalized;
            u=Vector3.Cross(v,axis);
            Vector3 At(float along,float rise)=>wrist+(axis*along+u*rise)*k;
            int start=positions.Count;
            void Section(float along,float rise,float depth,float breadth,int paint)
            {
                int begin=positions.Count;
                Ring(At(along,rise),u*(depth*k),v*(breadth*k),12,Tint(paint,.54f),begin>start);
                for(int j=begin;j<positions.Count;j++)
                {
                    float height=positions[j].y-wrist.y;
                    colours[j]=Color.Lerp(colours[j],Tint(0xd49768,.39f),
                        .68f*SmoothStep(0,1,(-height-1)*.18f)*SmoothStep(1,0,(along-14)*.1f));
                }
            }
            Section(-2,0,4.2f,4.3f,0x55372b);
            Section(1,0,7.2f,6.2f,0x89442a);
            Section(6,0,10.4f,8.8f,0xb26130);
            Section(12,0,11.1f,9.1f,0xac552c);
            Section(16,-1,9.6f,7.7f,0x97452a);
            Section(19,-4.7f,5.1f,5.9f,0x9f4f2a);
            Section(24,-6,3.2f,3.7f,0x86422c);
            Section(28,-5.8f,2.6f,2.9f,0x492b24);
            Section(33,-4,1.6f,1.74f,0x35231e);
            Section(35,-2,.45f,.62f,0x30221f);
            Ends(start,12);
            Oval(At(23,-2.8f),new Vector3(1.8f,1.55f,1.85f)*k,0xca905f,7);
            claws[side]=CrabRange(first,shoulder);
            start=positions.Count;
            Section(14,4,3.1f,2.8f,0x593423);
            Section(18,5.9f,4.6f,4.4f,0xb76231);
            Section(23,6.3f,3.78f,3.6f,0x954329);
            Section(27,5.7f,2.96f,2.72f,0x522d25);
            Section(32,3.5f,1.78f,1.66f,0x3a2520);
            Section(35,.35f,.47f,.67f,0x2e211c);
            Ends(start,12);
            Oval(At(25,3.1f),new Vector3(1.62f,1.44f,1.54f)*k,0xb77b52,7);
            pincers[side]=CrabRange(start,At(16,5),v);
        }

        CrabPart CrabLimb(Vector3 a,Vector3 b,float r,int link)
        {
            int first=positions.Count;
            Vector3 axis=b-a, dir=axis.normalized;
            Vector3 v=Vector3.Cross(dir,Vector3.up).normalized, u=Vector3.Cross(v,dir);
            void Section(float t,float depth,float breadth,int paint)
            {
                float arch=(link==2 ? .57f : .27f)*Sin(t*PI)*r;
                Ring(a+t*axis+arch*u,u*(depth*r),v*(breadth*r),8,Tint(paint,.42f),positions.Count>first);
            }
            Section(-.046f,.59f,.58f,0x513129);
            Section(.045f,.83f,.82f,0xd1935a);
            if(link==2)
            {
                Section(.23f,.89f,.68f,0xab6239);
                Section(.64f,.58f,.42f,0x73422b);
                Section(.81f,.43f,.34f,0x472b24);
                Section(1,.085f,.08f,0x34221e);
            }
            else
            {
                Section(.21f,1.12f,.86f,0xa75a33);
                Section(.48f,1,.76f,0x83442b);
                Section(.76f,.82f,.64f,0x9a4b29);
                Section(.92f,.86f,.73f,0xc78047);
                Section(1.04f,.64f,.56f,0x583324);
            }
            Ends(first,8);
            return CrabRange(first,a,axis);
        }

        // Each row runs from the socket (x,z) to the resting tip (x,z).
        static readonly Vector4[] CrabSplay={
            new(34,12,81,37),new(36,3,89,14),new(33,-9,87,-18),new(26,-19,72,-47)
        };

        void CrabStride(int i,float distance,float motion,Vector3 shift,Quaternion body,
            out Vector3 hip,out Vector3 elbow,out Vector3 ankle,out Vector3 tip)
        {
            int row=i%4,s=i<4 ? -1 : 1;
            Vector4 leg=CrabSplay[row];
            hip=shift+body*new Vector3(s*leg.x,19,leg.y);
            // The supporting tip moves exactly opposite to the route. Reverse
            // travel simply runs the same continuous footfall curve backwards.
            const float stance=.62f;
            float phase=Repeat(distance/CrabStep+.53f*row+.5f*(i/4),1);
            float swing=Clamp01((phase-stance)/(1-stance));
            float offset=CrabStep*(.5f*stance-phase+SmoothStep(0,1,swing));
            tip=new(s*leg.z+offset,0,leg.w);
            float ground=crabGroundY==null ? 0 : Clamp(1000*crabGroundY(.001f*tip),-10,10);
            float lift=Sin(PI*swing);
            tip.y=ground+motion*7.2f*lift*lift;
            Vector3 spread=new(s*(leg.z-leg.x),0,leg.w-leg.y);
            ankle=tip+Vector3.up*11-spread.normalized*12;
            // The merus and propodus stay rigid. Solve the upper joint in
            // the plane through the planted toe and the moving body socket.
            float reach=spread.magnitude;
            float upper=reach*.52f+4.1f, lower=reach*.48f+2.5f;
            Vector3 line=ankle-hip;
            float d=line.magnitude;
            Vector3 unit=line/d;
            float along=(upper*upper-lower*lower+d*d)/(2*d);
            Vector3 bend=(Vector3.up-unit*unit.y).normalized;
            elbow=hip+unit*along+bend*Sqrt(Max(0,upper*upper-along*along));
        }

        void MoveCrabPart(CrabPart part,Vector3 pivot,Quaternion turn)
        {
            Matrix4x4 rotation=Matrix4x4.Rotate(turn);
            Vector3 delta=pivot-rotation.MultiplyVector(part.pivot);
            for(int j=part.start;j<part.end;j++)
            {
                crabPose[j]=(rotation.MultiplyVector(crabRest[j])+delta)*.001f;
                crabBentNormals[j]=rotation.MultiplyVector(crabNormals[j]);
            }
        }

        void PoseCrab(float t,float walkDistance,float move01,float alert01)
        {
            float alert=Clamp01(alert01), motion=Clamp01(move01);
            float beat=walkDistance*(2000*PI/CrabStep);
            float breathing=Sin(2.23f*t)+.32f*Sin(3.77f*t);
            Vector3 shift=new(0,.31f*breathing+.75f*motion*Sin(2*beat)-4.2f*alert,0);
            Quaternion body=Quaternion.Euler(.42f*breathing+4*alert,0,-1.43f*motion*Cos(beat));
            MoveCrabPart(shell,shift,body);
            for(int i=0;i<8;i++)
            {
                CrabStride(i,walkDistance*1000,motion,shift,body,out var hip,out var elbow,out var ankle,out var tip);
                Link(crabLegs[3*i],hip,elbow);
                Link(crabLegs[3*i+1],elbow,ankle);
                Link(crabLegs[3*i+2],ankle,tip);
            }
            for(int i=0;i<2;i++)
            {
                int s=2*i-1;
                float look=Sin(1.67f*t+i*2.13f);
                float pick=SmoothStep(0,1,(Sin(t*(i==0 ? 1.24f : .83f)+s)-.56f)*2.3f)*(1-alert)*(1-motion);
                var arm=claws[i];
                Vector3 shoulder=shift+body*arm.pivot;
                Quaternion reach=body*Quaternion.Euler(3*pick-6*alert,s*(4*alert-8*pick),
                    s*(2*look-7*pick+3*motion*Sin(beat+s)));
                MoveCrabPart(arm,shoulder,reach);
                var finger=pincers[i];
                Vector3 hinge=shoulder+reach*(finger.pivot-arm.pivot);
                float gap=(1-alert)*(3+1.9f*look+13*pick);
                MoveCrabPart(finger,hinge,reach*Quaternion.AngleAxis(gap,finger.axis));
                var eye=eyeStalks[i];
                MoveCrabPart(eye,shift+body*eye.pivot,body*Quaternion.Euler(4*look+34*alert,0,-s*3*look));
                var antenna=feelers[i];
                float twitch=Sin(8.3f*t+2*i)*Sin(.93f*t+s);
                MoveCrabPart(antenna,shift+body*antenna.pivot,body*Quaternion.Euler(
                    4*twitch+18*alert,s*(6*look+3*twitch+17*alert),0));
            }
            const UnityEngine.Rendering.MeshUpdateFlags flags=UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds;
            crabMesh.SetVertices(crabPose,0,crabPose.Length,flags);
            crabMesh.SetNormals(crabBentNormals,0,crabBentNormals.Length,flags);

            void Link(CrabPart part,Vector3 a,Vector3 b)
                =>MoveCrabPart(part,a,Quaternion.FromToRotation(part.axis,b-a));
        }
    }
}
