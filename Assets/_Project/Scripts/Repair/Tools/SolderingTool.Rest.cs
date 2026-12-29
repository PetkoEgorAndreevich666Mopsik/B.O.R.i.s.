using UnityEngine;
using Finish = BORis.MiraMesh.Finish;

namespace BORis
{
    public sealed partial class SolderingTool
    {
        Transform rest;
        Mesh footMesh, socketMesh;
        Material[] paints;

        // The power unit stays at the back. The separate rest fits between
        // the drive stand, the screw tray and the tweezers at the front.
        // Parent it to the installed station so removal hides both together.
        void FitRest(Transform bench)
        {
            rest = new GameObject("Iron rest").transform;
            rest.SetParent(transform.parent,false);
            rest.SetPositionAndRotation(bench.TransformPoint(-.462f,1.104f,-.581f),bench.rotation);
            var socket = new GameObject("Insulated socket").transform;
            socket.SetParent(rest,false);
            socket.SetLocalPositionAndRotation(new Vector3(0,.032f,.016f),Quaternion.Euler(-28,22,0));
            transform.SetPositionAndRotation(socket.position,socket.rotation);

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            paints = new Material[(int)Finish.Brass+1];
            void FinishWith(Finish slot, Color32 tint, float metal, float gloss)
            {
                var paint = new Material(shader) { color = tint, hideFlags = HideFlags.HideAndDontSave };
                paint.SetFloat("_Metallic",metal);
                paint.SetFloat("_Smoothness",gloss);
                paints[(int)slot] = paint;
            }
            FinishWith(Finish.Rubber,new(39,47,50,255),.05f,.21f);
            FinishWith(Finish.Case,new(60,106,109,255),.24f,.36f);
            FinishWith(Finish.Ceramic,new(218,205,168,255),0,.41f);
            FinishWith(Finish.Steel,new(157,164,158,255),.63f,.45f);
            FinishWith(Finish.Brass,new(207,145,71,255),.58f,.49f);

            // Dimensions in millimetres. Low cast base, dark anti-slip pad,
            // two slotted screws and a recessed seat for the swivel.
            var foot = new MiraMesh();
            foot.Box(Finish.Rubber,0,0,125,139,-2,5,2);
            foot.Box(Finish.Case,0,0,130,144,4,16,5);
            foot.Box(Finish.Rubber,0,0,108,121,16,17);
            foot.Turn(Finish.Steel,0,16,32,(42,17),(40,20),(33,22),(28,33),(0,33));
            foot.Box(Finish.Brass,0,-48,66,4,17,18);
            for (int side = -1; side<=1; side+=2)
            {
                foot.Turn(Finish.Steel,side*46,-47,12,(5,17),(5,18),(4,19),(0,19));
                foot.Print(Finish.Rubber,side*46,-47,6,1.2f,19.1f);
            }
            footMesh = foot.Build(rest,"Enamel base",paints);

            // The tip sits clear of the floor inside the ceramic bore.
            // The 19 mm grip collar stops just above the rolled rim.
            var cup = new MiraMesh();
            cup.Turn(Finish.Case,0,0,32,(25,-8),(31,-2),(29,12),(25,24),(24,49));
            cup.Turn(Finish.Steel,0,0,32,(24,45),(26,48),(26,51),(24,53),(20,53));
            cup.Turn(Finish.Ceramic,0,0,32,(21,52),(21,55),(19,57),(14,57),(13,55),(12,15));
            cup.Turn(Finish.Rubber,0,0,32,(12,15),(10,-5),(0,-5));
            cup.Turn(Finish.Brass,0,0,32,(25,24),(26,25),(26,29),(24,30));
            socketMesh = cup.Build(socket,"Ceramic liner",paints);
        }

        void OnDestroy()
        {
            if (rest) Destroy(rest.gameObject);
            if (footMesh) Destroy(footMesh);
            if (socketMesh) Destroy(socketMesh);
            if (paints != null)
                foreach (var paint in paints) if (paint) Destroy(paint);
        }
    }
}
