using UnityEngine;

namespace BORis
{
    internal sealed partial class CoastArchitecture
    {
        const float FeedPitch=.27f;
        static readonly Vector3 Station=new(-.14f,0,.226f);
        static readonly int AssemblyLight=Shader.PropertyToID("_BorisAssembly");
        CoastalWeather assemblyClock;
        Transform assemblyLift, pallet, holdDown, driver;
        public float AssemblyDrive {get;private set;}
        public int AssemblyStep {get;private set;}

        void BuildAssembly(Vector3 p)
        {
            assemblyClock=GetComponent<CoastalWeather>();
            // The lift rides on the two guides in Cabinet. Only the pallet
            // indexes across it. Everything clears the apron at local Z .34.
            Box(iron,new(0,-.484f,.191f),new(1.052f,.044f,.263f),.008f);
            for(int s=-1;s<=1;s+=2)
            {
                Box(steel,new(.524f*s,-.485f,.201f),new(.027f,.09f,.087f),.005f);
                Tube(zinc,new(-.51f,-.457f,.19f+s*.069f),new(.51f,-.457f,.19f+s*.069f),.011f);
            }
            assemblyLift=Finish("C-06 • заготовки",coast);
            Box(steel,new(0,-.438f,.19f),new(.515f,.03f,.263f),.006f);
            for(int s=-1;s<=1;s+=2)
            {
                var q=new Vector3(s*FeedPitch*.5f,0,Station.z);
                Tube(iron,q-.424f*Y,q-.38f*Y,.086f,16,.074f);
                Tube(ochre,q-.415f*Y,q-.404f*Y,.088f,16);
                AssemblyShell(q);
            }
            pallet=Finish("C-06 • кондуктор",assemblyLift);

            var axis=p+Station;
            // Rigid press frame. The narrow crown pads bear on the two
            // flat lands outside the socket before the driver advances.
            Box(iron,axis+.466f*Y,new(.25f,.176f,.158f),.02f);
            Box(steel,axis+.445f*Y+.081f*Z,new(.208f,.091f,.016f),.006f);
            Tube(ochre,axis+.306f*Y,axis+.389f*Y,.055f,18);
            Tube(iron,axis+.295f*Y,axis+.313f*Y,.053f,18);
            for(int s=-1;s<=1;s+=2)
            {
                var guide=axis+.072f*s*X;
                Tube(steel,guide+.28f*Y,guide+.393f*Y,.025f);
                Tube(iron,guide+.273f*Y,guide+.29f*Y,.026f);
                Stud(guide+.446f*Y+.089f*Z,Z,.011f);
                var line=axis+.103f*s*X;
                Tube(black,line+.38f*Y,line+.332f*Y,.006f);
                Bend(black,line+.332f*Y-s*.016f*X,s*.016f*X,-.016f*Y,.006f);
            }
            Finish("C-06 • привод пресса",coast);
            for(int s=-1;s<=1;s+=2)
            {
                var jaw=.072f*s*X;
                Tube(zinc,jaw+.116f*Y,jaw+.306f*Y,.014f);
                Box(ochre,jaw+.109f*Y,new(.039f,.043f,.087f),.007f);
                Box(black,jaw+.084f*Y,new(.028f,.008f,.068f),.002f);
                Stud(jaw+.109f*Y+.0435f*Z,Z,.008f);
            }
            holdDown=Finish("C-06 • прижим",coast);
            Tube(zinc,.191f*Y,.322f*Y,.025f,16);
            Tube(iron,.152f*Y,.204f*Y,.036f,16);
            Tube(zinc,.128f*Y,.153f*Y,.019f,12,.032f);
            Tube(iron,.096f*Y,.132f*Y,.012f,6);
            Box(ochre,new(0,.178f,.036f),new(.011f,.041f,.004f));
            driver=Finish("C-06 • шпиндель",coast);
            UpdateAssembly();
        }

        void AssemblyShell(Vector3 q)
        {
            // Unpopulated visors and open shoulder bearings. Identical blanks
            // face along the line, rather than tracking the observer.
            Box(ivory,q-.27f*Y,new(.199f,.224f,.154f),.035f);
            Box(iron,q-.344f*Y,new(.194f,.017f,.156f),.004f);
            Box(steel,q-.257f*Y+.077f*Z,new(.141f,.116f,.014f),.005f);
            Box(ivory,q-.257f*Y+.085f*Z,new(.129f,.105f,.013f),.005f);
            for(int i=-1;i<=1;i++)
                Box(iron,q+new Vector3(i*.023f,-.263f,.092f),new(.01f,.044f,.005f),.002f);
            Tube(iron,q-.175f*Y,q-.093f*Y,.052f);
            Tube(zinc,q-.152f*Y,q-.134f*Y,.065f,16);
            Box(ivory,q-.089f*Y,new(.184f,.054f,.13f),.019f);
            Box(black,q-.036f*Y,new(.203f,.074f,.166f),.026f);
            // Dark gasket and side caps separate consecutive castings even
            // in the foreshortened view along the wall from the balcony.
            Box(iron,q+.001f*Y,new(.217f,.022f,.179f),.009f);
            Box(ivory,q+.044f*Y,new(.208f,.072f,.163f),.021f);
            for(int k=-1;k<=1;k++)
                Box(steel,q+new Vector3(.022f*k,.043f,.082f),new(.01f,.027f,.003f));
            Tube(steel,q+.08f*Y,q+.09f*Y,.036f,16);
            Tube(zinc,q+.09f*Y,q+.096f*Y,.021f,6);
            for(int s=-1;s<=1;s+=2)
            {
                var hub=q+X*(s*.091f)-Y*.226f;
                Tube(steel,hub,hub+s*X*.025f,.055f,16);
                Tube(black,hub+s*X*.025f,hub+s*X*.03f,.04f);
                Tube(zinc,hub+s*X*.03f,hub+s*X*.035f,.021f,12);
                Tube(iron,hub+s*X*.035f,hub+s*X*.036f,.013f,6);
                var ear=q+.095f*s*X+.011f*Y;
                Tube(black,ear,ear+.02f*s*X,.048f,16);
                Tube(steel,ear+.019f*s*X,ear+.023f*s*X,.037f,16);
                Tube(ochre,ear+.023f*s*X,ear+.026f*s*X,.024f,16);
                Tube(iron,ear+.026f*s*X,ear+.027f*s*X,.014f,6);
                Stud(q+new Vector3(.048f*s,-.224f,.091f),Z,.006f);
            }
        }

        static float Stroke(float t,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));

        void UpdateAssembly()
        {
            float t=Mathf.Repeat(assemblyClock.MachineryClock-18.5f*115+6,48);
            float height=Stroke(t,0,3.3f)-Stroke(t,16.2f,20);
            assemblyLift.localPosition=InspectionBay-.91f*(1-height)*Y;
            pallet.localPosition=X*(Station.x+FeedPitch*(.5f-Stroke(t,8.75f,10.75f)));
            float u=t>=10.75f?t-7.45f:t;
            float clamp=Stroke(u,3.3f,4.25f)-Stroke(u,8,8.75f);
            float plunge=Stroke(u,4.25f,5.65f)-Stroke(u,7,8);
            var axis=InspectionBay+Station;
            holdDown.localPosition=axis+.096f*(1-clamp)*Y;
            driver.localPosition=axis+.12f*(1-plunge)*Y;
            driver.localRotation=Quaternion.Euler(0,720*Stroke(u,5.65f,7),0);
            float work=Stroke(u,5.65f,5.88f)-Stroke(u,6.68f,7);
            Vector3 tip=coast.TransformPoint(axis+.096f*Y);
            Shader.SetGlobalVector(AssemblyLight,new Vector4(tip.x,tip.y,tip.z,work));

            // Normalised derivative of the same smooth stroke for motor audio.
            void Phase(int step,float time,float start,float end)
            {
                AssemblyStep=step;
                float x=Mathf.InverseLerp(start,end,time);
                AssemblyDrive=4*x*(1-x);
            }
            if(t>=20) Phase(0,t,20,20);
            else if(t>=16.2f) Phase(6,t,16.2f,20);
            else if(t<3.3f) Phase(1,t,0,3.3f);
            else if(t>=8.75f && t<10.75f) Phase(1,t,8.75f,10.75f);
            else if(u<4.25f) Phase(2,u,3.3f,4.25f);
            else if(u<5.65f) Phase(3,u,4.25f,5.65f);
            else if(u<7) Phase(4,u,5.65f,7);
            else if(u<8) Phase(3,u,7,8);
            else Phase(5,u,8,8.75f);
        }

        void OnDisable()=>Shader.SetGlobalVector(AssemblyLight,Vector4.zero);
    }
}
