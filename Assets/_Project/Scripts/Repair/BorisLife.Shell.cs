#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        Transform serviceDoor;

        void BuildShell()
        {
            Piece(body, "Shell", default, new(.91f,.67f,.43f), cream);
            Piece(body, "Back seal", new(0,0,.214f), new(.843f,.605f,.008f), dark);
            Piece(body, "Back plate", new(0,0,.218f), new(.836f,.598f,.009f), cream);
            Piece(body, "Service rim", new(0,-.012f,-.219f), new(.87f,.59f,.078f), enamel);
            Piece(body, "Bay", new(0,-.012f,-.253f), new(.71f,.45f,.047f), rubber);
            Piece(body, "Control", new(0,.098f,-.282f), new(.266f,.112f,.04f), jade);
            for (int j=0; j<4; j++)
                Piece(body, "Memory", new((j-1.5f)*.058f,.1f,-.305f), new(.039f,.064f,.013f), dark);
            Disc(body, "Hub", new(0,-.084f,-.28f), .194f,.045f, brass);
            Disc(body, "Cover", new(0,-.084f,-.31f), .14f,.025f, dark);
            Disc(body, "Heartbeat", new(0,-.084f,-.33f), .067f,.02f, glow);
            BuildDoor();

            // The collar and the lower ferrule stay on the frame when the head turns.
            float height = drum.bounds.size.y;
            Piece(body, "Bearing", new(0,.353f,0), new(.287f,.041f/height,.287f), dark, drum);
            Piece(body, "Throat", new(0,.429f,0), new(.214f,.117f/height,.214f), steel, drum);
            Piece(body, "Cable clamp", new(0,.292f,-.265f), new(.082f,.039f,.055f), dark);

            Piece(head, "Head", default, new(.658f,.426f,.37f), cream);
            Piece(head, "Seal", new(0,0,-.181f), new(.604f,.362f,.043f), dark);
            Piece(head, "Face", new(0,0,-.196f), new(.588f,.348f,.03f), lens);
            Piece(head, "Aerial foot", new(0,.214f,0), new(.041f,.016f/height,.041f), dark, drum);
            Piece(head, "Aerial", new(0,.284f,0), new(.019f,.145f/height,.019f), steel, drum);
            lamp = Piece(head, "Tip", new(0,.362f,0), Vector3.one*.052f, glow, ball);
            for (int j=0; j<grille.Length; j++)
                grille[j] = Piece(head,"Voice",new((j-2)*.025f,-.103f,-.215f),new(.012f,.026f,.009f),steel);

            ribbon = Child(body, "Neck flex", default).gameObject.AddComponent<LineRenderer>();
            ribbon.sharedMaterial = flex;
            ribbon.useWorldSpace = false;
            ribbon.widthMultiplier = .026f;
            ribbon.positionCount = loop.Length;
            ribbon.numCornerVertices = 3;
        }

        void BuildShellSide(Side part, int s)
        {
            part.eye = Disc(head, "Eye", default, .121f, .015f, glow);
            part.ear = Piece(head,"Pickup",new(s*.348f,0,0),new(.061f,.203f,.17f),jade);
            part.pickup = Piece(part.ear,"Receiver",new(0,0,-.49f),new(.56f,.63f,.11f),dark)
                .GetComponent<Renderer>();

            Piece(body,"Back runner",new(s*.369f,0,.225f),new(.032f,.481f,.009f),rubber);
            for (int j=-2; j<=2; j++)
                Piece(body,"Exhaust",new(s*.454f,.063f+j*.03f,.118f),new(.005f,.013f,.095f),dark);
            Piece(body,"Branch",new(s*.198f,-.084f,-.295f),new(.236f,.034f,.03f),brass);
            Piece(body,"Riser",new(s*.303f,.023f,-.295f),new(.035f,.23f,.03f),brass);
            for (int j=0; j<5; j++)
                Piece(body,"Fins",new(s*(.158f+.024f*j),.089f,-.292f),new(.013f,.122f,.049f),steel);
            part.sent = Disc(body,"Request",new(s*.169f,-.16f,-.306f),.037f,.022f,dark).GetComponent<Renderer>();
            part.back = Disc(body,"Return",new(s*.25f,-.16f,-.306f),.037f,.022f,dark).GetComponent<Renderer>();
        }

        void BuildDoor()
        {
            // The returns run outside the live bay. The heartbeat projects to Z = -.350.
            serviceDoor = Child(body, "Service door", new(0,-.020f,-.352f));
            Piece(serviceDoor,"Gasket",new(0,0,-.003f),new(.872f,.586f,.006f),dark);
            Piece(serviceDoor,"Enamel",new(0,0,-.010f),new(.836f,.568f,.016f),enamel);
            for (int s=-1; s<=1; s+=2)
            {
                Piece(body,"Side flange",new(s*.395f,-.020f,-.305f),new(.058f,.528f,.094f),dark);
                Piece(body,"Cross flange",new(0,s*.256f-.020f,-.305f),new(.756f,.058f,.094f),dark);
                for (int j=-1; j<=1; j+=2)
                {
                    var at = new Vector3(s*.351f,j*.217f,-.018f);
                    Disc(serviceDoor,"Seat",at,.061f,.006f/drum.bounds.size.y,rubber);
                    Disc(serviceDoor,"Bolt",at+Vector3.back*.006f,.052f,.012f/drum.bounds.size.y,dark);
                    Piece(serviceDoor,"Slot",at+Vector3.back*.012f,new(.046f,.008f,.003f),rubber)
                        .localRotation = Quaternion.Euler(0,0,19);
                }
            }

            for (int j=0; j<4; j++)
            {
                float y = .121f-j*.055f;
                Piece(serviceDoor,"Vent",new(-.242f,y-.009f,-.019f),new(.178f,.012f,.006f),rubber);
                Piece(serviceDoor,"Louvre",new(-.242f,y+.005f,-.023f),new(.191f,.022f,.020f),enamel)
                    .localRotation = Quaternion.Euler(25,0,0);
            }

            var badge = Child(serviceDoor,"Nameplate",new(.226f,.122f,-.018f));
            Piece(badge,"Rim",new(0,0,-.003f),new(.246f,.087f,.009f),brass);
            Piece(badge,"Porcelain",new(0,0,-.009f),new(.236f,.078f,.006f),cream);
            for (int s=-1; s<=1; s+=2)
            for (int j=-1; j<=1; j+=2)
                Disc(badge,"Stud",new(s*.108f,j*.029f,-.012f),.009f,.004f/drum.bounds.size.y,dark);
            Piece(badge,"БОРИС",new(0,0,-.013f),Vector3.one*.001f,Paint("095253"),BadgeLetters());
        }

        // Flat lettering in millimetres. One lit mesh, independent of the HUD font atlas.
        Mesh BadgeLetters()
        {
            var vertices = new List<Vector3>();
            var faces = new List<int>();
            void Stroke(int column, params Vector2[] path)
            {
                var origin = new Vector2(column*39,0);
                for (int i=1; i<path.Length; i++)
                {
                    var along = (path[i]-path[i-1]).normalized*4;
                    var across = Vector2.Perpendicular(along);
                    var a = origin+path[i-1]-along;
                    var b = origin+path[i]+along;
                    int k = vertices.Count;
                    vertices.Add(a+across);
                    vertices.Add(b+across);
                    vertices.Add(b-across);
                    vertices.Add(a-across);
                    faces.AddRange(new[] { k,k+1,k+2, k,k+2,k+3 });
                }
            }
            Stroke(-2,new(10,17),new(-11,17),new(-11,-17),new(6,-17),new(11,-12),new(11,-4),new(6,1),new(-11,1));
            Stroke(-1,new(-6,17),new(6,17),new(11,12),new(11,-12),new(6,-17),new(-6,-17),new(-11,-12),new(-11,12),new(-6,17));
            Stroke(0,new(-11,-17),new(-11,17),new(6,17),new(11,12),new(11,5),new(6,0),new(-11,0));
            Stroke(1,new(-11,17),new(-11,-17),new(11,17),new(11,-17));
            Stroke(2,new(10,12),new(5,17),new(-6,17),new(-11,12),new(-11,-12),new(-6,-17),new(5,-17),new(10,-12));
            var mesh = new Mesh { name = "БОРИС" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            owned.Add(mesh);
            return mesh;
        }
    }
}
#endif
