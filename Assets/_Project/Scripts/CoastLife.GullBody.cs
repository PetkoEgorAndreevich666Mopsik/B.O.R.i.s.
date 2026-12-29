using UnityEngine;
using static UnityEngine.Mathf;

namespace BORis
{
    public sealed partial class CoastLife
    {
        // In breast space +X is forward. Only the bill and eyes turn rigidly.
        // The white coat is a single surface from the belly to the crown.
        static readonly Vector3 SkullCentre = new(.106f,.305f,0);
        static readonly Vector3 EyeCentre = new(.025f,.013f,0);
        const float HeadDepth=.069f, HeadHeight=.057f, HeadWidth=.060f;
        const int NeckSteps=56, CrownRows=23, TailCount=12;
        Transform gullSkull, gullEyes, gullJaw, gullTail;
        Mesh gullCoat, gullFan;
        Vector3[] coatRest, coatPose, fanRest, fanPose, fanNormals, fanBentNormals;
        Color[] coatPaint;
        float[] throatWeight, cheekWeight;
        float lastSpread=-1;
        int crownStart;

        void BuildGullBody()
        {
            BuildGullCoat();
            gullSkull=Group(breast,"Crown");
            BuildGullBill();
            BuildGullEyes();
            BuildGullTail();
            PoseGullBody(0,0,0,0,0,0,0,0,0);
        }

        Mesh GullSkin(Transform node,out Vector3[] rest,out Vector3[] pose)
        {
            var skin=new Mesh { name=node.name };
            skin.MarkDynamic();
            meshes.Add(skin);
            rest=positions.ToArray();
            pose=new Vector3[rest.Length];
            skin.SetVertices(rest);
            skin.SetUVs(0,rest);
            skin.SetColors(colours);
            skin.SetTriangles(faces,0);
            skin.RecalculateNormals();
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=skin;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=coating;
            positions.Clear();
            colours.Clear();
            faces.Clear();
            return skin;
        }

        void BuildGullCoat()
        {
            // Horizontal sections (height, stern, chest, half-width). The keel
            // is shallow under the tail and deepest just ahead of the legs.
            Vector4[] sections={
                new(.094f,.005f,.011f,.004f), new(.096f,-.028f,.044f,.022f),
                new(.103f,-.068f,.072f,.038f),new(.116f,-.114f,.103f,.055f),
                new(.132f,-.150f,.128f,.067f),new(.149f,-.180f,.144f,.075f),
                new(.165f,-.205f,.155f,.081f),new(.179f,-.210f,.161f,.084f),
                new(.196f,-.185f,.165f,.085f),new(.215f,-.152f,.166f,.083f),
                new(.232f,-.121f,.164f,.079f),new(.246f,-.091f,.160f,.073f),
                new(.257f,-.060f,.154f,.068f),new(.266f,-.024f,.150f,.063f),
                new(.274f,.007f,.151f,.060f), new(.282f,.022f,.159f,.059f)
            };
            Color cream=Tint(0xf5f1e8,.14f), pearl=Tint(0xbdbdb9,.12f);
            Color dove=Tint(0x758698,.15f), silver=Tint(0x9daab6,.16f);
            foreach(Vector4 p in sections)
            {
                int start=positions.Count;
                Ring(new((p.y+p.z)*.5f,p.x,0),Vector3.right*((p.z-p.y)*.5f),
                     Vector3.back*p.w,NeckSteps,cream,start!=0);
                for(int i=start;i<positions.Count;i++)
                {
                    Vector3 a=positions[i];
                    // Narrow the flanks under the folded primaries. The slate
                    // mantle wraps from the shoulders towards the rump.
                    a.z*=1+Clamp((a.x-.05f)*1.38f,-.4f,.024f)*InverseLerp(.286f,.196f,a.y);
                    positions[i]=a;
                    float bib=InverseLerp(.11f,.219f,a.y);
                    float border=.153f+a.x*.37f+Abs(a.z)*.57f;
                    float mantle=SmoothStep(0,1,(a.y-border)*53)*SmoothStep(1,0,(a.x-.03f)*22)
                                 *SmoothStep(0,1,(a.y-.163f)*75);
                    var down=Color.Lerp(pearl,cream,bib);
                    colours[i]=Color.Lerp(down,Color.Lerp(dove,silver,InverseLerp(-.17f,.05f,a.x)),mantle);
                }
            }
            crownStart=positions.Count;
            for(int j=0;j<=CrownRows;j++)
            {
                float angle=Lerp(-.29f,1.551f,(float)j/CrownRows);
                Ring(SkullCentre+Vector3.up*(HeadHeight*Sin(angle)),
                    Vector3.right*(HeadDepth*Cos(angle)),Vector3.back*(HeadWidth*Cos(angle)),
                    NeckSteps,cream,true);
            }
            Ends(0,NeckSteps);
            coatPaint=colours.ToArray();
            gullCoat=GullSkin(Group(breast,"Silver mantle and throat"),out coatRest,out coatPose);
            throatWeight=new float[crownStart];
            cheekWeight=new float[crownStart];
            for(int i=0;i<crownStart;i++)
            {
                Vector3 a=coatRest[i];
                float baseY=Lerp(.206f,.149f,InverseLerp(-.12f,.15f,a.x));
                throatWeight[i]=SmoothStep(0,1,InverseLerp(baseY,.289f,a.y));
                // Shoulders stay anchored when the head leans over a wing.
                cheekWeight[i]=throatWeight[i]*SmoothStep(.18f,1,InverseLerp(-.072f,.036f,a.x));
            }
            // Parameterise the crown by directions on a sphere. The skull's
            // ellipsoid rotates inside this chart, so looking backwards through
            // 170 degrees never twists the throat like a bound cloth tube.
            for(int i=crownStart;i<coatRest.Length;i++)
            {
                Vector3 d=coatRest[i]-SkullCentre;
                coatRest[i]=new(d.x/HeadDepth,d.y/HeadHeight,d.z/HeadWidth);
            }
        }

        void BuildGullBill()
        {
            // Both halves follow the same curved cutting edge. Tuck the short
            // lower mandible underneath the hooked tip of the upper mandible.
            BillSection(.047f,-.009f,.029f,.020f,0xb58037);
            BillSection(.062f,-.009f,.023f,.017f,0xd39131);
            BillSection(.073f,-.008f,.018f,.014f,0xedaa32);
            BillSection(.089f,-.008f,.016f,.011f,0xf9b639);
            BillSection(.108f,-.009f,.017f,.010f,0xffc248);
            BillSection(.116f,-.010f,.017f,.0096f,0xfdb93e);
            BillSection(.121f,-.011f,.017f,.009f,0xfbb33c);
            BillSection(.125f,-.012f,.016f,.008f,0xf9ab35);
            BillSection(.128f,-.014f,.015f,.007f,0xf4a239);
            BillSection(.133f,-.018f,.011f,.005f,0xe09034);
            BillSection(.135f,-.020f,.004f,.003f,0xc87b31);
            Ends(0,20);
            for(int s=-1;s<=1;s+=2)
            {
                // The long, recessed nare follows the taper of the keratin.
                Oval(new(.087f,.0019f,s*.0110f),new(.0062f,.0019f,.00125f),0xb77b2e,10);
                Oval(new(.087f,.0021f,s*.0117f),new(.0048f,.0012f,.00085f),0x614320,10);
            }
            Finish(gullSkull,"Culmen and nares");
            BillSection(.048f,-.009f,-.012f,.016f,0xb1692e);
            BillSection(.065f,-.009f,-.009f,.014f,0xda892b);
            BillSection(.084f,-.008f,-.007f,.010f,0xf6b335);
            BillSection(.099f,-.0086f,-.008f,.009f,0xfab43a);
            BillSection(.110f,-.0093f,-.010f,.009f,0xf5a334);
            BillSection(.114f,-.0099f,-.011f,.009f,0xed3815);
            BillSection(.118f,-.0108f,-.011f,.0088f,0xfb260e);
            BillSection(.122f,-.012f,-.008f,.007f,0xe92110);
            BillSection(.127f,-.014f,-.004f,.005f,0xef9132);
            BillSection(.131f,-.017f,-.001f,.002f,0xe89534);
            Ends(0,20);
            Vector3 hinge=new(.052f,-.009f,0);
            for(int i=0;i<positions.Count;i++) positions[i]-=hinge;
            gullJaw=Finish(gullSkull,"Gonys");
            gullJaw.localPosition=hinge;
        }

        void BillSection(float x,float edge,float height,float halfWidth,int hue)
        {
            int start=positions.Count;
            var shell=Tint(hue,.34f);
            Ring(new(x,edge,0),Vector3.up,Vector3.forward*halfWidth,20,shell,start!=0);
            for(int i=start;i<positions.Count;i++)
            {
                Vector3 p=positions[i];
                float t=p.y-edge;
                // A shallow, dark inside lip marks the closed bill without
                // drawing a black outline around the sunlit upper surface.
                float lift=height>0 ? t : -t;
                p.y=edge+height*(lift>0 ? lift : -.04f*lift);
                positions[i]=p;
                colours[i]=Color.Lerp(Tint(0x713926,.18f),shell,Clamp01(.46f+1.75f*lift));
                if(height>0 && x>.116f && x<.128f)
                    colours[i]=Color.Lerp(colours[i],Tint(0xe92311,.33f),SmoothStep(1,0,Abs(lift-.21f)*2.53f));
            }
        }

        void BuildGullEyes()
        {
            const int steps=32;
            for(int s=-1;s<=1;s+=2)
            {
                // A shallow almond-shaped orbital rim, warm iris and wet pupil.
                // Project each ring onto the skull to keep its far edge flush.
                int start=positions.Count;
                Iris(.0122f,.0078f,-.00042f,0xb6a89a,.14f,false);
                Iris(.0096f,.0070f,.00019f,0x986e54,.16f,true);
                Iris(.0081f,.0061f,.00054f,0x35251f,.24f,true);
                Iris(.0062f,.0053f,.00117f,0xe1b579,.44f,true);
                Iris(.0048f,.0046f,.00157f,0x936537,.52f,true);
                Iris(.0044f,.0042f,.00172f,0x151d21,.74f,true);
                Iris(.0012f,.0011f,.00225f,0x10151c,.82f,true);
                Ends(start,steps);
                Oval(new(.0014f,.0017f,s*.05565f),new(.00128f,.00128f,.001f),0xfff7e1,10,.22f);

                void Iris(float width,float height,float bulge,int paint,float gloss,bool join)
                {
                    int first=positions.Count;
                    Ring(Vector3.zero,Vector3.right*(s*width),Vector3.up*height,steps,Tint(paint,gloss),join);
                    for(int i=first;i<positions.Count;i++)
                    {
                        Vector3 p=positions[i];
                        float lid=InverseLerp(.005f,.010f,width);
                        p.y*=1-lid*(.08f+.4f*Abs(p.x)/width);
                        p.y+=lid*(.0005f-.035f*p.x);
                        if(p.y>0) colours[i]=Color.Lerp(colours[i],Tint(0x322722,.2f),.43f*lid);
                        float x=(EyeCentre.x+p.x)/HeadDepth, y=(EyeCentre.y+p.y)/HeadHeight;
                        p.z=s*(HeadWidth*Sqrt(1-x*x-y*y)+bulge);
                        positions[i]=p;
                    }
                }
            }
            gullEyes=Finish(gullSkull,"Orbital rings");
            gullEyes.localPosition=EyeCentre;
        }

        void BuildGullTail()
        {
            gullTail=Group(breast,"Steering feathers");
            gullTail.localPosition=new(-.118f,.18f,0);
            for(int i=0;i<TailCount;i++)
            {
                int first=positions.Count;
                float side=2f*i/(TailCount-1)-1;
                float span=.169f-.015f*side*side;
                // The central pair shingles over each successive lateral pair.
                for(int k=0;k<=8;k++)
                {
                    float phi=k*PI/8;
                    float t=.5f-.5f*Cos(phi);
                    float rise=-.030f*t-.006f*Abs(side)+.004f*Sin(phi);
                    float radius=(.004f+.014f*Sin(phi))*(k==8 ? .18f : 1);
                    var c=Color.Lerp(Tint(0xb4bcc6,.12f),Tint(0xe9e8df,.15f),t);
                    Ring(new(-span*t,rise,.019f*side),Vector3.up*(.0024f-.0017f*t),
                        Vector3.back*radius,8,c,k>0);
                }
                Ends(first,8);
            }
            gullFan=GullSkin(gullTail,out fanRest,out fanPose);
            fanNormals=gullFan.normals;
            fanBentNormals=new Vector3[fanNormals.Length];
        }

        void PoseGullBody(float yaw,float pitch,float extension,float preen,float blink,float gape,
                          float tailSpread,float tailPitch,float tailRoll)
        {
            float turn=SmoothStep(0,1,preen/.86f);
            float dip=SmoothStep(0,1,InverseLerp(.56f,1,preen));
            float reach=Max(0,extension), settle=Max(0,-extension);
            float gaze=Lerp(yaw,-172.5f,turn);
            float nod=Lerp(pitch,7,turn)-23*dip;
            Vector3 centre=SkullCentre+new Vector3(.098f*reach-.023f*settle,
                -.039f*reach-.018f*settle,-.017f*Sin(yaw*Deg2Rad)*(1-reach));
            // Swing the bill clear of the shoulder before dipping into it.
            centre=Vector3.Lerp(centre,new(.078f,.326f,.047f),turn)
                  +new Vector3(0,.014f,.018f)*Sin(PI*turn);
            var direction=Quaternion.AngleAxis(gaze,Vector3.up)*Quaternion.AngleAxis(nod,Vector3.forward);
            gullSkull.SetLocalPositionAndRotation(centre,direction);
            gullEyes.localScale=new(1,1-.92f*blink,1-.035f*blink);
            gullJaw.localRotation=Quaternion.AngleAxis(-21*gape,Vector3.forward);

            Vector3 delta=centre-SkullCentre, beak=direction*Vector3.right, up=direction*Vector3.up;
            for(int i=0;i<crownStart;i++)
            {
                Vector3 d=delta*throatWeight[i];
                d.z=delta.z*cheekWeight[i];
                coatPose[i]=coatRest[i]+d;
            }
            Color ivory=Tint(0xf6f2e9,.14f), brow=Tint(0xb5a89f,.13f);
            for(int i=crownStart;i<coatPose.Length;i++)
            {
                Vector3 n=coatRest[i];
                float x=Vector3.Dot(n,beak), y=Vector3.Dot(n,up);
                // Sweep the forehead down onto the bill. Keep the cheeks
                // full, with a flatter crown and a soft shelf over the eye.
                float lores=SmoothStep(0,1,(x-.71f)*4)*SmoothStep(1,0,(y-.04f)*2.1f)
                           *SmoothStep(0,1,(y+.34f)*3.15f);
                float crown=Clamp01((y-.62f)/.38f);
                float eyeX=x-EyeCentre.x/HeadDepth;
                float eyeY=y-EyeCentre.y/HeadHeight+.065f*eyeX;
                float length=SmoothStep(1,0,Abs(eyeX)*1.61f);
                float shade=length*SmoothStep(1,0,Abs(eyeY-.03f)*4.66f);
                float ridge=length*SmoothStep(1,0,Abs(eyeY-.157f)*6.2f);
                coatPose[i]=centre+n*(HeadWidth+.0016f*ridge)
                    +beak*((HeadDepth-HeadWidth)*x+.0058f*lores)
                    +up*((HeadHeight-HeadWidth)*y-.0024f*crown*crown);
                coatPaint[i]=Color.Lerp(ivory,brow,shade);
            }
            // Relax six rows of down across the nape and chin. Keep the mantle
            // and the eye sockets fixed even at full extension or a deep tuck.
            for(int pass=0;pass<2;pass++)
            for(int j=0;j<NeckSteps;j++)
            {
                int start=crownStart-4*NeckSteps+j;
                Vector3 below=coatPose[start-NeckSteps];
                for(int i=start;i<crownStart+2*NeckSteps;i+=NeckSteps)
                {
                    Vector3 here=coatPose[i];
                    coatPose[i]=.25f*(below+coatPose[i+NeckSteps])+.5f*here;
                    below=here;
                }
            }
            gullCoat.SetVertices(coatPose);
            gullCoat.RecalculateBounds();
            gullCoat.SetColors(coatPaint);
            gullCoat.RecalculateNormals();

            gullTail.localRotation=Quaternion.Euler(tailRoll,0,-tailPitch);
            if(tailSpread==lastSpread) return;
            lastSpread=tailSpread;
            int count=fanRest.Length/TailCount;
            for(int i=0;i<TailCount;i++)
            {
                float side=2f*i/(TailCount-1)-1;
                var rot=Quaternion.AngleAxis(side*Lerp(10,36,tailSpread),Vector3.up);
                for(int j=i*count;j<(i+1)*count;j++)
                {
                    fanPose[j]=rot*fanRest[j];
                    fanBentNormals[j]=rot*fanNormals[j];
                }
            }
            gullFan.SetVertices(fanPose);
            gullFan.RecalculateBounds();
            gullFan.SetNormals(fanBentNormals);
        }
    }
}
