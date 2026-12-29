#if UNITY_EDITOR
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        static readonly Vector3 NeckEntry = new(.025f,.282f,-.286f);
        Transform mainBridge, fan, headPlug;
        Transform packSwitch, headStop, stopTongue;
        LineRenderer batteryLead;
        Renderer beforeHead, afterHead;
        Renderer heart, boardLamp;
        LineRenderer headFeed, collarFeed;
        Material insulation, signal, copper, controlWire, instruction;
        LineRenderer headReturn;
        Pulse neckPulse;
        float encoderTime;

        void BuildDistributor()
        {
            insulation = Paint("563C2E", .2f);
            signal = Paint("16B5BB", .19f, .42f, .42f);
            copper = Paint("C86432", .48f);
            controlWire = Paint("8E486B",.15f,.32f,.32f);
            instruction = Paint("FF6699",.1f,.41f,1.1f);
            // The external feed enters below the hub. The cells feed it from the left.
            Piece(body, "Battery tray", new(-.226f,.097f,-.285f), new(.18f,.176f,.026f), dark);
            for (int i=0; i<2; i++)
            {
                float x = -.265f + i*.078f;
                Piece(body,"Cell",new(x,.093f,-.307f),new(.067f,.132f,.043f),jade,rounded);
                Piece(body,"Terminal",new(x,.17f,-.307f),new(.034f,.016f,.028f),brass);
                Piece(body,"Polarity",new(x,.118f,-.33f),new(.033f,.008f,.003f),cream);
                if (i == 0) Piece(body,"Plus",new(x,.118f,-.33f),new(.008f,.033f,.003f),cream);
            }
            Piece(body,"Strap",new(-.226f,.052f,-.33f),new(.17f,.025f,.008f),steel);
            Piece(body,"Control",new(-.022f,.092f,-.286f),new(.19f,.15f,.025f),jade);
            for (int i=0; i<5; i++)
                Piece(body,"Pin",new(-.095f+i*.019f,.091f,-.302f),new(.009f,.127f,.01f),brass);
            Piece(body,"Processor",new(-.057f,.091f,-.311f),new(.093f,.088f,.018f),dark);
            boardLamp = Disc(body,"Controller supply",new(-.06f,.091f,-.323f),.032f,.004f,glow).GetComponent<Renderer>();
            Piece(body,"Memory socket",new(.105f,.091f,-.292f),new(.068f,.165f,.026f),steel);
            for (int i=0; i<3; i++)
                Piece(body,"Memory",new(.105f,.044f+i*.048f,-.313f),new(.057f,.038f,.018f),lens);

            // Copper heat spreader from the power switches and processor to the fin stack.
            Piece(body,"Heat pipe", new(.134f,.008f,-.294f),new(.235f,.018f,.019f),copper);
            Piece(body,"Hot side",new(.246f,.081f,-.29f),new(.135f,.16f,.024f),copper);
            for (int j=0; j<6; j++)
                Piece(body,"Fin",new(.181f+j*.027f,.101f,-.312f),new(.014f,.158f,.033f),steel);
            Disc(body,"Fan duct",new(.25f,.099f,-.33f),.116f,.005f,rubber);
            fan = Child(body,"Cooling fan",new(.25f,.099f,-.339f));
            for (int i=0; i<4; i++)
            {
                var blade = Child(fan,"Blade root",default);
                blade.localRotation = Quaternion.Euler(0,0,90*i);
                Piece(blade,"Blade",new(.023f,.009f,0),new(.047f,.023f,.007f),steel,rounded)
                    .localRotation = Quaternion.Euler(0,0,33);
            }
            Disc(fan,"Fan hub",new(0,0,-.005f),.029f,.003f,brass);
            Piece(body,"Hot outlet",new(.33f,.097f,-.305f),new(.027f,.173f,.026f),dark);
            for (int i=0; i<4; i++)
                Piece(body,"Outlet lip",new(.33f,.038f+.04f*i,-.32f),new(.028f,.012f,.008f),steel);

            BuildBackplane();
            BuildCooling();
            headFeed = Cable("Head feed",.022f,3);
            headFeed.useWorldSpace = false;
            headFeed.SetPosition(0,new(.025f,-.006f,-.326f));
            headFeed.SetPosition(1,new(.025f,.018f,-.39f));
            headFeed.SetPosition(2,new(.025f,.077f,-.39f));
            headPlug = BranchPlug("Head plug",new(.025f,.136f,-.39f),90);
            collarFeed = Cable("Collar feed",.021f,4);
            collarFeed.useWorldSpace = false;
            collarFeed.SetPosition(1,new(.025f,.265f,-.39f));
            collarFeed.SetPosition(2,new(.025f,.282f,-.373f));
            collarFeed.SetPosition(3,NeckEntry);
            headReturn = Cable("Head return",.017f,loop.Length+2);
            Disc(body,"Hub",new(0,-.057f,-.298f),.155f,.019f,brass);
            Disc(body,"Cover",new(0,-.057f,-.32f),.111f,.013f,dark);
            heart = Disc(body,"Heartbeat",new(0,-.057f,-.335f),.059f,.01f,glow).GetComponent<Renderer>();
            Piece(body,"Bench socket",new(0,-.131f,-.305f),new(.093f,.024f,.032f),steel);
            mainBridge = Child(body,"Bench plug",default);
            Piece(mainBridge,"Contact",new(0,.027f,0),new(.036f,.031f,.017f),brass);
            Piece(mainBridge,"Switch",default,new(.083f,.043f,.04f),enamel);
            Piece(mainBridge,"Index",new(0,0,-.022f),new(.042f,.009f,.004f),cream);
            BuildPackFeed();
            neckPulse = Marker(glow,.028f);
        }

        void BuildPackFeed()
        {
            packSwitch = Piece(inspection,"Pack selector",new(-.118f,.17f,-.365f),
                new(.037f,.02f,.017f),cream);
            batteryLead = Cable("Battery supply",.013f,5);
            batteryLead.transform.SetParent(inspection,false);
            batteryLead.useWorldSpace = false;
            batteryLead.SetPositions(new Vector3[] {
                new(-.118f,.162f,-.325f), new(-.132f,.145f,-.34f), new(-.132f,.012f,-.34f),
                new(-.114f,-.008f,-.34f), new(-.055f,-.026f,-.317f) });
            // The socket stays on the frame. Its second test point travels with the plug.
            beforeHead = Disc(inspection,"Head supply tap",new(.025f,.047f,-.405f),.021f,.005f,dark)
                .GetComponent<Renderer>();
            afterHead = Disc(headPlug,"Head load tap",new(.029f,0,-.029f),.021f,.005f,dark)
                .GetComponent<Renderer>();
            headStop = Child(inspection,"Head interlock",new(.066f,.163f,-.415f));
            Piece(headStop,"Stop guide",default,new(.024f,.06f,.015f),steel);
            stopTongue = Piece(headStop,"Catch",default,new(.036f,.014f,.012f),enamel);
        }

        void ShowPackFeed(RobotPower power)
        {
            mainBridge.localPosition = new(0,!onBattery && inputClosed ? -.167f : -.213f,-.312f);
            packSwitch.localPosition = new(-.118f,onBattery && inputClosed ? .193f : .17f,-.365f);
            batteryLead.sharedMaterial = onBattery && inputClosed ? flex : insulation;
            beforeHead.sharedMaterial = power.HeadFeedPowered ? glow : dark;
            afterHead.sharedMaterial = power.HeadPowered ? glow : dark;
            headStop.gameObject.SetActive(onBattery);
            float press = Mathf.Clamp01((blockedUntil-Time.unscaledTime-1.58f)/.22f);
            stopTongue.localPosition = new(HeadLocked ? -.018f : .009f,
                press*.006f*(headConnected ? 1 : -1),-.012f);
        }

        // All five removable links withdraw away from the common distributor.
        // The socket stays powered on its hub side, the cable follows the grip.
        Transform BranchPlug(string label,Vector3 seat,float angle)
        {
            var turn = Quaternion.Euler(0,0,angle);
            var socket = Piece(inspection,label+" socket",seat+turn*Vector3.left*.059f,
                new(.02f,.059f,.039f),steel);
            socket.localRotation = turn;
            var plug = Child(body,label,seat);
            plug.localRotation = turn;
            Piece(plug,"Pin",new(-.043f,0,0),new(.044f,.02f,.016f),brass);
            Piece(plug,"Grip",default,new(.063f,.071f,.044f),brass);
            for (int j=-1;j<=1;j+=2)
                Piece(plug,"Rib",new(j*.011f,0,-.022f),new(.007f,.047f,.005f),rubber);
            return plug;
        }

        static Vector3 LegSeat(int s) => new(s*.103f,s<0 ? -.202f : -.19f,-.392f);

        void Seat(Transform plug,Vector3 seated,bool connected)
        {
            bool visible = !serviceDoor.gameObject.activeSelf;
            if (plug.gameObject.activeSelf != visible) plug.gameObject.SetActive(visible);
            plug.localPosition = seated + plug.localRotation*Vector3.right*(connected ? 0 : .054f);
        }

        void BuildBranch(Side part, int s)
        {
            BuildChannels(part,s);
            Piece(body,"Fuse",new(s*.113f,-.057f,-.313f),new(.083f,.035f,.048f),brass);
            part.plug = BranchPlug(s<0 ? "Left plug" : "Right plug",new(s*.212f,-.057f,-.34f),s<0 ? 180 : 0);
            var seat = LegSeat(s);
            part.legPlug = BranchPlug(s<0 ? "Left leg plug" : "Right leg plug",seat,-90+s*25);
            var tap = seat+part.legPlug.localRotation*Vector3.left*.059f;
            part.legFeed = Cable("Hip fuse",.018f,2);
            part.legFeed.useWorldSpace = false;
            part.legFeed.SetPosition(0,new(s*.043f,-.108f,-.323f));
            part.legFeed.SetPosition(1,tap+Vector3.forward*.01f);
            part.sent = Disc(body,"Request",new(s*.134f,-.159f,-.307f),.037f,.019f,dark).GetComponent<Renderer>();
            part.back = Disc(body,"Return",new(s*.264f,-.159f,-.307f),.037f,.019f,dark).GetComponent<Renderer>();
            Piece(body,"Sensor trace",new(s*.201f,-.159f,-.322f),new(.124f,.009f,.006f),jade);
            part.armLoom = BuildLimb(false);
            part.legLoom = BuildLimb(true);
        }

        LineRenderer Cable(string label, float width, int count)
        {
            var cable = Child(body,label,default).gameObject.AddComponent<LineRenderer>();
            cable.widthMultiplier = width;
            cable.numCornerVertices = 4;
            cable.numCapVertices = 3;
            cable.positionCount = count;
            cable.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cable.receiveShadows = false;
            return cable;
        }

        void ShowDistribution(RobotPower power, float rotation)
        {
            heart.sharedMaterial = power.Heart ? glow : dark;
            boardLamp.sharedMaterial = power.Heart ? glow : dark;
            bool open = !serviceDoor.gameObject.activeSelf;
            if (inspection.gameObject.activeSelf != open) inspection.gameObject.SetActive(open);
            Seat(headPlug,new(.025f,.136f,-.39f),headConnected);
            headFeed.sharedMaterial = power.HeadFeedPowered ? flex : insulation;
            collarFeed.sharedMaterial = ribbon.sharedMaterial = power.HeadPowered ? flex : insulation;
            collarFeed.SetPosition(0,headPlug.localPosition+Vector3.up*.03f);
            headFeed.enabled = collarFeed.enabled = ribbon.enabled = open;
            if (collarCover.gameObject.activeSelf == open) collarCover.gameObject.SetActive(!open);
            ShowPackFeed(power);
            ShowCooling(power.Heart,TestingHands || Transferring || rotation>.02f);

            // The neck encoder follows the actual joint, including panel tracking.
            // Latch a short indication so the end of a small correction is visible.
            encoderTime = !power.Awake ? 0 : rotation > .02f ? .18f : Mathf.Max(0,encoderTime-Time.deltaTime);
            headReturn.enabled = open;
            headReturn.SetPosition(0,encoder.transform.position-body.forward*.006f);
            headReturn.SetPosition(1,body.TransformPoint(-.048f,.275f,-.402f));
            neckPulse.Show(headReturn,encoderTime > 0);
            if (!headReturn.enabled) return;
            headReturn.sharedMaterial = ReturnMaterial(power.Awake,encoderTime > 0);
            encoder.sharedMaterial = headReturn.sharedMaterial;
        }

        Material ReturnMaterial(bool powered,bool reporting) => !powered ? dark : reporting ? glow : signal;

        void RouteArm(Side part,int s,RobotPower power,bool command,bool confirmed)
        {
            Seat(part.plug,new(s*.212f,-.057f,-.34f),part.connected);
            var loom = part.armLoom;
            if (inspection.gameObject.activeSelf)
            {
                // The power lead leaves the removable pin. The other two start
                // on the local control card. They meet at the shoulder gland.
                var line = loom.supply;
                var back = loom.returnLead;
                var drive = loom.command;
                line.SetPosition(0,part.plug.TransformPoint(.03f,0,0));
                line.SetPosition(1,body.TransformPoint(s*.31f,-.055f,-.352f));
                line.SetPosition(2,body.TransformPoint(s*.33f,.021f,-.362f));
                drive.SetPosition(0,part.sent.transform.position+Vector3.back*.02f);
                drive.SetPosition(1,body.TransformPoint(s*.306f,-.134f,-.344f));
                drive.SetPosition(2,body.TransformPoint(s*.343f,.021f,-.371f));
                back.SetPosition(0,part.back.transform.position+Vector3.back*.02f);
                back.SetPosition(1,body.TransformPoint(s*.345f,-.159f,-.348f));
                back.SetPosition(2,body.TransformPoint(s*.355f,.021f,-.368f));
                line.SetPosition(3,body.TransformPoint(s*.336f,.21f,-.375f));
                drive.SetPosition(3,body.TransformPoint(s*.35f,.197f,-.374f));
                back.SetPosition(3,body.TransformPoint(s*.36f,.184f,-.375f));
                line.SetPosition(4,body.TransformPoint(s*.428f,.21f,-.377f));
                drive.SetPosition(4,body.TransformPoint(s*.428f,.197f,-.377f));
                back.SetPosition(4,body.TransformPoint(s*.428f,.184f,-.377f));
                // Return behind the reducer through the depth of the flange.
                line.SetPosition(5,body.TransformPoint(s*.443f,.21f,-.014f));
                drive.SetPosition(5,body.TransformPoint(s*.443f,.197f,-.014f));
                back.SetPosition(5,body.TransformPoint(s*.443f,.184f,-.014f));
            }
            RouteLimb(loom,s,false,part.shoulderCap.parent.position,part.elbow.position,
                part.wrist.position,part.palm.TransformPoint(0,.028f,-.05f),power.ArmPowered,
                command,confirmed);
        }

        void RouteLeg(Side part,int s,RobotPower power,bool contact)
        {
            Seat(part.legPlug,LegSeat(s),part.legConnected);
            var loom = part.legLoom;
            part.legFeed.enabled = inspection.gameObject.activeSelf;
            if (part.legFeed.enabled)
            {
                part.legFeed.sharedMaterial = power.Heart ? flex : insulation;
                part.loadPad.sharedMaterial = ReturnMaterial(power.LegPowered && !service,contact);
                var line = loom.supply;
                var back = loom.returnLead;
                var drive = loom.command;
                line.SetPosition(0,part.legPlug.TransformPoint(.031f,0,0));
                back.SetPosition(0,part.loadPad.transform.position+Vector3.back*.01f);
                drive.SetPosition(0,part.stepPad.transform.position+body.forward*-.006f);
                line.SetPosition(1,body.TransformPoint(s*.171f,-.264f,-.39f));
                drive.SetPosition(1,body.TransformPoint(s*.19f,-.264f,-.39f));
                back.SetPosition(1,body.TransformPoint(s*.21f,-.264f,-.39f));
                // Down the pelvic sill, then back into the hip socket.
                for (int i=2;i<=5;i++)
                {
                    var p = body.TransformPoint(s*.19f,-.301f-.01f*(i-2),-.39f+.126f*(i-2));
                    line.SetPosition(i,p-body.right*(s*.018f));
                    drive.SetPosition(i,p);
                    back.SetPosition(i,p+body.right*(s*.018f));
                }
            }
            bool stepping = Transferring && grip>=Clamp;
            part.stepPad.sharedMaterial = stepping ? instruction : dark;
            RouteLimb(loom,s,true,HipCentre(s),part.knee.position,
                part.foot.TransformPoint(0,.137f,0),part.sole.transform.position,power.LegPowered,stepping,contact);
        }

        Pulse Marker(Material ink,float diameter)
        {
            var dot = Piece(inspection,"Signal",default,Vector3.one*diameter,ink,ball);
            dot.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return new Pulse(dot);
        }

        // One travelling indication per rising edge. Measure along the changing
        // polyline so the marker never takes a shortcut across a joint.
        sealed class Pulse
        {
            readonly Transform dot;
            float age = float.PositiveInfinity;
            bool high;

            public Pulse(Transform dot) => this.dot = dot;

            public void Show(LineRenderer line,bool active,bool returning=true,bool finish=false,
                int visiblePoints=int.MaxValue,int visibleAfter=int.MaxValue)
            {
                const float duration = .35f;
                age = active && !high ? 0 : age+Time.deltaTime;
                high = active;
                if (!active && !finish) age = float.PositiveInfinity;
                bool visible = line.enabled && age < duration;
                if (!visible)
                {
                    if (dot.gameObject.activeSelf) dot.gameObject.SetActive(false);
                    return;
                }
                float distance = 0;
                for (int i=1;i<line.positionCount;i++)
                    distance += Vector3.Distance(line.GetPosition(i-1),line.GetPosition(i));
                distance *= returning ? age/duration : 1-age/duration;
                for (int i=line.positionCount-1;i>0;i--)
                {
                    Vector3 a = line.GetPosition(i), b = line.GetPosition(i-1);
                    float span = Vector3.Distance(a,b);
                    if (distance <= span)
                    {
                        bool shown = i < visiblePoints || i > visibleAfter;
                        if (shown != dot.gameObject.activeSelf) dot.gameObject.SetActive(shown);
                        dot.position = Vector3.MoveTowards(a,b,distance);
                        return;
                    }
                    distance -= span;
                }
            }
        }
    }
}
#endif
