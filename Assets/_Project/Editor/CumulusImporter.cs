using System;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace BORis.SkyImport
{
    // Bake the large billows at import time. The shader erodes this distance
    // field in motion with the same fine turbulence as the overhead clouds.
    [ScriptedImporter(2,"cumulus")]
    public sealed class CumulusImporter : ScriptedImporter
    {
        const int Side=384, Height=40, Metres=6, Reach=174;
        static int Wrap(int v) => (v%Side+Side)%Side;

        public override void OnImportAsset(AssetImportContext context)
        {
            var data=new byte[Side*Height*Side];
            foreach(string line in File.ReadLines(context.assetPath))
            {
                string row=line.Split('#')[0].Trim();
                if(row.Length==0) continue;
                var v=Array.ConvertAll(row.Split(' ',StringSplitOptions.RemoveEmptyEntries),int.Parse);
                if(v.Length!=5) throw new InvalidDataException("Expected x z width rise seed in "+line);
                Bank(data,v[0],v[1],v[2],v[3],v[4]);
            }
            var field=new Texture3D(Side,Height,Side,TextureFormat.R8,false) {
                name="C-07 • maritime cumulus", filterMode=FilterMode.Bilinear,
                wrapMode=TextureWrapMode.Repeat, wrapModeV=TextureWrapMode.Clamp
            };
            field.SetPixelData(data,0);
            field.Apply(false,true);
            context.AddObjectToAsset("Cumulus",field);
            context.SetMainObject(field);
        }

        static void Bank(byte[] data,float x,float z,float width,float rise,int seed)
        {
            var rng=new System.Random(seed);
            float Unit() => (float)rng.NextDouble();
            float skew=.62f*(Unit()-.5f);
            float peak=.62f*(Unit()-.5f);
            // A single growing head with a lower trailing shoulder. Tops
            // lean downwind, while the shared lifting level stays level.
            float lean=.09f+.18f*Mathf.Abs(skew);
            int count=Mathf.Clamp(Mathf.RoundToInt(width/57),3,9);
            for(int i=0;i<count;i++)
            {
                float t=(i+.25f+.5f*Unit())/count-.5f;
                float cx=x+width*t, cz=z+width*(skew*t+.18f*(Unit()-.5f));
                float flank=t-peak;
                float h=rise*(.28f+.72f*Mathf.Exp(-(flank<0?21:9)*flank*flank))*(.72f+.36f*Unit());
                float r=width/count*(.76f+.51f*Unit());
                // Broad, joined bases; the smaller thermals rise through them.
                Billow(data,cx,16,cz,r,h*.47f,r*.91f);
                float head=cx-lean*h;
                Billow(data,head,h*.47f,cz,.77f*r,h*.53f,.76f*r);
                for(int k=0;k<9;k++)
                {
                    float phi=Unit()*Mathf.PI*2, level=Unit();
                    float bud=Mathf.Min(h,r)*(.19f+.26f*Unit());
                    float spread=r*(.9f-.65f*level*level);
                    Billow(data,Mathf.Lerp(cx,head,level)+spread*Mathf.Sin(phi),h*(.19f+.65f*level),
                        cz+spread*Mathf.Cos(phi),bud,bud*(.79f+.54f*Unit()),bud);
                }
            }
        }

        // Store metres to the nearest lobe, positive outside. Stamp periodic
        // copies across X/Z seams, including empty space used for ray skipping.
        static void Billow(byte[] data,float x,float y,float z,float rx,float ry,float rz)
        {
            float radius=Mathf.Max(rx,Mathf.Max(ry,rz));
            int x0=Mathf.FloorToInt((x-radius-Reach)/Metres), x1=Mathf.CeilToInt((x+radius+Reach)/Metres);
            int z0=Mathf.FloorToInt((z-radius-Reach)/Metres), z1=Mathf.CeilToInt((z+radius+Reach)/Metres);
            for(int k=z0;k<=z1;k++)
            {
                float dz=(k+.5f)*Metres-z;
                int slice=Wrap(k)*Side*Height;
                for(int j=0;j<Height;j++)
                {
                    float dy=(j+.5f)*Metres-y;
                    float yz=dy*dy+dz*dz, scaled=dy*dy/(ry*ry)+dz*dz/(rz*rz);
                    for(int i=x0;i<=x1;i++)
                    {
                        float dx=(i+.5f)*Metres-x;
                        float dist=Mathf.Sqrt(dx*dx+yz);
                        int index=slice+j*Side+Wrap(i);
                        if(dist-radius>=Reach-data[index]) continue;
                        float extent=dist/Mathf.Sqrt(Mathf.Max(.00001f,scaled+dx*dx/(rx*rx)));
                        int value=Mathf.RoundToInt(Reach+extent-dist);
                        if(value>data[index]) data[index]=(byte)Mathf.Min(255,value);
                    }
                }
            }
        }
    }
}
