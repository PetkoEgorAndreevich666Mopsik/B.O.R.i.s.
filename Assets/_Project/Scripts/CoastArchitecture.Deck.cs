using UnityEngine;

namespace BORis
{
    internal sealed partial class CoastArchitecture
    {
        void BuildTerraceDeck()
        {
            // The walking plane is the original collider's y=0. Recess the
            // structure below the inserts so the trench has real depth.
            Box(iron,new(1.1f,-.373f,4.815f),new(9.996f,.398f,3.65f),.024f);
            Box(steel,new(1.1f,-.184f,6.609f),new(10,.032f,.084f),.004f);
            Box(iron,new(1.1f,-.197f,6.644f),new(9.99f,.033f,.014f),.003f);

            // End plates tie the stanchion bridges into the box girder.
            // Keep them between the scuppers, inside the existing drip line.
            Box(iron,new(1.1f,-.542f,6.63f),new(9.99f,.032f,.042f),.005f);
            for(int i=0;i<=6;i++)
            {
                var plate=new Vector3(-3.82f+i*1.64f,-.37f,6.642f);
                Box(steel,plate,new(.132f,.302f,.012f),.003f);
                for(int j=-1;j<=1;j+=2)
                    Stud(plate+Y*(.109f*j)+Z*.006f,Z,.012f);
            }

            const float pitch=10f/7;
            for(int i=0;i<7;i++)
            {
                float x=-3.9f+pitch*(i+.5f);
                Box(deck,new(x,-.088f,4.785f),new(pitch-.01f,.176f,3.07f),.005f);
                if(i>0) Box(black,new(x-.5f*pitch,-.012f,4.785f),new(.011f,.016f,3.07f),.002f);
                for(int s=-1;s<=1;s+=2)
                {
                    DeckSocket(x+s*.66f,3.37f);
                    DeckSocket(x+s*.66f,6.285f);
                }
            }
            for(int s=-1;s<=1;s+=2)
            {
                float x=1.1f+s*4.995f;
                Box(iron,new(x,-.089f,4.79f),new(.01f,.18f,3.08f),.002f);
                Box(steel,new(1.1f+s*4.97f,-.184f,4.952f),new(.06f,.023f,3.23f),.004f);
            }
            TerraceSill();
            TerraceDrain();
        }

        void DeckSocket(float x,float z)
        {
            // The ring and screw share an edge. Alternating the inner radius
            // gives six straight flats inside the twelve-sided head.
            var seal=Get(black);
            var lip=Get(zinc);
            var screw=Get(iron);
            Vector3 p=new(x,.0007f,z),seat=p+.002f*Y,edge=p-.0008f*Y;
            Vector3 a=X,ha=.006f*X;
            for(int i=1;i<=12;i++)
            {
                float angle=i*Mathf.PI/6;
                var b=X*Mathf.Cos(angle)+Z*Mathf.Sin(angle);
                var hb=b*(i%2==0 ? .006f : .00519615f);
                var radial=(a+b).normalized;
                seal.Face(edge+a*.022f,edge+b*.022f,p+b*.018f,p+a*.018f,Y);
                lip.Face(p+a*.018f,p+b*.018f,seat+b*.016f,seat+a*.016f,(radial+Y).normalized);
                lip.Face(seat+a*.016f,seat+b*.016f,seat+b*.012f,seat+a*.012f,Y);
                screw.Face(seat+a*.012f,seat+b*.012f,seat+hb,seat+ha,Y);
                seal.Face(seat+ha,seat+hb,p+hb,p+ha,Vector3.Cross(hb-ha,Y).normalized);
                seal.Face(p+ha,p+hb,p,p,Y);
                a=b;
                ha=hb;
            }
        }

        // Reuse the two moving "Grab" nodes and four mounts. Their positions,
        // interaction rays and parent slide with the original door.
        void TerracePulls(Transform door)
        {
            var brass=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Brushed pull"};
            brass.color=new Color32(174,115,53,255);
            brass.SetFloat("_Metallic",.51f);
            brass.SetFloat("_Smoothness",.48f);
            owned.Add(brass);
            Tube(brass,-.302f*Y,.302f*Y,.019f,24);
            foreach(float y in new[]{-.27f,.19f})
                Tube(brass,Y*(y-.023f),Y*(y+.023f),.024f,24);
            for(int s=-1;s<=1;s+=2)
            {
                var end=Y*s;
                Tube(brass,.298f*end,.307f*end,.021f,24);
                Tube(brass,.307f*end,.31f*end,.021f,24,.017f);
            }
            Mesh pull=BakeMesh("C-07 • turned handle",Get(brass));
            batches.Remove(brass);

            Mesh Mount(float side)
            {
                // Stile at x=1.18, grip at 1.093, foot centred at 1.13.
                var outwards=Z*side;
                Box(brass,.05f*X-.016f*outwards,new(.046f,.096f,.011f),.004f);
                Box(brass,.05f*X+.009f*outwards,new(.037f,.039f,.043f),.005f);
                Box(brass,.008f*X+.028f*outwards,new(.1f,.034f,.028f),.006f);
                for(int s=-1;s<=1;s+=2)
                {
                    var screw=.05f*X+.034f*s*Y;
                    Tube(brass,screw-.012f*outwards,screw-.007f*outwards,.007f,6);
                }
                var mesh=BakeMesh("C-07 • handle rose",Get(brass));
                batches.Remove(brass);
                return mesh;
            }
            Mesh inside=Mount(-1),outside=Mount(1);
            foreach(Transform piece in door)
            {
                if(piece.name!="Grab" && piece.name!="Handle foot") continue;
                piece.localScale=Vector3.one;
                piece.GetComponent<MeshFilter>().sharedMesh=piece.name=="Grab"?pull:
                    piece.localPosition.z>0?outside:inside;
                piece.GetComponent<MeshRenderer>().sharedMaterial=brass;
            }
        }

        void TerraceSill()
        {
            // Under the fixed glass the existing sill reaches z=3.085.
            // The wider tread spans only the open doorway, between mullions.
            Box(iron,new(1.1f,-.087f,3.119f),new(9.99f,.174f,.262f),.003f);
            Box(steel,new(4.05f,.003f,3.0425f),new(2.332f,.006f,.085f),.002f);
            Box(black,new(1.1f,.002f,3.094f),new(9.526f,.005f,.018f),.002f);
            Box(steel,new(1.1f,.003f,3.17f),new(9.526f,.006f,.134f),.002f);
            Box(black,new(1.1f,.001f,3.244f),new(9.526f,.003f,.014f),.001f);
            for(int j=0;j<3;j++)
                Box(zinc,new(1.1f,.009f,3.122f+.046f*j),new(9.526f,.007f,.012f),.003f);
            for(int i=0;i<12;i++)
            {
                Vector3 p=new(-3.52f+i*.84f,.006f,3.191f);
                Tube(iron,p,p+.001f*Y,.01f,10);
                Tube(zinc,p+.001f*Y,p+.002f*Y,.007f,6);
            }
        }

        void TerraceDrain()
        {
            // One lift-out grate per bay. Keep the full 156 mm steel bridge
            // under every stanchion clear of the bearing bars.
            Box(iron,new(1.1f,-.057f,6.625f),new(10,.114f,.052f),.005f);
            Box(black,new(1.1f,-.171f,6.46f),new(9.99f,.01f,.271f));
            for(int i=0;i<6;i++)
            {
                float x=-3f+i*1.64f;
                // Open scupper through the fascia, exiting over the drip lip.
                for(int s=-1;s<=1;s+=2)
                {
                    Box(iron,new(x+s*.46f,-.141f,6.625f),new(.72f,.056f,.05f),.002f);
                    Box(iron,new(x+s*.732f,-.024f,6.46f),new(.012f,.044f,.274f),.002f);
                }
                Box(steel,new(x,-.168f,6.587f),new(.202f,.008f,.128f),.002f);
                Box(steel,new(x,-.04f,6.33f),new(1.48f,.08f,.02f),.003f);
                Box(iron,new(x,-.044f,6.35f),new(1.474f,.012f,.035f));
                Box(iron,new(x,-.044f,6.582f),new(1.474f,.012f,.04f));
                for(int j=0;j<5;j++)
                    Box(steel,new(x,-.007f,6.35f+j*.059f),new(1.455f,.01f,.007f));
                for(int j=0;j<29;j++)
                    Box(iron,new(x+.05f*(j-14),-.021f,6.468f),new(.008f,.04f,.26f));
            }
        }
    }
}
