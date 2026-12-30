using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        // A shared gliding pose for the birds over the channel. Keep the
        // palette of the visitor on the rail, with the weight of the head
        // drawn forward and the feet tucked against the lower tail coverts.
        Mesh BuildFlightMesh()
        {
            var ivory=Tint(0xf5f1e8,.14f);
            var pearl=Tint(0xc5c9c8,.12f);
            var dove=Tint(0x758698,.15f);
            var slate=Tint(0x212b37,.14f);
            const int ribs=14;
            Loft(0xf5f1e8,ribs,
                new(-.218f,-.008f,.010f,.018f),new(-.192f,-.011f,.021f,.042f),
                new(-.155f,-.016f,.034f,.054f),new(-.110f,-.023f,.048f,.064f),
                new(-.059f,-.028f,.063f,.074f),new(-.007f,-.025f,.071f,.080f),
                new( .034f,-.021f,.069f,.077f),new( .078f,-.012f,.061f,.065f),
                new( .112f, .001f,.051f,.050f),new( .140f, .015f,.046f,.044f),
                new( .163f, .023f,.049f,.047f),new( .183f, .026f,.048f,.045f),
                new( .203f, .026f,.040f,.038f),new( .217f, .024f,.028f,.028f),
                new( .223f, .022f,.013f,.015f));
            for(int i=0;i<positions.Count;i++)
            {
                Vector3 p=positions[i];
                float bib=InverseLerp(-.091f,.004f,p.y);
                float mantle=SmoothStep(0,1,InverseLerp(.081f,.008f,p.x))
                    *SmoothStep(0,1,InverseLerp(-.017f,.018f,p.y+.2f*Abs(p.z)))
                    *InverseLerp(-.197f,-.134f,p.x);
                colours[i]=Color.Lerp(Color.Lerp(pearl,ivory,bib),dove,mantle);
            }
            Shaft(new(.191f,.036f,-.044f),new(.191f,.036f,.044f),.006f,0x21272c,8);
            int beak=positions.Count;
            Loft(0xfbb33c,8,
                new(.204f,.019f,.018f,.016f),new(.226f,.020f,.014f,.012f),
                new(.247f,.019f,.011f,.009f),new(.262f,.017f,.012f,.008f),
                new(.273f,.013f,.009f,.005f),new(.279f,.007f,.003f,.002f));
            for(int i=beak;i<positions.Count;i++)
            {
                Vector3 p=positions[i];
                if(p.y<.016f) colours[i]=Tint(p.x>.253f && p.x<.273f ? 0xe84b22 : 0xc67b30,.17f);
            }
            for(int s=-1;s<=1;s+=2)
                Shaft(new(-.094f,-.061f,.026f*s),new(-.222f,-.031f,.031f*s),.008f,0xb97854,6,.004f);

            // Curved, overlapping quills keep a readable silhouette down to
            // a few pixels. The outer three carry an enclosed white mirror.
            const int vane=6;
            void Feather(Vector3 a,Vector3 control,Vector3 end,float width,int primary)
            {
                int first=positions.Count;
                Vector3 axis=(end-a).normalized;
                Vector3 across=Vector3.Cross(Vector3.up,axis).normalized;
                Vector3 up=Vector3.Cross(axis,across);
                void Slice(float t,float size,Color c)
                {
                    float h=1-t;
                    Vector3 p=a*(h*h)+control*(2*h*t)+end*(t*t);
                    Ring(p,across*(width*size),up*(.0036f*size),vane,c,t>0);
                }
                if(primary<0)
                {
                    Slice(0,.57f,pearl);
                    Slice(.53f,1,ivory);
                    Slice(.93f,.82f,ivory);
                    Slice(1,.19f,pearl);
                }
                else
                {
                    Color edge=primary<2 ? Tint(0x566676,.13f) : slate;
                    Slice(0,.42f,dove);
                    Slice(.37f,1,Color.Lerp(dove,pearl,.37f));
                    Slice(.72f-.038f*primary,.98f,edge);
                    if(primary>=5)
                    {
                        Slice(.74f,.86f,slate);
                        Slice(.82f+.014f*(primary-5),.78f,ivory);
                        Slice(.92f,.56f,slate);
                    }
                    Slice(.96f,.39f,edge);
                    Slice(1,.065f,ivory);
                }
                Ends(first,vane);
            }
            int tailStart=positions.Count;
            for(int j=-4;j<=4;j++)
            {
                float q=j*.25f;
                Feather(new(-.143f,-.017f,.028f*q),new(-.234f,-.012f,.073f*q),
                    new(-.306f+.021f*q*q,-.018f-.013f*q*q,.092f*q),.0165f,-1);
            }

            int wingStart=positions.Count;
            for(int s=-1;s<=1;s+=2)
            {
                // Rounded leading edge, a hollow under the elbow and a
                // raised wrist. Sweep the hand back into the primary fan.
                int first=positions.Count;
                const int around=12;
                void Airfoil(float span,float lead,float aft,float lift,float thickness)
                {
                    int start=positions.Count;
                    for(int j=0;j<around;j++)
                    {
                        float angle=j*2*PI/around;
                        float chord=.5f-.5f*Cos(angle);
                        float height=s*Sin(angle);
                        float camber=.036f*Sin(PI*chord)-.074f*chord;
                        float y=lift+camber*(lead-aft)+height*thickness*(1.22f-.97f*chord);
                        positions.Add(new(Lerp(lead,aft,chord),y,span*s));
                        var coat=Color.Lerp(Tint(0xd3d6d2,.12f),Tint(0x8796a6,.16f),Clamp01(.58f+height));
                        if(chord>.91f) coat=chord>.99f ? ivory : dove;
                        if(span>.44f) coat=Color.Lerp(coat,slate,InverseLerp(.44f,.535f,span));
                        colours.Add(coat);
                    }
                    if(start==first) return;
                    for(int j=0;j<around;j++)
                    {
                        int a=start+j,b=start+(j+1)%around;
                        Face(a-around,b-around,b);
                        Face(a-around,b,a);
                    }
                }
                Airfoil(.039f,.075f,-.108f,.006f,.026f);
                Airfoil(.076f,.076f,-.126f,.013f,.024f);
                Airfoil(.129f,.053f,-.153f,.016f,.022f);
                Airfoil(.177f,.044f,-.158f,.018f,.019f);
                Airfoil(.231f,.065f,-.148f,.033f,.016f);
                Airfoil(.288f,.099f,-.126f,.052f,.013f);
                Airfoil(.335f,.112f,-.101f,.061f,.011f);
                Airfoil(.392f,.107f,-.091f,.060f,.009f);
                Airfoil(.448f,.086f,-.075f,.056f,.007f);
                Airfoil(.493f,.062f,-.066f,.048f,.005f);
                Airfoil(.535f,.026f,-.048f,.039f,.003f);
                Ends(first,around);
                for(int i=0;i<8;i++)
                {
                    float q=i/7f;
                    var a=new Vector3(-.090f+.164f*q,.034f+.021f*q,(.283f+.073f*q)*s);
                    var tip=new Vector3(-.149f-.014f*Sin(q*PI)+.058f*q*q*q,
                        .035f+.017f*q-.064f*q*q,(.361f+.319f*q+.024f*Sin(q*PI))*s);
                    var bend=(a+tip)*.5f+new Vector3(.009f+.071f*q,.009f+.028f*q,.006f*s);
                    Feather(a,bend,tip,.039f-.005f*q,i);
                }
            }
            // The vertex shader treats the forearm and primaries as a
            // continuous span. Only the tail fan follows the rudder motion.
            var mask=new List<Vector2>(positions.Count);
            for(int i=0;i<positions.Count;i++)
                mask.Add(i>=wingStart ? Vector2.right : i>=tailStart ? Vector2.up : Vector2.zero);
            var mesh=new Mesh {name="Channel gull • gliding"};
            meshes.Add(mesh);
            mesh.SetVertices(positions);
            mesh.SetColors(colours);
            mesh.SetUVs(0,mask);
            mesh.SetTriangles(faces,0,false);
            mesh.RecalculateNormals();
            mesh.bounds=new Bounds(Vector3.zero,new Vector3(.88f,1.54f,1.52f));
            positions.Clear();
            colours.Clear();
            faces.Clear();
            return mesh;
        }
    }
}
