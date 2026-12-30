using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace BORis
{
    // One metre per texel in the plane normal to the sun. The centre of the
    // cookie stays on the windows as the sun moves. A small strip through it
    // also drives the bounce at reception, over the bench and at calibration.
    internal sealed class CoastShade
    {
        const int Span=64;
        static readonly Vector3 Centre=new(1.1f,1.9f,3);
        readonly Light sun;
        readonly UniversalAdditionalLightData data;
        readonly Vector2 size, offset;
        readonly Texture original;
        readonly Material tracer;
        readonly RenderTexture penumbra;
        readonly RenderTexture lunar;
        static readonly int Transmission=Shader.PropertyToID("_BorisLunarTransmission");
        readonly System.Action<AsyncGPUReadbackRequest> receive;
        bool pending;
        float next;
        Vector3 target;
        Vector3 sample;
        Vector3 sampledDirection;

        internal CoastShade(Light source,Texture volume)
        {
            sun=source;
            data=source.GetUniversalAdditionalLightData();
            size=data.lightCookieSize;
            offset=data.lightCookieOffset;
            original=sun.cookie;
            var shader=Resources.Load<Shader>("CoastShade");
            if(!volume || !shader || !shader.isSupported ||
               !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8)) return;
            tracer=new Material(shader);
            tracer.SetTexture("_CloudVolume",volume);
            tracer.SetVector("_Center",Centre);
            penumbra=new RenderTexture(Span,Span,0,RenderTextureFormat.R8,RenderTextureReadWrite.Linear)
                {name="C-07 • тень облаков",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            lunar=new RenderTexture(2,2,0,RenderTextureFormat.R8,RenderTextureReadWrite.Linear)
                {name="C-07 • лунный свет",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            receive=ReadStrip;
        }

        // Four samples across the lunar disc, averaged on the GPU. No extra
        // volume traversal per water pixel and no readback delay at moonset.
        internal void UpdateMoon(CoastSky sky,float storm)
        {
            if(!tracer || sky.Night<=0 || sky.Moon.y<=0 || storm>=1)
            {
                Shader.SetGlobalTexture(Transmission,Texture2D.whiteTexture);
                return;
            }
            var previous=RenderTexture.active;
            tracer.SetFloat("_Lunar",1);
            Graphics.Blit(null,lunar,tracer,0);
            tracer.SetFloat("_Lunar",0);
            RenderTexture.active=previous;
            Shader.SetGlobalTexture(Transmission,lunar);
        }

        internal Vector3 Update(Vector3 direction,float storm,float fog)
        {
            // Match the fade of the cloud bank into the marine haze. A uniform
            // sky in rain or fog already has its own diffuse illumination.
            float strength=.89f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.046f,.164f,direction.y))
                *(1-fog)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,.35f,storm)));
            if(!tracer || strength<.001f)
            {
                Clear();
                return Vector3.zero;
            }

            var tr=sun.transform;
            data.lightCookieSize=new Vector2(Span,Span);
            data.lightCookieOffset=tr.InverseTransformPoint(Centre);
            tracer.SetVector("_Across",Span*tr.right);
            tracer.SetVector("_Up",Span*tr.up);
            tracer.SetFloat("_Strength",strength);
            var raw=RenderTexture.GetTemporary(new RenderTextureDescriptor(Span,Span,RenderTextureFormat.R8,0)
                {useMipMap=true,mipCount=2,autoGenerateMips=true,sRGB=false,msaaSamples=1});
            raw.filterMode=FilterMode.Bilinear;
            var previous=RenderTexture.active;
            Graphics.Blit(null,raw,tracer,0);
            Graphics.Blit(raw,penumbra,tracer,1);
            RenderTexture.active=previous;
            RenderTexture.ReleaseTemporary(raw);
            sun.cookie=penumbra;

            // Never stall the render thread for the secondary lights. At low
            // frame rates allow just one outstanding request, also during F7.
            if(!pending && SystemInfo.supportsAsyncGPUReadback && Time.time>=next)
            {
                pending=true;
                next=Time.time+.05f;
                sampledDirection=direction;
                AsyncGPUReadback.Request(penumbra,0,Span/2-6,12,Span/2-2,4,0,1,receive);
            }
            sample=Vector3.Lerp(sample,target,1-Mathf.Exp(-4.2f*Time.deltaTime));
            return sample;
        }

        void ReadStrip(AsyncGPUReadbackRequest request)
        {
            pending=false;
            if(request.hasError || !sun || !penumbra || sun.cookie!=penumbra ||
               Vector3.Dot(-sun.transform.forward,sampledDirection)<.999f) return;
            var strip=request.GetData<byte>();
            Vector3 sum=default;
            for(int row=0;row<4;row++)
            for(int i=row*12;i<row*12+4;i++)
                sum+=new Vector3(strip[i],strip[i+4],strip[i+8]);
            // For sunlight entering from the sea, light-space right faces
            // reception. Reverse at the eastern side of the sky.
            if(sun.transform.right.x<0) (sum.x,sum.z)=(sum.z,sum.x);
            target=Vector3.one-sum/(16*255f);
        }

        internal void Clear()
        {
            target=sample=Vector3.zero;
            if(!sun || !penumbra || sun.cookie!=penumbra) return;
            sun.cookie=original;
            data.lightCookieSize=size;
            data.lightCookieOffset=offset;
        }

        internal void Dispose()
        {
            Clear();
            if(tracer) Object.Destroy(tracer);
            if(penumbra) Object.Destroy(penumbra);
            if(lunar) Object.Destroy(lunar);
        }
    }
}
