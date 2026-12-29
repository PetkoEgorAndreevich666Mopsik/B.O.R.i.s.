using UnityEngine;
using Finish = BORis.MiraMesh.Finish;

namespace BORis
{
    // MiraMesh uses millimetres. X follows the guides, Z is up the cabinet
    // and Y measures the stand-off from the original front of the plinth.
    internal sealed class ConsoleHatch : MonoBehaviour
    {
        readonly Material[] finishes = new Material[(int)Finish.Brass + 1];
        Mesh cabinetMesh, coverMesh, catchMesh;
        Transform cover, lever;
        float travel;
        bool opening;

        public string Prompt => opening ? "Закрыть люк пульта" : "Открыть люк пульта";

        internal static ConsoleHatch Build(Transform parent)
        {
            var root = new GameObject("ConsoleHatch");
            root.transform.SetParent(parent, false);
            root.transform.SetLocalPositionAndRotation(new(-4.898f,.278f,-3.65f),
                Quaternion.LookRotation(Vector3.up, Vector3.right));
            var hatch = root.AddComponent<ConsoleHatch>();
            hatch.Paints();
            hatch.BuildCabinet();
            hatch.BuildCover();
            hatch.enabled = false;
            return hatch;
        }

        public void Interact()
        {
            opening = !opening;
            enabled = true;
            WorkshopAudio.Play(opening && travel < .18f ? WorkshopSound.LatchSnap : WorkshopSound.HingeMotion,
                .19f, lever.position);
        }

        void Update()
        {
            // A single reversible cursor first releases the pawl, then moves
            // the door. Reversing mid-slide cannot leave a delayed callback.
            float old = travel;
            travel = Mathf.MoveTowards(old, opening ? 1 : 0, Time.deltaTime / .56f);
            float unlock = Mathf.SmoothStep(0,1,travel/.18f);
            float slide = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,1,travel));
            lever.localRotation = Quaternion.Euler(0,unlock*76,0);
            cover.localPosition = new(.52f*slide,.004f*unlock,0);
            if (old < .18f && travel >= .18f)
                WorkshopAudio.Play(WorkshopSound.HingeMotion,.16f,cover.position);
            if (travel != (opening ? 1 : 0)) return;
            WorkshopAudio.Play(opening ? WorkshopSound.FrameCatch : WorkshopSound.LatchSnap,.21f,lever.position);
            enabled = false;
        }

        void OnDestroy()
        {
            if (cabinetMesh) Destroy(cabinetMesh);
            if (coverMesh) Destroy(coverMesh);
            if (catchMesh) Destroy(catchMesh);
            foreach (var mat in finishes) if (mat) Destroy(mat);
        }

        void Paints()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            void Paint(Finish id, int rgb, float metal, float gloss)
            {
                var mat = finishes[(int)id] = new Material(shader)
                {
                    name = "Console hatch " + id,
                    color = new Color32((byte)(rgb >> 16),(byte)(rgb >> 8),(byte)rgb,255),
                    hideFlags = HideFlags.HideAndDontSave
                };
                mat.SetFloat("_Metallic",metal);
                mat.SetFloat("_Smoothness",gloss);
            }

            Paint(Finish.Case,    0x504E4C,.27f,.40f);
            Paint(Finish.Edge,    0x80776D,.5f,.44f);
            Paint(Finish.Steel,   0xBFBAAD,.56f,.51f);
            Paint(Finish.Copper,  0xBD6336,.44f,.46f);
            Paint(Finish.Mask,    0x346257,.08f,.34f);
            Paint(Finish.Trace,   0xA94229,.05f,.27f);
            Paint(Finish.Ceramic, 0xE2CC9F,.03f,.29f);
            Paint(Finish.Rubber,  0x201F20,.01f,.23f);
            Paint(Finish.Brass,   0xD6A052,.46f,.52f);
        }

        void BuildCabinet()
        {
            var hit = gameObject.AddComponent<BoxCollider>();
            hit.center = new(0,.025f,0);
            hit.size = new(.507f,.049f,.338f);

            var b = new MiraMesh();
            b.Box(Finish.Rubber,260,0,1114,389,-1,7,3);
            b.Box(Finish.Edge,260,0,1104,380,6,12,2);
            b.Box(Finish.Rubber,0,0,510,334,11,14);
            // The right-hand parking bay is recessed behind the moving skin.
            b.Box(Finish.Case,524,0,508,334,11,50,6);
            for (int i=0;i<6;i++)
            {
                int z = -79 + 31*i;
                b.Box(Finish.Rubber,539,z,282,16,48,52,2);
                b.Box(Finish.Edge,539,z+5,277,10,52,57,2);
            }
            foreach (int s in new[]{-1,1})
            {
                b.Box(Finish.Case,260+s*534,0,29,348,10,78,4);
                b.Box(Finish.Edge,260,s*176,1106,27,9,72,3);
                b.Box(Finish.Steel,260,s*161,1056,11,54,77,2);
                b.Box(Finish.Rubber,260,s*170,1041,7,72,74);
                foreach (int end in new[]{-1,1})
                    Screw(b,260+end*534,s*159,78);
            }
            b.Box(Finish.Edge,255,0,20,325,10,55,3);
            PowerUnit(b);
            LogicBoard(b);
            Harness(b);
            cabinetMesh = b.Build(transform,"Console supply and control",finishes);
        }

        static void Screw(MiraMesh b, float x, float z, float depth)
        {
            b.Turn(Finish.Steel,x,z,8,(7,depth-2),(7,depth+2),(5,depth+4),(0,depth+4));
            b.Box(Finish.Rubber,x,z,7,1.8f,depth+4,depth+4.6f);
        }

        static void PowerUnit(MiraMesh b)
        {
            b.Box(Finish.Edge,-136,27,188,211,14,21,3);
            b.Box(Finish.Rubber,-136,47,164,150,20,27,4);
            // Split windings with a laminated iron core and a strap over the centre.
            for (int side=-1; side<=1; side+=2)
            {
                int x = -136+side*38;
                b.Box(Finish.Copper,x,47,52,112,26,47,6);
                for (int i=0;i<12;i++) b.Box(Finish.Brass,x,-2+9*i,51,3,46,49,1);
                b.Box(Finish.Case,x,47,18,118,47,51,1);
                foreach (int sign in new[]{-1,1})
                    Screw(b,-136+side*80,28+sign*92,21);
            }
            for (int i=0;i<5;i++)
            {
                int x = -201+32*i;
                b.Box(Finish.Ceramic,x,-49,28,34,21,38,2);
                Screw(b,x,-49,38);
            }
            b.Box(Finish.Rubber,-141,-105,166,45,14,22);
            for (int i=0;i<3;i++)
            {
                float x = -193+52*i;
                b.Turn(Finish.Case,x,-105,16,(20,22),(20,47),(18,50),(0,50));
                b.Turn(Finish.Steel,x,-105,16,(16,50),(15,52),(0,52));
                b.Box(Finish.Edge,x,-105,18,2,52,53);
                b.Box(Finish.Edge,x,-105,2,18,52,53);
            }
        }

        static void LogicBoard(MiraMesh b)
        {
            b.Box(Finish.Mask,114,9,221,253,14,22,2);
            foreach (int s in new[]{-1,1})
            {
                Screw(b,18,9+s*110,22);
                Screw(b,210,9+s*110,22);
            }
            for (int i=0;i<3;i++)
            {
                int x = 52+i*63;
                b.Box(Finish.Rubber,x,78,56,59,22,28,2);
                b.Box(i==1 ? Finish.Trace : Finish.Ceramic,x,78,49,52,27,48,4);
                b.Box(Finish.Edge,x,80,23,5,48,49);
                for (int k=0;k<3;k++)
                {
                    b.Box(Finish.Copper,x-9+k*9,37,2,30,22,23);
                    b.Box(Finish.Copper,x-9+k*9,115,2,20,22,23);
                }
            }
            for (int row=0;row<2;row++)
            {
                int z = 8-row*56;
                b.Box(Finish.Rubber,66,z,61,30,22,34,2);
                for (int j=0;j<7;j++)
                {
                    b.Box(Finish.Steel,42+8*j,z-17,3,7,22,29);
                    b.Box(Finish.Steel,42+8*j,z+17,3,7,22,29);
                }
                b.Box(Finish.Edge,155,z,88,38,22,26);
                for (int j=0;j<9;j++) b.Box(Finish.Steel,119+9*j,z,4,38,26,45,1);
            }
            b.Box(Finish.Ceramic,116,-91,127,21,22,33,2);
            for (int i=0;i<12;i++) b.Box(Finish.Brass,61+i*10,-91,4,16,32,36);
        }

        static void Harness(MiraMesh b)
        {
            for (int i=0;i<4;i++)
            {
                Finish wire = i==0 ? Finish.Trace : i==1 ? Finish.Ceramic : Finish.Rubber;
                int x = -201+i*32, y = -70-i*4, depth = 40+i*3;
                b.Box(wire,x,(y-49)*.5f,5,-y-49,depth-3,depth+2);
                b.Box(wire,(x-24+i*8)*.5f,y,-24+i*8-x+5,5,depth-3,depth+2);
                b.Box(wire,-24+i*8,9,5,271,depth-3,depth+2);
                b.Box(wire,43+i*8,-124-i*6,139,5,depth-3,depth+2);
                b.Box(wire,110+i*8,-107-i*3,5,34+i*6,depth-3,depth+2);
            }
            foreach (int z in new[]{-91,-11,109})
                b.Box(Finish.Edge,-12,z,38,9,35,55,2);
            b.Box(Finish.Rubber,-12,139,46,19,14,57,3);
            b.Box(Finish.Rubber,120,-91,46,17,35,56,2);
        }

        void BuildCover()
        {
            var d = new MiraMesh();
            d.Box(Finish.Edge,0,0,517,331,59,73,5);
            d.Box(Finish.Case,0,0,506,321,70,78,4);
            d.Box(Finish.Edge,0,0,482,294,77,80,1);
            d.Box(Finish.Case,0,0,473,284,79,82,1);
            foreach (int s in new[]{-1,1})
            {
                Screw(d,s*235,-139,81);
                Screw(d,s*235,139,81);
            }
            for (int i=0;i<6;i++)
            {
                int z = 36-i*22;
                d.Box(Finish.Rubber,18,z,230,12,81,84);
                d.Box(Finish.Edge,18,z+5,226,8,83,90,3);
            }
            // Slotted D grip and a direction arrow on the sliding face.
            foreach (int s in new[]{-1,1})
                d.Box(Finish.Edge,193,s*64,36,29,80,100,5);
            d.Box(Finish.Steel,193,0,28,144,96,113,7);
            d.Box(Finish.Ceramic,22,97,86,7,81,83);
            for (int i=0;i<5;i++)
                foreach (int s in new[]{-1,1})
                    d.Box(Finish.Ceramic,65-5*i,97+s*i*4,8,6,82,83);
            d.Turn(Finish.Rubber,-179,0,24,(46,82),(46,88),(43,91),(0,91));
            d.Turn(Finish.Steel,-179,0,24,(38,90),(36,94),(0,94));
            coverMesh = d.Build(transform,"Sliding service cover",finishes);
            cover = transform.Find("Sliding service cover");
            var hit = cover.gameObject.AddComponent<BoxCollider>();
            hit.center = new(0,.083f,0);
            hit.size = new(.517f,.053f,.331f);

            var latch = new MiraMesh();
            latch.Turn(Finish.Case,0,0,20,(29,0),(29,6),(26,9),(0,9));
            latch.Box(Finish.Trace,0,0,19,68,6,22,5);
            latch.Box(Finish.Ceramic,0,22,7,11,22,23);
            catchMesh = latch.Build(cover,"Quarter turn",finishes);
            lever = cover.Find("Quarter turn");
            lever.localPosition = new(-.179f,.094f,0);
        }
    }
}
