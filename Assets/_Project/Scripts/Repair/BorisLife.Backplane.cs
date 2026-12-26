#if UNITY_EDITOR
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        Transform inspection;
        Renderer encoder;
        readonly Transform[] combs = new Transform[2], pelvicLinks = new Transform[2];

        // The service view also exposes the glands behind the structural flanges.
        // Fixed looms stay on the chassis. Only the joint runs need re-routing.
        void Loom(string name, Material finish, float width, params Vector3[] path)
        {
            var wire = Cable(name,width,path.Length);
            wire.transform.SetParent(inspection,false);
            wire.useWorldSpace = false;
            wire.sharedMaterial = finish;
            wire.SetPositions(path);
        }

        void BuildBackplane()
        {
            inspection = Child(body,"Behind flanges",default);
            var braid = Paint("B5A583",.31f,.33f,.22f);
            var jacket = Paint("B54726",.13f,.32f,.21f);
            var tin = Paint("738888",.36f,.32f,.19f);
            // Pair of insulated leads from the cell tabs to the isolator.
            Piece(inspection,"Pack isolator",new(-.118f,.184f,-.315f),new(.043f,.058f,.038f),steel);
            for (int i=0; i<2; i++)
            {
                float x = -.265f+.078f*i, y = .229f-.024f*i;
                Loom("Battery tail",i==0 ? jacket : braid,.014f,
                    new(x,.17f,-.333f),new(x,y-.018f,-.366f),new(x+.018f,y,-.366f),
                    new(-.149f,y,-.363f),new(-.109f-i*.018f,y-.031f,-.34f),new(-.109f-i*.018f,.168f,-.33f));
                Piece(inspection,"Clamp",new(x,.173f,-.327f),new(.028f,.014f,.018f),steel);
            }
            Piece(inspection,"Memory header",new(-.099f,.14f,-.305f),new(.028f,.013f,.021f),steel);
            for (int i=0; i<3; i++)
            {
                float x = .062f+.009f*i;
                Piece(inspection,"Memory bus",new(x,.091f,-.326f),new(.005f,.13f,.004f),brass);
                Piece(inspection,"Card clip",new(.138f,.044f+i*.048f,-.32f),new(.016f,.022f,.018f),brass);
                // Each ribbon lane reaches its own pin on every card. Keep
                // crossing traces on the back layer, joined only at their vias.
                for (int j=0;j<4;j++)
                {
                    float pin = .084f+.012f*j, y = .032f+i*.048f;
                    Piece(inspection,"Edge contact",new(pin,y,-.323f),new(.005f,.012f,.004f),steel);
                    if (j==3)
                    {
                        Piece(inspection,"Clip contact",new(.127f,y+.003f,-.323f),new(.014f,.004f,.004f),brass);
                        continue;
                    }
                    float rail = .062f+.009f*j, row = y+(j-1)*.004f;
                    Piece(inspection,"Via",new(rail,row,-.322f),new(.003f,.003f,.009f),steel);
                    Piece(inspection,"Via",new(pin,row,-.32f),new(.003f,.003f,.005f),steel);
                    Piece(inspection,"Card trace",new((rail+pin)*.5f,row,-.318f),
                        new(pin-rail,.002f,.003f),brass);
                }
                Loom("Logic ribbon",tin,.005f,new(x,.15f,-.326f),new(x,.194f+i*.009f,-.365f),
                    new(-.09f-i*.009f,.194f+i*.009f,-.365f),new(-.09f-i*.009f,.138f,-.303f));
            }
            // Copper return bend under the processor, then a guarded impeller.
            Loom("Heat return",copper,.011f,new(-.065f,.052f,-.312f),new(-.065f,.019f,-.313f),
                new(-.045f,-.001f,-.316f),new(.154f,-.001f,-.3f),new(.183f,.028f,-.31f));
            for (int j=-1;j<=1;j+=2)
                Piece(inspection,"Fan guard",new(.25f,.099f,-.35f),new(.142f,.006f,.005f),dark)
                    .localRotation = Quaternion.Euler(0,0,45*j);
            Disc(inspection,"Fan spindle",new(.25f,.099f,-.352f),.019f,.003f,brass);
            Piece(inspection,"Blower relay",new(.118f,.18f,-.326f),new(.034f,.03f,.024f),steel);
            encoder = Disc(inspection,"Neck encoder",new(-.06f,.144f,-.324f),.038f,.006f,dark)
                .GetComponent<Renderer>();
            // A segmented collar surrounds the live centre of the distributor.
            for (int i=0;i<8;i++)
            {
                float a = (i+.5f)*45;
                var radial = Quaternion.Euler(0,0,a);
                Piece(inspection,"Hub winding",new Vector3(0,-.057f,-.324f)+radial*Vector3.up*.068f,
                    new(.024f,.021f,.025f),copper).localRotation = radial;
            }
        }

        void BuildChannels(Side part,int s)
        {
            var bank = Child(inspection,s < 0 ? "Left bus" : "Right bus",default);
            // Lay the two rails out from the centre with the same local coordinates.
            bank.localScale = new(s,1,1);
            Piece(bank,"Stringer",new(.332f,-.014f,-.329f),new(.06f,.385f,.024f),dark);
            Piece(bank,"Shoulder trunk",new(.401f,.194f,-.357f),new(.121f,.075f,.016f),rubber);
            for (int j=0;j<3;j++)
            {
                Piece(bank,"Collar band",new(.364f+.042f*j,.194f,-.365f),new(.016f,.089f,.015f),steel);
                Piece(bank,"Strap",new(.333f,.136f-j*.119f,-.344f),new(.074f,.016f,.015f),steel);
            }
            Piece(bank,"Hip gland",new(.19f,-.271f,-.365f),new(.099f,.066f,.021f),rubber);
            for (int j=-1;j<=1;j+=2)
                Piece(bank,"Gland band",new(.19f,-.271f+j*.024f,-.381f),new(.106f,.012f,.012f),steel);

            // Local drive with command and readback test points, power stage and
            // a separate socket for the pressure return from the foot.
            Piece(bank,"Drive card",new(.205f,-.156f,-.287f),new(.196f,.143f,.017f),jade);
            Piece(bank,"Driver",new(.2f,-.122f,-.302f),new(.093f,.045f,.019f),lens);
            for (int j=0;j<6;j++)
            {
                float x = .164f+.014f*j;
                Piece(bank,"Driver pins",new(x,-.122f,-.298f),new(.006f,.064f,.004f),brass);
                Piece(bank,"Step trace",new(x,-.172f,-.297f),new(.005f,.055f,.004f),brass);
            }
            int index = s<0 ? 0 : 1;
            combs[index] = Piece(bank,"Input comb",new(.2f,-.098f,-.314f),new(.053f,.026f,.024f),steel);
            pelvicLinks[index] = Piece(bank,"Pelvic link",new(.253f,-.214f,-.31f),new(.031f,.025f,.03f),steel);
            Piece(bank,"Step bus",new(.205f,-.199f,-.303f),new(.103f,.007f,.017f),brass);
            Piece(bank,"Load trace",new(.271f,-.207f,-.304f),new(.05f,.005f,.018f),brass);
            for (int j=0;j<2;j++)
            {
                float x = .132f+.136f*j;
                Disc(bank,"Capacitor",new(x,-.113f,-.306f),.035f,.02f,rubber);
                Disc(bank,"Can",new(x,-.113f,-.327f),.023f,.003f,steel);
                Disc(bank,"Test ring",new(x,-.159f,-.306f),.05f,.014f,brass);
            }
            Disc(bank,"Step socket",new(.215f,-.213f,-.313f),.04f,.015f,dark);
            part.stepPad = Disc(bank,"Step request",new(.215f,-.213f,-.334f),.028f,
                .012f/drum.bounds.size.y,controlWire).GetComponent<Renderer>();
            Disc(bank,"Foot socket",new(.292f,-.211f,-.314f),.045f,.011f,dark);
            part.loadPad = Disc(bank,"Load",new(.292f,-.211f,-.328f),.03f,.005f,signal).GetComponent<Renderer>();
            if (s<0)
            {
                for (int j=0;j<3;j++)
                {
                    var at = new Vector3(.174f+j*.036f,-.13f,-.322f);
                    Disc(bank,"Choke",at,.032f,.013f,copper);
                    Disc(bank,"Core",at+Vector3.back*.015f,.016f,.004f,dark);
                }
            }
            else
            {
                for (int j=0;j<5;j++)
                    Piece(bank,"FET fin",new(.164f+j*.018f,-.179f,-.313f),new(.008f,.026f,.03f),steel);
            }
        }
    }
}
#endif
