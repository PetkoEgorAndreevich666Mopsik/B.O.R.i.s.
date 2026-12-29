using UnityEngine;

namespace BORis
{
    internal sealed partial class CoastArchitecture
    {
        const float GripHeight=1.014f,GripRadius=.036f,ElbowRadius=.078f;
        const float RailEdge=6.57f,SideStart=3.49f;

        void BuildTerraceRails()
        {
            // Keep the centre span uninterrupted. Both the oak cap and the
            // gull's feet register against the crown of this 72 mm tube.
            Vector3 start=new(-3.82f,0,RailEdge);
            for(int i=0;i<=6;i++)
            {
                Vector3 p=start+X*(i*1.64f);
                // Cross-member occupies a gap between removable grate trays.
                Box(iron,new(p.x,-.046f,6.4595f),new(.156f,.096f,.283f),.004f);
                Stud(new(p.x,-.074f,6.651f),Z,.018f);
                int corner=i==0?-1:i==6?1:0;
                TerraceStanchion(p,-Z,corner);
                if(corner==0) continue;

                Vector3 outward=X*corner;
                Vector3 foot=new(p.x,0,SideStart);
                TerraceStanchion(foot,-outward,returnEnd:true);
                TerraceStanchion(foot+Z*1.54f,-outward,selector:corner<0);
                TerraceWires(foot,Z,2,1.54f);

                // Returned end dies into its upright without an open cap.
                Vector3 hand=foot+Y*GripHeight;
                Bend(railEnamel,hand+ElbowRadius*(Z-Y),-Z*ElbowRadius,Y*ElbowRadius,GripRadius);
                Vector3 end=p+Y*GripHeight;
                Bend(railEnamel,end-ElbowRadius*(outward+Z),outward*ElbowRadius,Z*ElbowRadius,GripRadius);
                Tube(railEnamel,hand+Z*ElbowRadius,end-Z*ElbowRadius,GripRadius,20,-1,false);
                GripWeld(hand+Z*ElbowRadius,Z);
                GripWeld(end-Z*ElbowRadius,Z);
                GripWeld(end-outward*ElbowRadius,X);
            }
            Vector3 top=start+Y*GripHeight;
            Tube(railEnamel,top+X*ElbowRadius,top+X*(9.84f-ElbowRadius),GripRadius,20,-1,false);
            TerraceWires(start,X,6,1.64f);
        }

        void GripWeld(Vector3 p,Vector3 axis)
        {
            // Low rolled bead conceals the joint between extrusion and bend.
            Tube(railEnamel,p-axis*.009f,p,.033f,20,.038f,false);
            Tube(railEnamel,p,p+axis*.009f,.038f,20,.033f,false);
        }

        void TerraceStanchion(Vector3 p,Vector3 inward,int corner=0,bool returnEnd=false,bool selector=false)
        {
            Box(black,p+.003f*Y,new(.145f,.006f,.145f),.001f);
            Box(iron,p+.015f*Y,new(.146f,.02f,.146f),.003f);
            for(int i=-1;i<=1;i+=2)
            for(int j=-1;j<=1;j+=2)
                Stud(p+new Vector3(i*.052f,.025f,j*.052f),Y,.009f);

            // Welded shoe. Only the selector takes a round post to fit its
            // existing two clamp rings. The others are square hollow sections.
            Box(iron,p+Y*.032f,new(.077f,.016f,.077f),.004f);
            float h=returnEnd?GripHeight-ElbowRadius:.981f;
            if(selector)
                Tube(railEnamel,p+.034f*Y,p+h*Y,.033f,16,-1,false);
            else
                Box(railEnamel,p+Y*((h+.034f)*.5f),new(.064f,h-.034f,.064f),.005f);

            if(returnEnd)
                Tube(railEnamel,p+(h-.018f)*Y,p+(h+.003f)*Y,.042f,16);
            else
            {
                // Offset a corner saddle onto the centreline of the elbow.
                Vector3 seat=p+Y*.977f;
                if(corner!=0) seat-=(X*corner+Z)*(ElbowRadius*.2928932f);
                Box(railEnamel,seat,new(.067f,.022f,.067f),.004f);
            }

            if(selector) return;
            Vector3 marker=p+Y*.87f;
            Quaternion facing=Quaternion.LookRotation(inward,Y);
            Box(iron,marker+inward*.037f,new(.05f,.108f,.014f),.004f,facing);
            Box(ivory,marker+inward*.045f,new(.038f,.078f,.006f),.002f,facing);
            for(int t=-1;t<=1;t+=2)
            {
                Vector3 screw=marker+Y*(t*.046f)+inward*.044f;
                Tube(zinc,screw,screw+inward*.002f,.003f,6);
            }
        }

        void TerraceWires(Vector3 start,Vector3 along,int spans,float pitch)
        {
            for(int line=1;line<=3;line++)
            {
                Vector3 origin=start+Y*(.253f*line);
                for(int i=0;i<spans;i++)
                {
                    Vector3 a=origin+along*(pitch*i);
                    Vector3 b=origin+along*(pitch*(i+1));
                    // A single tensioned line passes through the intermediate
                    // bushes. Only the two terminal posts carry adjusters.
                    Vector3 left=WireSocket(a,along,i==0);
                    Vector3 right=WireSocket(b,-along,i==spans-1);
                    Vector3 previous=left;
                    for(int k=1;k<=4;k++)
                    {
                        float t=.25f*k;
                        Vector3 q=Vector3.Lerp(left,right,t)-Y*(.02f*t*(1-t));
                        Tube(rope,previous,q,.007f,8,-1,false);
                        previous=q;
                    }
                }
            }
        }

        Vector3 WireSocket(Vector3 post,Vector3 axis,bool terminal)
        {
            Vector3 At(float d)=>post+axis*d;
            Tube(iron,At(.027f),At(.037f),.021f,12);
            if(!terminal)
            {
                Tube(steel,At(.037f),At(.045f),.014f,10,.011f);
                return At(.044f);
            }

            // Lock nut, exposed stud, wrench flats and tapered swage.
            Tube(zinc,At(.037f),At(.053f),.017f,6);
            Tube(steel,At(.053f),At(.089f),.008f,8,-1,false);
            Tube(zinc,At(.081f),At(.09f),.0145f,6);
            Tube(iron,At(.09f),At(.173f),.016f,8);
            Tube(steel,At(.173f),At(.206f),.013f,10,.0095f);
            return At(.205f);
        }
    }
}
