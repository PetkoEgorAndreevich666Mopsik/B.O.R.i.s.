using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        // +X towards the bill. Both webbed feet remain planted at y=0.
        // UV0 separates the wings from the neck for small movements on the rock.
        Mesh BuildCormorantMesh()
        {
            // Horizontal sections from the tail coverts to the shoulders.
            void Section(float y,float x,float depth,float breadth,int pigment,bool join=true)
                =>Ring(new(x,y,0),Vector3.right*depth,Vector3.back*breadth,16,Tint(pigment,.18f),join);
            Section(.119f,-.097f,.025f,.023f,0x181d22,false);
            Section(.145f,-.079f,.066f,.054f,0x1e2428);
            Section(.181f,-.047f,.111f,.078f,0x292a29);
            Section(.235f,-.018f,.137f,.095f,0x2f302f);
            Section(.289f,.013f,.131f,.098f,0x273034);
            Section(.347f,.037f,.111f,.087f,0x263637);
            Section(.383f,.057f,.084f,.068f,0x293637);
            Section(.411f,.073f,.051f,.048f,0x243032);
            Section(.43f,.079f,.025f,.027f,0x1e282c);
            Ends(0,16);
            // Long stiff rectrices act as a prop when the bird leans back.
            for(int i=-4;i<=4;i++)
            {
                float f=i*.25f;
                DryingFeather(new(-.087f,.184f,.037f*f),new(-.319f+.035f*f*f,.03f+.01f*f*f,.079f*f),
                    Vector3.forward,Vector3.up*.012f,.015f,i%2==0 ? 0x26282a : 0x1c2228);
            }
            // Each articulated link gets its own UV code. The thigh coverts
            // follow the pelvis while the web stays flat during compression.
            var legs=new (int thigh,int shin,int web,int end)[2];
            for(int s=-1;s<=1;s+=2)
            {
                Vector3 hock=new(-.054f,.077f,.05f*s), heel=new(-.021f,.011f,.048f*s);
                Oval(new(-.023f,.177f,.044f*s),new(.049f,.071f,.042f),0x25282a,9);
                int thigh=positions.Count;
                Shaft(new(.007f,.162f,.052f*s),hock,.023f,0x2a2d2f,8,.013f);
                int shin=positions.Count;
                Shaft(hock,heel,.012f,0x393837,8,.009f);
                // All four toes share one continuous web.
                int start=positions.Count;
                Ring(heel+Vector3.left*.011f,Vector3.up*.007f,Vector3.forward*.011f,8,Tint(0x262729,.19f),false);
                Ring(new(.015f,.005f,.054f*s),Vector3.up*.005f,Vector3.forward*.022f,8,Tint(0x393537,.19f),true);
                Ring(new(.049f,.003f,.057f*s),Vector3.up*.003f,Vector3.forward*.026f,8,Tint(0x2a292b,.19f),true);
                Ends(start,8);
                for(int j=0;j<4;j++)
                    Shaft(heel,new(.066f-.006f*Abs(j-2),.002f,(.026f+.021f*j)*s),.005f,0x29262a,6,.0018f);
                legs[s<0 ? 0 : 1]=(thigh,shin,start,positions.Count);
            }

            // The base overlaps the breast so a slight turn about (.068,.372,0)
            // never opens the throat. The nape narrows behind the cheek.
            int neck=positions.Count;
            Section(.359f,.065f,.062f,.054f,0x232f32,false);
            Section(.403f,.076f,.059f,.049f,0x273737);
            Section(.45f,.093f,.049f,.042f,0x213437);
            Section(.49f,.094f,.042f,.037f,0x202d32);
            Section(.531f,.076f,.037f,.034f,0x1a282d);
            Section(.572f,.064f,.036f,.032f,0x203235);
            Section(.607f,.069f,.036f,.033f,0x223638);
            Section(.636f,.094f,.052f,.036f,0x263433);
            Section(.659f,.122f,.066f,.042f,0x292e2c);
            Section(.684f,.126f,.068f,.043f,0x223135);
            Section(.703f,.121f,.054f,.036f,0x202c30);
            Section(.715f,.118f,.032f,.022f,0x203238);
            Section(.719f,.117f,.009f,.007f,0x28373b);
            Ends(neck,16);
            for(int s=-1;s<=1;s+=2)
            {
                Oval(new(.153f,.658f,.029f*s),new(.033f,.017f,.011f),0xa86928,9,.2f);
                Oval(new(.153f,.682f,.04f*s),new(.007f,.007f,.0047f),0x447568,8,.28f);
                Oval(new(.155f,.682f,.044f*s),new(.004f,.004f,.002f),0x101519,7,.36f);
            }
            int bill=positions.Count;
            void Culmen(float x,float y,float depth,float width,int colour)
                =>Ring(new(x,y,0),Vector3.up*depth,Vector3.forward*width,10,
                    Tint(colour,.23f),positions.Count>bill);
            Culmen(.148f,.662f,.022f,.028f,0xb97d36);
            Culmen(.181f,.661f,.021f,.022f,0xd19542);
            Culmen(.201f,.665f,.014f,.015f,0x93816b);
            Culmen(.236f,.666f,.011f,.01f,0x8e877e);
            Culmen(.248f,.663f,.01f,.008f,0x685b51);
            Culmen(.254f,.657f,.009f,.006f,0x473e37);
            Culmen(.256f,.648f,.006f,.003f,0x383432);
            Ends(bill,10);

            int wings=positions.Count;
            CormorantWing(-1);
            CormorantWing(1);
            var mask=new Vector2[positions.Count];
            foreach(var leg in legs)
            {
                for(int i=leg.thigh;i<leg.end;i++)
                    mask[i].x=i<leg.shin ? 2 : i<leg.web ? 3 : 4;
            }
            for(int i=neck;i<wings;i++) mask[i]=Vector2.up;
            for(int i=wings;i<mask.Length;i++) mask[i]=Vector2.right;
            var mesh=new Mesh{name="Cormorant • drying wings"};
            meshes.Add(mesh);
            mesh.SetVertices(positions);
            mesh.SetColors(colours);
            mesh.SetUVs(0,mask);
            mesh.SetTriangles(faces,0,false);
            mesh.RecalculateNormals();
            mesh.bounds=new Bounds(new(.12f,.32f,0),new(1.74f,1.8f,1.68f));
            positions.Clear();
            colours.Clear();
            faces.Clear();
            return mesh;
        }

        void CormorantWing(int s)
        {
            // Leading edge from shoulder (.028,.344,±.075) to wrist. The
            // wrist is high, the fingers hang down with a slight twist.
            int first=positions.Count;
            Vector3 At(float x,float y,float span)=>new(x,y-.022f*span*(1-s),s*span);
            void Cover(float span,float x,float y,float chord,float depth,int colour)
            {
                Vector3 axis=new(.549f,.836f,0);
                Vector3 normal=new(-.836f*s,.549f*s,0);
                int begin=positions.Count;
                Ring(At(x,y,span),axis*chord,normal*depth,12,Tint(colour,.2f),begin>first);
                for(int j=begin;j<positions.Count;j++)
                {
                    float edge=Cos((j-begin)*PI/6);
                    float sheen=Clamp01(.6f+14*(x-positions[j].x));
                    colours[j]=Color.Lerp(colours[j],Tint(0x463e33,.18f),sheen*.66f);
                    colours[j]=Color.Lerp(colours[j],Tint(0x172229,.15f),edge*edge*.65f);
                }
            }
            Cover(.044f,.013f,.341f,.073f,.036f,0x283333);
            Cover(.109f,-.017f,.353f,.106f,.04f,0x2f393a);
            Cover(.188f,-.049f,.36f,.113f,.029f,0x28302d);
            Cover(.261f,-.05f,.38f,.107f,.024f,0x2d3230);
            Cover(.345f,-.026f,.407f,.099f,.02f,0x2c3231);
            Cover(.421f,.001f,.432f,.085f,.018f,0x2b3539);
            Cover(.47f,.01f,.431f,.073f,.015f,0x233135);
            Cover(.525f,.008f,.413f,.051f,.012f,0x223035);
            Cover(.553f,.003f,.393f,.027f,.006f,0x22292b);
            Ends(first,12);
            // Overlapping inner vanes retain a continuous trailing edge.
            for(int j=0;j<12;j++)
            {
                float f=j/11f;
                float bend=Sin(f*PI);
                Vector3 quill=At(-.005f-.047f*bend,.335f+.09f*f,.069f+.34f*f);
                Vector3 tip=At(-.138f-.036f*bend,.189f+.033f*f+.004f*Cos(j*2.12f),.081f+.389f*f);
                DryingFeather(quill,tip,Vector3.forward,new(-.014f,.007f,0),.026f,j%2==0 ? 0x25292e : 0x21262a);
            }
            // The outer primaries part into broad, tapered fingers.
            Vector3[] tips={
                At(-.146f,.214f,.497f),At(-.134f,.206f,.527f),At(-.114f,.21f,.557f),
                At(-.091f,.222f,.59f),At(-.068f,.234f,.627f),At(-.048f,.251f,.658f),
                At(-.021f,.278f,.686f),At(.006f,.316f,.697f),At(.032f,.356f,.679f),
                At(.047f,.397f,.63f)
            };
            for(int j=0;j<tips.Length;j++)
            {
                float f=j/9f;
                Vector3 root=At(-.035f+.08f*f,.376f+.092f*f,.38f+.081f*f);
                Vector3 across=new(.21f+.24f*f,f,-s*(1-f));
                DryingFeather(root,tips[j],across,new(.008f,.012f,.028f*s),.029f-.006f*f,
                    j%2==0 ? 0x192329 : 0x20272c);
            }
        }

        void DryingFeather(Vector3 root,Vector3 tip,Vector3 across,Vector3 bow,float width,int colour)
        {
            Vector3 dir=(tip-root).normalized;
            Vector3 normal=Vector3.Cross(dir,across).normalized;
            Vector3 tangent=Vector3.Cross(normal,dir);
            int first=positions.Count;
            void Vane(float t,float breadth)
            {
                Vector3 point=Vector3.Lerp(root,tip,t)+bow*(4*t*(1-t));
                float radius=width*breadth;
                Color ink=Color.Lerp(Tint(colour,.16f),Tint(0x131a21,.13f),t*t*.74f);
                Ring(point,tangent*radius,normal*(.001f+.095f*radius),6,ink,positions.Count>first);
            }
            Vane(0,.55f);
            Vane(.37f,1);
            Vane(.7f,.92f);
            Vane(.92f,.55f);
            Vane(1,.106f);
            Ends(first,6);
        }
    }
}
