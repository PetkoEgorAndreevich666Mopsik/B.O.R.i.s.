using System.Collections;
using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        // Keep every moving pane, curtain and item on the bench on its original
        // transform. Only the stationary returns receive the new metalwork.
        void MarineFinishes()
        {
            WorkshopBounce();
            var brass = Paint("Patinated brass", 0xb18a58, .57f, .43f);
            var rim = Paint("Burnished steel", 0x9c9589, .57f, .51f);
            var small = Paint("Oiled graphite", 0x333337, .19f, .28f);
            var frame = room.Find("Panorama");
            if (frame)
            {
                foreach (Transform item in frame)
                {
                    if (item.name == "Mullion")
                    {
                        var p = item.position;
                        Box(iron,p + Vector3.back*.049f,new(.041f,3.8f,.011f));
                        foreach (int sign in new[]{-1,1})
                        {
                            // Glazing bead and captive rubber lip stop inside
                            // the 78 mm clear gap behind the travelling leaf.
                            Box(shadow,p+new Vector3(sign*.037f,0,-.017f),new(.012f,3.75f,.02f));
                            Box(rim,p+new Vector3(sign*.028f,0,-.045f),new(.004f,3.8f,.006f));
                        }
                        foreach(float y in new[]{.212f,3.158f,3.701f})
                        {
                            var foot = new Vector3(p.x,y,p.z-.054f);
                            Box(graphite,foot,new(.058f,.093f,.009f));
                            Pin(foot+Vector3.back*.004f,Vector3.back,.009f);
                        }
                    }
                    else if (item.name == "Sill")
                    {
                        var p=item.position;
                        float w=item.localScale.x;
                        Box(iron,p+new Vector3(0,.087f,-.032f),new(w,.007f,.09f));
                        Box(shadow,p+new Vector3(0,.094f,-.015f),new(w,.012f,.021f));
                        Box(rim,p+new Vector3(0,.083f,-.086f),new(w,.007f,.006f));
                        // A narrow service transom only over the fixed lights.
                        Box(graphite,new(p.x,3.158f,p.z-.023f),new(w,.048f,.046f));
                        Box(iron,new(p.x,3.136f,p.z-.04f),new(w,.008f,.024f));
                        int count=Mathf.CeilToInt(w/.44f);
                        for(int i=0;i<count;i++)
                            Pin(new(p.x+w*((i+.5f)/count-.5f),.136f,p.z-.085f),Vector3.back,.006f);
                    }
                }
                // The bottom guide never extends beyond the existing track.
                foreach(float z in new[]{2.776f,2.888f})
                {
                    Box(graphite,new(2.96f,.0034f,z),new(4.71f,.005f,.022f));
                    Box(rim,new(2.96f,.006f,z),new(4.71f,.004f,.007f));
                }
                Flush(Node("Витрина • прижимные планки",Vector3.zero));
                ReturnFittings(rim,small);
                TideDial(brass,small);
            }

            foreach(var root in gameObject.scene.GetRootGameObjects())
            {
                if (!root.TryGetComponent<Workbench>(out _)) continue;
                MatAndSupport(root.transform,rim,small);
                BenchFittings(root.transform,rim,small);
                break;
            }

            void Pin(Vector3 p, Vector3 face, float radius)
            {
                Tube(small,p,p+face*.002f,radius*1.24f,10);
                Tube(rim,p+face*.002f,p+face*.006f,radius,6);
            }
        }

        // The full-width A-02 spare drawer and the robot transport envelope
        // share the rectangular table. Fit the circular pad inside those limits.
        void MatAndSupport(Transform bench, Material rim, Material small)
        {
            var mat=bench.Find("ServiceMat");
            if (!mat || !mat.TryGetComponent<Renderer>(out var top)) return;
            var oak=Resources.Load<Material>("C07Surfaces/Oak");
            if (oak)
            {
                var dark=new Material(oak){name="C-07 • oiled oak",color=new Color32(199,189,173,255)};
                dark.SetTextureScale("_BaseMap",new Vector2(1.35f,.93f));
                dark.SetFloat("_Smoothness",.83f);
                owned.Add(dark);
                top.sharedMaterial=dark;
            }

            // Planar UVs keep the grain direction continuous across the centre.
            // A narrow bound edge is just high enough to catch the task lamp.
            var pad=Paint("Pressed rubber",0x525458,.02f,.33f);
            pad.SetTexture("_BaseMap",Resources.Load<Texture2D>("C07Console/Enamel"));
            var centre=mat.localPosition + Vector3.up*(mat.localScale.y*.5f);
            float radius=mat.localScale.z*.454f;
            const int sides=96;
            for(int j=0;j<sides;j++)
            {
                float t=j*(2*Mathf.PI/sides), u=(j+1)*(2*Mathf.PI/sides);
                Vector3 a=new(Mathf.Cos(t),0,Mathf.Sin(t)),b=new(Mathf.Cos(u),0,Mathf.Sin(u));
                Ring(pad,0,.001f,radius-.017f,.001f);
                Ring(shadow,radius-.017f,.001f,radius-.014f,.0017f);
                Ring(small,radius-.014f,.0017f,radius-.004f,.0017f);
                Ring(shadow,radius-.004f,.0017f,radius,0);

                void Ring(Material m,float r0,float h0,float r1,float h1)
                {
                    var face=Part(m);
                    var bottom=centre+Vector3.up*h0;
                    var edge=centre+Vector3.up*h1;
                    face.Quad(bottom+a*r0,bottom+b*r0,edge+b*r1,edge+a*r1);
                    for(int k=face.vertices.Count-4;k<face.vertices.Count;k++)
                    {
                        var point=face.vertices[k];
                        face.uv[k]=new Vector2(point.x,point.z)*3f;
                    }
                }
            }

            // A centre post carries the heavy working area through the bottom
            // shelf. The two drawer banks and both clearances stay intact.
            void Turn(Material m,float low,float high,float rad,float end)
                => Tube(m,new(0,low,0),new(0,high,0),rad,48,end,false);
            Turn(small,.003f,.026f,.473f,.473f);
            Turn(iron,.026f,.043f,.473f,.456f);
            Turn(graphite,.043f,.194f,.353f,.353f);
            Turn(small,.258f,.27f,.463f,.463f);
            Turn(iron,.27f,.308f,.459f,.459f);
            Turn(rim,.308f,.313f,.459f,.452f);
            Turn(iron,.313f,.314f,.452f,.361f);
            Turn(rim,.314f,.325f,.361f,.346f);
            Turn(iron,.325f,.863f,.346f,.346f);
            Turn(graphite,.863f,.888f,.346f,.431f);
            Turn(iron,.888f,.913f,.431f,.431f);
            Turn(iron,.043f,.044f,.456f,.351f);
            for(int j=0;j<16;j++)
            {
                float angle=(j+.5f)*Mathf.PI/8;
                Vector3 p=new(.404f*Mathf.Cos(angle),.3135f,.404f*Mathf.Sin(angle));
                Tube(small,p,p+Vector3.up*.006f,.027f);
                Tube(rim,p+Vector3.up*.006f,p+Vector3.up*.023f,.019f,6);
            }
            var fit=Node("Рабочий круг и опора",bench.position);
            fit.rotation=bench.rotation;
            Flush(fit);
        }

        void TideDial(Material brass, Material small)
        {
            // A remote tide gauge on the west return, clear of the switches.
            // Ticks cover ±35 cm from the harbour datum, five cm per interval.
            var origin=new Vector3(-4.49f,1.69f,2.997f);
            var wall=Node("Уровень воды • C-07",origin);
            var z=Vector3.back;
            var conduit=Vector3.left*.19f;
            Tube(iron,conduit+z*.024f,conduit+z*.024f+Vector3.down*1.67f,.019f);
            for(int i=0;i<3;i++)
            {
                var p=conduit+Vector3.down*(.38f+i*.52f);
                Box(graphite,p+z*.008f,new(.103f,.055f,.023f));
                Tube(brass,p+z*.024f,p+z*.024f+Vector3.down*.032f,.022f);
            }
            Tube(graphite,conduit+z*.024f+Vector3.down*1.629f,conduit+z*.024f+Vector3.down*1.69f,.034f);
            Tube(graphite,Vector3.zero,z*.047f,.238f,56);
            Tube(iron,z*.047f,z*.103f,.218f,56,.215f);
            Tube(brass,z*.103f,z*.118f,.217f,56,.215f);
            Tube(small,z*.118f,z*.123f,.199f,56);
            var ivory=Paint("Gauge • porcelain",0xe8ddc3,.02f,.34f);
            Tube(ivory,z*.123f,z*.125f,.184f,64);
            Tube(steel,z*.119f,z*.123f,.195f,64,.19f,false);
            // A broad union on the intake side and a crimp on the small tube.
            var foot=conduit+z*.024f+Vector3.down*.239f;
            Tube(steel,foot,foot+Vector3.up*.069f,.027f,6);
            Tube(brass,foot+Vector3.up*.068f,foot+Vector3.up*.121f,.034f,12,.029f);
            Tube(graphite,foot+Vector3.up*.121f,foot+Vector3.up*.164f,.041f,16);
            for(int j=0;j<3;j++)
            {
                Vector3 p=conduit+Vector3.down*(.38f+j*.52f);
                for(int s=-1;s<=1;s+=2)
                {
                    var screw=p+Vector3.right*(s*.037f)+z*.02f;
                    Tube(steel,screw,screw+z*.006f,.009f,6);
                    Box(shadow,screw+z*.0064f,new(.011f,.002f,.001f));
                }
            }
            for(int i=0;i<8;i++)
            {
                float rad=i*Mathf.PI/4;
                Vector3 p=new Vector3(Mathf.Cos(rad),Mathf.Sin(rad),0)*.207f;
                Tube(iron,p+z*.118f,p+z*.121f,.006f,6);
            }
            for(int k=-35;k<=35;k++)
            {
                var mark=Quaternion.Euler(0,0,-k*3.4f);
                var length=k%5==0 ? .024f : .011f;
                Box(k>25?oxide:small,mark*(Vector3.up*(.174f-length*.5f))+z*.126f,
                    new(k%5 == 0 ? .005f : .0021f,length,.0014f),mark);
            }
            // Falling / rising level symbols, legible without an overlay.
            for(int side=-1;side<=1;side+=2)
            {
                float px=.098f*side;
                var p=new Vector3(px,-.031f,-.126f);
                Box(small,p,new(.042f,.005f,.001f));
                if(side>0)Box(small,p,new(.005f,.042f,.001f));
            }
            for(int j=0;j<3;j++)
                for(int k=0;k<10;k++)
                {
                    Vector3 At(int x)=>new((x-5)*.0116f,-.09f-j*.014f+.004f*Mathf.Sin(x*1.25f),-.127f);
                    Tube(small,At(k),At(k+1),.0022f,6);
                }
            Tube(brass,z*.125f,z*.143f,.016f,20);
            Tube(iron,z*.143f,z*.147f,.009f,16);
            Tube(glass,z*.149f,z*.15f,.19f,48);
            Flush(wall);
            var needle=Node("Стрелка уровня",origin+z*.136f);
            Box(oxide,new(0,.058f,0),new(.009f,.19f,.004f));
            Tube(oxide,new(0,-.03f,0),new(0,-.03f,-.004f),.014f,16);
            Flush(needle);
            if (isActiveAndEnabled) StartCoroutine(FollowWater(needle));
        }

        IEnumerator FollowWater(Transform needle)
        {
            // The room can be furnished a frame before the sea is installed.
            yield return null;
            var tide=room.GetComponentInParent<TideCoast>();
            while (tide && needle)
            {
                needle.localRotation=Quaternion.Euler(0,0,-340*Mathf.Clamp(tide.SeaLevel+1,-.35f,.35f));
                yield return null;
            }
        }
    }
}
