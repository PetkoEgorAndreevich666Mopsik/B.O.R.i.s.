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
                    light.transform.rotation = Quaternion.LookRotation(new Vector3(-.38f,-1,-.33f));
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
            var fill = Node("Отражённый свет приёмной",new(-3.54f,2.66f,-2.91f));
            fill.SetParent(room.Find("Intake light"),true);
            var spill = fill.gameObject.AddComponent<Light>();
            spill.type = LightType.Spot;
            spill.spotAngle = 119;
            spill.innerSpotAngle = 48;
            spill.range = 4.5f;
            spill.intensity = 2.1f;
            spill.color = new Color(1,.851f,.686f);
            fill.rotation = Quaternion.LookRotation(new(-1,-.77f,.05f));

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
            void Contact(float x,float z,float w,float d)
            {
                Surface sheet = Part(occlusion);
                var o = new Vector3(x,.0024f,z);
                var a = Vector3.right*(w*.5f);
                var b = Vector3.forward*(d*.5f);
                sheet.Quad(o-a+b,o+a+b,o+a-b,o-a-b);
                int end = sheet.uv.Count;
                sheet.uv[end-3] = Vector2.right;
                sheet.uv[end-2] = Vector2.one;
                sheet.uv[end-1] = Vector2.up;
            }
            Contact(.7f,-1.4f,4.57f,2.6f);
            foreach (float x in new[]{-.43f,1.83f})
                Contact(x,-1.4f,1.54f,2.2f);
            Contact(-5.12f,-3.38f,1.38f,2.61f);
            Contact(-5.06f,1.1f,1.85f,3.14f);
            Contact(6.35f,-1.87f,1.98f,9.93f);
            Contact(3.27f,-6.19f,8.14f,1.77f);
            Contact(-.35f,-5.89f,1.29f,.855f);
            Flush(Node("Контакт с полом",Vector3.zero));
        }
    }
}
