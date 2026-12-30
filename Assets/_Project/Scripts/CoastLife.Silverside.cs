using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        // All six fish share the same bind pose. Use millimetres while making
        // the tiny gill and iris faces, then convert to metres for the current.
        Mesh SilversideMesh()
        {
            const int sides=24;
            // X, dorsal and ventral outlines, half width. The keel is deeper
            // behind the gill covers and draws in quickly at the caudal stem.
            Vector4[] body={
                new(-54,2.2f,-2,1), new(-51,4,-3.4f,2), new(-44,4.5f,-3.9f,2.6f),
                new(-34,6.2f,-5.2f,3.7f), new(-21,8.6f,-7.9f,5.3f), new(-8,10.7f,-10,7),
                new(7,12.3f,-12.7f,8.6f), new(22,13,-14.1f,9.6f), new(35,12.6f,-14,10),
                new(46,11.6f,-12.6f,9.8f), new(54,10.5f,-10.6f,9), new(61,9.1f,-8.1f,7.9f),
                new(67,7.3f,-5.4f,6.4f), new(73,4.7f,-2.7f,4.1f), new(77,2.3f,-.6f,1.9f)
            };
            var uv=new List<Vector2>(1024);
            int Add(Vector3 p,Color colour,float part,float h=0)
            {
                positions.Add(p);
                colours.Add(colour);
                uv.Add(new(part,h));
                return positions.Count-1;
            }

            // Lay a narrow silver line under a dark shoulder. Both soften
            // into the cheek. The alpha channel controls reflection only.
            Color Skin(float x,int j)
            {
                int band=Min(j,sides-j);
                Color tint=band switch {
                    0 => Tint(0x334f4b,.18f),
                    1 => Tint(0x3e5e56,.21f),
                    2 => Tint(0x55796d,.26f),
                    3 => Tint(0x71958a,.38f),
                    4 => Tint(0x426767,.33f),
                    5 => Tint(0xe0ece0,1),
                    6 => Tint(0x95b8b5,.77f),
                    7 => Tint(0x779995,.46f),
                    8 => Tint(0xa8beb5,.43f),
                    _ => Tint(0xd2d5be,.32f)
                };
                float head=SmoothStep(0,1,InverseLerp(43,59,x));
                var cheek=Color.Lerp(Tint(0x456864,.2f),Tint(0xadbeb3,.49f),InverseLerp(1,7,band));
                return Color.Lerp(tint,cheek,head);
            }

            // Each section runs from the crown towards +Z. The same winding
            // joins the iris rings from the eye socket to the convex pupil.
            void Join(int start,int n)
            {
                for(int j=0;j<n;j++)
                {
                    int a=start+j,b=start+(j+1)%n;
                    Face(a-n,b-n,b);
                    Face(a-n,b,a);
                }
            }
            foreach(var p in body)
            {
                int first=positions.Count;
                for(int j=0;j<sides;j++)
                {
                    float theta=j*2*PI/sides,h=Cos(theta);
                    Add(new(p.x,Lerp(p.z,p.y,.5f+.5f*h),p.w*Sin(theta)),Skin(p.x,j),0,h);
                }
                if(first>0) Join(first,sides);
            }
            int tail=Add(new(-55,0,0),Tint(0x507373,.3f),0);
            int nose=Add(new(78,1,0),Tint(0x668579,.24f),0);
            for(int j=0;j<sides;j++)
            {
                int k=(j+1)%sides;
                Face(tail,k,j);
                Face(nose,tail-sides+j,tail-sides+k);
            }

            // Sample the loft for details which have to hug the curved cheek.
            Vector3 Cheek(float x,float y,int sign)
            {
                int k=1;
                while(k<body.Length-1 && body[k].x<x) k++;
                var a=body[k-1]; var b=body[k];
                var p=Vector4.Lerp(a,b,InverseLerp(a.x,b.x,x));
                float h=2*InverseLerp(p.z,p.y,y)-1;
                return new(x,y,sign*p.w*Sqrt(Max(0,1-h*h)));
            }
            void Eye(int sign)
            {
                const int n=14;
                Vector3 axis=new Vector3(.21f,.28f,sign).normalized;
                Vector3 u=Vector3.Cross(Vector3.up,axis).normalized,v=Vector3.Cross(axis,u);
                var centre=Cheek(62,3.5f,sign)-.48f*axis;
                void Iris(float radius,float rise,int colour,float gloss)
                {
                    int first=positions.Count;
                    for(int j=0;j<n;j++)
                    {
                        float a=j*2*PI/n;
                        Add(centre+axis*rise+radius*(u*Cos(a)+v*Sin(a)),Tint(colour,gloss),2);
                    }
                    if(rise>0) Join(first,n);
                }
                Iris(3.8f,0,0x304e49,.16f);
                Iris(3.22f,1.09f,0x233935,.24f);
                Iris(2.87f,1.36f,0xc0c09a,.58f);
                Iris(2.17f,1.58f,0x878f72,.45f);
                Iris(1.93f,1.64f,0x101f22,.26f);
                int pupil=Add(centre+axis*2.1f,Tint(0x0d1b1d,.36f),2);
                for(int j=0;j<n;j++) Face(pupil,pupil-n+j,pupil-n+(j+1)%n);
            }

            // Thin membranes have separate normals on the two faces. Rays
            // sweep back from the attached edge and fan towards a curved tip.
            void Fin(Vector3 a,Vector3 b,Vector3 outer,Vector3 bend,Vector3 inner,int count=6)
            {
                for(int side=0;side<2;side++)
                for(int i=0;i<=count;i++)
                {
                    float f=(float)i/count;
                    Vector3 root=Vector3.Lerp(a,b,f);
                    Vector3 tip=outer*((1-f)*(1-f))+bend*(2*f*(1-f))+inner*(f*f);
                    bool ray=(i&1)==0;
                    int j=Add(root,Tint(ray?0x536d62:0x759087,.24f),1);
                    Add(tip,Tint(ray?0x799282:0x9fb8a4,.16f),1,1);
                    if(i==0) continue;
                    // Both surfaces share the same diagonal, including on
                    // the swept pectorals where a pair of rays is skew.
                    if(side==0)
                    {
                        Face(j-2,j-1,j+1);
                        Face(j-2,j+1,j);
                    }
                    else
                    {
                        Face(j-2,j+1,j-1);
                        Face(j-2,j,j+1);
                    }
                }
            }
            for(int s=-1;s<=1;s+=2)
            {
                Eye(s);
                // The dark rear edge of the operculum and its raised lip.
                for(int i=0;i<=10;i++)
                {
                    float f=i*.1f,y=8-17*f,x=51-5*Sin(f*PI)+f;
                    int j=Add(Cheek(x,y,s),Tint(0x38534e,.18f),3);
                    Add(Cheek(x+1,y,s)+Vector3.forward*(.32f*s),Tint(0x3c5d54,.25f),3);
                    Add(Cheek(x+3,y,s),Tint(0xc1d1c0,.57f),3);
                    if(i==0) continue;
                    for(int k=j;k<=j+1;k++)
                    {
                        int l=s>0?k:k+1,r=s>0?k+1:k;
                        Face(l-3,l,r);
                        Face(l-3,r,r-3);
                    }
                }
                // Mouth, pectoral and pelvic fins, then each lobe of the fork.
                int lip=Add(Cheek(70,-1,s),Tint(0x3e544b,.15f),3);
                Add(Cheek(76,.09f,s)+Vector3.forward*(s*.52f),Tint(0x203631,.15f),3);
                Add(Cheek(76,.9f,s)+Vector3.forward*(s*.49f),Tint(0x203631,.15f),3);
                Face(lip,lip+(s>0?1:2),lip+(s>0?2:1));
                Fin(new(43,0,9*s),new(39,-4,8*s),new(21,2,20*s),new(24,-4,19*s),new(32,-6,14*s));
                Fin(new(10,-10,4*s),new(5,-10,4*s),new(-4,-17,10*s),new(-6,-15,8*s),new(-3,-12,6*s),4);
                Fin(new(-49,3*s,0),new(-52,0,0),new(-78,18*s,0),new(-66,7*s,0),new(-65,0,0),10);
            }
            Fin(new(20,12,0),new(5,11,0),new(9,21,0),new(1,16,0),new(-1,13,0));
            Fin(new(-9,9,0),new(-24,6,0),new(-18,16,0),new(-22,11,0),new(-30,8,0));
            Fin(new(-8,-9,0),new(-26,-6,0),new(-18,-15,0),new(-23,-11,0),new(-31,-8,0));

            var mesh=new Mesh {name="Silverside • lateral line and forked fins"};
            meshes.Add(mesh);
            mesh.SetVertices(positions);
            mesh.SetTriangles(faces,0,false);
            mesh.RecalculateNormals();
            for(int i=0;i<positions.Count;i++) positions[i]*=.001f;
            mesh.SetVertices(positions);
            mesh.SetColors(colours);
            mesh.SetUVs(0,uv);
            mesh.bounds=new Bounds(Vector3.zero,new Vector3(.162f,.054f,.084f));
            positions.Clear();
            faces.Clear();
            colours.Clear();
            return mesh;
        }
    }
}
