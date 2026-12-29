using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        void Desk()
        {
            const float z = -3.39f;
            Block("Основание пульта", new(-5.112f,.4f,z), new(.375f,.8f,1.365f));
            // The FBX between the two covers carries the CRT, keys and document tray.
            Fillet(graphite, new(-5.207f,1.179f,z), new(.174f,2.356f,1.388f), .019f);
            foreach (int side in new[]{-1,1})
            {
                float edge = z + side*.668f;
                Fillet(shadow, new(-5.105f,1.35f,edge), new(.063f,1.24f,.048f), .009f);
                Fillet(iron, new(-5.081f,1.36f,edge), new(.034f,1.19f,.034f), .007f);
                // The brackets are let into the side rails, clear of the screen hinges.
                foreach (float y in new[]{.865f,1.837f})
                {
                    Fillet(graphite, new(-5.058f,y,edge), new(.058f,.091f,.05f), .009f);
                    PanelScrew(-5.029f,y,edge);
                }
            }
            ConsolePlinth(z);
            ConsoleHeader(z);
            DispatchKey();
            Flush(IntakeNode("Заводской шкаф управления", Vector3.zero));
            ConsoleHatch.Build(intake);
        }

        // Slotted service screws in dished washers. Only the heads catch bare-metal light.
        void PanelScrew(float x, float y, float z)
        {
            Vector3 p = new(x,y,z);
            Tube(shadow,p-Vector3.right*.002f,p+Vector3.right*.002f,.014f,16);
            Tube(steel,p+Vector3.right*.001f,p+Vector3.right*.006f,.0115f,16,.008f);
            Box(shadow,p+Vector3.right*.006f,new(.0012f,.0024f,.012f),
                Quaternion.Euler(360*(y+z),0,0));
        }

        void ConsolePlinth(float z)
        {
            // Keep the service door tracks on the original x = -4.898 mounting plane.
            Fillet(shadow, new(-5.074f,.439f,z), new(.309f,.864f,1.332f), .027f);
            Fillet(iron, new(-5.073f,.421f,z), new(.323f,.775f,1.348f), .026f);
            Fillet(shadow, new(-4.917f,.411f,z), new(.023f,.704f,1.221f), .011f);
            Fillet(graphite, new(-4.911f,.411f,z), new(.026f,.688f,1.205f), .012f);
            Fillet(shadow, new(-5.064f,.041f,z), new(.349f,.082f,1.325f), .012f);
            Fillet(graphite, new(-4.894f,.057f,z), new(.036f,.055f,1.32f), .01f);
            // The tray brackets carry the weight into the frame on either side of the slide.
            foreach (int side in new[]{-1,1})
            {
                float post = z + side*.633f;
                Fillet(graphite, new(-4.91f,.473f,post), new(.049f,.823f,.056f), .008f);
                Fillet(iron, new(-4.887f,.817f,post), new(.038f,.202f,.047f), .007f);
                Fillet(iron, new(-4.942f,.909f,post), new(.216f,.044f,.042f), .009f);
                Fillet(iron, new(-4.85f,.86f,post), new(.155f,.03f,.027f), .006f,
                    Quaternion.Euler(0,0,54));
                foreach (float y in new[]{.108f,.512f,.683f}) PanelScrew(-4.885f,y,post);
                PanelScrew(-4.868f,.759f,post);
            }
            // Recessed data plate and breather above the full sweep of the hatch.
            Fillet(shadow, new(-4.893f,.607f,z-.335f), new(.016f,.123f,.434f), .007f);
            Fillet(iron, new(-4.883f,.607f,z-.335f), new(.014f,.113f,.424f), .006f);
            Fillet(graphite, new(-4.876f,.607f,z-.335f), new(.007f,.093f,.398f), .003f);
            Sign("C-07   /   ПРИЁМ", new(-4.871f,.607f,z-.335f), .041f, paper.color);
            foreach (int side in new[]{-1,1}) PanelScrew(-4.873f,.607f,z-.335f+side*.183f);
            for (int i=0; i<3; i++)
                Louvres(-4.898f,.605f,z+.036f+i*.205f,3,.16f);
        }

        void Louvres(float x, float y, float z, int count, float width)
        {
            for (int i=0; i<count; i++)
            {
                float row = y + (i-(count-1)*.5f)*.049f;
                Fillet(shadow, new(x,row,z), new(.01f,.026f,width), .005f);
                Fillet(iron, new(x+.009f,row+.009f,z), new(.035f,.014f,width-.004f),
                    .006f, Quaternion.Euler(0,0,-28));
                // A narrow exposed edge on the return of each pressed slot.
                Box(steel, new(x+.024f,row+.004f,z), new(.004f,.002f,width-.022f));
            }
        }

        void ConsoleHeader(float z)
        {
            Fillet(graphite, new(-5.073f,2.113f,z), new(.316f,.46f,1.33f), .035f);
            Fillet(shadow, new(-4.92f,2.113f,z), new(.03f,.421f,1.288f), .014f);
            Fillet(graphite, new(-4.907f,2.113f,z), new(.032f,.407f,1.273f), .015f);
            Fillet(iron, new(-5.034f,2.344f,z), new(.349f,.044f,1.369f), .014f);
            foreach (int side in new[]{-1,1})
            {
                float edge = z+side*.598f;
                foreach (float y in new[]{1.947f,2.278f}) PanelScrew(-4.891f,y,edge);
                // Compression fittings on the two incoming steel conduits.
                float port = z+side*.419f;
                Tube(shadow,new(-5.18f,2.359f,port),new(-5.18f,2.388f,port),.047f);
                Tube(steel,new(-5.18f,2.386f,port),new(-5.18f,2.413f,port),.039f,8);
                Tube(iron,new(-5.18f,2.407f,port),new(-5.18f,2.492f,port),.027f);
                Tube(iron,new(-5.18f,2.487f,port),new(-5.30f,2.487f,port),.034f);
            }
            Louvres(-4.891f,2.113f,z-.453f,6,.189f);
            Louvres(-4.891f,2.113f,z-.227f,6,.189f);
        }

        void DispatchKey()
        {
            // Independent line controls stay live with terminal power disconnected.
            const float z = -3.065f;
            Fillet(shadow,new(-4.887f,2.113f,z),new(.037f,.303f,.487f),.018f);
            Fillet(iron,new(-4.869f,2.113f,z),new(.039f,.288f,.474f),.018f);
            Fillet(graphite,new(-4.844f,2.113f,z),new(.025f,.261f,.443f),.012f);
            foreach (int side in new[]{-1,1})
                foreach (float y in new[]{2.014f,2.214f}) PanelScrew(-4.832f,y,z+side*.198f);
            Fillet(shadow,new(-4.832f,2.193f,z),new(.011f,.069f,.356f),.005f);
            var label = window.transform.Find("SendRobotLabel");
            var text = label.GetComponentInChildren<UnityEngine.UI.Text>();
            label.localScale = Vector3.one * .00175f;
            text.rectTransform.anchoredPosition = Vector2.zero;
            text.color = new Color32(255,218,161,255);
            label.position = intake.TransformPoint(-4.824f,2.193f,z);

            const float press = 2.075f;
            Fillet(steel,new(-4.831f,press,z),new(.018f,.139f,.37f),.008f);
            Fillet(shadow,new(-4.824f,press,z),new(.027f,.128f,.356f),.012f);
            var button = window.SendButton.transform;
            button.position = intake.TransformPoint(-4.821f,press,z);
            button.localScale = new(.321f,.09f,.064f);
            // Replace the primitive mesh only. The original button owns the hit and HUD target.
            button.GetComponent<Renderer>().enabled = false;
            Fillet(oxide,new(-4.821f,press,z),new(.064f,.09f,.321f),.016f);
            foreach (int side in new[]{-1,1})
            {
                Fillet(iron,new(-4.805f,press+side*.071f,z),new(.074f,.019f,.341f),.008f);
                for (int i=0; i<3; i++)
                    Fillet(oxide,new(-4.789f,press,z+side*(.111f+.012f*i)),new(.006f,.052f,.006f),.002f);
            }
            Fillet(paper,new(-4.789f,press,z), new(.003f,.011f,.116f), .001f);

            const float lampZ = -3.365f;
            const float lampY = 2.091f;
            var light = window.transform.Find("WindowIndicator");
            light.position = intake.TransformPoint(-4.844f,lampY,lampZ);
            light.localScale = Vector3.one * .09f;
            Tube(shadow,new(-4.90f,lampY,lampZ),new(-4.873f,lampY,lampZ),.067f,24);
            Tube(iron,new(-4.876f,lampY,lampZ),new(-4.85f,lampY,lampZ),.063f,24,.058f);
            Tube(steel,new(-4.851f,lampY,lampZ),new(-4.84f,lampY,lampZ),.058f,24,.055f);
            Tube(shadow,new(-4.841f,lampY,lampZ),new(-4.834f,lampY,lampZ),.05f,24);
        }
    }
}
