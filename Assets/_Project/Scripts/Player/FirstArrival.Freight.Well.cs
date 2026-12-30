using UnityEngine;
using static BORis.FirstArrival.Coat;

namespace BORis
{
    public sealed partial class FirstArrival
    {
        // A moving section of the blind shaft is visible only through the two
        // windows. Its last cross member becomes the lintel of the landing.
        const float WellPitch = 2.12f;
        const float WellSpeed = 5.13f;
        const float WellLampZ = 1.174f;
        static readonly int WellLampID = Shader.PropertyToID("_WellLamp");
        float wellDistance;
        Light wellSpill;
        MeshRenderer wellHousing;

        void Shaft(Transform car)
        {
            shaft = Group("Шахта",car,Vector3.zero);
            girders = Group("Связи",shaft,Vector3.zero);
            var bay = Group("Пояс шахты",girders,Vector3.zero);
            var steel = new Mould(true);
            WellFrame(steel);
            WellServices(steel);
            steel.Bake(this,bay);
            // One shared mesh. At the wrap, two full bays still cover the
            // opening, including the most oblique view from the glass.
            for (int i=1;i<3;i++)
                Instantiate(bay,girders,false).localPosition = Vector3.up*(i*WellPitch);

            var header = new Mould(true);
            header.Panel(0,-.086f,1.33f,3.10f,.172f,.332f,Iron);
            header.Panel(0,-.152f,1.33f,3.11f,.034f,.365f,Jade);
            header.Panel(0,-.038f,1.156f,3.10f,.041f,.016f,Slate);
            for (int i=-5;i<=5;i++)
                header.Stud(.282f*i,-.096f,1.158f,.014f,Alloy,6);
            header.Bake(this,Group("Ригель площадки",girders,Vector3.zero));

            shaftLamp = Group("Свет шахты",shaft,Vector3.zero);
            var lamp = new Mould(true);
            WellFixture(lamp);
            lamp.Bake(this,shaftLamp);
            wellHousing = shaftLamp.GetComponent<MeshRenderer>();
            wellSpill = Group("Отблеск на направляющих",shaftLamp,Vector3.back*.025f)
                .gameObject.AddComponent<Light>();
            wellSpill.type = LightType.Spot;
            wellSpill.spotAngle = 148;
            wellSpill.innerSpotAngle = 92;
            wellSpill.color = new(1f,.61f,.27f);
            wellSpill.range = .77f;
            wellSpill.shadows = LightShadows.None;
            TravelWell(0);
        }

        void TravelWell(float seconds)
        {
            // No separate wall clock. A paused motor stops every layer.
            if (stopTime<=0) wellDistance = (seconds-1.08f)*WellSpeed;
            float bottom = Mathf.Repeat(wellDistance,WellPitch)-WellPitch;
            float rise = 0;
            if (stopTime>0)
            {
                // The last section can start anywhere in one pitch. Integrate
                // v*(1-t^n) to reach the same lintel height from every phase,
                // matching the incoming speed and only ever slowing down.
                const float duration = 1.1f, travel = WellSpeed*duration;
                float t = Mathf.Clamp01(stopTime/duration);
                float loss = 1-(3.12f-bottom)/travel;
                rise = travel*(t-loss*Mathf.Pow(t,1/loss));
            }
            girders.localPosition = Vector3.up*(bottom+rise);

            // One light every sixth bay, alternating sides. The wrap is
            // outside the car. At 7.65 s even its spill is below the floor.
            const float interval = 6*WellPitch;
            int index = Mathf.FloorToInt(wellDistance/interval+.5f);
            float y = wellDistance-index*interval+1.32f;
            bool mounted = y>=bottom && y<bottom+3*WellPitch;
            wellHousing.enabled = mounted;
            y += rise;
            bool right = (index&1)==0;
            float x = right ? .437f : -.437f;
            shaftLamp.localPosition = new(x,y,WellLampZ);
            shaftLamp.localRotation = right ? Quaternion.identity : Quaternion.Euler(0,0,180);
            float visible = mounted ? Mathf.SmoothStep(0,1,Mathf.Min(y+.86f,3.78f-y)) : 0;
            wellSpill.intensity = .32f*visible;
            freightSteel.SetVector(WellLampID,new Vector4(x,y,WellLampZ,visible));
        }

        static void WellFrame(Mould m)
        {
            const float h = WellPitch*.5f;
            // Recessed backing, boxed returns, and a rolled cross beam. Work
            // from the back towards the rider to keep the layers separated.
            m.Panel(0,h,1.521f,3.1f,WellPitch,.034f,Dark);
            m.Panel(0,.084f,1.416f,3.1f,.152f,.028f,Iron);
            m.Panel(0,.014f,1.426f,3.1f,.025f,.156f,Jade);
            m.Panel(0,.158f,1.426f,3.1f,.018f,.156f,Jade);
            for (int s=-1;s<=1;s+=2)
            {
                m.Panel(s*1.566f,h,1.336f,.032f,WellPitch,.404f,Dark);
                m.Panel(s*.782f,h+.08f,1.497f,1.512f,WellPitch-.192f,.014f,Rubber);
                m.Panel(s*1.298f,h,1.328f,.157f,WellPitch,.040f,Iron);
                m.Panel(s*1.298f,.086f,1.375f,.135f,.110f,.054f,Iron);
                m.Stud(s*1.298f,.086f,1.302f,.023f,Alloy,6);
                // The rear diagonal lands at the two flange edges. Its folded
                // lip catches the moving light even from the trolley side.
                var a = new Vector3(.081f*s,.195f,1.458f);
                var b = new Vector3(1.289f*s,WellPitch-.031f,1.458f);
                var centre = (a+b)*.5f;
                var angle = Quaternion.FromToRotation(Vector3.up,b-a);
                var lip = centre+angle*new Vector3(.039f*s,0,-.023f);
                m.Panel(centre.x,centre.y,centre.z,.092f,(a-b).magnitude,.018f,Jade,0,angle);
                m.Panel(lip.x,lip.y,lip.z,.014f,(a-b).magnitude,.028f,Iron,0,angle);
                foreach (float x in new[]{.08f,.448f,1.083f})
                {
                    m.Panel(s*x,.087f,1.394f,.105f,.109f,.016f,Slate,.009f);
                    m.Stud(s*x,.087f,1.38f,.021f,Alloy,6);
                }
                // Guide shoe, polished running surface and bolted splice.
                float rail = s*.656f;
                m.Panel(rail,h,1.334f,.035f,WellPitch,.028f,Iron);
                m.Panel(rail,h,1.302f,.106f,WellPitch,.036f,Jade);
                m.Panel(rail,h,1.28f,.034f,WellPitch,.008f,Alloy);
                m.Panel(rail,.085f,1.375f,.218f,.112f,.054f,Iron);
                for (int j=-1;j<=1;j+=2)
                    m.Stud(rail+j*.078f,.085f,1.342f,.015f,Bronze,6);
            }
        }

        static void WellServices(Mould m)
        {
            for (int s=-1;s<=1;s+=2)
            {
                // Taut rope bank forward of the guides. Its clear vertical
                // path is deliberately separate from the clamped power runs.
                for (int j=0;j<3;j++)
                {
                    float x = s*(.846f+j*.054f);
                    m.Tube(new(x,0,1.194f),new(x,WellPitch,1.194f),.016f,j==1?Iron:Slate);
                }
                float feed = s*.201f;
                m.Tube(new(feed,0,1.324f),new(feed,WellPitch,1.324f),.022f,Rubber);
                float bus = feed+s*.062f;
                m.Tube(new(bus,0,1.324f),new(bus,WellPitch,1.324f),.014f,Pipe);
                m.Panel(feed+s*.03f,.088f,1.372f,.157f,.071f,.06f,Iron);
                m.Panel(feed+s*.03f,.088f,1.295f,.157f,.042f,.014f,Bronze,.006f);
                for (int j=-1;j<=1;j+=2)
                {
                    float x = feed+s*.03f+j*.066f;
                    m.Tube(new(x,.088f,1.276f),new(x,.088f,1.345f),.008f,Iron,6);
                }
                m.Tube(new(feed,.67f,1.324f),new(feed,.78f,1.324f),.029f,Iron);
                m.Tube(new(feed,.695f,1.324f),new(feed,.714f,1.324f),.031f,Ochre);
            }
        }

        static void WellFixture(Mould m)
        {
            // The junction box is tapped into the small conduit. The face
            // and four cage rods sit clear of the car's sliding door track.
            m.Panel(-.174f,0,.148f,.061f,.133f,.057f,Iron,.009f);
            m.Tube(new(-.151f,0,.148f),new(0,0,.148f),.012f,Pipe);
            m.Tube(new(0,0,.148f),new(0,0,.082f),.022f,Iron);
            m.Panel(0,0,.078f,.175f,.325f,.035f,Iron,.065f);
            m.Panel(0,0,.048f,.152f,.301f,.025f,Bronze,.065f);
            m.Panel(0,0,.009f,.118f,.264f,.056f,Bulb,.055f);
            for(int j=-3;j<=3;j+=2)
            {
                float y = j*.033f;
                m.Tube(new(-.069f,y,-.027f),new(.069f,y,-.027f),.006f,Iron,6);
                for (int s=-1;s<=1;s+=2)
                    m.Tube(new(s*.069f,y,-.027f),new(s*.069f,y,.043f),.006f,Iron,6);
            }
        }
    }
}
