using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        void Lighting()
        {
            var globe = Paint("Opal glass",0xffdfab,.02f,.43f,1.32f);
            // Each pair stays on the existing light circuit, including saved switch state.
            foreach (Transform tube in room.Find("Ceiling diffusers"))
            {
                if (tube.name != "Opal glass") continue;
                float x = tube.position.x;
                for (int i=0; i<2; i++)
                {
                    float z = i==0 ? -4.26f : -1.17f;
                    var luminaire = i==0 ? tube : Instantiate(tube,tube.parent);
                    luminaire.position = new(x,3.54f,z);
                    luminaire.localScale = new(.164f,.057f,.997f);
                    luminaire.GetComponent<Renderer>().sharedMaterial = globe;
                    Box(graphite,new(x,3.62f,z),new(.232f,.116f,1.19f));
                    Box(iron,new(x,3.578f,z),new(.262f,.031f,1.22f));
                    foreach(int sign in new[]{-1,1})
                    {
                        Box(iron,new(x,3.553f,z+.548f*sign),new(.223f,.103f,.087f));
                        Tube(iron,new(x,3.67f,z+.445f*sign),new(x,3.8f,z+.445f*sign),.036f);
                        Tube(iron,new(x+.082f*sign,3.493f,z-.554f),
                            new(x+.082f*sign,3.493f,z+.554f),.009f,8);
                    }
                    for (int j=0;j<9;j++)
                    {
                        float rail = z+(j-4)*.117f;
                        Tube(iron,new(x-.085f,3.495f,rail),new(x+.085f,3.495f,rail),.006f,6);
                        foreach (int s in new[]{-1,1})
                            Tube(iron,new(x+.085f*s,3.495f,rail),new(x+.112f*s,3.585f,rail),.006f,6);
                    }
                }
            }
            Flush(Node("Защитные решётки",Vector3.zero));
            lamp.sharedMaterial = globe;
            room.Find("Intake light").GetComponent<Renderer>().sharedMaterial = globe;

            foreach (var light in session.Opening.GetComponentsInChildren<Light>(true))
            {
                if (light.name is "Ceiling downlight" or "Main ceiling light")
                {
                    light.color = new Color(1,.918f,.81f);
                    light.intensity = 4.45f;
                    light.spotAngle = 118;
                    light.innerSpotAngle = 73;
                    var p = light.transform.position;
                    light.transform.position = new(p.x,3.455f,p.z < -2 ? -4.26f : -1.17f);
                }
                else if (light.name == "Service counter lamp")
                {
                    light.transform.rotation = Quaternion.LookRotation(new Vector3(.33f,-1,-.38f));
                    light.spotAngle = 125;
                    light.intensity = 1.98f;
                }
            }
            var benchLamp = session.Opening.BenchLamp;
            benchLamp.color = new Color(1,.836f,.63f);
            benchLamp.type = LightType.Spot;
            benchLamp.transform.rotation = Quaternion.LookRotation(new(0,-1,.29f));
            benchLamp.range = 3.8f;
            benchLamp.intensity = 5.4f;
            benchLamp.spotAngle = 85;
            benchLamp.innerSpotAngle = 44;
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
            void Contact(float x,float z,float w,float d) => ContactPad(occlusion,new(x,.0024f,z),w,d);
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
            Contact(-4.59f,-3.78f,1.49f,3.12f);
            Contact(-4.85f,-1.55f,1.31f,2.07f);
            Contact(-4.52f,1.08f,1.42f,4.03f);
            Contact(-3.985f,1.857f,.69f,.71f);
            Contact(6.35f,.62f,1.98f,3.67f);
            Contact(6.21f,-3.69f,1.38f,4.63f);
            Flush(Node("Контакт с полом",Vector3.zero));
        }
    }
}
