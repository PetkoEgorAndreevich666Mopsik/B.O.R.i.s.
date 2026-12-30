using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        Light northBounce, benchBounce, gaugeBounce, ceilingBounce, westReveal, eastReveal;
        MeshRenderer roof, roofShadow;

        // Secondary light only. The sun, moon, clock, main lamp and existing
        // glazing light remain under the control of their original circuits.
        void WorkshopBounce()
        {
            // Workbench hides the ceiling for the overhead inspection camera.
            // Retain the original roof's sun occlusion without restoring a mesh
            // in the player's view or adding a collider to the picking rays.
            var shell=GameObject.Find("Roof");
            if(shell && shell.scene==gameObject.scene && shell.TryGetComponent(out roof) &&
               shell.TryGetComponent<MeshFilter>(out var source))
            {
                var proxy=new GameObject("C-07 • тень перекрытия");
                proxy.transform.SetParent(shell.transform,false);
                proxy.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
                roofShadow=proxy.AddComponent<MeshRenderer>();
                roofShadow.sharedMaterial=roof.sharedMaterial;
                roofShadow.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                roofShadow.enabled=false;
            }
            // Only set the initial cone here. Workbench takes ownership of
            // the aim and intensity for close inspections and restores both.
            var task=session.Opening.BenchLamp;
            // A broad pool catches both edges of the oak bench without
            // clipping the centre of the mat or the top of the soldering jig.
            task.intensity=5.45f;
            task.innerSpotAngle=44;
            task.spotAngle=91;
            task.shadowNearPlane=.19f;
            task.shadowStrength=.68f;
            task.shadowBias=.11f;
            task.shadowNormalBias=.16f;
            northBounce=Spot("Свет с моря",new(-1.38f,2.45f,2.55f),
                new(.48f,1.04f,-1.6f),8.85f,96,47);
            benchBounce=Spot("Отсвет на инструментах",new(2.49f,2.52f,-2.96f),
                new(.95f,1.25f,-1.3f),4.65f,105,39);
            gaugeBounce=Spot("Свет в простенке",new(-3.05f,2.29f,.76f),
                new(-4.48f,1.67f,2.94f),4.72f,106,34);
            ceilingBounce=Spot("Тёплый отсвет подвеса",new(.72f,2.52f,-1.69f),
                new(.72f,3.98f,1.34f),6.4f,116,58);

            // Broad, inward-facing spill from the two sides of the panorama.
            // Keep the cones off the sea and let them graze the side walls.
            westReveal=Spot("C-07 • свет у приёмки",new(-2.25f,2.52f,2.89f),
                new(-4.78f,1.25f,.18f),9.7f,108,56);
            eastReveal=Spot("C-07 • свет у калибровки",new(3.91f,2.87f,3.02f),
                new(6.66f,1.72f,-.38f),10.2f,111,44);

            Light Spot(string label,Vector3 position,Vector3 aim,float range,float width,float core)
            {
                var pivot=Node(label,position);
                pivot.rotation=Quaternion.LookRotation(aim-position);
                Light spot=pivot.gameObject.AddComponent<Light>();
                spot.enabled=false;
                spot.type=LightType.Spot;
                spot.range=range;
                spot.spotAngle=width;
                spot.innerSpotAngle=core;
                spot.shadows=LightShadows.None;
                return spot;
            }
        }

        internal void BounceFromWindow(CoastalWeather.WindowLight window,bool mounted,bool inspecting,float flash)
        {
            if (!northBounce) return;
            if(roofShadow) roofShadow.enabled=roof && roof.forceRenderingOff;
            var opening=session.Opening;
            var task=opening.BenchLamp;
            float main=opening.MainLightOn ? 1 : 0;
            float lit=task && task.isActiveAndEnabled ? 1 : 0;
            UpdateMetalReflections(window,main,mounted ? lit : 0,inspecting,flash);
            float amber=window.amber;
            float pearl=window.diffuse*(1-amber);
            Color cool=window.skyTint;
            Color warm=new(1,.806f,.63f);
            if (task)
            {
                var mode=mounted ? LightShadows.Soft : LightShadows.None;
                if(task.shadows!=mode) task.shadows=mode;
                float neutral=Mathf.Clamp01(window.clearDiffuse*(1-window.clearAmber)+.91f*window.clearAmber);
                task.color=mounted ? Color.Lerp(new(1,.716f,.495f),new(.978f,.944f,.884f),neutral) : new(1,.829f,.624f);
            }
            // The steel-blue return from the storm is strongest at the glazing.
            // Protect the lifted workpiece from moving, coloured task lights.
            Color spill=Color.Lerp(cool,new(1,.521f,.252f),amber);
            spill=Color.Lerp(spill,new(.56f,.74f,1),flash);
            float night=window.aperture*window.night;
            // Each reveal receives its own portion of sunlight through the glass.
            void Reveal(Light source,float shade,float scale)
            {
                float beam=window.clearAmber*(1-shade);
                float soft=window.clearDiffuse*(1-beam)*(1-.39f*shade);
                var tint=Color.Lerp(cool,new(1,.521f,.252f),beam);
                Glow(source,Color.Lerp(tint,new(.56f,.74f,1),flash),scale*
                    (6.42f*soft+3.8f*beam+night*(.39f+.55f*window.cloud)+12f*flash));
            }
            Reveal(westReveal,window.shadow.x,1.66f);
            Reveal(eastReveal,window.shadow.z,.83f);
            Glow(northBounce,inspecting ? new(.81f,.878f,1) : spill,
                inspecting ? 2.2f*window.aperture : 10.7f*pearl+1.5f*amber+.47f*night+4*flash);
            Glow(benchBounce,inspecting ? warm : Color.Lerp(new(1,.735f,.51f),cool,pearl),
                .54f*main+(mounted ? .62f : 1.68f)*lit+(inspecting ? 0 : 1.81f*pearl));
            Glow(gaugeBounce,Color.Lerp(warm,cool,pearl),
                .52f*main+.26f*lit+1.21f*pearl+.65f*amber);
            Glow(ceilingBounce,new(1,.666f,.414f),
                (mounted ? lit*(8.3f-7f*window.clearDiffuse*(1-window.clearAmber)) : 0)+4.1f*amber);

            static void Glow(Light light, Color colour,float amount)
            {
                bool on=amount>.005f;
                if(light.enabled!=on) light.enabled=on;
                if(!on) return;
                light.color=colour;
                light.intensity=amount;
            }
        }

        void BenchFittings(Transform bench, Material rim, Material small, bool rectangular)
        {
            Texture enamelGrain=Resources.Load<Texture2D>("C07Console/Enamel");
            var teal=Paint("Износостойкая эмаль",0x52777a,.19f,.44f);
            teal.SetTexture("_BaseMap",enamelGrain);
            var grip=Paint("Рукоятка",0x3f7099,.09f,.35f);
            var gripWood=Paint("Промасленная рукоятка",0xa8693f,.02f,.34f);
            var casing=Paint("Корпус прибора",0x393d40,.24f,.43f);
            var legend=Paint("Сегменты индикатора",0x2ba49a,.03f,.39f,.87f);
            var metal=Paint("Никелированная сталь",0xc2bdb2,.44f,.54f);
            // Only the original imported tool models. Leave sockets, outlines,
            // transport, the customer's parts and all stateful displays intact.
            foreach(string path in new[]{"SolderingStationInstalled/SolderingStationModel",
                "HandToolRack/ToolRackModel","Brush/BrushModel","Screwdriver/ScrewdriverModel",
                "DriveTestStand/StandBase/DriveStandModel"})
            {
                var mount=bench.Find(path);
                if (!mount) continue;
                foreach(var mesh in mount.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var finishes=mesh.sharedMaterials;
                    for(int i=0;i<finishes.Length;i++)
                    {
                        if (!finishes[i]) continue;
                        finishes[i]=finishes[i].name switch
                        {
                            "WB_Teal"=>teal, "Steel"=>metal, "WB_Dark"=>casing,
                            "WB_Blue"=>grip, "WB_Wood"=>gripWood, "WB_Cyan"=>legend,
                            _=>finishes[i]
                        };
                    }
                    mesh.sharedMaterials=finishes;
                }
            }

            if (rectangular) RectangularBenchTrim(rim,small,metal);
            // Reuse the workshop's soft occlusion mask only under fixed feet.
            // No contact patch under instruments which can be picked up.
            var contact=owned.Find(o=>o is Material m && m.name=="Contact • workshop") as Material;
            void Footprint(float x,float z,float width,float depth,float y)
            {
                if(!contact) return;
                var layer=Part(contact);
                Vector3 p=new(x,y,z);
                var a=Vector3.right*(width*.5f);
                var b=Vector3.forward*(depth*.5f);
                layer.Quad(p-a+b,p+a+b,p+a-b,p-a-b);
                int end=layer.uv.Count;
                layer.uv[end-3]=Vector2.right;
                layer.uv[end-2]=Vector2.one;
                layer.uv[end-1]=Vector2.up;
            }
            if (rectangular || contact)
            {
                float height = rectangular ? 1.103f : 1.104f;
                if (rectangular) Footprint(-.9f,-.65f,.74f,.45f,height);
                else Footprint(-1.13f,-.72f,.636f,.361f,1.103f);
                Footprint(1.13f,-.63f,.69f,.417f,height);
                Footprint(.6f,-.75f,.397f,.26f,height);
                if (rectangular) Footprint(0,0,1.09f,1.09f,.259f);
                var structure=Node(rectangular ? "Обвязка стола и крепёж" : "Тени опор приборов",bench.position);
                structure.rotation=bench.rotation;
                Flush(structure);
            }

            var station=bench.Find("SolderingStationInstalled");
            if (!station) return;
            // The solder spool and the stand are existing functional objects.
            // Detail their edges, secure the cord behind the case, keep the
            // front display and the lateral iron pickup completely unoccluded.
            Vector3 up=Vector3.up;
            Vector3 spool=new(-.14f,.31f,.02f);
            if (rectangular) Footprint(0,0,.683f,.518f,.013f);
            else Footprint(0,0,.59f,.445f,.002f);
            Tube(rim,spool-up*.047f,spool+up*.047f,.0715f,34);
            for(int i=0;i<7;i++)
            {
                Vector3 p=spool+up*(i*.012f-.041f);
                Tube(metal,p,p+up*.009f,.072f,34,.073f,false);
            }
            for(int s=-1;s<=1;s+=2)
            {
                var end=spool+s*up*.047f;
                Tube(graphite,end,end+up*(.011f*s),.079f,36);
                Tube(rim,end+up*(.011f*s),end+up*(.014f*s),.029f,24);
            }
            Tube(small,spool+up*.059f,spool+up*.064f,.016f,16);
            for(int j=0;j<7;j++)
            {
                float z=-.111f+j*.039f;
                Box(shadow,new(-.2705f,.152f,z),new(.004f,.069f,.019f));
                Box(rim,new(-.2725f,.188f,z),new(.008f,.004f,.021f));
            }
            for(int k=0;k<3;k++)
                Tube(steel,new(.19f,.297f+k*.018f,.04f),new(.19f,.303f+k*.018f,.04f),.035f,18);
            var cord=new Vector3(.056f,.112f,.201f);
            Tube(graphite,cord,cord+Vector3.forward*.057f,.022f,10,.014f);
            for(int j=0;j<5;j++)
            {
                var p=cord+Vector3.forward*(.011f*j);
                Tube(rim,p,p+Vector3.forward*.003f,.022f-.0014f*j,12);
            }
            Vector3 previous=cord+Vector3.forward*.057f;
            for(int j=1;j<=16;j++)
            {
                float u=j/16f, v=1-u;
                Vector3 point=new(.056f-.081f*u*u,.112f+.102f*u*v-.112f*u*u,
                    .258f+.159f*u*(1.46f-.52f*u));
                Tube(shadow,previous,point,.012f,9,.012f,false);
                previous=point;
            }
            Tube(graphite,previous,previous-up*.134f,.017f,10);
            Box(graphite,new(-.023f,-.107f,.386f),new(.127f,.101f,.074f));
            var service=Node("Катушка припоя и ввод питания",station.position);
            service.rotation=station.rotation;
            Flush(service);
            service.SetParent(station,true);
        }

        void RectangularBenchTrim(Material rim,Material small,Material metal)
        {
            // The vertical apron and shelf keep their darker old oil finish.
            // The more frequently resurfaced top uses its own, lighter oak.
            var apron=transform.Find("Workbench · oak and oxide");
            if (apron && apron.TryGetComponent<MeshRenderer>(out var front))
            {
                var palette=front.sharedMaterials;
                for(int i=0;i<palette.Length;i++)
                {
                    if(!palette[i] || palette[i].name!="Aged oak") continue;
                    var oak=new Material(palette[i]){name="Дуб подстолья",color=new Color32(149,154,153,255)};
                    oak.SetFloat("_Smoothness",.69f);
                    owned.Add(oak);
                    palette[i]=oak;
                }
                front.sharedMaterials=palette;
            }
            // The ServiceMat is also the interaction plane. The splines,
            // rebates and scuffs stop short of the centre pad and the tool feet.
            var seam=Paint("Шов дубовых ламелей",0x633e2b,.04f,.28f);
            var rubbed=Paint("Протёртая кромка дуба",0xb1845c,.02f,.34f);
            for(int row=-4;row<=4;row++)
            {
                float z=.192f*row;
                float gap=Mathf.Sqrt(Mathf.Max(0,.818f*.818f-z*z));
                float span=1.634f-gap;
                foreach(int s in new[]{-1,1})
                {
                    float mid=s*(gap+span*.5f);
                    Box(seam,new(mid,1.1012f,z),new(span,.0005f,.0041f));
                    Box(rubbed,new(mid,1.1012f,z+.0031f),new(span,.0005f,.0018f));
                }
            }
            var random=new System.Random(7063);
            for(int side=-1;side<=1;side+=2)
            {
                // Narrow rolled edging, founded on the stationary steel lip.
                Tube(rim,new(-1.689f,1.159f,.942f*side),new(1.689f,1.159f,.942f*side),.005f,9);
                Tube(rim,new(1.689f*side,1.159f,-.942f),new(1.689f*side,1.159f,.942f),.005f,9);
                for(int i=0;i<9;i++)
                {
                    Vector3 head=new((i-4)*.388f,1.129f,.947f*side);
                    Vector3 n=Vector3.forward*side;
                    Tube(small,head,head+n*.003f,.0123f);
                    Tube(metal,head+n*.003f,head+n*.005f,.0089f,10);
                    Box(small,head+n*.0052f,new(.011f,.002f,.001f),Quaternion.Euler(0,0,i*67));
                }
                for(int j=0;j<37;j++)
                {
                    float x=2.92f*((float)random.NextDouble()-.5f);
                    float length=.008f+.062f*(float)random.NextDouble();
                    Box(j%4==0?rim:small,new(x,1.153f-.011f*(float)random.NextDouble(),.948f*side),
                        new(length,.0027f,.0018f),Quaternion.Euler(0,0,-9+j%19));
                }
                if(side>0) continue;
                // Recessed cable channel and steel straps on the rear apron.
                for(int k=0;k<2;k++)
                {
                    float y=.949f+.052f*k;
                    Tube(shadow,new(.03f,y,.988f),new(1.38f,y,.988f),.014f);
                }
                for(int k=0;k<3;k++)
                {
                    Vector3 clamp=new(.15f+.475f*k,.974f,1.004f);
                    Box(iron,clamp,new(.045f,.126f,.013f));
                    foreach(int s in new[]{-1,1})
                    {
                        var screw=clamp+Vector3.up*(s*.05f);
                        Tube(metal,screw,screw+Vector3.forward*.012f,.0085f,6);
                    }
                }
                for(int i=0;i<6;i++)
                {
                    float x=.249f+i*.041f;
                    Box(rim,new(x,1.161f,-.93f),new(.0026f,.002f,i%5==0?.024f:.013f));
                }
            }
        }

        void ReturnFittings(Material rim,Material small)
        {
            // Fixed brackets and counterbores are recessed into the head,
            // behind the pull cord and clear of both travelling curtains.
            foreach(float x in new[]{-3.66f,-1.15f,1.39f,2.85f,5.25f,5.86f})
            {
                Box(iron,new(x,3.708f,2.934f),new(.153f,.19f,.026f));
                Box(small,new(x,3.802f,2.844f),new(.154f,.031f,.213f));
                foreach(int s in new[]{-1,1})
                {
                    float dx=x+.049f*s;
                    Tube(iron,new(dx,3.775f,2.772f),new(dx,3.65f,2.932f),.018f,8);
                    Tube(rim,new(dx,3.651f,2.927f),new(dx,3.651f,2.899f),.012f,6);
                }
            }
            // Form ties and repairs on the west return only. The offset holes
            // below the dial follow the pitch of a removed rectangular plate.
            var patch=Paint("Заделка анкеров",0x87847d,.02f,.23f);
            patch.SetTexture("_BaseMap",Resources.Load<Texture2D>("C07Console/Enamel"));
            for(int i=0;i<4;i++)
            {
                float y=.52f+.96f*i;
                foreach(float x in new[]{-5.02f,-4.09f})
                {
                    Vector3 tie=new(x,y,3f);
                    Tube(iron,tie,tie+Vector3.back*.003f,.025f,16);
                    Tube(patch,tie+Vector3.back*.003f,tie+Vector3.back*.005f,.021f,15);
                }
            }
            foreach(float x in new[]{-4.29f,-4.58f})
            foreach(float y in new[]{1.16f,1.32f})
            {
                var p=new Vector3(x,y,3f);
                Tube(small,p,p+Vector3.back*.003f,.009f);
                Tube(patch,p+Vector3.back*.003f,p+Vector3.back*.005f,.006f,9);
            }
            Box(graphite,new(-4.43f,.108f,2.954f),new(.514f,.187f,.086f));
            Box(iron,new(-4.43f,.113f,2.9f),new(.452f,.127f,.029f));
            for(int k=0;k<8;k++)
                Box(shadow,new(-4.54f+k*.039f,.115f,2.881f),new(.011f,.069f,.013f));
            Flush(Node("Узлы над витриной и старые анкеры",Vector3.zero));
        }
    }
}
