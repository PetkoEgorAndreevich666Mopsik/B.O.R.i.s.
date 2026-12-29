#if UNITY_EDITOR
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        Mesh wheel, pinion, bevel, brakeSpring;

        sealed class Drive
        {
            public Transform housing, shaft, rotor, takeoff, bus, pilot, trunnion, crown, brake, spring;
            public Renderer coils;
        }

        void PrepareInspection(Side part,int sign)
        {
            // The section replaces the solid outer skins. Keep all transforms
            // and contact surfaces in the live rig, including the palm and sole.
            var shoulder = body.Find(sign<0 ? "Right shoulder" : "Left shoulder");
            part.armLoom.upper.Cover(shoulder,part.upper);
            part.armLoom.lower.Cover(part.elbow,part.forearm,part.wristFork.Find("Wrist cover"));
            part.legLoom.upper.Cover(part.thigh);
            part.legLoom.lower.Cover(part.knee,part.shin,part.foot.Find("Ankle"),
                part.foot.Find("Ankle pivot"),part.foot.Find("Boot"),part.foot.Find("Toe"));
            var mount = Piece(inspection,"Shoulder mount",new(.477f*sign,.17f,.022f),new(.143f,.096f,.087f),steel,rounded);
            part.hipSeat = Piece(inspection,"Hip carrier",default,new(.118f,.064f,.09f),steel,rounded);
            part.isolator = Piece(inspection,"Suspension pad",default,new(.092f,1,.094f),rubber,rounded);
            var boot = part.legLoom.boot = Child(inspection,"Boot channel",default);
            for (int j=-1;j<=1;j+=2)
                Piece(boot,"Toe cheek",new(j*.092f,.083f,-.049f),new(.046f,.076f,.327f),cream,rounded);
            Piece(boot,"Ankle cup",new(0,.121f,.033f),new(.132f,.047f,.086f),steel,rounded);
            Piece(boot,"Ankle saddle",new(0,.151f,.016f),new(.104f,.084f,.073f),rubber,rounded);
            Piece(boot,"Sole channel",new(0,.071f,.026f),new(.076f,.084f,.043f),jade,rounded);
            part.armLoom.upper.Inside(mount);
            // The inner guide remains visible behind the moving shoulder drive.
            part.armLoom.upper.Inside(Piece(shoulder,"Guide rod",new(-sign*.070f,0,0),
                new(.143f,.055f,.054f),steel,rounded));
            part.legLoom.upper.Inside(part.hipSeat);
            part.legLoom.upper.Inside(part.isolator);
            part.legLoom.lower.Inside(boot);
        }

        void BuildSection(LimbLoom loom,bool leg)
        {
            loom.upper = RailSection(leg,cream,true);
            loom.lower = RailSection(leg,jade,false);
            loom.root = Gearbox(leg ? "Hip" : "Shoulder");
            loom.hinge = Gearbox(leg ? "Knee" : "Elbow",leg ? .066f : .054f);
            loom.upper.Inside(loom.root);
            loom.lower.Inside(loom.hinge);
            loom.sensor = Child(inspection,leg ? "Foot sensor" : "Grip sensor",default);
            // The sole already has a contact strip. Expose the grip transducer
            // through the front of the palm, above the finger sockets.
            if (leg) Piece(loom.sensor,"Load terminal",new(0,0,.01f),new(.047f,.025f,.022f),steel,rounded);
            else
            {
                Piece(loom.sensor,"Sensor barrel",new(0,0,-.022f),new(.028f,.023f,.045f),steel,rounded);
                Disc(loom.sensor,"Sensor rim",new(0,0,-.045f),.030f,.002f,dark);
                loom.lens = Disc(loom.sensor,"Grip readback",new(0,0,-.048f),.019f,.002f,signal).GetComponent<Renderer>();
            }
            loom.lower.Inside(loom.sensor);
        }

        Section RailSection(bool leg,Material paint,bool upper)
        {
            var frame = Child(inspection,upper ? "Proximal channel" : "Distal channel",default);
            float width = leg ? .145f : .113f;
            bool wrist = !leg && !upper;
            // Ladder frame. Leave openings to see the loop from the side
            // without swinging a structural rail out of the way of the camera.
            Piece(frame,"Cross stay",new(0,.117f,.049f),new(width,.019f,.014f),rubber,rounded);
            for (int j=-1;j<=1;j+=2)
            {
                float x = j*(width*.5f-.009f);
                Piece(frame,"Fork cheek",new(x,.073f,.031f),new(.016f,.103f,.035f),steel,rounded);
                Piece(frame,"Section lip",new(x,wrist ? .153f : .176f,.032f),new(.021f,wrist ? .178f : .224f,.041f),paint,rounded);
                Piece(frame,"Inner rail",new(x,.164f,-.016f),new(.009f,.17f,.009f),steel);
                for (int k=0;k<2;k++)
                    Piece(frame,"Anchor",new(x,.088f+k*.112f,-.003f),new(.02f,.013f,.039f),brass);
            }
            Piece(frame,"Relief saddle",new(0,Relief,.025f),new(width,.022f,.031f),steel);
            Piece(frame,"Loom tie",new(0,Relief,-.02f),new(width,.009f,.007f),dark);
            if (wrist)
            {
                // The rails terminate on the same rotary seat exposed when
                // the lid comes off. The sensor belongs to the hand.
                Piece(frame,"Fork mount",new(0,.243f,0),new(width,.036f,.094f),dark,rounded);
            }
            else
            {
                Piece(frame,"End socket",new(0,.275f,.027f),new(width*.82f,.042f,.052f),dark,rounded);
                Piece(frame,"Link bush",new(0,.307f,.012f),Vector3.one*.064f,steel,ball);
            }
            var stay = Piece(inspection,upper ? "Bearing support" : "Crank support",
                default,new(.023f,1,.025f),steel,rounded);
            var section = new Section {frame=frame,stay=stay};
            section.Inside(frame);
            section.Inside(stay);
            return section;
        }

        // Radial tooth flanks with a short land. The two pitch radii are
        // 36 and 18 mm. Mesh instances are shared across the eight drives.
        Mesh Gear(int count,float pitch,bool conical=false)
        {
            int slices = count*4;
            var v = new Vector3[2*slices+2];
            var tris = new int[12*slices];
            v[2*slices] = Vector3.back*.006f;
            v[2*slices+1] = Vector3.forward*.006f;
            int index = 0;
            void Triangle(int a,int b,int c)
            {
                tris[index++]=a; tris[index++]=b; tris[index++]=c;
            }
            for (int i=0;i<slices;i++)
            {
                float a = (i-1.5f)*(2*Mathf.PI/slices);
                float r = pitch+(i%4==1 || i%4==2 ? .003f : -.004f)*(conical ? .6f : 1f);
                var radial = new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                float taper = conical ? .006f : 0;
                int j = (i+1)%slices;
                v[i] = radial*(r+taper)+Vector3.back*.006f;
                v[i+slices] = radial*(r-taper)+Vector3.forward*.006f;
                Triangle(2*slices,j,i);
                Triangle(2*slices+1,i+slices,j+slices);
                Triangle(i,j,j+slices);
                Triangle(i,j+slices,i+slices);
            }
            var mesh = new Mesh {name="Reducer gear",vertices=v,triangles=tris};
            mesh.RecalculateNormals();
            owned.Add(mesh);
            return mesh;
        }

        Drive Gearbox(string label,float half=0)
        {
            bool baseDrive = half==0;
            if (!wheel)
            {
                wheel = Gear(16,.036f);
                pinion = Gear(8,.018f);
                bevel = Gear(12,.021f,true);
                var helix = new Vector3[49];
                for (int i=0;i<helix.Length;i++)
                {
                    float t = i/48f;
                    float a = 6*Mathf.PI*t;
                    helix[i] = new(.006f*Mathf.Cos(a),.006f*Mathf.Sin(a),.0135f*t);
                }
                brakeSpring = Tube(helix,Vector3.right,.0012f);
            }
            var housing = Child(inspection,label+" drive",default);
            Disc(housing,"Reducer housing",new(0,0,.025f),baseDrive ? .134f : .103f,.011f,dark);
            Disc(housing,"Motor casing",new(0,.054f,.032f),.067f,.016f,jade);
            var motor = new Vector3(0,.054f,0);
            var coils = Disc(housing,"Motor winding",motor+Vector3.forward*.014f,.055f,.006f,copper);
            var shaft = Child(housing,"Output shaft",default);
            Piece(shaft,"Output gear",default,Vector3.one,brass,wheel);
            Disc(shaft,"Journal",default,.031f,.016f,steel);
            var rotor = Child(housing,"Motor shaft",motor);
            Disc(rotor,"Motor spindle",new(0,0,.025f),.012f,.025f,steel);
            Piece(rotor,"Motor pinion",default,Vector3.one,steel,pinion);
            for (int side=-1;side<=1;side+=2)
            {
                Piece(shaft,"Key",new(0,-.022f,side*.008f),new(.009f,.018f,.005f),rubber);
                Piece(rotor,"Key",new(0,.008f,side*.008f),new(.007f,.015f,.005f),enamel);
            }
            var drive = new Drive {housing=housing,shaft=shaft,rotor=rotor,coils=coils.GetComponent<Renderer>()};
            // Normally closed brake on the motor shaft. With the coil off,
            // spring pressure holds the friction disc against the backplate.
            Disc(rotor,"Brake disc",new(0,0,.05f),.045f,.003f,brass);
            drive.brake = Child(housing,"Spring brake",motor);
            Disc(drive.brake,"Friction pad",default,.043f,.002f,rubber);
            Piece(drive.brake,"Shoe",new(0,0,.005f),new(.052f,.015f,.007f),steel,rounded);
            drive.spring = Piece(drive.brake,"Compression spring",new(0,0,.0085f),Vector3.one,copper,brakeSpring);
            Piece(housing,"Brake mount",motor+Vector3.forward*.082f,new(.058f,.024f,.01f),dark,rounded);
            for (int j=-1;j<=1;j+=2)
                Disc(housing,"Guide rod",motor+new Vector3(.023f*j,0,.061f),.006f,.021f,steel);
            if (baseDrive)
            {
                // Right-angle take-off. The horizontal journal lifts the arm
                // while the ball seat allows the link to swing sideways.
                Disc(shaft,"Input hub",new(0,0,.033f),.022f,.021f,steel);
                Piece(shaft,"Bevel input",new(0,0,.057f),Vector3.one,steel,bevel);
                drive.trunnion = Child(inspection,label+" trunnion",default);
                Disc(drive.trunnion,"Cross shaft",default,.021f,.063f,brass).localRotation = Quaternion.Euler(0,0,90);
                drive.crown = Piece(drive.trunnion,"Bevel output",default,Vector3.one,brass,bevel);
                for (int j=-1;j<=1;j+=2)
                {
                    Disc(housing,"Bearing block",new(j*.055f,0,.078f),.048f,.009f,steel).localRotation = Quaternion.Euler(0,0,90);
                    Piece(drive.trunnion,"Lift fork",new(j*.04f,-.035f,0),new(.013f,.09f,.036f),jade,rounded);
                }
            }
            else
            {
                Disc(shaft,"Pivot pin",new(0,0,half),.036f,half+.004f,steel);
                Disc(housing,"Rear bearing",new(0,0,2*half-.009f),.048f,.009f,brass);
                Disc(shaft,"Retainer",new(0,0,2*half+.004f),.042f,.003f,steel);
                Piece(shaft,"Output crank",new(0,-.04f,.022f),new(.031f,.087f,.015f),jade,rounded);
                Piece(shaft,"Crank foot",new(0,-.076f,.038f),new(.034f,.025f,.049f),steel,rounded);
            }
            drive.takeoff = Piece(inspection,"Motor tap",default,new(.043f,.016f,.02f),rubber,rounded);
            drive.bus = Piece(inspection,"Winding feed",default,new(.011f,1,.011f),flex);
            drive.pilot = Piece(inspection,"Control lead",default,new(.006f,1,.006f),controlWire);
            return drive;
        }

        void PoseSection(LimbLoom loom,bool leg,int sign,Vector3 pivot,Vector3 axis,bool powered,bool moving)
        {
            var p = loom.centre;
            Vector3 up = (p[Root]-pivot).normalized, down = (p[Exit+2]-pivot).normalized;
            // The two forks turn with their links, including when the camera
            // moves. The open face is fixed between the front and outer cheek.
            int face = leg ? -sign : sign;
            void Align(Section section,Vector3 direction,int sense)
            {
                var normal = Vector3.Cross(axis,direction)*sense+axis*(face*(leg ? .44f : .91f));
                section.frame.SetPositionAndRotation(pivot,Quaternion.LookRotation(normal,direction));
            }
            Align(loom.upper,up,leg ? 1 : -1);
            Align(loom.lower,down,leg ? -1 : 1);
            loom.sensor.position = p[Exit+3];
            var part = limbs[sign>0 ? 1 : 0];
            if (leg)
            {
                var foot = part.foot;
                loom.boot.SetPositionAndRotation(foot.position,foot.rotation);
                loom.sensor.rotation = foot.rotation;
            }
            else
            {
                loom.sensor.rotation = part.palm.rotation;
                loom.lens.sharedMaterial = loom.returnLead.sharedMaterial;
            }
            // The solved pose supplies the angles. The motor and shaft turn
            // in opposite directions, by the actual tooth ratio of the mesh.
            void Turn(Drive drive,Vector3 centre,Quaternion basis,float angle,int tap)
            {
                drive.housing.SetPositionAndRotation(centre,basis);
                drive.shaft.localRotation = Quaternion.AngleAxis(angle,Vector3.forward);
                drive.rotor.localRotation = Quaternion.AngleAxis(22.5f-2*angle,Vector3.forward);
                drive.coils.sharedMaterial = !powered ? dark : moving ? instruction : copper;
                drive.brake.localPosition = new(0,.054f,moving ? .059f : .055f);
                drive.spring.localScale = new(1,1,moving ? .0095f/.0135f : 1);
                drive.takeoff.SetPositionAndRotation(p[tap],Quaternion.LookRotation(Vector3.Cross(axis,up),up));
                Link(drive.bus,loom.supply.GetPosition(tap),drive.housing.TransformPoint(.01f,.053f,.041f));
                Link(drive.pilot,p[tap],drive.housing.TransformPoint(-.01f,.053f,.041f));
                drive.bus.GetComponent<Renderer>().sharedMaterial = loom.supply.sharedMaterial;
                drive.pilot.GetComponent<Renderer>().sharedMaterial = loom.command.sharedMaterial;
            }
            float lift = Mathf.Atan2(Vector3.Dot(up,body.forward),Vector3.Dot(up,body.up))*Mathf.Rad2Deg;
            loom.root.trunnion.SetPositionAndRotation(p[Root],body.rotation*Quaternion.Euler(lift,0,0));
            loom.root.crown.localPosition = new(sign*.021f,0,0);
            loom.root.crown.localRotation = Quaternion.Euler(0,-sign*90,15);
            Turn(loom.root,p[Root]-body.forward*.078f,body.rotation*Quaternion.Euler(0,0,leg ? 180 : 0),
                sign*lift,Root);
            // Reducer in the outer cheek. Its keyed output runs along the pin
            // and the crank points down the driven link at every flexion angle.
            Turn(loom.hinge,pivot-axis*(face*(leg ? .066f : .054f)),
                Quaternion.LookRotation(axis*face,up),face*(Vector3.Angle(up,down)-180),Entry+Ramp-5);
            Link(loom.upper.stay,loom.hinge.housing.TransformPoint(0,0,leg ? .123f : .099f),
                loom.upper.frame.TransformPoint(0,.117f,.049f));
            Link(loom.lower.stay,loom.hinge.shaft.TransformPoint(0,-.076f,.038f),
                loom.lower.frame.TransformPoint(0,.117f,.049f));
        }
    }
}
#endif
