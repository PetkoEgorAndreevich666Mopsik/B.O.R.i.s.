#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        Mesh upperSleeve, foreSleeve, bush;
        bool slimGrip = true;

        // An arm transform spans both centres. Only the middle of that length
        // carries the full section. Its mesh bounds describe the actual sleeve.
        Mesh Sleeve(float start, float end, float taper)
        {
            var mesh = Housing(.255f,taper);
            var vertices = mesh.vertices;
            for (int i=0; i<vertices.Length; i++)
                vertices[i].y = Mathf.Lerp(start,end,vertices[i].y+.5f)/ArmLength;
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            return mesh;
        }

        // Hollow around local Z. The 18 mm pin has room inside a 21 mm bore
        // (radii). The two cheeks turn on either side of the moving eye.
        Mesh Bushing()
        {
            const int count = 32;
            var points = new List<Vector3>();
            var faces = new List<int>();
            Vector3 Point(int slice,int corner)
            {
                float a = slice*(2*Mathf.PI/count);
                float r = corner < 2 ? .050f : .021f;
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
            var mesh = new Mesh { name = "Elbow bushing" };
            mesh.SetVertices(points);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            owned.Add(mesh);
            return mesh;
        }

        void BuildArm(Side part, Transform root, int s)
        {
            if (!bush)
            {
                upperSleeve = Sleeve(.134f,.241f,.08f);
                foreSleeve = Sleeve(.139f,.248f,-.12f);
                bush = Bushing();
            }

            var shoulder = Child(body, s<0 ? "Right shoulder" : "Left shoulder",new(s*ShoulderX,.17f,0));
            Piece(shoulder,"Mount",new(-s*.088f,0,0),new(.022f,.142f,.132f),dark);
            Piece(shoulder,"Shoulder",default,Vector3.one*.154f,cream,ball);
            Disc(shoulder,"Bearing",new(0,0,-.07f),.079f,.010f/drum.bounds.size.y,dark);
            Disc(shoulder,"Axle",new(0,0,-.076f),.038f,.008f/drum.bounds.size.y,brass);

            part.upper = Piece(root,"Upper arm",default,new(.117f,ArmLength,.128f),cream,upperSleeve);
            part.forearm = Piece(root,"Forearm",default,new(.123f,ArmLength,.151f),jade,foreSleeve);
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
            Disc(part.elbow,"Pivot",default,.036f,.112f/drum.bounds.size.y,brass);
            foreach (int face in new[]{-1,1})
            {
                Piece(fork,"Cheek",new(0,.095f,face*.040f),new(.102f,.114f,.019f),cream,rounded);
                Piece(fork,"Bushing",new(0,0,face*.040f),new(1,1,.019f),jade,bush);
                Disc(part.elbow,"Cap",new(0,0,face*.055f),.097f,.010f/drum.bounds.size.y,jade);
                Disc(part.elbow,"Stud",new(0,0,face*.064f),.036f,.008f/drum.bounds.size.y,brass);
            }
            Piece(fork,"Yoke",new(s*.021f,.125f,0),new(.085f,.076f,.104f),cream,rounded);
            Piece(rod,"Shroud",new(-s*.034f,.127f,0),new(.065f,.095f,.121f),jade,rounded);
            Piece(fork,"Shoulder stem",new(0,.203f,0),new(.08f,.066f,.08f),cream,rounded);
            Piece(rod,"Eye",default,new(1,1,.048f),steel,bush);
            Piece(rod,"Tongue",new(0,.09f,0),new(.093f,.125f,.048f),jade,rounded);
            Piece(rod,"Wrist stem",new(0,.262f,0),new(.068f,.044f,.068f),dark,drum);
            Piece(rod,"Ferrule",new(0,.249f,0),new(.099f,.012f,.099f),jade,drum);
            Piece(rod,"Wrist ball",new(0,ArmLength,0),Vector3.one*.074f,dark,ball);
            var inset = Child(rod,"Forearm trim",new(0,.195f,0));
            inset.localRotation = Quaternion.Euler(0,-s*90,0);
            Inlay(inset,.062f,.072f,.099f);
            BuildGrip(part,root,s);
        }

        void BendArm(Side part, int s)
        {
            var from = body.TransformPoint(s*ShoulderX,.17f,0);
            var to = part.wrist.position;
            var pole = body.TransformDirection(s*.23f,-1,.42f);
            var centre = BendPoint(from,to,pole,ArmLength);
            var up = from-centre;
            var forward = to-centre;
            // Keep a continuous hinge axis even when it turns edge-on to the camera.
            var axis = s*Vector3.Cross(up,forward).normalized;
            var rotation = Quaternion.LookRotation(axis,up);
            part.elbow.SetPositionAndRotation(centre,rotation);
            part.upper.SetPositionAndRotation(centre,rotation);
            part.forearm.SetPositionAndRotation(centre,Quaternion.LookRotation(axis,forward));
        }

        const float JawLength = .080f, PadReach = .048f;

        // Keep the rubber pads and knuckles on the same pivot on both stands.
        static void PoseFingers(Side part,float angle)
        {
            var turn = Quaternion.Euler(angle,0,0);
            part.finger.localRotation = part.pad.localRotation = turn;
            part.pad.localPosition = part.finger.localPosition + turn * new Vector3(0,-PadReach,.029f);
        }

        void BuildGrip(Side part, Transform root, int s)
        {
            var palm = part.palm = Child(root,"Grip",default);
            Piece(palm,"Crosshead",new(0,.034f,-.01f),new(.126f,.084f,.239f),jade,rounded);
            part.wrist = Child(palm,"Socket",default);
            Piece(part.wrist,"Wrist pin",new(s*.047f,0,0),new(.032f,.020f,.032f),steel,drum)
                .localRotation = Quaternion.Euler(0,0,90);
            part.wide = Child(palm,"Full bridge",default);
            part.slim = Child(palm,"Open bridge",default);
            Piece(part.wide,"Cuff",default,new(.083f,.066f,.074f),jade,rounded);
            for (int j=-1; j<=1; j+=2)
                Piece(part.slim,"Cuff",new(0,0,j*.023f),new(.083f,.061f,.029f),jade,rounded);

            // Two rubber pads pitch about a common axis. The opposing thumb
            // locates the back of the lip while the palm takes its top face.
            Piece(palm,"Thumb",new(0,-.035f,.082f),new(.061f,.094f,.041f),cream,fingerShell);
            Piece(palm,"Heel",new(0,-.056f,.053f),new(.055f,.052f,.018f),rubber,rounded);
            part.finger = Child(palm,"Finger",new(0,-.026f,-.098f));
            part.pad = Child(palm,"Pad",default);
            for (int i=0; i<2; i++)
            {
                Piece(palm,"Finger socket",new((2*i-1)*.032f,.008f,-.098f),
                    new(.051f,.032f,.053f),jade,rounded);
                Piece(part.pad,"Knuckle",new((2*i-1)*.032f,PadReach,-.029f),Vector3.one*.036f,cream,ball);
                part.jaws[i] = Piece(part.finger,"Jaw",default,Vector3.one,cream,fingerShell);
                part.pads[i] = Piece(part.pad,"Tip",default,Vector3.one,rubber,rounded);
            }
            SetProfile(part);
        }

        void SetProfile(Side part)
        {
            part.wide.gameObject.SetActive(!slimGrip);
            part.slim.gameObject.SetActive(slimGrip);
            float width = slimGrip ? .049f : .053f;
            for (int i=0; i<2; i++)
            {
                part.jaws[i].localScale = new(width,JawLength,.046f);
                float x = (2*i-1)*(.115f-width)*.5f;
                part.jaws[i].localPosition = new(x,-JawLength*.5f,-.007f);
                part.pads[i].localScale = new(width-.005f,.054f,.029f);
                part.pads[i].localPosition = new(x,0,0);
            }
        }
    }
}
#endif
