#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        sealed class Digit
        {
            public Transform root, middle, end, pad;
            public readonly Transform[] shells = new Transform[3];
        }

        // Lengths between the actual pin centres, from index to little finger.
        static readonly string[] DigitNames = { "Index", "Middle finger", "Ring", "Little" };
        static readonly Vector3[] Lengths = {
            new(.034f,.026f,.026f), new(.038f,.027f,.027f),
            new(.036f,.025f,.025f), new(.029f,.021f,.023f)
        };
        const float PadDepth = .014f, PadWidth = .0215f;

        // Rounded sections from the knuckles to the heel. Mirroring the
        // centres (not the transform scale) keeps outward normals on both hands.
        Mesh PalmCasting(int sign, bool lid, bool articulated)
        {
            const int sides = 32;
            var points = new List<Vector3>();
            var faces = new List<int>();
            float Curve(float a) => Mathf.Sign(a)*Mathf.Pow(Mathf.Abs(a),.62f);
            void Section(float z,float x,float width,float floor,float top)
            {
                int start = points.Count;
                for (int i=0;i<sides;i++)
                {
                    float a = i*(2*Mathf.PI/sides);
                    float u = Curve(Mathf.Cos(a)), v = Curve(Mathf.Sin(a));
                    float arch = (lid ? 4 : 2)*(1-u*u);
                    points.Add(new Vector3(x*sign+width*u*.5f,Mathf.Lerp(floor,top,(v+1)*.5f)+arch,z)*.001f);
                    if (start==0) continue;
                    int j=start+i,k=start+(i+1)%sides;
                    faces.AddRange(new[]{j-sides,k-sides,k, j-sides,k,j});
                }
            }
            if (lid)
            {
                Section(articulated ? -70 : -76, 10, 66,42,46);
                Section(articulated ? -67 : -72, 10, 85,42,54);
                Section(-63,  9, 96,42,59);
                Section(-41,  7,102,43,62);
                Section(-14,  5,102,43,61);
                Section(  6,  4, 96,41,57);
                Section( 18,  4, 82,39,52);
                Section( 21,  4, 64,38,44);
            }
            else
            {
                if (articulated)
                {
                    Section(-74,12, 97, 8,35);
                    Section(-72,12,112, 3,42);
                    Section(-69,11,118, 0,47);
                }
                else
                {
                    Section(-95,12, 89,15,35);
                    Section(-91,12,105, 5,43);
                    Section(-81,11,113, 0,47);
                }
                Section(-60,  8,122, 0,50);
                Section(-32,  3,132, 0,51);
                Section( -5, -2,138, 0,49);
                Section( 18, -2,129, 0,49);
                Section( 32,  1,116, 2,articulated ? 55 : 48);
                Section( 42,  5,102, 5,articulated ? 61 : 47);
                Section( 48,  6, 89, 9,articulated ? 65 : 45);
                Section( 51,  6, 70,14,articulated ? 66 : 41);
                if (articulated)
                {
                    Section(56,6,78,20,69);
                    Section(64,6,67,26,72);
                    Section(70,6,54,30,73);
                    Section(72,6,45,31,73);
                }
            }
            int last = points.Count-sides;
            for (int i=1;i<sides-1;i++)
                faces.AddRange(new[]{0,i+1,i,last,last+i,last+i+1});
            var mesh = new Mesh { name=lid ? "Dorsal plate" : "Palm casting" };
            mesh.SetVertices(points);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            owned.Add(mesh);
            return mesh;
        }

        void BuildGrip(Side part,Transform root,int s)
        {
            part.handSign = s;
            var palm = part.palm = Child(root,"Grip",default);
            part.wrist = Child(palm,"Socket",new(s*.006f,.052f,.108f));
            part.wrist.localRotation = Quaternion.Euler(0,s*90,0);
            part.wide = Child(palm,"Full bridge",default);
            part.slim = Child(palm,"Open bridge",default);
            if (part.forearm)
            {
                FitPalmSocket(part,part.wide,false);
                FitPalmSocket(part,part.slim,true);
            }

            Piece(palm,"Palm",default,Vector3.one,jade,PalmCasting(s,false,part.forearm));
            Piece(palm,"Dorsal plate",default,Vector3.one,cream,PalmCasting(s,true,part.forearm));
            Piece(palm,"Palm contact",new(.012f*s,-.003f,-.012f),new(.066f,.010f,.060f),rubber,rounded);
            // Two captive screws and a recessed grip strip on the back plate.
            foreach (int j in new[]{-1,1})
            {
                var seat = new Vector3((.008f+j*.035f)*s,.059f,-.052f);
                Piece(palm,"Seat",seat,new(.013f,.006f/drum.bounds.size.y,.013f),dark,drum);
                Piece(palm,"Screw",seat+Vector3.up*.003f,new(.009f,.003f/drum.bounds.size.y,.009f),brass,drum);
                Piece(palm,"Slot",seat+Vector3.up*.0046f,new(.006f,.0006f,.0014f),dark)
                    .localRotation=Quaternion.Euler(0,j*30,0);
            }
            for (int i=-1;i<=1;i++)
                Piece(palm,"Grip rib",new(.006f*s,.064f-i*.0007f,-.028f+.010f*i),
                    new(.044f,.004f,.004f),jade,rounded);

            for (int i=0;i<4;i++) BuildDigit(part,i);
            BuildThumb(part);
            SetProfile(part);
        }

        void FingerPin(Transform parent,string name,Vector3 centre,float diameter,float width)
        {
            Disc(parent,name,centre,diameter,width/drum.bounds.size.y,dark)
                .localRotation = Quaternion.Euler(0,0,90);
            Disc(parent,name+" core",centre,diameter*.53f,(width+.001f)/drum.bounds.size.y,brass)
                .localRotation = Quaternion.Euler(0,0,90);
        }

        void BuildDigit(Side part,int i)
        {
            var d = part.fingers[i] = new Digit();
            Vector3 length = Lengths[i];
            float x = (part.forearm ? .012f : 0) + (i-1.5f)*.026f;
            // Work back from the contact plane. On the whole arm the pins sit
            // on the distal end face. The card jig retains its underslung pins.
            float z = -.078f+length.x*Mathf.Sin(ClosedAngle(part)*Mathf.Deg2Rad)-length.y*Mathf.Sin(6*Mathf.Deg2Rad);
            var pivot = new Vector3(part.handSign*x,part.forearm ? .009f : -.014f,z);
            if (part.forearm)
                Piece(part.palm,"Knuckle seat",pivot+new Vector3(0,.022f,.014f),new(.024f,.024f,.029f),jade,rounded);
            else
                Piece(part.palm,"Knuckle seat",pivot+Vector3.up*.021f,new(.024f,.022f,.031f),jade,rounded);
            FingerPin(part.palm,"Knuckle",pivot,.020f,.023f);
            d.root = Child(part.palm,DigitNames[i],pivot);
            d.middle = Child(d.root,"Middle",Vector3.down*length.x);
            d.end = Child(d.middle,"Distal",Vector3.down*length.y);
            FingerPin(d.middle,"Joint",default,.017f,.022f);
            FingerPin(d.end,"Joint",default,.015f,.020f);
            for (int k=0;k<3;k++)
            {
                var link = k==0 ? d.root : k==1 ? d.middle : d.end;
                float h = length[k];
                d.shells[k] = Piece(link,"Phalanx",Vector3.down*h*.5f,
                    new(.022f,h-(k==2 ? .002f : .005f),.024f-k*.001f),cream,rounded);
            }
            d.pad = Piece(d.end,"Tip",new(0,-length.z*.5f,.0165f),new(PadWidth,length.z-.003f,PadDepth),rubber,rounded);
        }

        static Vector3 ThumbAxis(int s) => new Vector3(-s*.23f,1,0).normalized;

        void BuildThumb(Side part)
        {
            int s = part.handSign;
            var palm = part.palm;
            // The metacarpal sweeps from beside the index to the back of the
            // workpiece. Its inclined axis also moves the thumb clear of the cuff.
            part.saddle = Child(palm,"Opposition",new(-s*.053f,part.forearm ? .011f : .006f,.031f));
            var axis = ThumbAxis(s);
            var bearing = Piece(palm,"Thumb bearing",part.saddle.localPosition+axis*.014f,
                new(.028f,.019f/drum.bounds.size.y,.028f),dark,drum);
            bearing.localRotation = Quaternion.FromToRotation(Vector3.up,axis);
            var offset = new Vector3(s*.032f,0,.036f);
            // Carry the saddle over the lip, then drop the axle behind the panel.
            // Its pin is below the wrist bearings even at full opposition.
            var bridge = part.forearm ? new Vector3(.023f,.012f,.049f) : new Vector3(.032f,.023f,offset.magnitude+.012f);
            Piece(part.saddle,"Thumb saddle",offset*.5f,bridge,jade,rounded)
                .localRotation = Quaternion.LookRotation(offset);
            if (part.forearm)
            {
                Piece(part.saddle,"Thumb bracket",offset+Vector3.down*.010f,
                    new(.023f,.029f,.018f),jade,rounded);
                offset.y = -.024f;
            }
            part.thumb = Child(part.saddle,"Thumb",offset);
            FingerPin(part.thumb,"Thumb axle",default,.029f,.036f);
            Piece(part.thumb,"Thumb base",new(0,-.0215f,0),new(.036f,.039f,.034f),cream,rounded);
            part.thumbEnd = Child(part.thumb,"Distal",new(0,-.043f,0));
            FingerPin(part.thumbEnd,"Thumb axle",default,.024f,.032f);
            Piece(part.thumbEnd,"Thumb end",new(0,-.022f,.003f),new(.033f,.043f,.031f),cream,fingerShell);
            part.heel = Piece(part.thumbEnd,"Heel",new(0,-.032f,-.015f),new(.032f,.029f,.016f),rubber,rounded);
        }

        void SetProfile(Side part)
        {
            part.wide.gameObject.SetActive(!slimGrip);
            part.slim.gameObject.SetActive(slimGrip);
            foreach (var digit in part.fingers)
            for (int k=0;k<3;k++)
            {
                var shell = digit.shells[k];
                var scale = shell.localScale;
                scale.x = (slimGrip ? .022f : .024f)-k*.001f;
                shell.localScale = scale;
            }
        }

        static float ClosedAngle(Side part) => part.forearm ? -29 : 4;

        // Fingers open together but curl progressively from index to little.
        // The thumb rolls away from the four fingers and closes on the rear land.
        static void PoseFingers(Side part,float opening,float rest=0,float probe=0,float opposition=0)
        {
            float relaxed = rest*(1-probe);
            int s = part.handSign;
            for (int i=0;i<4;i++)
            {
                var digit = part.fingers[i];
                float spread = s*(i-1.5f)*(2*relaxed+5*probe);
                float closed = ClosedAngle(part);
                float baseAngle = Mathf.Lerp(closed+26*opening,51,probe);
                baseAngle = Mathf.Lerp(baseAngle,part.forearm ? 87-1.5f*i : 21-2*i,relaxed);
                float middleAngle = Mathf.Lerp(-6-closed+5*opening,-4,probe);
                float endAngle = Mathf.Lerp(6-11*opening,-3,probe);
                digit.root.localRotation = Quaternion.AngleAxis(spread,Vector3.forward)
                    *Quaternion.AngleAxis(baseAngle,Vector3.right);
                digit.middle.localRotation = Quaternion.Euler(Mathf.Lerp(middleAngle,-6-i,relaxed),0,0);
                digit.end.localRotation = Quaternion.Euler(Mathf.Lerp(endAngle,-6-i,relaxed),0,0);
            }
            // Stay lateral during the free test. Roll behind the edge only on approach.
            part.saddle.localRotation = Quaternion.AngleAxis(-s*(part.forearm ? 142*opposition : 129*rest),ThumbAxis(s));
            float swing = Mathf.Max(opening,probe);
            float curl = part.forearm ? 92*opposition*(1-probe) : 61*relaxed;
            part.thumb.localRotation = Quaternion.Euler(-(part.forearm ? 8 : 18)*swing-curl-50*probe,0,
                s*(30-37*swing-32*relaxed+9*probe));
            part.thumbEnd.localRotation = Quaternion.Euler(7*swing+17*relaxed+10*probe,0,
                s*(-30+30*swing+30*relaxed));
        }

        static bool ProbeReached(Side part) =>
            Quaternion.Angle(part.fingers[0].root.localRotation,
                Quaternion.AngleAxis(-7.5f*part.handSign,Vector3.forward)*Quaternion.Euler(51,0,0))<.1f;

        // Check the four actual finger faces and the opposed thumb. Both the
        // intake card and the panel share the same front and rear contact planes.
        static bool GripSeated(Side part)
        {
            var face = part.enamelFace;
            foreach (var digit in part.fingers)
            {
                var pad = digit.pad;
                var p = face.InverseTransformPoint(pad.TransformPoint(0,0,.5f));
                if (Mathf.Abs(p.z+.5f)*face.localScale.z>.001f || Mathf.Abs(p.y)>.5f ||
                    (Mathf.Abs(p.x)-.5f)*face.localScale.x>=pad.localScale.x*.5f) return false;
            }
            var rear = part.thumbFace;
            var back = rear.InverseTransformPoint(part.heel.TransformPoint(0,0,-.5f));
            return Mathf.Abs(back.z-.5f)*rear.localScale.z<.001f &&
                Mathf.Abs(back.x)<.5f && Mathf.Abs(back.y)<.5f;
        }
    }
}
#endif
