using UnityEngine;
using UnityEditor;

public sealed partial class CoastalWorkshopBuilder
{
    // Periodic 3D density. The sky integrates this volume in world space with a moving sun.
    Texture3D CloudField()
    {
        const int n=64;
        var volume=new Texture3D(n,n,n,TextureFormat.R8,false)
        {
            wrapMode=TextureWrapMode.Repeat,
            filterMode=FilterMode.Bilinear
        };
        var pixels=new byte[n*n*n];
        var random=new System.Random(580);
        var values=new float[pixels.Length];
        for(int i=0;i<values.Length;i++) values[i]=(float)random.NextDouble();
        float Sample(int x,int y,int z,int cells)
        {
            int mask=cells-1;
            return values[(x&mask)+n*((y&mask)+n*(z&mask))];
        }
        float Smooth(float x) => x*x*(3-2*x);
        for(int k=0;k<pixels.Length;k++)
        {
            float density=0, amplitude=.54f;
            for(int cells=4;cells<=32;cells*=2)
            {
                float scale=(float)cells/n;
                float u=(k%n)*scale,v=(k/n%n)*scale,w=(k/(n*n))*scale;
                int x=(int)u,y=(int)v,z=(int)w;
                float a=Smooth(u-x),b=Smooth(v-y),c=Smooth(w-z);
                float Row(int j,int l)=>Mathf.Lerp(Sample(x,j,l,cells),Sample(x+1,j,l,cells),a);
                density+=amplitude*Mathf.Lerp(Mathf.Lerp(Row(y,z),Row(y+1,z),b),
                    Mathf.Lerp(Row(y,z+1),Row(y+1,z+1),b),c);
                amplitude*=.5f;
            }
            pixels[k]=(byte)Mathf.RoundToInt(Mathf.Clamp01(density)*255);
        }
        volume.SetPixelData(pixels,0);
        volume.Apply(false);
        return Asset(volume,"CloudDensity",".asset");
    }

    void Instrumentation(Transform station)
    {
        // Bench oscilloscope, with an inset graticule and two independent channels.
        var meter=Group("Dual trace scope",station);
        meter.localPosition=new(-.28f,1.135f,-.58f);
        var porcelain=Finish("Parchment","D7C6A0");
        var rubber=Finish("Rubber","192429");
        var phosphor=Finish("Scope glass","234C4C");
        var mint=Finish("Phosphor","94F7C6");
        mint.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;
        mint.EnableKeyword("_EMISSION");
        mint.SetColor("_EmissionColor",new Color(.14f,.81f,.46f));
        Box(meter,"Case",new(0,.29f,0),new(1.02f,.49f,.43f),porcelain);
        Box(meter,"Bezel",new(0,.289f,-.224f),new(.975f,.452f,.036f),steel);
        Box(meter,"CRT seal",new(-.177f,.287f,-.251f),new(.558f,.405f,.037f),rubber);
        Box(meter,"CRT face",new(-.177f,.287f,-.271f),new(.516f,.362f,.015f),phosphor);
        for(int i=0;i<9;i++)
            Box(meter,"Division",new(-.177f+.051f*(i-4),.287f,-.279f),new(.002f,.352f,.001f),enamel);
        for(int i=0;i<7;i++)
            Box(meter,"Division",new(-.177f,.287f+.05f*(i-3),-.280f),new(.505f,.002f,.001f),enamel);
        Vector3 Trace(float u)=>new(-.427f+.50f*u,.287f+.084f*Mathf.Sin(16*u)+.022f*Mathf.Sin(32*u),-.285f);
        var trace=Group("Trace",meter);
        for(int j=0;j<36;j++) Pipe(trace,Trace(j/36f),Trace((j+1)/36f),.007f,mint);
        foreach(float side in new[]{-1f,1f})
        {
            Box(meter,"Foot",new(.38f*side,.024f,0),new(.12f,.048f,.36f),rubber);
            Pipe(meter,new(.411f*side,.533f,0),new(.411f*side,.633f,0),.043f,steel);
            float x=.292f+.084f*side;
            for(int row=0;row<2;row++)
            {
                float y=.432f-row*.142f;
                Pipe(meter,new(x,y,-.235f),new(x,y,-.26f),.129f,porcelain);
                Pipe(meter,new(x,y,-.26f),new(x,y,-.315f),.098f,row==0?enamel:rubber);
                Box(meter,"Pointer",new(x,y+.028f,-.318f),new(.009f,.034f,.009f),porcelain);
            }
            Pipe(meter,new(x,.13f,-.24f),new(x,.13f,-.294f),.059f,side>0?brass:enamel);
            Vector3 Lead(float u)=>new(x+.31f*u+.064f*side*Mathf.Sin(u*Mathf.PI),
                .13f-.106f*Mathf.Sin(u*Mathf.PI)+.23f*u*u,-.294f-.10f*Mathf.Sin(u*Mathf.PI));
            for(int j=0;j<14;j++) Pipe(meter,Lead(j/14f),Lead((j+1)/14f),.014f,side>0?brass:rubber);
            Pipe(meter,Lead(1),new(x+.31f,.36f,0),.027f,steel);
        }
        Pipe(meter,new(-.43f,.635f,0),new(.43f,.635f,0),.052f,rubber);
        for(int j=0;j<7;j++)
            Box(meter,"Vent",new(.512f,.356f-j*.035f,0),new(.004f,.014f,.28f),rubber);

        var motor=Group("Armature test cradle",station);
        motor.localPosition=new(.815f,1.135f,-.59f);
        Box(motor,"Isolation pad",new(0,.04f,0),new(.918f,.078f,.475f),rubber);
        Box(motor,"Bed",new(0,.1f,0),new(.87f,.047f,.441f),enamel);
        Vector3 Axis(float x)=>new(x,.336f,0);
        Pipe(motor,Axis(-.46f),Axis(.46f),.074f,porcelain);
        Pipe(motor,Axis(-.257f),Axis(.257f),.235f,steel);
        for(int j=0;j<12;j++)
        {
            var fin=Group("Copper winding",motor);
            fin.localPosition=Axis(0);
            fin.localRotation=Quaternion.Euler(30*j,0,0);
            Box(fin,"Coil",new(0,.121f,0),new(.438f,.058f,.049f),brass);
        }
        foreach(float side in new[]{-1f,1f})
        {
            float x=side*.33f;
            Box(motor,"Yoke",new(x,.224f,0),new(.08f,.209f,.165f),enamel);
            Pipe(motor,Axis(x-.049f),Axis(x+.049f),.204f,enamel);
            Pipe(motor,Axis(.255f*side),Axis(.213f*side),.32f,steel);
            Pipe(motor,Axis(.38f*side),Axis(.408f*side),.144f,brass);
        }
    }
    void ServiceRiser(Transform works,Transform slope,float x,float side)
    {
        // The cage follows the incline above the change in wall angle.
        var cage=Group("Ladder guard",slope);
        cage.localPosition=new(x-Center+.27f,0,.32f);
        Vector3 Hoop(float angle,float height)=>new(.48f*Mathf.Cos(angle),height,.71f*Mathf.Sin(angle));
        for(int level=0;level<5;level++)
        {
            float y=level*1.1f+.14f;
            for(int j=0;j<10;j++)
                Pipe(cage,Hoop(j*Mathf.PI/10,y),Hoop((j+1)*Mathf.PI/10,y),.042f,paint);
        }
        for(int i=1;i<6;i++) Pipe(cage,Hoop(i*Mathf.PI/6,.14f),Hoop(i*Mathf.PI/6,4.54f),.031f,panel);
        var manifold=Group("Coolant manifold",works);
        manifold.localPosition=new(x-side*1.31f,1.43f,3.8f);
        Box(manifold,"Manifold",Vector3.zero,new(.93f,.53f,.31f),steel);
        for(int i=-1;i<=1;i++)
        {
            float u=i*.292f;
            Pipe(manifold,new(u,0,.14f),new(u,0,.21f),.252f,enamel);
            Pipe(manifold,new(u,0,.21f),new(u,0,.26f),.17f,brass);
            Box(manifold,"Valve key",new(u,0,.27f),new(.04f,.144f,.049f),steel)
                .localRotation=Quaternion.Euler(0,0,i*35);
        }
        // Branch from the wall riser to the neighbouring maintenance platform.
        Vector3 Cable(float u)=>new(x-Center+side*(.8f+u*6.37f),5.12f-1.42f*Mathf.Sin(u*Mathf.PI),.38f);
        for(int j=0;j<16;j++) Pipe(slope,Cable(j/16f),Cable((j+1)/16f),.092f,steel);
        foreach(float u in new[]{0f,1f})
            Box(slope,"Cable gland",Cable(u),new(.42f,.66f,.55f),panel);
    }

    void Legends()
    {
        void Plate(string key,Vector3 position,float yaw)
        {
            var plaque=Group("Switch legend "+key,room);
            plaque.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
            Box(plaque,"Enamel",Vector3.zero,new(.257f,.071f,.021f),steel);
            Label(plaque,key,new(0,0,-.013f),.029f);
        }
        Plate("general",new(EntryX-.94f,1.485f,Back+.012f),180);
        Plate("parts",new(EntryX-1.38f,1.485f,Back+.012f),180);
        Plate("bench",new(-1.07f,1.485f,Back+.012f),180);
        Plate("vent",new(-.59f,1.485f,Back+.012f),180);
        Plate("counter",new(West+.012f,1.485f,BayZ+1.28f),-90);
        Plate("curtain",new(East-.012f,1.485f,2.39f),90);
        Plate("meter",new(East-.012f,1.485f,-1.19f),90);
    }
}
