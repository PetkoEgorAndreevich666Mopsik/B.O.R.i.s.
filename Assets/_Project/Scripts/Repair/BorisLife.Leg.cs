#if UNITY_EDITOR
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        Mesh shinCasting;

        void Inlay(Transform root, float depth, float width, float length)
        {
            Piece(root,"Rim",new(0,0,-depth),new(width+.008f,length+.008f,.010f),dark,rounded);
            Piece(root,"Inspection hatch",new(0,0,-depth-.005f),new(width,length,.012f),cream,rounded);
            for (int j=-1; j<=1; j+=2)
            {
                var p = new Vector3(0,j*length*.298f,-depth-.013f);
                Disc(root,"Screw",p,.020f,.005f,brass);
                var slot = Piece(root,"Driver slot",p-Vector3.forward*.003f,new(.014f,.003f,.002f),dark);
                slot.localRotation = Quaternion.Euler(0,0,j*29);
            }
        }

        void BuildLeg(Side part,Transform root)
        {
            part.foot = Child(root,"Foot",default);
            Piece(part.foot,"Sole",new(0,.032f,-.049f),new(.238f,.040f,.34f),rubber);
            for (int i=0; i<7; i++)
                Piece(part.foot,"Tread",new(0,.009f,-.20f+i*.05033f),new(.224f,.018f,.038f),rubber);
            Piece(part.foot,"Boot",new(0,.086f,-.049f),new(.232f,.079f,.324f),cream,rounded);
            Piece(part.foot,"Toe",new(0,.081f,-.199f),new(.186f,.062f,.042f),cream,rounded);
            part.sole = Piece(part.foot,"Contact",new(0,.080f,-.219f),new(.138f,.029f,.012f),jade,rounded)
                .GetComponent<Renderer>();
            Piece(part.foot,"Ankle",new(0,.127f,0),new(.156f,.012f,.156f),steel,drum);
            Piece(part.foot,"Ankle pivot",new(0,.137f,0),Vector3.one*.097f,rubber,ball);
            if (!shinCasting) shinCasting = Housing(.27f,.20f);

            // Each link retains its full pivot span. Stop the enamel short of
            // the joint and put the transverse pin on the angle bisector.
            part.thigh = Child(root,"Leg",default);
            Piece(part.thigh,"Hip seat",new(0,.386f,0),new(.129f,.365f,.129f),dark,drum);
            Piece(part.thigh,"Thigh",new(0,-.014f,0),new(.163f,.522f,.158f),cream,rounded);
            Piece(part.thigh,"Knee socket",new(0,-.317f,0),new(.113f,.095f,.112f),steel,drum);
            part.knee = Child(root,"Knee",default);
            Piece(part.knee,"Pivot",default,new(.103f,.169f,.103f),steel,drum).localRotation = Quaternion.Euler(0,0,90);
            Piece(part.knee,"Gaiter",default,new(.144f,.144f,.145f),rubber,ball);
            Disc(part.knee,"Kneecap",new(0,0,-.063f),.132f,.018f,jade);
            Disc(part.knee,"Stud",new(0,0,-.084f),.027f,.004f,brass);
            part.shin = Child(root,"Strut",default);
            Piece(part.shin,"Shin",new(0,.016f,0),new(.137f,.54f,.149f),jade,shinCasting);
            Piece(part.shin,"Bellows",new(0,-.340f,0),new(.119f,.207f,.119f),dark,drum);
            Piece(part.shin,"Seal",new(0,-.323f,0),new(.137f,.044f,.137f),rubber,drum);
            Piece(part.shin,"Knee stem",new(0,.33f,0),new(.110f,.139f,.108f),dark,drum);
            var trim = Child(part.shin,"Shin trim",default);
            trim.localScale = new(1,1/.326f,1);
            trim.localRotation = Quaternion.Euler(-1.5f,0,0);
            Inlay(trim,.074f,.052f,.137f);
        }
    }
}
#endif
