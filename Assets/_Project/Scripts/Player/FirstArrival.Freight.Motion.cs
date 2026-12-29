using UnityEngine;
using UnityEngine.InputSystem;
using static BORis.FirstArrival.Coat;

namespace BORis
{
    public sealed partial class FirstArrival
    {
        readonly Transform[] pushKeys = new Transform[23];
        int heldKey = -1;
        float outageTime;
        bool breakerTripped;
        Light inspectionLight;

        void Instruments(Transform car)
        {
            var m = new Mould(true);
            // The counter is recessed below the pivot so the hand cannot obscure a digit.
            const float h = DialHeight;
            m.Dial(h,.757f,.445f,Iron);
            m.Dial(h,.738f,.424f,Alloy);
            m.Dial(h,.719f,.411f,Dark);
            m.Dial(h,.7f,.397f,GaugeFace);
            m.Panel(0,h-.014f,.704f,.913f,.038f,.054f,Bronze,.012f);
            for (int s=-1;s<=1;s+=2)
                m.Stud(s*.424f,h-.014f,.677f,.011f,Iron,6);
            needle.localPosition = new(0,h-.05f,.655f+RiderSetback);
            var hand = new Mould(true);
            hand.Tube(new(0,-.04f,0),new(0,.356f,0),.017f,Cord,10,.003f);
            hand.Stud(0,0,-.009f,.041f,Dark,24);
            hand.Stud(0,0,-.02f,.031f,Bronze,24);
            hand.Stud(0,0,-.031f,.017f,Iron,6);
            hand.Bake(this,needle);

            const float cy = h-.118f;
            m.Panel(0,cy,.683f,.228f,.117f,.04f,Iron,.019f);
            for(int i=0;i<3;i++)
            {
                float x=(i-1)*.058f;
                drums[i]=Group("Барабан",car,new(x,cy,.684f));
                var drum=new Mould(true);
                for(int n=0;n<10;n++)
                {
                    var turn=Quaternion.Euler(36*n,0,0);
                    var point=turn*new Vector3(0,0,-.077f);
                    drum.Panel(0,point.y,point.z,.056f,.05f,.003f,(Coat)((int)DrumFace+n),0,turn);
                }
                drum.Bake(this,drums[i]);
            }
            for(int s=-1;s<=1;s+=2)
            {
                m.Panel(0,cy+s*.053f,.6f,.228f,.06f,.015f,Iron,.004f);
                m.Panel(0,cy+s*.086f,.657f,.228f,.009f,.132f,Iron);
                m.Panel(s*.1f,cy,.657f,.026f,.17f,.132f,Iron,.004f);
                m.Panel(0,cy+s*.027f,.592f,.18f,.006f,.007f,Alloy);
                m.Stud(s*.102f,cy,.59f,.006f,Bronze,6);
            }

            m.Panel(PanelX,1.445f,.758f,.294f,.927f,.076f,Iron,.018f);
            m.Panel(PanelX,1.445f,.709f,.274f,.906f,.03f,Stone,.012f);
            m.Panel(PanelX,1.447f,.689f,.257f,.865f,.012f,Iron,.013f);
            foreach (int s in new[]{-1,1})
            foreach (int z in new[]{-1,1})
                m.Stud(PanelX+s*.115f,1.445f+z*.431f,.69f,.008f,Bronze,6);
            m.Panel(PanelX-.087f,1.824f,.678f,.067f,.035f,.011f,TargetLegend);
            m.Panel(PanelX+.017f,1.824f,.674f,.114f,.068f,.014f,Bronze,.005f);
            for(int i=0;i<3;i++)
                m.Panel(PanelX+.017f+(i-1)*.034f,1.824f,.664f,.032f,.054f,.008f,(Coat)((int)DrumFace+(i==2?1:0)));
            m.Stud(PanelX+.102f,1.824f,.67f,.018f,Iron,16);
            m.Stud(PanelX+.102f,1.824f,.664f,.013f,Honey,16);
            var lamp = new Mould(true);
            lamp.Stud(PanelX-.083f,1.177f,.661f,.036f,Honey,32);
            landingSignal=Group("Выбранная площадка",car,Vector3.zero);
            lamp.Bake(this,landingSignal);
            for(int i=0;i<23;i++)
            {
                bool round = i<21;
                float x=PanelX+(round ? i%3-1 : i==21 ? -.724f : .724f)*.083f;
                float y=round ? 1.177f+(i/3)*.094f : 1.072f;
                if (round)
                {
                    m.Stud(x,y,.681f,.039f,Dark,24);
                    m.Stud(x,y,.674f,.035f,Bronze,24);
                    m.Stud(x,y,.671f,.032f,Iron,24);
                }
                else m.Panel(x,y,.676f,.119f,.066f,.022f,Bronze,.01f);
                var cap = new Mould(true);
                if (round) cap.Stud(0,0,0,.03f,(Coat)((int)FloorKey+i),24);
                else cap.Panel(0,0,0,.104f,.053f,.019f,i==21?ClearKey:RunKey,.008f);
                pushKeys[i]=Group(round ? $"Площадка {(i==0?1:6*i):000}" : i==21 ? "Сброс" : "Ход",car,new(x,y,.655f));
                cap.Bake(this,pushKeys[i]);
            }
            m.Bake(this,Group("МШ 21 • пульт и циферблат",car,Vector3.zero));
        }

        void Shaft(Transform car)
        {
            shaft=Group("Шахта",car,Vector3.zero);
            var m = new Mould(true);
            m.Panel(0,1.35f,1.978f,5,5,.095f,Dark);
            // Block oblique sight lines through the windows to the stationary hall.
            for(int s=-1;s<=1;s+=2)
            {
                m.Panel(s*2.45f,1.35f,1.565f,.06f,5,.85f,Dark);
                m.Panel(0,1.35f+s*2.44f,1.565f,4.9f,.06f,.85f,Dark);
            }
            for(int i=-2;i<=2;i++)
            {
                float x=i*.504f;
                m.Panel(x,1.4f,1.657f,.07f,4.8f,.204f,Iron);
                m.Panel(x,1.4f,1.543f,.127f,4.8f,.035f,StoneB);
                m.Tube(new(x+.153f,-1.2f,1.594f), new(x+.153f,3.88f,1.594f),.019f,Rubber);
            }
            m.Bake(this,shaft);
            girders=Group("Связи",shaft,Vector3.zero);
            var beam = new Mould(true);
            for(int i=-2;i<=1;i++)
            {
                float y=1.75f*i;
                beam.Panel(0,y,1.407f,3.118f,.103f,.061f,Iron);
                for (int s=-1;s<=1;s+=2)
                {
                    beam.Panel(s*.685f,y+.875f,1.456f,.082f,2.209f,.047f,StoneB,0,Quaternion.Euler(0,0,s*38));
                    for(int j=-1;j<=1;j++)
                        beam.Stud(s*(.234f+j*.063f),y,1.37f,.012f,Alloy,6);
                }
            }
            beam.Bake(this,girders);
            shaftLamp=Group("Свет шахты",shaft,Vector3.zero);
            var fixture = new Mould(true);
            fixture.Panel(0,0,0,.147f,.268f,.068f,Alloy,.062f);
            fixture.Panel(0,0,-.047f,.101f,.217f,.057f,Bulb,.048f);
            for(int j=-2;j<=2;j++)
                fixture.Panel(0,j*.035f,-.079f,.123f,.008f,.011f,Iron);
            fixture.Bake(this,shaftLamp);
            // Moving spill on the ribs makes the descent read through both panes.
            var pool=Group("Свет на связях",shaftLamp,new(0,0,-.10f)).gameObject.AddComponent<Light>();
            pool.type=LightType.Spot;
            pool.spotAngle=138f;
            pool.innerSpotAngle=72f;
            pool.color=new(1f,.575f,.194f);
            pool.range=.89f;
            pool.intensity=.36f;
            pool.shadows=LightShadows.None;
        }

        void SetFreightPosition(float level)
        {
            needle.localRotation = Quaternion.Euler(0,0,Mathf.Lerp(86.85f,-86.85f,(level-1)/119f));
            int passed = Mathf.CeilToInt(level);
            for(int i=2;i>=0;i--)
            {
                drums[i].localRotation=Quaternion.Euler(-36*(passed%10),0,0);
                passed/=10;
            }
            shaft.gameObject.SetActive(level>1);
            landingSignal.gameObject.SetActive(level>1);
        }

        void AdvanceFreight(float braking)
        {
            // Travel is synchronised to the existing case sequence. A short
            // cutout does not trap a player who is already carrying the case.
            const float faultAt = 7.65f;
            if (!breakerTripped && Riding && RideSeconds>=faultAt && !InPrelude)
            {
                breakerTripped = true;
                outageTime = 2.7f;
                lift.Pause();
                CabinSupply(false);
            }
            if (outageTime>0)
            {
                outageTime = Riding ? Mathf.Max(0,outageTime-Time.deltaTime) : 0;
                if (outageTime>0) return;
                CabinSupply(true);
                lift.UnPause();
            }
            RideSeconds += Time.deltaTime*(1-braking);
            if (!breakerTripped && Riding && !InPrelude) RideSeconds=Mathf.Min(faultAt,RideSeconds);
            float level = RideSeconds<faultAt ? Mathf.Lerp(108,64.5f,RideSeconds/faultAt)
                : 2+62.5f*Mathf.Exp((faultAt-RideSeconds)*.092f);
            SetFreightPosition(Mathf.Lerp(level,1,braking));
            if (!shaft.gameObject.activeSelf) return;
            girders.localPosition = new(0,Mathf.Repeat(RideSeconds*1.91f,1.75f),0);
            shaftLamp.localPosition = new(.437f,Mathf.Repeat(RideSeconds*1.91f+.8f,4.91f)-.6f,1.242f);
        }

        void CabinSupply(bool power)
        {
            foreach (var light in carLights) light.enabled = power;
            shaftLamp.gameObject.SetActive(power);
            freightSteel.SetColor("_EmissionColor",power ? Color.white*1.54f : Color.black);
            freightSteel.SetColor("_BaseColor",power ? Color.white : new Color(.22f,.22f,.22f));
            if (power && inspectionLight) inspectionLight.enabled = false;
            if (!power)
            {
                inspectionLight = Group("Фонарик",player.View.transform,new(.11f,-.112f,.04f)).gameObject.AddComponent<Light>();
                inspectionLight.type=LightType.Spot;
                inspectionLight.range=5.8f;
                inspectionLight.spotAngle=45;
                inspectionLight.innerSpotAngle=16;
                inspectionLight.intensity=7.2f;
                inspectionLight.color = new Color(1,.898f,.714f);
            }
        }

        void UpdateFreight()
        {
            // First shift has a preselected destination. Mechanical play remains
            // available during travel, while the route interlock prevents changes.
            var mouse=Mouse.current;
            if (!mouse?.leftButton.wasPressedThisFrame ?? true)
            {
                if (heldKey>=0 && (mouse==null || !mouse.leftButton.isPressed || BlocksInput || !Riding))
                {
                    var button=pushKeys[heldKey];
                    button.localPosition+=Vector3.back*.003f;
                    heldKey=-1;
                }
                return;
            }
            if (BlocksInput || heldKey>=0 || !Riding || interaction.IsPointerOverUI) return;
            var eye=player.View.transform;
            if (eye.forward.z<.2f) return;
            var panel=pushKeys[0];
            float t=(panel.position.z-eye.position.z)/eye.forward.z;
            if (t<0 || t>1.8f) return;
            if (Physics.Raycast(eye.position,eye.forward,t,~(1 << player.gameObject.layer),QueryTriggerInteraction.Ignore)) return;
            Vector3 point=eye.position+t*eye.forward;
            for(int i=0;i<pushKeys.Length;i++)
            {
                var delta=point-pushKeys[i].position;
                if (i<21 ? delta.sqrMagnitude>.001f : Mathf.Abs(delta.x)>.053f || Mathf.Abs(delta.y)>.027f) continue;
                heldKey=i;
                pushKeys[i].localPosition+=Vector3.forward*.003f;
                WorkshopAudio.Play(WorkshopSound.LeverPress,.12f,point);
                return;
            }
        }
    }
}
