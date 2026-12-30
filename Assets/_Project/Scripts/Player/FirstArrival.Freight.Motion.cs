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
        const float OutageDuration = 2.7f;
        const float faultAt = 7.65f;
        static readonly int BeamID = Shader.PropertyToID("_Torch");
        bool manualBeam;
        UnityEngine.UI.RawImage cabinPrint;
        Material printStock;
        Color printGlow;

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
            needle.localPosition = new(0,h,.655f+RiderSetback);
            var hand = new Mould(true);
            hand.Tube(new(0,-.037f,0),new(0,.357f,0),.014f,Cord,10,.002f);
            hand.Stud(0,0,-.009f,.041f,Dark,24);
            hand.Stud(0,0,-.02f,.031f,Bronze,24);
            hand.Stud(0,0,-.031f,.017f,Iron,6);
            hand.Bake(this,needle);

            const float cy = h-.118f;
            m.Panel(0,cy,.694f,.243f,.122f,.026f,Iron,.019f);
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
                m.Panel(0,cy+s*.056f,.6f,.228f,.053f,.011f,Iron,.004f);
                m.Panel(0,cy+s*.086f,.657f,.228f,.009f,.132f,Iron);
                m.Panel(s*.1f,cy,.657f,.026f,.17f,.132f,Iron,.004f);
                m.Panel(0,cy+s*.031f,.594f,.18f,.004f,.004f,Bronze);
                m.Stud(s*.102f,cy,.59f,.006f,Bronze,6);
                m.Panel(s*.029f,cy,.600f,.0024f,.057f,.006f,Iron);
                m.Stud(s*.114f,cy,.69f,.009f,Iron,8);
            }

            m.Panel(PanelX,1.445f,.758f,.294f,.927f,.076f,Iron,.018f);
            m.Panel(PanelX,1.445f,.709f,.274f,.906f,.03f,Stone,.012f);
            m.Panel(PanelX,1.447f,.689f,.257f,.865f,.012f,Iron,.013f);
            m.Panel(PanelX,1.771f,.681f,.24f,.003f,.003f,Bronze);
            m.Panel(PanelX,1.124f,.681f,.24f,.003f,.003f,Bronze);
            foreach (int s in new[]{-1,1})
            foreach (int z in new[]{-1,1})
            {
                m.Stud(PanelX+s*.115f,1.445f+z*.431f,.686f,.008f,Bronze,12);
                m.Panel(PanelX+s*.115f,1.445f+z*.431f,.6768f,.011f,.0018f,.001f,Dark,
                    0,Quaternion.Euler(0,0,s*z*32));
            }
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

        void SetFreightPosition(float level)
        {
            needle.localRotation = Quaternion.Euler(0,0,Mathf.Lerp(86.85f,-86.85f,(level-1)/119f));
            int passed = Mathf.CeilToInt(level);
            // The gear teeth engage just before the next mark. Carry only
            // through the wheels which actually cross zero, e.g. 100 -> 099.
            float roll = Mathf.SmoothStep(0,1,(passed-level-.71f)/.29f);
            for(int i=2;i>=0;i--)
            {
                int digit = passed%10;
                drums[i].localRotation=Quaternion.Euler(-36*(digit-roll),0,0);
                if (digit!=0) roll = 0;
                passed/=10;
            }
            bool travelling = level>1;
            shaft.gameObject.SetActive(travelling);
            landingSignal.gameObject.SetActive(travelling);
            if (!travelling) freightSteel.SetVector(WellLampID,Vector4.zero);
        }

        void AdvanceFreight(float braking)
        {
            // Travel is synchronised to the existing case sequence. A short
            // cutout does not trap a player who is already carrying the case.
            if (!breakerTripped && Riding && !InPrelude)
                CueTrip(faultAt - RideSeconds);
            if (!breakerTripped && Riding && RideSeconds>=faultAt && !InPrelude)
            {
                breakerTripped = true;
                outageTime = OutageDuration;
                StopDrive();
                CabinSupply(false);
            }
            if (outageTime>0)
            {
                outageTime = Riding ? Mathf.Max(0,outageTime-Time.deltaTime) : 0;
                if (outageTime>0)
                {
                    CueRestart(outageTime);
                    // A short unlit beat makes the stopped machinery legible.
                    // Preserve automatic assistance for the case tutorial.
                    if (!BlocksInput && Keyboard.current?.fKey.wasPressedThisFrame == true)
                    {
                        manualBeam = true;
                        InspectionBeam(!inspectionLight.enabled);
                    }
                    if (!manualBeam && !inspectionLight.enabled && outageTime<=OutageDuration-.62f)
                        InspectionBeam(true);
                    ShadePrint();
                    return;
                }
                CabinSupply(true);
                if (Riding) ResumeDrive();
            }
            RideSeconds += Time.deltaTime*(1-braking);
            if (!breakerTripped && Riding && !InPrelude) RideSeconds=Mathf.Min(faultAt,RideSeconds);
            MixDrive(braking);
            float level = RideSeconds<faultAt ? Mathf.Lerp(108,64.5f,RideSeconds/faultAt)
                : 2+62.5f*Mathf.Exp((faultAt-RideSeconds)*.092f);
            SetFreightPosition(Mathf.Lerp(level,1,braking));
            if (!shaft.gameObject.activeSelf) return;
            TravelWell(RideSeconds);
        }

        void CabinSupply(bool power)
        {
            foreach (var light in carLights) light.enabled = power;
            shaftLamp.gameObject.SetActive(power);
            freightSteel.SetFloat("_Supply",power ? 1f : 0f);
            if (!power && !inspectionLight)
            {
                inspectionLight = Group("Фонарик",player.View.transform,new(.11f,-.112f,.04f)).gameObject.AddComponent<Light>();
                inspectionLight.type=LightType.Spot;
                inspectionLight.range=5.8f;
                inspectionLight.spotAngle=45;
                inspectionLight.innerSpotAngle=16;
                inspectionLight.intensity=7.2f;
                inspectionLight.color = new Color(1,.898f,.714f);
            }
            manualBeam = false;
            InspectionBeam(false, click: false);
            if (power && cabinPrint)
            {
                cabinPrint.color=Color.white;
                printStock.SetColor("_EmissionColor",printGlow);
            }
        }

        // The printed picture is a world-space canvas. Keep it from glowing in
        // the dark, but preserve its legibility when held up for inspection.
        void ShadePrint()
        {
            if (!cabinPrint || !cabinPrint.isActiveAndEnabled) return;
            var eye=player.View.transform;
            var ray=(cabinPrint.transform.position-eye.position).normalized;
            float beam=inspectionLight.enabled ? Mathf.InverseLerp(.91f,.985f,Vector3.Dot(eye.forward,ray)) : 0;
            float shade=inFingers==photoHit.transform ? 1 : Mathf.Lerp(.067f,.94f,beam);
            cabinPrint.color=new Color(shade,shade,shade);
            printStock.SetColor("_EmissionColor",inFingers==photoHit.transform ? printGlow : Color.black);
        }

        void InspectionBeam(bool on, bool click = true)
        {
            if (click && inspectionLight.enabled != on) torchClick.Play();
            inspectionLight.enabled = on;
            freightSteel.SetFloat(BeamID,on ? 1 : 0);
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
