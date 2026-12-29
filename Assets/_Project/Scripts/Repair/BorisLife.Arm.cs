#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        Mesh bush;
        bool slimGrip = true;

        // An arm transform spans both centres. Only the middle of that length
        // carries the full section. Its mesh bounds describe the actual sleeve.
        Mesh Sleeve(float start, float end,float offset)
        {
            var mesh = Housing(.115f);
            var vertices = mesh.vertices;
            for (int i=0; i<vertices.Length; i++)
            {
                vertices[i].x += offset;
                vertices[i].y = Mathf.Lerp(start,end,vertices[i].y+.5f)/ArmLength;
            }
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            return mesh;
        }

        // Hollow around local Z. Outer radius 50 mm before scaling.
        Mesh Bushing(float bore = .021f)
        {
            const int count = 32;
            var points = new List<Vector3>();
            var faces = new List<int>();
            Vector3 Point(int slice,int corner)
            {
                float a = slice*(2*Mathf.PI/count);
                float r = corner < 2 ? .050f : bore;
                return new(r*Mathf.Cos(a),r*Mathf.Sin(a),corner==0 || corner==3 ? -.5f : .5f);
            }
            for (int j=0; j<4; j++)
            for (int i=0; i<count; i++)
            {
                int k = points.Count, next = (j+1)%4;
                points.Add(Point(i,j));
                points.Add(Point(i+1,j));
                points.Add(Point(i+1,next));
                points.Add(Point(i,next));
                faces.AddRange(new[] { k,k+1,k+2, k,k+2,k+3 });
            }
            var mesh = new Mesh { name = "Bearing sleeve" };
            mesh.SetVertices(points);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            owned.Add(mesh);
            return mesh;
        }

        // Millimetre sections perpendicular to the joint axis. Keep the end
        // faces flat so the turning collars have a clean, circular contact.
        Mesh WristCasting(string label, Vector3 axis, Vector3 width,
            params (float station, float u, float v, float radiusU, float radiusV, float power)[] sections)
        {
            const int samples = 48;
            Vector3 depth = Vector3.Cross(axis,width);
            var points = new List<Vector3>();
            var faces = new List<int>();
            float Curve(float value, float power) =>
                Mathf.Abs(value)<.00001f ? 0 : Mathf.Sign(value)*Mathf.Pow(Mathf.Abs(value),power);
            foreach (var ring in sections)
            {
                int first = points.Count;
                for (int i=0;i<samples;i++)
                {
                    float angle = i*(2*Mathf.PI/samples);
                    float u = ring.u + ring.radiusU*Curve(Mathf.Cos(angle),ring.power);
                    float v = ring.v + ring.radiusV*Curve(Mathf.Sin(angle),ring.power);
                    points.Add((axis*ring.station + width*u + depth*v)*.001f);
                    if (first==0) continue;
                    int j=first+i, k=first+(i+1)%samples;
                    faces.AddRange(new[] {j-samples,k-samples,k, j-samples,k,j});
                }
            }
            void Cap(int from, bool end)
            {
                int start = points.Count;
                for (int i=0;i<samples;i++) points.Add(points[from+i]);
                for (int i=1;i<samples-1;i++)
                {
                    faces.Add(start);
                    faces.Add(start+(end ? i : i+1));
                    faces.Add(start+(end ? i+1 : i));
                }
            }
            Cap(points.Count-samples,true);
            Cap(0,false);
            var mesh = new Mesh { name = label };
            mesh.SetVertices(points);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            owned.Add(mesh);
            return mesh;
        }

        // The casting enters the proximal end of the hand opposite the four knuckles.
        // Its first cross section seats on the output race, the last lies inside the palm.
        const float FlangeEnd = .036f;
        void FitPalmSocket(Side part, Transform mount, bool slim)
        {
            int s = part.handSign;
            mount.localRotation = part.wrist.localRotation;
            mount.localPosition = part.wrist.localPosition + Vector3.back * FlangeEnd;
            var socket = WristCasting("Palm socket",Vector3.right*s,Vector3.up,
                (0, 0,0,22,22,1),
                (3,-1,0,23,27,.78f),
                (9,-4,0,21,slim ? 34 : 38,.57f),
                (18,-9,0,19,41,.55f),
                (30,-17,0,16,42,.58f),
                (42,-24,0,10,34,.64f));
            Piece(mount,"Cuff",default,Vector3.one,jade,socket);
        }

        void BuildArm(Side part, Transform root, int s)
        {
            if (!bush) bush = Bushing();

            // Width runs along the hinge axis (local Z on each link, X on the cap).
            // Keep the lid seats and the link lengths independent of that dimension.
            const float shoulderWidth = .136f, upperWidth = .138f, forearmWidth = .142f;
            var shoulder = Child(body, s<0 ? "Right shoulder" : "Left shoulder",new(s*ShoulderX,.17f,0));
            // The fixed guide stays bolted to the chassis. The ram retracts
            // into the body and stays captive at full extension.
            var guide = Child(body,"Shoulder guide",new(s*.466f,.17f,0));
            Piece(guide,"Mount",default,new(.046f,.120f,.108f),dark);
            Piece(guide,"Wiper",new(s*.020f,0,0),new(.009f,.110f,.104f),brass);

            Piece(shoulder,"Shoulder slide",new(-s*.117f,0,0),new(.158f,.083f,.082f),steel,rounded);
            Piece(shoulder,"Slide collar",new(-s*.076f,0,0),new(.022f,.105f,.100f),dark);
            Piece(shoulder,"Slide lip",new(-s*.087f,0,0),new(.006f,.098f,.094f),cream);
            var cap = part.shoulderCap = Child(shoulder,"Socket cover",default);
            Piece(cap,"Shoulder",default,new(shoulderWidth,.138f,.132f),cream);
            float height = drum.bounds.size.y;
            Disc(cap,"Socket rim",new(0,0,-.065f),.112f,.006f/height,steel);
            Disc(cap,"Bearing",new(0,0,-.069f),.099f,.006f/height,dark);
            Disc(cap,"Axle",new(0,0,-.073f),.048f,.005f/height,brass);
            Piece(cap,"Slot",new(0,0,-.0755f),new(.036f,.006f,.001f),rubber,rounded)
                .localRotation = Quaternion.Euler(0,0,20*s);

            var bearing = Child(cap,"Side hub",new(s*(shoulderWidth*.5f-.001f),0,0));
            bearing.localRotation = Quaternion.Euler(0,s*90,0);
            Disc(bearing,"Outer race",default,.114f,.006f/height,cream);
            Disc(bearing,"Ring",new(0,0,.004f),.098f,.006f/height,steel);
            Disc(bearing,"Insert",new(0,0,.007f),.084f,.004f/height,dark);
            Disc(bearing,"Head",new(0,0,.010f),.055f,.006f/height,brass);
            Piece(bearing,"Slot",new(0,0,.013f),new(.041f,.006f,.001f),rubber,rounded)
                .localRotation = Quaternion.Euler(0,0,-24*s);

            // Put the deeper half outside the fold, leaving room for both lids.
            part.upper = Piece(root,"Upper arm",default,new(.1f,ArmLength,upperWidth),cream,
                Sleeve(.103f,.239f,s*.036f/.1f));
            part.forearm = Piece(root,"Forearm",default,new(.096f,ArmLength,forearmWidth),jade,
                Sleeve(.103f,.248f,-s*.035f/.096f));
            // Undo the mesh scale for subparts so all offsets below are in metres.
            Transform Fitting(Transform link)
            {
                var t = Child(link,"Fitting",default);
                var size = link.localScale;
                t.localScale = new(1/size.x,1/size.y,1/size.z);
                return t;
            }
            var fork = Fitting(part.upper);
            var rod = Fitting(part.forearm);
            part.elbow = Child(root,"Elbow",default);
            // The bushings end 49.5 mm from centre. Retain the full bearing
            // span and bring the two covers in towards the ends of the pin.
            const float barrelEndMm = 52, barrelEnd = barrelEndMm*.001f;
            Disc(part.elbow,"Pivot",default,.036f,2*barrelEnd/height,brass);
            var barrel = WristCasting("Elbow barrel",Vector3.forward,Vector3.right,
                (-barrelEndMm,0,0,60,60,1),(-barrelEndMm+2,0,0,65,65,1),(-barrelEndMm+6,0,0,67,67,1),
                (barrelEndMm-6,0,0,67,67,1),(barrelEndMm-2,0,0,65,65,1),(barrelEndMm,0,0,60,60,1));
            Piece(part.elbow,"Elbow guard",default,Vector3.one,jade,barrel);
            foreach (int face in new[]{-1,1})
            {
                Piece(fork,"Cheek",new(s*.025f,.088f,face*.040f),new(.070f,.118f,.019f),cream,rounded);
                Piece(fork,"Bushing",new(0,0,face*.040f),new(1,1,.019f),jade,bush);
                var faceplate = Child(part.elbow,"Elbow plate",new(0,0,face*barrelEnd));
                if (face<0) faceplate.localRotation = Quaternion.Euler(0,180,0);
                Disc(faceplate,"Seal",new(0,0,.001f),.120f,.004f/height,dark);
                Disc(faceplate,"Enamel",new(0,0,.006f),.126f,.008f/height,jade);
                Disc(faceplate,"Fastener",new(0,0,.011f),.076f,.005f/height,steel);
                Disc(part.elbow,"Cap",new(0,0,face*(barrelEnd+.014f)),.056f,.005f/height,dark);
                Disc(part.elbow,"Stud",new(0,0,face*(barrelEnd+.019f)),.044f,.006f/height,brass);
                Piece(faceplate,"Slot",new(0,0,.022f),new(.034f,.005f,.001f),rubber,rounded)
                    .localRotation = Quaternion.Euler(0,0,53*s*face);
            }
            // Leave a 74 mm throat around the rotating 50 mm bush, including
            // its diagonal bounds. Nothing crosses the plane of the seal.
            const float upperNeck = upperWidth-.015f, lowerNeck = forearmWidth-.018f;
            Piece(fork,"Yoke",new(s*.032f,.106f,0),new(.084f,.064f,upperNeck),cream);
            Piece(rod,"Shroud",new(-s*.037f,.114f,0),new(.067f,.080f,lowerNeck),jade);
            Piece(fork,"Upper lip",new(s*.024f,.087f,0),new(.097f,.026f,upperNeck),cream);
            Piece(rod,"Lower lip",new(-s*.024f,.086f,0),new(.097f,.024f,lowerNeck),jade);
            Piece(rod,"Swivel seal",new(-s*.032f,.100f,0),new(.109f,.010f/height,lowerNeck-.012f),dark,drum);
            Piece(fork,"Shoulder stem",new(s*.030f,.237f,0),new(.072f,.056f,.08f),dark,rounded);
            Piece(rod,"Eye",default,new(1,1,.048f),steel,bush);
            Piece(rod,"Tongue",new(-s*.0265f,.09f,0),new(.071f,.125f,.048f),jade,rounded);
            // Fair the offset sleeve into the rotating fork with an oval end cap.
            var nose = WristCasting("Forearm nose",Vector3.up,Vector3.forward,
                (-13,  0,-35*s, 66,44,.45f),
                (-7,   0,-30*s, 70,46,.48f),
                (-2,   0,-20*s, 67,49,.56f),
                ( 3,   0,-10*s, 59,48,.69f),
                ( 6,   0, -3*s, 53,47,.86f),
                (7.5f, 0,    0, 49,46,1));
            Piece(rod,"Ferrule",new(0,.2535f,0),Vector3.one,jade,nose);
            BuildWrist(part,root);
            FitLid(part.armLoom.upper,fork,new(-s*.014f,.171f,0),s*90,upperWidth,.136f,cream,s,0);
            part.armLoom.upper.Cover(guide);
            FitLid(part.armLoom.lower,rod,new(s*.013f,.1755f,0),-s*90,forearmWidth,.145f,jade,s,1);
            BuildGrip(part,root,s);
        }

        void BendArm(Side part, int s, Vector3 to, float offer, float reach)
        {
            // The shoulder slides outward on the chassis as Boris reaches over
            // the stop. Both rigid links keep their exact pin-to-pin length.
            var shoulder = part.shoulderCap.parent;
            float slide = reach*.099f;
            shoulder.localPosition = new(s*(ShoulderX+slide),.17f,0);

            var from = shoulder.position;
            var pole = body.TransformDirection(s*.23f,-1,.42f+.45f*reach);
            var centre = BendPoint(from,to,pole,ArmLength);
            var up = from-centre;
            var forward = to-centre;
            var axis = s*Vector3.Cross(up,forward).normalized;
            var rotation = Quaternion.LookRotation(axis,up);
            part.shoulderCap.rotation = rotation*Quaternion.Euler(0,s*90,0);
            part.elbow.SetPositionAndRotation(centre,Quaternion.LookRotation(axis,up-forward));
            part.upper.SetPositionAndRotation(centre,rotation);
            part.forearm.SetPositionAndRotation(centre,Quaternion.LookRotation(axis,forward));

            // The dorsal plate faces the player at rest. On approach the four
            // fingers curl over the edge while the thumb passes behind it.
            var input = forward.normalized;
            var free = body.rotation * Quaternion.FromToRotation(Vector3.back,body.InverseTransformDirection(input));
            var hand = Quaternion.Slerp(free,Quaternion.identity,offer);
            part.palm.SetPositionAndRotation(to-hand*part.wrist.localPosition,hand);

            // Roll the clevis about the forearm. Its transverse pin and the
            // second pin in the heel are perpendicular even on a combined tilt.
            var pin = Vector3.Cross(part.palm.up,input).normalized;
            part.wristFork.SetPositionAndRotation(to,Quaternion.LookRotation(pin,input));
            part.wristCross.rotation = Quaternion.LookRotation(pin,Vector3.Cross(pin,part.palm.up));
            part.wristRocker.rotation = Quaternion.LookRotation(Vector3.Cross(part.palm.up,-part.palm.forward),-part.palm.forward);
        }

        void BuildWrist(Side part,Transform root)
        {
            var fork = part.wristFork = Child(root,"Wrist fork",default);
            var cross = part.wristCross = Child(fork,"Cross",default);
            var rocker = part.wristRocker = Child(cross,"Rocker",default);
            float height = drum.bounds.size.y;
            void Journal(Transform parent,string name,float y,float diameter,float length,Material surface) =>
                Piece(parent,name,new(0,y,0),new(diameter,length/height,diameter),surface,drum);

            Journal(fork,"Rotary seat",-.049f,.092f,.006f,dark);
            Journal(fork,"Retaining ring",-.0445f,.090f,.003f,brass);
            Journal(fork,"Fork base",-.039f,.091f,.008f,jade);
            var cheek = WristCasting("Fork shoulder",Vector3.up,Vector3.right,
                (-41,0,0,25,9,.58f),(-36,0,0,28,10,.53f),
                (-24,0,0,27,10,.55f),(-12,0,0,24,10,.7f),(-3,0,0,23,9,.85f));
            var rim = Bushing(.036f);
            var pinSeat = Bushing(.027f);
            var guard = Child(fork,"Wrist cover",default);
            Disc(fork,"Wrist pin",default,.020f,.090f/height,steel);
            for (int face=-1;face<=1;face+=2)
            {
                float z = face*.034f;
                Piece(fork,"Fork ear",new(0,0,z),Vector3.one,jade,cheek);
                Piece(fork,"Fork bearing",new(0,0,z),new(.52f,.52f,.020f),jade,bush);
                Piece(fork,"Thrust washer",new(0,0,face*.0225f),new(.49f,.49f,.003f),brass,bush);
                Piece(guard,"Enamel rim",new(0,0,face*.046f),new(.57f,.57f,.004f),jade,rim);
                Piece(fork,"Pin seat",new(0,0,face*.0455f),new(.38f,.38f,.003f),dark,pinSeat);
                Disc(fork,"Pin head",new(0,0,face*.048f),.028f,.004f/height,brass);
                Piece(fork,"Keyway",new(0,0,face*.050f),new(.019f,.003f,.001f),dark)
                    .localRotation = Quaternion.Euler(0,0,32);
            }
            Piece(cross,"Wrist eye",default,new(.50f,.50f,.042f),steel,bush);
            Disc(cross,"Cross pin",default,.015f,.054f/height,steel).localRotation=Quaternion.Euler(0,0,90);
            for (int face=-1;face<=1;face+=2)
            {
                float x = face*.023f;
                Piece(rocker,"Heel ear",new(x,.012f,0),new(.008f,.043f,.027f),jade,rounded);
                Disc(rocker,"Heel pivot",new(face*.028f,0,0),.016f,.003f/height,brass)
                    .localRotation=Quaternion.Euler(0,0,90);
            }
            Journal(rocker,"Output journal",.028f,.049f,.006f,steel);
            Journal(rocker,"Roll seal",.031f,.051f,.002f,rubber);
            Journal(rocker,"Palm flange",.034f,.052f,.004f,jade);
        }
    }
}
#endif
