using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        // A single toothed belt drives two opposed shoes. The centre-to-centre
        // spacing leaves a full 1.03 m stroke at either end of the opening.
        Transform beltHood;
        readonly Light[] driveLights = new Light[2];
        Collider hoodHit;
        readonly Transform[] pulleys = new Transform[2], shoes = new Transform[2];
        readonly Transform[] teeth = new Transform[2];
        const float ToothPitch=.024f;
        float hoodAngle, previousTravel = -1;
        bool hoodUp;

        void GateDrive()
        {
            const float height=2.638f;
            // Offset the case to keep the reduction motor beside the left pulley.
            const float mid=Centre-.116f;
            Fillet(graphite,new(-5.217f,height,mid),new(.186f,.307f,2.806f),.014f);
            Box(shadow,new(-5.108f,height,mid),new(.04f,.254f,2.733f));
            foreach(int sign in new[]{-1,1})
            {
                Fillet(iron,new(-5.04f,height+sign*.14f,mid),new(.23f,.026f,2.805f),.005f);
                Fillet(graphite,new(-5.04f,height,mid+sign*1.388f),new(.23f,.273f,.024f),.005f);
                Box(shadow,new(-5.02f,height+sign*.076f,Centre),new(.051f,.009f,2.264f));
                Box(steel,new(-5.031f,height+.14f,Centre+sign*.716f),new(.092f,.022f,.281f));
                // Guide behind the clamps, clear of the return run.
                Tube(iron,new(-5.074f,height+sign*.108f,Centre-1.2f),
                    new(-5.074f,height+sign*.108f,Centre+1.2f),.013f);
                for(int j=0;j<4;j++)
                    Bolt(new(-5.073f,height+sign*.108f,Centre+(j-1.5f)*.648f),.007f);
            }
            var motor=new Vector3(-5.023f,height,Centre-1.491f);
            Tube(iron,motor,motor+Vector3.forward*.265f,.055f,24);
            Tube(oxide,motor+Vector3.forward*.018f,motor+Vector3.forward*.211f,.079f,32);
            for(int i=0;i<16;i++)
            {
                var turn=Quaternion.Euler(0,0,22.5f*i);
                Box(oxide,motor+turn*new Vector3(.081f,0,.116f),new(.021f,.009f,.141f),turn);
            }
            foreach(float z in new[]{.013f,.208f})
                Tube(graphite,motor+Vector3.forward*z,motor+Vector3.forward*(z+.016f),.087f,32);
            Fillet(iron,new(-5.083f,height,Centre-1.163f),new(.089f,.187f,.199f),.018f);
            Tube(iron,new(-5.106f,height,Centre+1.132f),new(-5.056f,height,Centre+1.132f),.058f,24);
            Flush(IntakeNode("Верхний привод ворот",Vector3.zero));

            for(int i=0;i<2;i++)
            {
                int sign=i*2-1;
                float level=-sign*.076f;
                teeth[i]=IntakeNode("Зубчатая ветвь ремня",new(-5.02f,height+level*.904f,Centre));
                for(int j=-46;j<=46;j++)
                    Box(iron,new(0,0,j*ToothPitch),new(.046f,.006f,.01f));
                Flush(teeth[i]);
                var wheel=pulleys[i]=IntakeNode("Ролик ремня",new(-5.018f,height,Centre+sign*1.132f));
                Tube(iron,new(-.052f,0,0),new(.048f,0,0),.076f,36);
                Tube(steel,new(.045f,0,0),new(.051f,0,0),.079f,36);
                Tube(graphite,new(.05f,0,0),new(.054f,0,0),.067f,36);
                Tube(iron,new(.054f,0,0),new(.062f,0,0),.027f);
                Bolt(new(.062f,0,0),.011f);
                for(int k=0;k<6;k++)
                {
                    float theta=k*Mathf.PI/3;
                    Bolt(new(.053f,.05f*Mathf.Cos(theta),.05f*Mathf.Sin(theta)),.005f);
                }
                Flush(wheel);
                shoes[i]=IntakeNode("Поводок створки",new(-5.018f,height,Centre));
                Fillet(steel,new(0,level,0),new(.083f,.04f,.077f),.006f);
                Box(iron,new(-.047f,(level-.155f)/2,0),new(.021f,level+.158f,.059f));
                Fillet(graphite,new(-.171f,-.163f,0),new(.291f,.035f,.079f),.006f);
                foreach(int edge in new[]{-1,1}) Bolt(new(.043f,level,edge*.022f),.006f);
                Flush(shoes[i]);
            }
            beltHood=IntakeNode("Крышка привода",new(-4.902f,height+.15f,mid));
            Fillet(graphite,new(0,-.151f,0),new(.042f,.294f,2.815f),.013f);
            Fillet(iron,new(.021f,-.154f,0),new(.012f,.234f,2.728f),.005f);
            Fillet(graphite,new(.029f,-.155f,0),new(.01f,.212f,2.708f),.004f);
            Fillet(shadow,new(.038f,-.201f,0),new(.021f,.055f,.34f),.008f);
            Tube(steel,new(.09f,-.207f,-.116f),new(.09f,-.207f,.116f),.013f,16);
            foreach(int s in new[]{-1,1})
            {
                float station = s*.85f;
                Box(iron,new(-.027f,-.174f,station),new(.023f,.058f,.242f));
                Box(bulb,new(-.04f,-.174f,station),new(.008f,.042f,.22f));
                var light = driveLights[s<0 ? 0 : 1] =
                    new GameObject("Подсветка ролика").AddComponent<Light>();
                light.transform.SetParent(beltHood,false);
                light.transform.localPosition=new(-.055f,-.174f,station);
                light.transform.localRotation=Quaternion.LookRotation(new(-.49f,.81f,s*.22f));
                light.type=LightType.Spot;
                light.innerSpotAngle=78;
                light.spotAngle=142;
                light.range=1.06f;
                light.color=new(1f,.875f,.68f);
                light.enabled=false;
                Tube(steel,new(.044f,-.207f,s*.116f),new(.09f,-.207f,s*.116f),.013f);
                Tube(iron,new(0,0,s*.671f),new(0,0,s*.866f),.021f);
                for(int i=0;i<4;i++) Bolt(new(.033f,-.14f,s*(.365f+.222f*i)),.011f);
                for(int j=0;j<7;j++)
                {
                    float z=s*(1.074f+j*.031f);
                    var slant=Quaternion.Euler(-19,0,0);
                    Box(shadow,new(.035f,-.149f,z),new(.006f,.115f,.017f),slant);
                    Fillet(iron,new(.039f,-.149f,z+.01f),new(.011f,.119f,.007f),.002f,slant);
                }
            }
            Flush(beltHood);
            hoodHit=beltHood.gameObject.AddComponent<BoxCollider>();
            ((BoxCollider)hoodHit).center=new(.027f,-.159f,0);
            ((BoxCollider)hoodHit).size=new(.094f,.295f,2.814f);
        }

        internal bool ReadDrive(Collider hit,bool press,out string prompt)
        {
            prompt="";
            if(!hoodHit || hit!=hoodHit)return false;
            if(press)
            {
                hoodUp=!hoodUp;
                WorkshopAudio.Play(WorkshopSound.LatchSnap,.3f,beltHood.position);
            }
            prompt=hoodUp ? "Опустить крышку привода" : "Открыть привод ворот";
            return true;
        }

        void AnimateDrive(float travel)
        {
            if(!beltHood)return;
            float next=Mathf.MoveTowards(hoodAngle,hoodUp ? 1 : 0,Time.deltaTime*1.69f);
            if(next!=hoodAngle)
            {
                hoodAngle=next;
                beltHood.localRotation=Quaternion.Euler(0,0,Mathf.SmoothStep(0,114,hoodAngle));
                foreach (var light in driveLights)
                {
                    light.enabled = hoodAngle > .6f;
                    light.intensity = .22f * Mathf.InverseLerp(.6f,1,hoodAngle);
                }
            }
            if(travel==previousTravel)return;
            previousTravel=travel;
            for(int i=0;i<2;i++)
            {
                pulleys[i].localRotation=Quaternion.Euler(-travel/.076f*Mathf.Rad2Deg,0,0);
                var point=shoes[i].localPosition;
                int sign=2*i-1;
                point.z=Centre+sign*(.046f+travel);
                shoes[i].localPosition=point;
                // One full tooth period is visually identical to the next.
                var run=teeth[i].localPosition;
                run.z=Centre+sign*(Mathf.Repeat(travel+ToothPitch*.5f,ToothPitch)-ToothPitch*.5f);
                teeth[i].localPosition=run;
            }
        }
    }
}
