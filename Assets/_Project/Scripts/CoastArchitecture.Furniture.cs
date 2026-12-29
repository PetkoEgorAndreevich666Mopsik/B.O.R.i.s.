using UnityEngine;

namespace BORis
{
    internal sealed partial class CoastArchitecture
    {
        void BuildTerraceFurniture()
        {
            Vector3 seat=new(-2.48f,0,3.82f);
            TerraceBench(seat);
            TerraceLantern(seat+.687f*X);
            TerracePlanter(new(-3.57f,0,3.96f));
            TerraceGrip();
        }

        // OakColor has nine strips. Follow one strip all the way along each
        // board, including the bevels, instead of restarting on every face.
        void OakBoard(Vector3 centre,Vector3 size,float bevel,int strip,Quaternion rotation=default)
        {
            if(rotation==default)rotation=Quaternion.identity;
            Batch b=Get(oak);
            int start=b.points.Count;
            Box(oak,centre,size,bevel,rotation);
            var local=Quaternion.Inverse(rotation);
            for(int i=start;i<b.points.Count;i++)
            {
                Vector3 q=local*(b.points[i]-centre), n=local*b.normals[i];
                bool end=Mathf.Abs(n.x)>.95f;
                float u=end?q.z*1.8f:q.x*.66f;
                float v=end?q.y:Vector3.Dot(q,Vector3.Cross(n,X).normalized);
                b.uv[i]=new Vector2(u+strip*.171f,(strip+.5f)/9+v*.43f);
            }
        }

        void TerraceBench(Vector3 p)
        {
            var tilt=Quaternion.AngleAxis(-6,X);
            var back=p+new Vector3(0,.858f,-.16f);
            OakBoard(back,new(1.8f,.208f,.054f),.011f,7,tilt);
            for(int i=-1;i<=1;i++)
                OakBoard(p+new Vector3(0,.48f,.167f*i),new(1.8f,.056f,.155f),.008f,3+2*i);

            for(int side=-1;side<=1;side+=2)
            {
                var frame=p+X*(side*.722f);
                for(int sign=-1;sign<=1;sign+=2)
                {
                    Vector3 foot=frame+Z*(sign*.184f);
                    Box(black,foot+.004f*Y,new(.115f,.008f,.085f),.003f);
                    Box(iron,foot+.016f*Y,new(.126f,.016f,.092f),.004f);
                    Box(iron,foot+.21f*Y,new(.059f,.383f,.065f),.006f);
                    Box(steel,foot+.038f*Y,new(.068f,.036f,.074f),.005f);
                    for(int k=-1;k<=1;k+=2) Stud(foot+.024f*Y+.048f*k*X,Y,.007f);
                }
                Box(iron,frame+.167f*Y,new(.038f,.044f,.34f),.004f);
                Box(iron,frame+.422f*Y,new(.071f,.06f,.468f),.005f);

                // Rear upright seats in a shoe over the through-bolted rear board.
                var mount=back+.722f*side*X;
                Box(iron,mount+tilt*new Vector3(0,-.125f,-.05f),new(.062f,.442f,.049f),.007f,tilt);
                Box(iron,frame+new Vector3(0,.52f,-.173f),new(.09f,.024f,.119f),.005f);
                Stud(frame+new Vector3(0,.532f,-.128f),Y,.009f);
                for(int k=-1;k<=1;k+=2)
                {
                    Stud(mount+tilt*new Vector3(0,k*.057f,.027f),tilt*Z,.011f);
                    // Flush ferrules leave the centre plank clear for the lamp.
                    var screw=frame+new Vector3(0,.508f,.0835f*(k+1));
                    Tube(iron,screw-.002f*Y,screw+.0005f*Y,.012f,12);
                    Tube(zinc,screw,screw+.001f*Y,.008f,10);
                }
            }
            bench=Finish("Скамья мастера",coast);
            var collision=bench.gameObject.AddComponent<BoxCollider>();
            collision.size=new(1.8f,.52f,.49f);
            collision.center=p+Y*.255f;
        }

        void TerraceLantern(Vector3 p)
        {
            // Turned foot, reservoir, spun rain hood and rolled drip edge.
            void Ring(Material m,float a,float b,float r,float end=-1)
                =>Tube(m,p+Y*a,p+Y*b,r,24,end);
            Ring(iron,0,.014f,.096f,.1f);
            Ring(steel,.013f,.026f,.1f,.086f);
            Ring(iron,.025f,.07f,.086f,.079f);
            Ring(zinc,.057f,.065f,.082f);
            Ring(iron,.068f,.082f,.079f,.072f);
            Ring(glow,.081f,.241f,.059f);
            Ring(iron,.239f,.252f,.076f,.086f);
            Ring(steel,.25f,.259f,.097f);
            Ring(iron,.258f,.286f,.096f,.052f);
            Ring(steel,.285f,.302f,.05f);
            Ring(iron,.3f,.313f,.057f,.041f);
            for(int i=0;i<6;i++)
            {
                var guard=p+Quaternion.AngleAxis(60*i,Y)*Z*.068f;
                Tube(iron,guard+.078f*Y,guard+.242f*Y,.004f,7);
            }
            foreach(float height in new[]{.119f,.201f})
                Bend(iron,p+height*Y,X*.069f,Z*.069f,.003f,2*Mathf.PI,24);

            var hinge=p+.237f*Y;
            var crown=p+.319f*Y;
            for(int sign=-1;sign<=1;sign+=2)
            {
                var side=X*sign;
                Tube(iron,p+.054f*Y+.078f*side,hinge+.078f*side,.009f,10);
                Tube(steel,hinge+.065f*side,hinge+.105f*side,.014f);
                Stud(hinge+.105f*side,side,.007f);
                Tube(iron,hinge+.103f*side,crown+.103f*side,.006f);
                Bend(iron,crown+.054f*side,side*.049f,Y*.069f,.006f);
            }
            Tube(iron,crown+.069f*Y-.055f*X,crown+.069f*Y+.055f*X,.006f);
            Tube(zinc,crown+.069f*Y-.048f*X,crown+.069f*Y+.048f*X,.01f);
            lamp=Finish("Переносной фонарь",coast);
            var light=new GameObject("Тёплый свет").AddComponent<Light>();
            light.transform.SetParent(lamp,false);
            light.transform.localPosition=p+.192f*Y+.14f*Z;
            light.type=LightType.Point;
            light.range=1.7f;
            light.intensity=.055f;
            light.color=new(1,.61f,.257f);
        }

        void TerracePlanter(Vector3 p)
        {
            // A reused enamel pail. The rolled rim stands proud of the soil,
            // and the loose wire bail rests against the seaward face.
            Tube(iron,p,p+.018f*Y,.146f,28);
            Tube(ivory,p+.016f*Y,p+.247f*Y,.141f,28,.16f);
            Tube(steel,p+.032f*Y,p+.04f*Y,.146f,28);
            Tube(steel,p+.22f*Y,p+.228f*Y,.16f,28);
            Tube(iron,p+.245f*Y,p+.265f*Y,.163f,28);
            Tube(black,p+.264f*Y,p+.272f*Y,.157f,28,.151f);
            Bend(zinc,p+.269f*Y,X*.162f,Z*.162f,.008f,2*Mathf.PI,28);
            var pin=p+.208f*Y;
            for(int s=-1;s<=1;s+=2)
            {
                Box(iron,p+.207f*Y+.158f*s*X,new(.011f,.062f,.042f),.005f);
                Stud(pin+.163f*s*X,X*s,.011f);
            }
            Bend(steel,pin,X*.17f,-.069f*Y+.162f*Z,.004f,Mathf.PI,20);

            for(int i=0;i<15;i++)
            {
                var q=p+.269f*Y+Quaternion.AngleAxis(i*137.51f,Y)*X*(.08f+.053f*Mathf.Sin(i*1.9f));
                float size=.011f+.004f*Mathf.Sin(i*2.3f);
                Tube(i%4==1?steel:iron,q,q+.6f*size*Y,size,6,.65f*size);
            }

            var freshGreen=FinishCoat("New coastal shoots",0x8f9d55,3,.28f);
            for(int i=0;i<24;i++)
            {
                float t=i/23f;
                var dir=Quaternion.AngleAxis(i*137.51f,Y)*X;
                float reach=.206f-.15f*t+.014f*Mathf.Sin(i*3.79f);
                float height=.068f+.343f*t+.038f*Mathf.Cos(i*2.5f);
                var basePoint=p+Y*.265f+dir*(.018f*(1-t));
                var tip=basePoint+dir*reach+height*Y;
                var control=basePoint+Y*(.268f+.062f*t)+.029f*dir;
                TerraceLeaf(Get(i>16||i%5==1?freshGreen:moss),basePoint,control,tip,dir,.037f-.016f*t,i);
            }
            planter=Finish("Растение в старой банке",coast);
        }

        // Two folded halves of a blade bend about a common midrib. The
        // undersides are also visible from inside the workshop through the glass.
        static void TerraceLeaf(Batch batch,Vector3 root,Vector3 control,Vector3 tip,Vector3 outwards,float width,int seed)
        {
            Vector3 side=Vector3.Cross(Y,outwards);
            Vector3 mid=root,left=root-side*.004f,right=root+side*.004f;
            Vector3 previousLeft=-outwards,previousRight=-outwards;
            for(int i=1;i<=8;i++)
            {
                float t=i/8f;
                var tangent=Vector3.Lerp(control-root,tip-control,t).normalized;
                var across=Quaternion.AngleAxis(32*t*Mathf.Sin(seed*2f),tangent)*side;
                var up=Vector3.Cross(tangent,across);
                float w=width*(.025f+.975f*Mathf.Sin(Mathf.PI*t));
                var centre=Vector3.Lerp(Vector3.Lerp(root,control,t),Vector3.Lerp(control,tip,t),t);
                var a=centre+w*(.31f*up-across);
                var b=centre+w*(.31f*up+across);
                var n1=(up+.31f*across).normalized;
                var n2=(up-.31f*across).normalized;
                batch.Face(left,mid,centre,a,n1,previousLeft,previousLeft,n1,n1);
                batch.Face(mid,right,b,centre,n2,previousRight,previousRight,n2,n2);
                batch.Face(left,mid,centre,a,-n1,-previousLeft,-previousLeft,-n1,-n1);
                batch.Face(mid,right,b,centre,-n2,-previousRight,-previousRight,-n2,-n2);
                previousLeft=n1;previousRight=n2;
                left=a;right=b;mid=centre;
            }
        }

        void TerraceGrip()
        {
            // Keep the original perch height and flat top clear. Two pairs
            // of split saddle clamps secure the timber from underneath.
            var axis=new Vector3(1.1f,1.014f,6.57f);
            OakBoard(axis+.04f*Y,new(2.612f,.052f,.108f),.023f,6);
            foreach(float x in new[]{-1.16f,-.47f,.47f,1.16f})
            {
                var q=axis+x*X;
                Bend(iron,q,Z*.038f,-Y*.038f,.005f,Mathf.PI,12);
                for(int s=-1;s<=1;s+=2)
                {
                    var under=q+.038f*Z*s;
                    Tube(iron,under,under+.029f*Y,.005f,8);
                    Box(steel,under+.014f*Y,new(.045f,.028f,.011f),.004f);
                    Stud(under+.011f*Y+.0055f*Z*s,Z*s,.007f);
                }
            }
            wood=Finish("Деревянная накладка",coast);
        }
    }
}
