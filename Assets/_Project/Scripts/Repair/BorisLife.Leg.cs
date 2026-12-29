#if UNITY_EDITOR
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        const float LegLength = .326f;

        void BuildLeg(Side part,Transform root,int sign)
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

            // Each link retains its full pivot span. Stop the enamel short of
            // the joint and put the transverse pin on the angle bisector.
            part.thigh = Child(root,"Leg",default);
            Piece(part.thigh,"Hip seat",new(0,.386f,.018f),new(.114f,.365f,.108f),dark,drum);
            Piece(part.thigh,"Thigh",new(0,-.028f,.017f),new(.191f,.546f,.114f),cream);
            Piece(part.thigh,"Knee socket",new(0,-.317f,.015f),new(.113f,.095f,.104f),steel,drum);
            part.knee = Child(root,"Knee",default);
            Piece(part.knee,"Pivot",default,new(.103f,.169f,.103f),steel,drum).localRotation = Quaternion.Euler(0,0,90);
            Piece(part.knee,"Gaiter",default,new(.144f,.144f,.145f),rubber,ball);
            Piece(part.knee,"Kneecap",new(0,0,-.063f),new(.151f,.112f,.037f),jade);
            Disc(part.knee,"Stud",new(0,0,-.084f),.027f,.004f,brass);
            part.shin = Child(root,"Strut",default);
            Piece(part.shin,"Shin",new(0,.016f,.011f),new(.182f,.566f,.128f),jade);
            Piece(part.shin,"Bellows",new(0,-.340f,.009f),new(.119f,.207f,.119f),dark,drum);
            Piece(part.shin,"Seal",new(0,-.323f,0),new(.137f,.044f,.137f),rubber,drum);
            Piece(part.shin,"Knee stem",new(0,.33f,.006f),new(.110f,.139f,.108f),dark,drum);
            Transform Seat(Transform link,float y,float z)
            {
                var mount = Child(link,"Lid mount",new(0,y,z));
                mount.localScale = new(1,1/LegLength,1);
                return mount;
            }
            FitLid(part.legLoom.upper,Seat(part.thigh,-.028f,-.040f),default,0,.191f,.546f*LegLength,cream,sign,2);
            FitLid(part.legLoom.lower,Seat(part.shin,.016f,-.053f),default,0,.182f,.566f*LegLength,jade,sign,3);
        }
    }
}
#endif
