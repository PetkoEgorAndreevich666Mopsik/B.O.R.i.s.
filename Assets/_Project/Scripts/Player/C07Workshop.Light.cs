using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        // 56/01. The matte lens stays visible with its circuit off. The
        // roof hides the six housings and their glow for overhead views,
        // without cutting the real lights, entry lamp or service strip.
        Light[] PassageLights(Material opal, Material cold, out Transform ceilingGlass)
        {
            var glow = room.Find("Ceiling diffusers");
            var rails = Node("Врезные плафоны • 56/01",Vector3.zero);
            rails.SetParent(ceiling.transform,true);
            ceilingGlass = Node("Рассеиватели • 56/01",Vector3.zero);
            ceilingGlass.SetParent(rails,true);
            var gasket = Paint("Рамка • 56",0x534e48,.34f,.43f);
            var fixtures = System.Array.FindAll(session.Opening.GetComponentsInChildren<Light>(true),
                source => source.name is "Main ceiling light" or "Ceiling downlight");
            var extras = new Light[3];
            Transform[] templates = System.Array.FindAll(glow.GetComponentsInChildren<Transform>(true),
                t => t.name == "Opal glass");
            for (int i = 0; i < 6; ++i)
            {
                int side = i < 3 ? -1 : 1;
                Vector3 at = new(.7f + side*4.74f,3.70f,-4.74f + (i%3)*2.94f);
                Fillet(graphite,at,new(.302f,.038f,1.637f),.009f);
                Fillet(gasket,at + Vector3.down*.017f,new(.34f,.034f,1.68f),.012f);
                Fillet(iron,at + Vector3.down*.032f,new(.307f,.024f,1.634f),.009f);
                Fillet(shadow,at + Vector3.down*.044f,new(.269f,.015f,1.585f),.006f);
                Fillet(cold,at + Vector3.down*.053f,new(.242f,.024f,1.55f),.011f);
                foreach (float x in new[]{-.139f,.139f})
                foreach (float z in new[]{-.792f,.792f})
                {
                    var bolt = at + new Vector3(x,-.042f,z);
                    Tube(steel,bolt,bolt + Vector3.down*.006f,.009f,8);
                }

                var lens = i < 2 ? templates[i] : Instantiate(templates[0],glow);
                lens.SetParent(ceilingGlass,true);
                lens.name = "Opal glass";
                lens.position = at + Vector3.down*.062f;
                lens.localScale = new(.228f,.01f,1.53f);
                lens.GetComponent<Renderer>().sharedMaterial = opal;
                // Keep the original light names: CoastalWeather modulates
                // all six pools together as storm fronts and sunlight move.
                Light source;
                if (i < 4) source = fixtures[i];
                else
                {
                    source = extras[i-4] = new GameObject("Ceiling downlight").AddComponent<Light>();
                    source.transform.SetParent(session.Opening.transform,false);
                }
                source.transform.SetPositionAndRotation(at + Vector3.down*.095f,
                    Quaternion.LookRotation(new(-side*.18f,-1,0)));
                source.type = LightType.Spot;
                source.color = new Color(1,.918f,.81f);
                source.intensity = 4.45f;
                source.range = 6.35f;
                source.spotAngle = 112;
                source.innerSpotAngle = 68;
            }
            Flush(rails);
            extras[2] = EntryLight(glow,opal,cold);
            return extras;
        }

        // 56/05. The same IP enclosure used at the receiving gate, with
        // the warmer opal insert facing out over the entrance threshold.
        Light EntryLight(Transform glow, Material opal, Material cold)
        {
            var holder = Node("Вход • 56/05",new(-2.72f,2.65f,-6.578f));
            holder.rotation = Quaternion.Euler(0,-90,0);
            var model = Resources.Load<GameObject>("C07Intake/Bulkhead");
            foreach (var part in model.GetComponentsInChildren<MeshFilter>())
            {
                var piece = new GameObject(part.name,typeof(MeshFilter),typeof(MeshRenderer));
                piece.transform.SetParent(holder,false);
                piece.GetComponent<MeshFilter>().sharedMesh = part.sharedMesh;
                piece.GetComponent<Renderer>().sharedMaterial = part.name switch
                {
                    "bolt" => steel, "cage" or "reflector" => iron, "lens" => cold, _ => graphite
                };
                if (part.name != "lens") continue;
                var lit = Instantiate(piece,holder);
                lit.transform.localPosition = Vector3.right*.0015f;
                lit.GetComponent<Renderer>().sharedMaterial = opal;
                lit.transform.SetParent(glow,true);
            }
            var light = new GameObject("Свет порога").AddComponent<Light>();
            light.transform.SetParent(holder,false);
            light.transform.localPosition = new(.19f,-.037f,0);
            light.transform.localRotation = Quaternion.LookRotation(new(.22f,-1,0));
            light.type = LightType.Spot;
            light.color = new(1,.793f,.543f);
            light.range = 3.3f;
            light.intensity = 1.17f;
            light.spotAngle = 112;
            light.innerSpotAngle = 51;
            return light;
        }

        Transform ShelfLight(Material opal)
        {
            // 56/04. Reuse the displaced shelf fixture under the top oak
            // deck. The two existing forward lamps still reach the low bins.
            var stores = room.Find("Stock");
            var strip = room.Find("Task lights/Shelf diffuser");
            var source = session.Opening.ShelfSource;
            var holder = Node("Подсветка стеллажа • 56/04",stores.TransformPoint(0,2.74f,-.765f));
            holder.rotation = stores.rotation;
            Fillet(graphite,new(0,-.013f,0),new(2.268f,.027f,.089f),.007f);
            Fillet(steel,new(0,-.027f,0),new(2.237f,.012f,.071f),.004f);
            Flush(holder);
            strip.SetPositionAndRotation(holder.TransformPoint(0,-.035f,0),holder.rotation);
            strip.localScale = new(2.212f,.013f,.048f);
            strip.GetComponent<Renderer>().sharedMaterial = opal;
            source.transform.SetParent(holder,false);
            source.transform.SetLocalPositionAndRotation(new(0,-.057f,0),Quaternion.LookRotation(new(0,-1,.12f)));
            source.type = LightType.Spot;
            source.color = new(1,.84f,.682f);
            source.intensity = .136f;
            source.range = 1.28f;
            source.spotAngle = 129;
            source.innerSpotAngle = 83;
            return strip;
        }

        void Lighting()
        {
            var globe = Paint("Opal glass",0xffdfab,.02f,.43f,1.32f);
            var cold = Paint("Матовое стекло",0xb9afa0,.03f,.29f);
            var extraMain = PassageLights(globe,cold,out var ceilingGlass);
            var strip = ShelfLight(globe);
            var mount = EnamelPendant(cold,out var grip);
            session.Opening.InstallFixtures(mount,grip,extraMain,ceilingGlass,strip);
            room.Find("Switch legend bench").gameObject.SetActive(false);
            room.Find("Intake light").GetComponent<Renderer>().sharedMaterial = globe;
            var service = session.Opening.transform.Find("Service counter lamp").GetComponent<Light>();
            service.transform.rotation = Quaternion.LookRotation(new Vector3(.33f,-1,-.38f));
            service.spotAngle = 125;
            service.intensity = 1.98f;
            var fill = Node("Отражённый свет приёмной",intake.TransformPoint(-3.54f,2.66f,-2.91f));
            fill.SetParent(room.Find("Intake light"),true);
            var spill = fill.gameObject.AddComponent<Light>();
            spill.type = LightType.Spot;
            spill.spotAngle = 119;
            spill.innerSpotAngle = 48;
            spill.range = 4.5f;
            spill.intensity = 2.1f;
            spill.color = new Color(1,.851f,.686f);
            fill.rotation = intake.rotation * Quaternion.LookRotation(new(-1,-.77f,.05f));

            // Soft grounding beneath the frame, kick plates and stationary cupboards.
            var occlusion = Paint("Contact • workshop",0x281e16,0,.02f);
            var texture = new Texture2D(128,128,TextureFormat.RGBA32,true) {wrapMode=TextureWrapMode.Clamp};
            owned.Add(texture);
            for(int y=0;y<128;y++)
                for(int x=0;x<128;x++)
                {
                    float u = (x-63.5f)/63.5f, v = (y-63.5f)/63.5f;
                    float opacity = Mathf.SmoothStep(1,0,u*u*u*u+v*v*v*v);
                    texture.SetPixel(x,y,new Color(1,1,1,opacity*.66f));
                }
            texture.Apply(true,true);
            occlusion.SetTexture("_BaseMap",texture);
            occlusion.SetFloat("_Surface",1);
            occlusion.SetFloat("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            occlusion.SetFloat("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            occlusion.SetFloat("_ZWrite",0);
            occlusion.SetOverrideTag("RenderType","Transparent");
            occlusion.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            occlusion.SetShaderPassEnabled("ShadowCaster",false);
            occlusion.renderQueue=2980;
            void Contact(float x,float z,float w,float d, float y=.0024f) => ContactPad(occlusion,new(x,y,z),w,d);
            // Round column, tight flange seam, then diffuse occlusion under the
            // overhang. A single transparent layer avoids coplanar shadow cards.
            var underBench = new Material(occlusion) { name = "Contact • 03" };
            owned.Add(underBench);
            var radial = new Texture2D(192,192,TextureFormat.RGBA32,true) {wrapMode=TextureWrapMode.Clamp};
            owned.Add(radial);
            for (int y=0;y<192;y++)
                for (int x=0;x<192;x++)
                {
                    float r = new Vector2(x-95.5f,y-95.5f).magnitude * (2.24f/95.5f);
                    float top = Mathf.SmoothStep(.54f,0,Mathf.InverseLerp(.72f,2.23f,r));
                    float seal = Mathf.SmoothStep(.40f,0,Mathf.InverseLerp(.78f,.92f,r));
                    radial.SetPixel(x,y,new Color(1,1,1,top+seal));
                }
            radial.Apply(true,true);
            underBench.SetTexture("_BaseMap",radial);
            ContactPad(underBench,new(.7f,.0024f,-1.4f),4.48f,4.48f);
            Contact(4.13f,-6.42f,2.61f,1.38f);
            Contact(-.35f,-6.36f,3.14f,1.85f);
            // The precision table and stool rest on the 7 mm floor covering.
            Contact(-4.59f,-3.78f,1.49f,3.12f,.0078f);
            Contact(-4.85f,-1.55f,1.31f,2.07f,.0078f);
            Contact(-4.52f,1.08f,1.42f,4.03f,.0078f);
            Contact(-3.985f,1.857f,.69f,.71f,.0078f);
            Flush(Node("Контакт с полом",Vector3.zero));
        }
    }
}
