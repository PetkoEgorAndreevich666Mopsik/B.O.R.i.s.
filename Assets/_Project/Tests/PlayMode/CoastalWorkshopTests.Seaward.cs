#if UNITY_EDITOR
using System.Collections;
using System.IO;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public sealed partial class CoastalWorkshopTests
{
    [UnityTest]
    public IEnumerator ExteriorTracksTheVisibleOpeningWithoutStoppingWeather()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        weather.SendMessage("Restore",new CoastalWeather.State{started=true,hour=14,storm=1,front=4,wet=1});
        yield return null;
        var rain=GameObject.Find("C-07 • rain and runoff").GetComponent<MeshRenderer>();
        var sea=GameObject.Find("Tidal shelf").GetComponent<MeshRenderer>();
        var spray=GameObject.Find("Wind over the crests").GetComponent<MeshRenderer>();
        var target=RenderTexture.GetTemporary(384,216,24);
        void Check(float z,float yaw,bool hidden)
        {
            var previous=view.targetTexture;
            var active=RenderTexture.active;
            var tr=view.transform;
            var pose=new Pose(tr.position,tr.rotation);
            try
            {
                tr.SetPositionAndRotation(new(1.1f,1.65f,z),Quaternion.Euler(0,yaw,0));
                view.targetTexture=target;
                view.Render();
                foreach(var r in new[]{rain,sea,spray})
                {
                    Assert.That(r.enabled,Is.True,r.name);
                    Assert.That(r.forceRenderingOff,Is.EqualTo(hidden),r.name);
                }
                Assert.That(Shader.GetGlobalVector("_BorisRain").x,Is.GreaterThan(.8f));
            }
            finally
            {
                view.targetTexture=previous;
                RenderTexture.active=active;
                tr.SetPositionAndRotation(pose.position,pose.rotation);
            }
        }
        try
        {
            Assert.That(session.Opening.CurtainProgress,Is.Zero);
            Check(-3,0,true);
            Check(5.8f,0,false);
            Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
            yield return new WaitForSeconds(1.2f);
            Check(-3,0,false);
            Check(-3,180,true);
            Check(-3,72,false);
            Check(-3,0,false);
        }
        finally { RenderTexture.ReleaseTemporary(target); }
    }

    [Test]
    public void StormCrestsLeaveTerraceDry()
    {
        if(!SystemInfo.supportsComputeShaders) Assert.Ignore("This GPU cannot sample the wave field.");
        var gauge=UnityEditor.AssetDatabase.LoadAssetAtPath<ComputeShader>(
            "Assets/_Project/Tests/PlayMode/TerraceGauge.compute");
        Assert.IsNotNull(gauge);
        int kernel=gauge.FindKernel("Measure");
        const int moments=4096;
        var heights=new Vector4[moments];
        using(var samples=new ComputeBuffer(moments,4*sizeof(float)))
        {
            gauge.SetBuffer(kernel,"Heights",samples);
            gauge.Dispatch(kernel,moments/64,1,1);
            samples.GetData(heights);
        }
        float lip=float.NegativeInfinity, offshore=float.NegativeInfinity;
        float crest=float.NegativeInfinity, trough=float.PositiveInfinity;
        foreach(var h in heights)
        {
            lip=Mathf.Max(lip,h.x);
            offshore=Mathf.Max(offshore,h.y);
            crest=Mathf.Max(crest,h.z);
            trough=Mathf.Min(trough,h.w);
        }
        // Pessimistic upper bound: all three tidal terms and surge at once.
        const float highest=TideCoast.MaximumSeaLevel;
        Debug.Log($"C-07 storm. At rail {highest+lip:F3} m, channel {highest+offshore:F3} m, bay {highest+crest:F3} m, trough {highest+trough:F3} m.");
        Assert.That(highest+lip,Is.LessThan(-.53f),"clearance below walking surface");
        Assert.That(lip,Is.GreaterThan(.12f),"moving water beneath the grating");
        Assert.That(highest+Mathf.Max(crest,offshore),Is.LessThan(-.08f),"no wave above the floor across the bay");
        Assert.That(offshore,Is.GreaterThan(.5f),"retain swell in the channel");
        Assert.That(trough,Is.InRange(-.64f,-.5f),"the storm must also have moving troughs");
    }

    [UnityTest]
    public IEnumerator TerraceKeepsPerchAndDriesAfterRain()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
        yield return new WaitForSeconds(1.2f);
        Assert.IsTrue(session.Opening.HasStartedShift,"the weather clock runs only during a shift");
        var landing=GameObject.Find("C-07 • тросы, натяжители и водосток");
        Assert.IsNotNull(landing);
        // Decorative detail must never create a new step or block the sliding door.
        Assert.IsEmpty(landing.GetComponentsInChildren<Collider>(true));
        Material deck=null;
        Bounds handrail=default;
        foreach(var r in landing.GetComponentsInChildren<MeshRenderer>())
        {
            var material=r.sharedMaterial;
            Assert.IsTrue(material.shader.isSupported,material.name);
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(material.shader),material.name);
            if(material.GetFloat("_Kind")==5) handrail=r.bounds;
            if(material.GetFloat("_Kind")!=1) continue;
            deck=material;
            Assert.That(r.bounds.max.y,Is.EqualTo(0).Within(.001f));
            Assert.That(r.bounds.size.x,Is.EqualTo(10).Within(.02f));
            Assert.That(r.bounds.max.z,Is.EqualTo(6.32f).Within(.01f),"clear of the drain");
        }
        Assert.IsNotNull(deck);
        Assert.That(handrail.max.y,Is.EqualTo(1.05f).Within(.003f),"bare perch and elbow welds");
        Assert.That(handrail.max.z,Is.EqualTo(6.606f).Within(.003f));
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var state=weather.Current;
        state.started=true;
        state.front=0;
        state.hour=13;
        state.storm=state.snow=state.fog=0;
        state.wet=.86f;
        state.works=new CoastalWeather.Works{bench=true,oakRail=true};
        weather.SendMessage("Restore",state);
        yield return null; yield return null;
        Assert.That(deck.GetVector("_Fittings"),Is.EqualTo(new Vector4(1,0,0,1)));
        var grip=GameObject.Find("Деревянная накладка");
        var cap=System.Array.Find(grip.GetComponentsInChildren<MeshRenderer>(),r=>r.sharedMaterial.name=="Waxed oak");
        Assert.IsNotNull(cap);
        Assert.That(cap.sharedMaterial.GetFloat("_Smoothness"),Is.GreaterThan(.7f),"damp oak");
        Assert.That(cap.bounds.max.y,Is.EqualTo(1.08f).Within(.001f));
        float film=Shader.GetGlobalVector("_BorisAir").x;
        Assert.That(film,Is.InRange(.83f,.86f),"the wet film survives a clear-sky reload");
        yield return new WaitForSeconds(.35f);
        Assert.That(Shader.GetGlobalVector("_BorisAir").x,Is.LessThan(film).And.GreaterThan(.81f));
        weather.SetWorks(default);
        Assert.That(deck.GetVector("_Fittings"),Is.EqualTo(Vector4.zero));
        Assert.IsFalse(grip.activeSelf);
    }

    [UnityTest]
    public IEnumerator NightShoalKeepsFiniteHighlightsWithMSAA()
    {
        if(!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf))
            Assert.Ignore("An HDR colour target is required.");
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
        yield return new WaitForSeconds(1.2f);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        weather.SendMessage("Restore",new CoastalWeather.State{started=true,hour=23});
        yield return null;
        var shoal=GameObject.Find("Tidal pool shoal");
        Assert.That(shoal.transform.childCount,Is.Positive);

        // A single invalid specular sample on a flank spreads through the
        // refracted opaque copy and bloom. Read linear HDR before either
        // tonemapping or PNG encoding can hide an infinity.
        var cameraData=view.GetComponent("UniversalAdditionalCameraData");
        var post=cameraData.GetType().GetProperty("renderPostProcessing");
        bool savedPost=(bool)post.GetValue(cameraData),aa=view.allowMSAA;
        var saved=view.targetTexture;
        var active=RenderTexture.active;
        float fov=view.fieldOfView;
        // Include the shell colonies on both lips as well as the shoal.
        var cutout=new Texture2D(640,256,TextureFormat.RGBAFloat,false,true);
        try
        {
            view.allowMSAA=true;
            post.SetValue(cameraData,false);
            foreach(int samples in new[]{1,2,4})
            {
                var target=RenderTexture.GetTemporary(1024,512,24,RenderTextureFormat.ARGBHalf,
                    RenderTextureReadWrite.Linear,samples);
                try
                {
                    for(int step=0;step<5;step++)
                    {
                        yield return new WaitForSeconds(.11f);
                        var eye=view.transform;
                        var pose=new Pose(eye.position,eye.rotation);
                        try
                        {
                            float t=step*.25f;
                            eye.SetPositionAndRotation(new(1.1f,1.65f,6.03f+.12f*t),
                                Quaternion.Euler(37+4*t,1-t,0));
                            view.fieldOfView=46;
                            view.targetTexture=target;
                            view.Render();
                            RenderTexture.active=target;
                            cutout.ReadPixels(new(192,128,cutout.width,cutout.height),0,0,false);
                        }
                        finally
                        {
                            RenderTexture.active=active;
                            view.targetTexture=saved;
                            view.fieldOfView=fov;
                            eye.SetPositionAndRotation(pose.position,pose.rotation);
                        }
                        var pixels=cutout.GetRawTextureData<Color>();
                        float peak=0;
                        for(int k=0;k<pixels.Length;k++)
                        {
                            Color c=pixels[k];
                            // Also rejects NaN and infinity. No lights in this crop.
                            if(!(c.r+c.g+c.b>=0 && c.maxColorComponent<.35f))
                                Assert.Fail($"Shoal {samples}x frame {step} pixel {k} = {c}");
                            peak=Mathf.Max(peak,c.maxColorComponent);
                        }
                        Assert.That(peak,Is.Positive,"empty capture");
                    }
                }
                finally { RenderTexture.ReleaseTemporary(target); }
            }
        }
        finally
        {
            post.SetValue(cameraData,savedPost);
            view.allowMSAA=aa;
            Object.Destroy(cutout);
        }
    }

    [UnityTest]
    public IEnumerator PoolAnimalsFollowWaterAndHoldOnPause()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        yield return new WaitForSeconds(.4f);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var tide=weather.GetComponent<TideCoast>();
        var fish=GameObject.Find("Tidal pool shoal").transform;
        var crab=GameObject.Find("Shore crab").transform;
        Assert.AreEqual(6,fish.childCount);
        var shared=fish.GetChild(0).GetComponent<MeshFilter>().sharedMesh;
        Assert.That(shared.bounds.size.x,Is.InRange(.14f,.19f));
        var shell=crab.GetComponent<MeshFilter>().sharedMesh;
        Assert.That(shell.subMeshCount,Is.EqualTo(1));
        foreach(var animal in new[]{fish.GetChild(0),crab})
        {
            var shader=animal.GetComponent<MeshRenderer>().sharedMaterial.shader;
            Assert.That(shader.isSupported && !UnityEditor.ShaderUtil.ShaderHasError(shader),Is.True);
        }
        var day=typeof(WorkshopSession).GetProperty("Day");
        float step=Time.captureDeltaTime,scale=Time.timeScale;
        try
        {
            Time.captureDeltaTime=.1f;
            void Set(int date,float hour,int front,float storm)
            {
                day.SetValue(session,date);
                weather.SendMessage("Restore",new CoastalWeather.State{started=true,hour=hour,front=front,storm=storm});
            }
            Set(80,12,0,0);
            Vector3 home=crab.position;
            float path=0,low=0,high=0;
            float closest=float.PositiveInfinity,widest=0;
            for(int i=0;i<340;i++)
            {
                if(i==220) Set(14,14,0,0);
                if(i==294) Set(8,13,4,1);
                var last=crab.position;
                yield return null;
                path=Mathf.Max(path,Vector3.Distance(home,crab.position));
                Assert.That(Vector3.Distance(last,crab.position),Is.LessThan(.013f),"lateral step");
                Assert.That(crab.position.y,Is.InRange(-.985f,-.945f));
                float mean=0;
                for(int k=0;k<fish.childCount;k++)
                {
                    var swimmer=fish.GetChild(k);
                    var p=swimmer.position;
                    mean+=p.y/fish.childCount;
                    Assert.That(swimmer.GetComponent<MeshFilter>().sharedMesh,Is.SameAs(shared));
                    Assert.That(p.y,Is.InRange(-1.29f,Mathf.Max(-1.125f,tide.SeaLevel-.032f)-.06f));
                    Assert.That(p.z,Is.InRange(9f,9.79f));
                    Assert.That(p.x,Is.InRange(-.08f,1.89f));
                    for(int j=0;j<k;j++)
                        Assert.That(Vector3.Distance(p,fish.GetChild(j).position),Is.GreaterThan(.134f));
                }
                if(i<200)
                {
                    float span=Vector3.Distance(fish.GetChild(0).position,fish.GetChild(4).position);
                    closest=Mathf.Min(closest,span);
                    widest=Mathf.Max(widest,span);
                }
                if(i==205) low=mean;
                if(i==286) high=mean;
            }
            Assert.That(widest-closest,Is.GreaterThan(.12f),"vary spacing through turns");
            Assert.That(path,Is.GreaterThan(.15f),"foraging at low tide");
            Assert.That(high-low,Is.GreaterThan(.09f),"leave the deep pocket at high tide");
            var held=fish.GetChild(2).position;
            var ledge=crab.position;
            Time.timeScale=0;
            yield return null;
            yield return null;
            Assert.AreEqual(held,fish.GetChild(2).position);
            Assert.AreEqual(ledge,crab.position);
        }
        finally { Time.captureDeltaTime=step; Time.timeScale=scale; }
    }

    [UnityTest]
    public IEnumerator SeaFogBeadsOnTheGripWithoutStartingRain()
    {
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var field=GameObject.Find("C-07 • rain and runoff").GetComponent<MeshRenderer>();
        var state=weather.Current;
        state.started=true;
        state.hour=9;
        state.front=6;
        state.storm=.31f;
        state.snow=state.wet=0;
        foreach(float f in new[] { 0f,.6f,1f,.46f,0f })
        {
            state.fog=f;
            weather.SendMessage("Restore",state);
            Assert.AreEqual(f>0,field.enabled,"dew on a dry handrail");
            Assert.That(Shader.GetGlobalVector("_BorisCoast").z,Is.EqualTo(f).Within(.001f));
            Assert.That(Shader.GetGlobalVector("_BorisRain").x,Is.Zero,"no rainfall on the terrace");
            Assert.That(Shader.GetGlobalVector("_BorisRain").w,Is.Zero,"no runoff");
            Assert.That(Shader.GetGlobalVector("_BorisSquall").z,Is.Zero,"no offshore rain, including the dry endpoints");
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator FrontSeparatesRainSwellAndDryingAcrossSave()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        yield return new WaitForSeconds(1.2f);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        Vector4 Rain()=>Shader.GetGlobalVector("_BorisRain");
        Vector4 Front()=>Shader.GetGlobalVector("_BorisFront");
        float step=Time.captureDeltaTime, scale=Time.timeScale;
        try
        {
            Time.captureDeltaTime=.2f;
            weather.SendMessage("Restore",new CoastalWeather.State{started=true,hour=14,storm=.2f,front=2});
            Assert.That(weather.Swell,Is.EqualTo(.2f),"legacy save");
            bool offshore=false;
            for(int i=0;i<110;i++)
            {
                float old=weather.Swell;
                yield return null;
                Assert.That(weather.Swell,Is.InRange(old,old+.011f),"continuous build-up");
                Assert.That(Front().x+weather.Storm,Is.EqualTo(weather.Swell).Within(.0001f));
                if(Shader.GetGlobalVector("_BorisSquall").z>.05f && Rain().x==0 && Front().z>.5f)
                {
                    Assert.That(weather.Current.wet,Is.Zero);
                    offshore=true;
                }
            }
            Assert.IsTrue(offshore,"rain beyond the tower while the window is dry");
            Assert.That(Rain().x,Is.GreaterThan(.9f));
            var state=weather.Current;
            state.front=5;
            state.elapsed=0;
            weather.SendMessage("Restore",state);
            for(int i=0;i<92;i++) yield return null;
            Assert.That(Rain().x,Is.Zero);
            Assert.That(Rain().w,Is.GreaterThan(.6f));
            Assert.That(weather.Swell-weather.Storm,Is.GreaterThan(.1f));
            Assert.That(Front().w,Is.GreaterThan(.45f),"a gap under the receding shelf");

            var saved=JsonUtility.ToJson(weather.Current);
            var tail=Front();
            Time.timeScale=0;
            yield return null;
            Assert.AreEqual(saved,JsonUtility.ToJson(weather.Current));
            Time.timeScale=scale;
            weather.SendMessage("Restore",new CoastalWeather.State{started=true,hour=13});
            weather.SendMessage("Restore",JsonUtility.FromJson<CoastalWeather.State>(saved));
            Assert.That(Vector4.Distance(tail,Front()),Is.LessThan(.0001f));
            for(int i=0;i<160;i++) yield return null;
            Assert.That(Front().y+Front().w,Is.Zero,"low cloud clears before the deck dries");
            Assert.That(Rain().w,Is.Positive);
            Assert.That(weather.Swell,Is.EqualTo(.2f).Within(.015f));

            weather.SendMessage("Restore",new CoastalWeather.State{
                started=true,hour=12,storm=.58f,front=5,snow=1,snowpack=.75f});
            for(int i=0;i<96;i++) yield return null;
            Assert.That(weather.Snow,Is.Zero);
            Assert.That(weather.Current.wet,Is.GreaterThan(.4f));
            Assert.That(Front().y+Front().w,Is.Zero,"meltwater cannot create a rain cloud");
        }
        finally { Time.captureDeltaTime=step; Time.timeScale=scale; }
    }

    [UnityTest]
    public IEnumerator RainCrossesBayBeforeReachingGlassAndLeavesRunoff()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
        yield return new WaitForSeconds(1.2f);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var field=GameObject.Find("C-07 • rain and runoff").GetComponent<MeshRenderer>();
        var flakes=GameObject.Find("Rain").GetComponent<ParticleSystem>();
        var drop=GameObject.Find("C-07 • Drip").GetComponent<AudioSource>();
        Assert.IsNotNull(drop.clip);
        Assert.IsTrue(field.sharedMaterial.shader.isSupported);
        Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(field.sharedMaterial.shader));
        var mesh=field.GetComponent<MeshFilter>().sharedMesh;
        Assert.That(mesh.vertexCount,Is.LessThan(65536));
        Vector4 Local()=>Shader.GetGlobalVector("_BorisRain");
        Vector4 Offshore()=>Shader.GetGlobalVector("_BorisSquall");
        void Set(float strength,float water,int front,float snow=0)
        {
            var state=weather.Current;
            state.started=true;
            state.hour=14;
            state.front=front;
            state.storm=strength;
            state.fog=0;
            state.snow=snow;
            state.wet=water;
            weather.SendMessage("Restore",state);
        }
        Set(0,0,0);
        Assert.IsFalse(field.enabled);
        Set(.39f,0,1);
        Assert.That(Offshore().z,Is.Positive);
        Assert.That(Local().x,Is.Zero);
        Set(.86f,.4f,2);
        float ordinary=Local().z;
        Assert.That(Local().x,Is.GreaterThan(.79f));
        Assert.That(Local().y,Is.Zero);
        Set(1,.86f,4);
        Assert.That(field.enabled,Is.True);
        Assert.That(flakes.emission.rateOverTime.constant,Is.Zero,"no duplicate rain");
        Assert.That(Local().z,Is.GreaterThan(ordinary));
        Assert.That(Local().y,Is.GreaterThan(.98f));
        yield return new WaitForSeconds(.35f);
        Assert.That(Local().w,Is.GreaterThan(.86f));
        Set(.2f,.71f,5);
        Assert.That(Local().x,Is.Zero);
        Assert.That(Local().w,Is.InRange(.68f,.71f));
        Assert.IsTrue(field.enabled,"water continues to drip");
        Set(.58f,.35f,7,1);
        Assert.IsFalse(field.enabled,"wet snow uses its own emitter");
        var snowField=GameObject.Find("C-07 • wet snow").GetComponent<MeshRenderer>();
        Assert.IsTrue(snowField.enabled && snowField.sharedMaterial.shader.isSupported);
        Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(snowField.sharedMaterial.shader));
        Assert.That(flakes.emission.rateOverTime.constant,Is.Zero,"no duplicate snow");
        Set(0,0,0);
        Assert.IsFalse(snowField.enabled);
        Assert.IsFalse(field.enabled);
        Assert.That(Shader.GetGlobalVector("_BorisAir").w,Is.Zero);
    }

    [UnityTest]
    public IEnumerator LighthouseRetainsSnowThroughThawAndLightsInTwoStages()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
        yield return new WaitForSeconds(1.2f);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var station=GameObject.Find("Old harbour light").GetComponentInChildren<MeshRenderer>();
        var shaft=GameObject.Find("Fresnel beam").GetComponent<MeshRenderer>();
        var beacon=weather.GetComponent<HarborModels>();
        foreach(var item in new[]{station,shaft})
        {
            Assert.That(item.sharedMaterial.shader.isSupported);
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(item.sharedMaterial.shader));
        }
        Vector4 Optics()=>station.sharedMaterial.GetVector("_Optics");
        Vector4 Winter()=>Shader.GetGlobalVector("_BorisWinter");
        var saved=Time.captureDeltaTime;
        try
        {
            Time.captureDeltaTime=.2f;
            weather.SendMessage("Restore",new CoastalWeather.State{started=true,hour=13,front=7,storm=.58f,snow=1});
            float start=Optics().w;
            for(int i=0;i<16;i++)yield return null;
            Assert.That(Optics().w,Is.GreaterThan(start+.04f),"unlit station receives snow");
            Assert.That(Optics().x+Optics().y+beacon.Beam,Is.Zero);
            var state=weather.Current;
            state.snowpack=.64f;
            state.snow=state.storm=0;
            state.front=0;
            weather.SendMessage("Restore",JsonUtility.FromJson<CoastalWeather.State>(JsonUtility.ToJson(state)));
            Assert.That(Optics().w,Is.EqualTo(.64f).Within(.001f));
            Assert.That(Winter().x,Is.Zero);
            Assert.That(Winter().z,Is.Positive);
            for(int i=0;i<20;i++)yield return null;
            Assert.That(Optics().w,Is.InRange(.35f,.62f),"caps survive the last flakes");
            Assert.That(Optics().w,Is.EqualTo(Winter().y).Within(.001f));
            for(int i=0;i<115;i++)yield return null;
            Assert.That(Winter().y+Winter().z+Optics().w,Is.Zero);
            Assert.That(Shader.GetGlobalVector("_BorisAir").x,Is.Positive,"damp after thaw");
            state=weather.Current;
            state.hour=22;
            state.works.keeper=true;
            weather.SendMessage("Restore",state);
            Assert.That(Optics().x,Is.GreaterThan(.95f));
            Assert.That(Optics().y+beacon.Beam,Is.Zero);
            Assert.IsFalse(shaft.enabled);
            state.works.lantern=true;
            weather.SetWorks(state.works);
            Assert.IsTrue(shaft.enabled);
            float min=1,max=0;
            for(int i=0;i<94;i++)
            {
                yield return null;
                min=Mathf.Min(min,beacon.Beam);
                max=Mathf.Max(max,beacon.Beam);
                Assert.That(Optics().z,Is.EqualTo(Shader.GetGlobalVector("_BorisCoast").y).Within(.001f));
            }
            Assert.That(min,Is.LessThan(.01f));
            Assert.That(max,Is.GreaterThan(.84f));
        }
        finally { Time.captureDeltaTime=saved; }
    }

    [UnityTest]
    public IEnumerator OceanTracksStormAndDeparture()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
        yield return new WaitForSeconds(1.2f);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var tide=weather.GetComponent<TideCoast>();
        var traffic=weather.GetComponent<CoastLife>();
        var surface=GameObject.Find("Tidal shelf").GetComponent<MeshRenderer>().sharedMaterial;
        Assert.IsNotNull(surface.GetTexture("_Breaker"));
        var sky=weather.transform.Find("Ocean frontage/Dusk").GetComponent<MeshRenderer>().sharedMaterial;
        Assert.IsTrue(surface.shader.isSupported);
        Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(surface.shader));
        Assert.IsInstanceOf<Texture3D>(surface.GetTexture("_BorisCumulus"));
        Assert.AreSame(sky.GetTexture("_BorisCumulus"),surface.GetTexture("_BorisCumulus"),
            "Reflections and moving shadows must sample the bank visible through the window");
        Assert.AreEqual(sky.GetVector("_BorisCumulusScale"),surface.GetVector("_BorisCumulusScale"));
        void SetSea(float hour,bool storm)
        {
            var state=weather.Current;
            state.hour=hour;
            state.started=true;
            state.front=storm ? 4 : 0;
            state.storm=storm ? 1 : 0;
            weather.SendMessage("Restore",state);
        }

        // A profile restored during a gale should not send out a new boat.
        SetSea(13,true);
        yield return null; yield return null;
        Assert.IsFalse(traffic.MotorboatPassing);
        var spray=GameObject.Find("Wind over the crests").GetComponent<MeshRenderer>();
        Assert.That(spray.sharedMaterial.shader.isSupported,Is.True);
        Assert.That(spray.sharedMaterial.GetTexture("_Breaker"),Is.SameAs(surface.GetTexture("_Breaker")));
        Assert.That(spray.sharedMaterial.GetFloat("_WaterLevel"),Is.EqualTo(tide.SeaLevel).Within(.001f));

        // Seek to a different instant of the route in settled weather.
        SetSea(13.06f,false);
        yield return null; yield return null;
        Assert.That(spray.gameObject.activeInHierarchy,Is.False);
        Assert.That(traffic.MotorboatPassing,Is.True);
        var trail=GameObject.Find("Launch wake").GetComponent<MeshRenderer>();
        Assert.That(trail.sharedMaterial.shader.isSupported,Is.True);
        Assert.That(trail.GetComponent<MeshFilter>().sharedMesh.vertexCount,Is.GreaterThan(4));
        var start=traffic.MotorboatPosition;
        Assert.That(Mathf.Abs(start.y-tide.SeaLevel),Is.LessThan(1));
        // A front sweeping over a boat already under way must not hide it.
        SetSea(weather.Hour,true);
        yield return null; yield return null;
        Assert.IsTrue(spray.gameObject.activeInHierarchy);
        Assert.IsTrue(traffic.MotorboatPassing);
        Assert.That(traffic.MotorboatPosition.x,Is.GreaterThan(start.x));
        Assert.That(trail.sharedMaterial.GetFloat("_RouteFade"),Is.EqualTo(1).Within(.001f));
        Assert.That(surface.GetFloat("_WaterLevel"),Is.EqualTo(tide.SeaLevel).Within(.001f));
    }

    // Read back the same collision surface used for contact foam. Validate
    // the shipped layout, including every boulder added after the sill.
    [UnityTest]
    public IEnumerator BasinHasAnOpenNotchAndASubmergedShoal()
    {
        if(!SystemInfo.supportsAsyncGPUReadback) Assert.Ignore("Shelf readback unavailable.");
        var surface=GameObject.Find("Tidal shelf").GetComponent<MeshRenderer>().sharedMaterial;
        var shelf=surface.GetTexture("_Shelf");
        var inlet=GameObject.Find("Basalt inlet").GetComponent<MeshFilter>().sharedMesh;
        Assert.That(inlet.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1));
        Assert.That(inlet.bounds.max.y,Is.LessThan(-.1f),"rocks clear of the balcony");
        Assert.That(shelf.width,Is.EqualTo(1024));
        Assert.That(shelf.height,Is.EqualTo(256));
        var read=UnityEngine.Rendering.AsyncGPUReadback.Request(shelf,0);
        while(!read.done) yield return null;
        Assert.IsFalse(read.hasError);
        var map=read.GetData<byte>();
        float Bed(float x,float z) => map[Mathf.FloorToInt((z-3)*16)*1024+Mathf.FloorToInt((x+19)*16)]/85f-3;
        float sill=Bed(2.24f,10.38f), left=Bed(1.44f,10.62f), right=Bed(2.94f,10.38f);
        float shoal=-3;
        for(int i=0;i<=24;i++)
        for(int j=0;j<=9;j++)
            shoal=Mathf.Max(shoal,Bed(.25f+i/16f,9.1f+j/16f));
        Debug.Log($"C-07 bed. Sill {sill:F3}, shoulders {left:F3}, {right:F3}, shoal high point {shoal:F3}.");
        Assert.That(sill,Is.EqualTo(-.948f).Within(.024f));
        Assert.That(Mathf.Min(left,right),Is.GreaterThan(sill+.055f));
        Assert.That(shoal,Is.LessThan(-1.31f),"clearance under the lowest swimming fish");
    }

    [Test]
    public void PulseTravelsFromSillToShoal()
    {
        if(!SystemInfo.supportsComputeShaders) Assert.Ignore("Notch sampling unavailable.");
        var probe=Object.Instantiate(Resources.Load<ComputeShader>("TideNotch"));
        try
        {
            var sample=new Vector2[1];
            int kernel=probe.FindKernel("SampleNotch");
            using var gauge=new ComputeBuffer(1,2*sizeof(float));
            probe.SetBuffer(kernel,"Notch",gauge);
            probe.SetVector("_BorisSky",new Vector4(1,0,0,1));
            probe.SetFloat("_WakeTime",999);
            Vector2 Read(float t,float level)
            {
                probe.SetFloat("_WaterLevel",level);
                probe.SetVector("_NotchClock",new Vector4(0,t,0,0));
                probe.Dispatch(kernel,1,1,1);
                gauge.GetData(sample);
                return sample[0];
            }
            // Same phase as the overtopping crest in the daylight shot.
            const float time=13.4f;
            float delay=.63f*Vector2.Distance(new(2.24f,10.38f),new(1.03f,9.39f));
            Vector2 crest=Read(time,-.975f);
            Assert.That(crest.x,Is.GreaterThan(.5f));
            Assert.That(crest.y,Is.LessThan(.1f));
            Assert.That(Read(time+delay,-.975f).y,Is.EqualTo(crest.x).Within(.002f));
            Assert.That(Read(time,-1.2f).x,Is.Zero,"dry sill");
            Assert.That(Read(time,-.77f).x,Is.Zero,"submerged sill");
        }
        finally { Object.Destroy(probe); }
    }

    [UnityTest]
    public IEnumerator ShoreSoundFollowsTheGapAndStaysOutsideWhenDoorShuts()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        yield return new WaitForSeconds(.6f);
        var door=GameObject.Find("Sliding balcony door").GetComponent<WorkshopDoor>();
        AudioSource Voice(string name)=>GameObject.Find("C-07 • "+name).GetComponent<AudioSource>();
        var surf=Voice("Surf");
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var sound=(Behaviour)weather.GetComponent("CoastSound");
        Assert.IsNotNull(sound);
        foreach(string name in new[]{"Gale","Passing","Grille","Strain","Rain","Valve"})
        {
            var source=Voice(name);
            Assert.That(source.clip,Is.Not.Null,name);
            Assert.That(source.clip.channels,Is.EqualTo(source.loop ? 2 : 1),name);
            Assert.That(source.ignoreListenerPause,Is.EqualTo(source.loop),name);
        }
        Assert.That(Voice("Notch").spatialBlend,Is.GreaterThan(.8f));
        IEnumerator Listen(float x,float z,float yaw=0)
        {
            body.enabled=false;
            body.transform.SetPositionAndRotation(new(x,.04f,z),Quaternion.Euler(0,yaw,0));
            body.enabled=true;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.54f);
        }
        yield return Listen(-2.88f,1.94f);
        float left=surf.volume;
        yield return Listen(4.13f,1.94f);
        Assert.That(surf.volume,Is.EqualTo(left).Within(.004f),"uniform closed glass");
        Assert.That(door.TryToggle(body));
        yield return new WaitForSeconds(1.1f);
        float gap=surf.volume;
        Assert.That(gap,Is.GreaterThan(2*left));
        yield return Listen(-2.88f,1.94f);
        Assert.That(surf.volume,Is.InRange(left*1.05f,gap*.84f));
        Assert.That(surf.panStereo,Is.GreaterThan(.16f),"gap on the right");
        yield return Listen(-2.88f,1.94f,180);
        Assert.That(surf.panStereo,Is.LessThan(-.16f),"turning away swaps ears");
        yield return Listen(4.13f,5.7f);
        float open=surf.volume;
        Assert.That(door.TryToggle(body));
        yield return new WaitForSeconds(1.1f);
        Assert.That(door.OpenFraction,Is.Zero);
        Assert.That(surf.volume,Is.EqualTo(open).Within(.008f));
        Assert.That(surf.panStereo,Is.EqualTo(0).Within(.001f));
        weather.SendMessage("Restore",new CoastalWeather.State{started=true,hour=22,front=4,storm=1});
        yield return new WaitForSeconds(.67f);
        Assert.That(Voice("Gale").volume,Is.Positive);
        sound.enabled=false;
        Assert.That(surf.volume+Voice("Gale").volume,Is.Zero);
        sound.enabled=true;
        yield return new WaitForSeconds(.54f);
        Assert.That(surf.volume,Is.Positive);
        Assert.That(Voice("Gale").volume,Is.Positive);
    }

    [UnityTest]
    public IEnumerator SeawardControlsAndListening()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
        yield return new WaitForSeconds(1.2f);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var fittings=weather.GetComponent<CoastFittings>();
        var surf=GameObject.Find("C-07 • Surf").GetComponent<AudioSource>();
        var clarity=surf.GetComponent<AudioLowPassFilter>();
        foreach(var clip in new[]{"Surf","Machines","Pool","Rain","Vessel","Gull","Thunder","Rattle","Valve"})
            Assert.That(GameObject.Find("C-07 • "+clip).GetComponent<AudioSource>().clip,Is.Not.Null,clip);
        IEnumerator Stand(float x,float z)
        {
            body.enabled=false;
            body.transform.position=new Vector3(x,.04f,z);
            body.enabled=true;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.63f);
        }
        yield return Stand(4.25f,-4.6f);
        float rear=clarity.cutoffFrequency, rearVolume=surf.volume;
        yield return Stand(4.25f,1.94f);
        float glass=clarity.cutoffFrequency, glassVolume=surf.volume;
        Assert.That(glassVolume,Is.GreaterThan(rearVolume));
        Assert.That(glass,Is.GreaterThan(rear));
        Assert.That(GameObject.Find("Sliding balcony door").GetComponent<WorkshopDoor>().TryToggle(body),Is.True);
        yield return new WaitForSeconds(1.1f);
        float open=clarity.cutoffFrequency, openVolume=surf.volume;
        Assert.That(openVolume,Is.GreaterThan(glassVolume));
        Assert.That(open,Is.GreaterThan(glass));
        yield return Stand(-1.9f,5.32f);
        Assert.That(clarity.cutoffFrequency,Is.GreaterThan(open));
        Assert.That(surf.volume,Is.GreaterThan(openVolume));
        Debug.Log(System.FormattableString.Invariant($"C-07 surf. Gain {rearVolume:F4} {glassVolume:F4} {openVolume:F4} {surf.volume:F4} / LP Hz {rear:F0} {glass:F0} {open:F0} {clarity.cutoffFrequency:F0}"));
        body.SendMessage("FaceObject",fittings.Selector.bounds.center);
        yield return null;
        Physics.SyncTransforms();
        var eye=view.transform;
        Assert.That(Physics.Raycast(eye.position,eye.forward,out var hit,2.4f,~(1<<body.gameObject.layer),
            QueryTriggerInteraction.Ignore),Is.True);
        Assert.That(hit.collider,Is.EqualTo(fittings.Selector));
        IEnumerator Click()
        {
            input.Press(Mouse.current.leftButton,queueEventOnly:true);
            yield return null; yield return null;
            input.Release(Mouse.current.leftButton,queueEventOnly:true);
            yield return null; yield return null;
        }
        yield return Click();
        Assert.That(weather.Progress.bench,Is.True,"seat");
        yield return Click();
        Assert.That(weather.Progress.bench,Is.False,"remove seat");
        input.Press(Keyboard.current.digit2Key,queueEventOnly:true);
        yield return null;yield return null;
        input.Release(Keyboard.current.digit2Key,queueEventOnly:true);
        yield return Click();
        Assert.That(weather.Progress.lamp,Is.True);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;yield return null;
        var saved=Object.FindAnyObjectByType<CoastalWeather>().Progress;
        Assert.That(saved.lamp && !saved.bench && !saved.lantern,Is.True);
    }

    IEnumerator OpenLineDay(int day)
    {
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
        var store=new WorkshopProgressStore(WorkshopProgressStore.CoastalPath,2);
        var data=new WorkshopProgress
        {
            version=2, day=day, nextOrder="A-001", hasSolderingStation=true,
            room=new WorkshopOpening.SavedState
            {
                captured=true, mainLight=true, curtainsOpen=true, balconyOpen=true
            },
            coast=new CoastalWeather.State { started=true, hour=8 }
        };
        Assert.That(store.TryReset(data,out var reason),Is.True,reason);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        session=Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.Day,Is.EqualTo(day),session.SaveStatus);
        var player=Object.FindAnyObjectByType<PlayerController>();
        view=player.View;
        body=player.GetComponent<CharacterController>();
        body.enabled=false;
        body.transform.SetPositionAndRotation(new(1.1f,.04f,5.38f),Quaternion.identity);
        body.enabled=true;
    }

    [UnityTest]
    public IEnumerator LaunchUnloadsAndFerryWaitsForTheHarbour()
    {
        yield return OpenLineDay(5);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var life=weather.GetComponent<CoastLife>();
        IEnumerator Seek(float hour,int finished=0,bool light=false)
        {
            weather.SendMessage("Restore",new CoastalWeather.State
            {
                started=true,hour=hour,
                works=new CoastalWeather.Works{keeper=true,lantern=light,pierFinishedDay=finished}
            });
            yield return null;
            yield return null;
        }

        yield return Seek(13+9/115f);
        var launch=GameObject.Find("Utility launch").transform;
        var load=launch.Find("Parts crate");
        Assert.That(life.MotorboatPassing && load.gameObject.activeInHierarchy);
        Assert.That(launch.right.x,Is.GreaterThan(.97f));
        Assert.That(launch.GetComponent<Renderer>().sharedMaterial.GetFloat("_Launch"),Is.EqualTo(1));
        Material Exhaust(string name)
        {
            var paint=GameObject.Find(name).GetComponent<Renderer>().sharedMaterial;
            Assert.That(paint.shader.isSupported);
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(paint.shader));
            return paint;
        }
        var jet=Exhaust("Launch • exhaust");
        var laden=jet.GetVectorArray("_SmokePath");
        Assert.That(Vector3.Distance(laden[0],launch.TransformPoint(new(-.089f,3.392f,.589f))),Is.LessThan(.002f));
        Assert.That(laden[31].x,Is.LessThan(laden[0].x));
        yield return Seek(13+251.5f/115);
        Assert.That(life.MotorboatPassing && !load.gameObject.activeInHierarchy);
        Assert.That(launch.right.x,Is.LessThan(-.97f));
        var empty=jet.GetVectorArray("_SmokePath");
        Assert.That(empty[31].x,Is.GreaterThan(empty[0].x),"no exhaust left on the outbound route");
        Assert.That(empty[0].w,Is.LessThan(laden[0].w));
        var trail=GameObject.Find("Launch wake").GetComponent<Renderer>().sharedMaterial;
        var path=trail.GetVectorArray("_Trail");
        Assert.That(path[^1].x,Is.GreaterThan(path[0].x+15),"wash trails the empty stern");

        const float stop=19+94/115f;
        yield return Seek(stop,1,false);
        Assert.IsFalse(life.FerryPassing,"no lantern");
        yield return Seek(stop,3,true);
        Assert.IsFalse(life.FerryPassing,"pier finished only two days ago");
        Assert.IsNull(GameObject.Find("Island line • exhaust"));
        yield return Seek(19+54/115f,2,true);
        var diesel=Exhaust("Island line • exhaust");
        float underway=diesel.GetVectorArray("_SmokePath")[0].w;
        var wake=GameObject.Find("Fairway wake").GetComponent<Renderer>().sharedMaterial;
        Assert.That(wake.GetFloat("_Churn"),Is.GreaterThan(.05f));
        yield return Seek(stop,2,true);
        Assert.That(life.FerryDocked && life.FerryPassing);
        var ship=GameObject.Find("Last ferry").transform;
        Assert.That(ship.GetComponentsInChildren<MeshFilter>().Length,Is.EqualTo(3));
        var idle=diesel.GetVectorArray("_SmokePath");
        for(int i=0;i<3;i++)
            Assert.That(Vector3.Distance(idle[32*i],ship.TransformPoint(new(-14.12f+1.95f*i,20.9f,0))),Is.LessThan(.004f));
        Assert.That(idle[0].w,Is.LessThan(underway));
        Assert.That(idle[32].w,Is.GreaterThan(idle[0].w),"auxiliary still running");
        var glass=ship.GetComponent<Renderer>().sharedMaterial;
        var phase=glass.GetVector("_Saloon");
        Assert.That(phase.x,Is.EqualTo(94).Within(1));
        var door=ship.TransformPoint(new(9.9f,1.74f,7));
        var pier=GameObject.Find("Passenger pier and factory gate").transform;
        Assert.That(door.x,Is.EqualTo(pier.position.x).Within(.12f),"threshold faces pier");
        Assert.That(door.z,Is.GreaterThan(27),"keep the bow clear of the piles");
        Assert.That(wake.GetFloat("_Churn"),Is.Zero);
        foreach(var section in wake.GetVectorArray("_Trail"))
            Assert.That(new Vector2(section.z,section.w).magnitude,Is.EqualTo(1).Within(.001f),"wash dissipates");
        yield return Seek(19+120/115f,2,true);
        Assert.IsFalse(life.FerryDocked);
        Assert.That(life.FerryPosition.z,Is.GreaterThan(41));
        Assert.That(wake.GetFloat("_Churn"),Is.LessThan(0),"stern first");
        yield return Seek(stop,2,true);
        var restored=glass.GetVector("_Saloon");
        Assert.That(restored.x,Is.EqualTo(phase.x).Within(1));
        Assert.That(restored.y,Is.EqualTo(phase.y),"same passengers after restoring the passage");
        yield return Seek(19+169/115f,2,true);
        Assert.IsNull(GameObject.Find("Island line • exhaust"));
        Assert.IsNull(GameObject.Find("Launch • exhaust"));
        Assert.IsFalse(life.FerryPassing);
        Assert.IsFalse(ship.gameObject.activeInHierarchy);
        Assert.IsNull(GameObject.Find("Fairway wake"));
    }

    [UnityTest]
    public IEnumerator OldPierKeepsItsThresholdAndFollowsTheTide()
    {
        yield return OpenLineDay(5);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var sea=weather.GetComponent<TideCoast>();
        var pier=GameObject.Find("Passenger pier and factory gate");
        var mesh=pier.GetComponent<MeshFilter>().sharedMesh;
        var surface=pier.GetComponent<MeshRenderer>().sharedMaterial;
        Assert.That(mesh.subMeshCount,Is.EqualTo(1));
        Assert.That(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1));
        Assert.That(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color));
        Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(surface.shader));
        var threshold=pier.transform.position.y;
        // The pier extends straight away from the building. Look along the
        // actual mesh, not the original collision shell behind the facade.
        Assert.That(Vector3.Dot(pier.transform.forward,Vector3.forward),Is.GreaterThan(.9999f));
        Assert.That(pier.transform.position.x,Is.EqualTo(37.1f).Within(.001f));
        Assert.That(pier.transform.position.z,Is.EqualTo(3.4f).Within(.001f));
        var lobby=weather.transform.Find("Ocean frontage/Монолит • плиты и рёбра");
        var skin=System.Array.Find(lobby.GetComponentsInChildren<MeshFilter>(),
            f=>f.GetComponent<MeshRenderer>().sharedMaterial.name=="Weathered graphite concrete");
        Assert.IsNotNull(skin);
        var facade=skin.GetComponent<MeshRenderer>().sharedMaterial;
        Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(facade.shader));
        foreach(var map in new[]{"_BaseMap","_BumpMap","_Rough"})
        {
            Assert.IsNotNull(facade.GetTexture(map),map);
            Assert.AreSame(facade.GetTexture(map),surface.GetTexture(map),"Shared pier concrete "+map);
        }
        Assert.AreEqual(facade.GetColor("_BaseColor"),surface.GetColor("_BaseColor"));
        Assert.AreEqual(facade.GetFloat("_Gloss"),surface.GetFloat("_Gloss"));
        using(var data=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh))
        using(var points=new Unity.Collections.NativeArray<Vector3>(mesh.vertexCount,Unity.Collections.Allocator.Temp))
        using(var finish=new Unity.Collections.NativeArray<Vector2>(mesh.vertexCount,Unity.Collections.Allocator.Temp))
        {
            data[0].GetVertices(points);
            data[0].GetUVs(1,finish);
            float roofEnd=float.NegativeInfinity,doorBottom=float.PositiveInfinity;
            float sillFront=float.NegativeInfinity,frameFront=float.NegativeInfinity;
            var doors=new Bounds();
            bool hasLeaf=false;
            bool hasCoping=false,hasBase=false;
            // Heights at the bed, including the rake of the broken timbers.
            float[] pileCentres={21.43f,21.96f,22.81f,23.34f};
            bool[] reachesBed=new bool[pileCentres.Length];
            for(int i=0;i<points.Length;i++)
            {
                var p=points[i];
                int kind=Mathf.RoundToInt(finish[i].x);
                if(kind==3)
                {
                    hasCoping|=p.y>-.02f;
                    hasBase|=p.y<-1;
                }
                if(kind==6) roofEnd=Mathf.Max(roofEnd,p.z);
                // Nearest edges on the far return, in pier space. A ray to
                // the centre misses a protruding counter or blind.
                if(p.x>2.5f && p.z<0 && p.y>.5f)
                {
                    if(p.y<1) sillFront=Mathf.Max(sillFront,p.z);
                    else frameFront=Mathf.Max(frameFront,p.z);
                }
                if(kind==9)
                {
                    doorBottom=Mathf.Min(doorBottom,p.y);
                    if(!hasLeaf) doors=new Bounds(p,Vector3.zero);
                    hasLeaf=true;
                    doors.Encapsulate(p);
                }
                if(kind==2 && p.y < -6.8f && p.z>21)
                    for(int k=0;k<pileCentres.Length;k++)
                        if(Mathf.Abs(p.z-pileCentres[k])<.11f) reachesBed[k]=true;
            }
            Assert.That(roofEnd,Is.InRange(13f,14.35f),"two arches open at sea");
            Assert.IsTrue(hasBase && hasCoping,"Both caisson and coping use concrete finish 3");
            Assert.That(doorBottom,Is.InRange(-.01f,.08f),"no step into the factory");
            Assert.That(doors.size.x,Is.InRange(2.8f,3f),"both door leaves");
            Assert.That(doors.size.z,Is.LessThan(.09f),"door parallel to facade");
            Assert.That(doors.max.z,Is.InRange(-2.35f,-2.2f),"door at back of recess");
            Assert.That(sillFront,Is.GreaterThan(-2.4f),"clerk's counter");
            Assert.That(frameFront,Is.GreaterThan(-2.4f),"clerk's window");
            AssertPierRecess(skin.sharedMesh,pier.transform.position,sillFront,frameFront);
            Assert.That(reachesBed,Is.All.EqualTo(true),"both pairs of detached piles reach the bed");
        }
        float low=float.PositiveInfinity,high=float.NegativeInfinity;
        foreach(float hour in new[]{9f,12f,15f,18f})
        {
            weather.SendMessage("Restore",new CoastalWeather.State{started=true,hour=hour});
            yield return null;
            yield return null;
            Assert.That(surface.GetFloat("_WaterLevel"),Is.EqualTo(sea.SeaLevel).Within(.001f));
            Assert.That(pier.transform.position.y,Is.EqualTo(threshold),"landing is fixed");
            low=Mathf.Min(low,sea.SeaLevel);
            high=Mathf.Max(high,sea.SeaLevel);
        }
        Assert.That(high-low,Is.GreaterThan(.05f));
    }

    static void AssertPierRecess(Mesh wall, Vector3 lip, float sillFront, float frameFront)
    {
        // Probe the visible triangles. The old unbroken slab must block the
        // oblique balcony ray but must not fill the mouth when seen head on.
        using var read=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(wall);
        using var v=new Unity.Collections.NativeArray<Vector3>(wall.vertexCount,Unity.Collections.Allocator.Temp);
        using var ix=new Unity.Collections.NativeArray<int>(read[0].GetSubMesh(0).indexCount,Unity.Collections.Allocator.Temp);
        read[0].GetVertices(v);
        read[0].GetIndices(ix,0);
        bool Blocked(Vector3 from,Vector3 to)
        {
            var ray=new Ray(from,to-from);
            float distance=(to-from).magnitude;
            for(int i=0;i<ix.Length;i+=3)
            {
                Vector3 a=v[ix[i]],b=v[ix[i+1]],c=v[ix[i+2]];
                var plane=new Plane(a,b,c);
                if(!plane.Raycast(ray,out float t)||t>=distance)continue;
                var p=ray.GetPoint(t);
                if(Vector3.Dot(plane.normal,Vector3.Cross(b-a,p-a))>=-.0001f &&
                   Vector3.Dot(plane.normal,Vector3.Cross(c-b,p-b))>=-.0001f &&
                   Vector3.Dot(plane.normal,Vector3.Cross(a-c,p-c))>=-.0001f)return true;
            }
            return false;
        }
        foreach(float x in new[]{-1.4f,0,1.4f})
        {
            var door=lip+new Vector3(x,1.35f,-2.28f);
            var straight=lip+new Vector3(x,1.35f,2);
            Assert.IsFalse(Blocked(straight,door),"clear passage from the pier");
            Assert.IsTrue(Blocked(straight,door-Vector3.forward),"solid back of the lobby");
            Assert.IsTrue(Blocked(new Vector3(4.9f,1.65f,6.13f),door),"no sight of doors from C-07");
        }
        // Test the full width at the outer corner of C-07 as well as the
        // usual viewpoint. The far edge is the last part to disappear.
        foreach(var eye in new[]{new Vector3(4.9f,1.65f,6.13f),new Vector3(6.1f,1.65f,6.72f)})
        {
            Assert.IsTrue(Blocked(eye,lip+new Vector3(2.8f,.97f,sillFront)),"no sight of counter from C-07");
            Assert.IsTrue(Blocked(eye,lip+new Vector3(2.8f,1.67f,frameFront)),"no sight of frame from C-07");
        }
    }

    [UnityTest]
    public IEnumerator SeawardScheduledPass()
    {
        // A fresh second morning, not the player-gated crossing at the end of day 1.
        yield return OpenLineDay(2);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var life=weather.GetComponent<CoastLife>();
        var water=GameObject.Find("Tidal shelf").GetComponent<MeshRenderer>().sharedMaterial;
        float previous=0, oldStep=Time.captureDeltaTime;
        bool arrived=false, centred=false, left=false;
        int entry=0, departure=0;
        string folder=System.Environment.GetEnvironmentVariable("BORIS_SEAWARD_FRAMES");
        bool record=!string.IsNullOrEmpty(folder);
        RenderTexture target=null;
        Texture2D image=null;
        try
        {
            Time.captureDeltaTime=.2f;
            if(record)
            {
                folder=Path.Combine(folder,"passage");
                Directory.CreateDirectory(folder);
                target=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGB32);
                image=new Texture2D(1280,720,TextureFormat.RGB24,false);
            }
            for(int i=0;i<310;i++)
            {
                yield return null;
                float amount=life.FerryVisibility;
                Assert.That(Mathf.Abs(amount-previous),Is.LessThan(.033f),"one frame step");
                float t=(weather.Hour-(8+5/60f))*115;
                if(record)
                {
                    var active=RenderTexture.active;
                    var old=view.targetTexture;
                    try
                    {
                        view.targetTexture=target;
                        view.Render();
                        RenderTexture.active=target;
                        image.ReadPixels(new(0,0,1280,720),0,0,false);
                        File.WriteAllBytes(Path.Combine(folder,i.ToString("000")+".jpg"),image.EncodeToJPG(93));
                    }
                    finally { view.targetTexture=old; RenderTexture.active=active; }
                    Assert.That(water.GetVector("_RouteVisibility").x,Is.EqualTo(amount).Within(.0001f),"reflection");
                }
                if(life.FerryPassing)
                {
                    var ferry=GameObject.Find("Island line");
                    Assert.That(ferry,Is.Not.Null);
                    var hull=ferry.transform.Find("Last ferry");
                    foreach(var part in hull.GetComponentsInChildren<MeshRenderer>())
                        Assert.That(part.sharedMaterial.GetFloat("_RouteFade"),Is.EqualTo(amount).Within(.0001f),"hull");
                    var wash=GameObject.Find("Fairway wake").GetComponent<MeshRenderer>();
                    Assert.That(wash.sharedMaterial.GetFloat("_RouteFade"),Is.EqualTo(amount).Within(.0001f),"wake");
                    if(amount>previous)entry++;
                    if(amount<previous)departure++;
                    arrived=true;
                    if(Mathf.Abs(t-20)<.24f)
                    {
                        Assert.That(amount,Is.EqualTo(1));
                        Assert.That(Mathf.Abs(life.FerryPosition.x),Is.LessThan(6));
                        centred=true;
                    }
                }
                else if(arrived)
                {
                    Assert.That(amount,Is.Zero);
                    left=true;
                    break;
                }
                previous=amount;
            }
            Debug.Log($"Island line. Fade in {entry} frames, fade out {departure}, centre {centred}");
            Assert.That(entry,Is.GreaterThan(50));
            Assert.That(departure,Is.GreaterThan(50));
            Assert.That(centred && left,Is.True);
        }
        finally
        {
            Time.captureDeltaTime=oldStep;
            if(target)RenderTexture.ReleaseTemporary(target);
            if(image)Object.Destroy(image);
        }
    }

    [UnityTest]
    public IEnumerator MonolithUsesTheSkyVolumeAndKeepsTheOpeningClear()
    {
        yield return null;
        var coast=Object.FindAnyObjectByType<CoastalWeather>().transform.Find("Ocean frontage");
        var sky=coast.Find("Dusk").GetComponent<MeshRenderer>().sharedMaterial;
        var field=sky.GetTexture("_CloudVolume");
        Assert.IsInstanceOf<Texture3D>(field);
        var bank=sky.GetTexture("_BorisCumulus") as Texture3D;
        Assert.IsNotNull(bank,"Daylight cumulus field");
        Assert.AreSame(Resources.Load<Texture3D>("CoastPBR/Maritime"),bank);
        Assert.AreEqual(TextureWrapMode.Repeat,bank.wrapModeU);
        Assert.AreEqual(TextureWrapMode.Repeat,bank.wrapModeW);
        Assert.AreEqual(TextureWrapMode.Clamp,bank.wrapModeV);
        var scale=sky.GetVector("_BorisCumulusScale");
        Assert.AreEqual(1f,scale.w);
        Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(sky.shader));
        Assert.That(scale.x*bank.width*6,Is.EqualTo(1).Within(.0001f));
        Assert.That(scale.y*bank.height*6,Is.EqualTo(1).Within(.0001f));
        Assert.That(scale.z*bank.depth*6,Is.EqualTo(1).Within(.0001f));
        var concrete=coast.Find("Монолит • плиты и рёбра");
        Assert.IsNotNull(concrete);
        int structuralSurfaces=0;
        foreach(var part in concrete.GetComponentsInChildren<MeshRenderer>())
        {
            var material=part.sharedMaterial;
            if(!material.HasProperty("_Kind") || material.GetFloat("_Kind")>0)continue;
            Assert.IsTrue(material.shader.isSupported);
            Assert.AreSame(field,material.GetTexture("_CloudVolume"),"sky and upper wall must share clouds");
            Assert.AreSame(bank,material.GetTexture("_BorisCumulus"),"same maritime cloud bank at the crown");
            Assert.AreEqual(scale,material.GetVector("_BorisCumulusScale"));
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(material.shader));
            Assert.That(part.bounds.max.y,Is.GreaterThan(150),"facade must continue into high cloud");
            structuralSurfaces++;
        }
        Assert.That(structuralSurfaces,Is.GreaterThanOrEqualTo(2),"cladding and structural ribs");
        foreach(var label in new[]{"C-06 • доступ в цех","C-08 • пост смены оборудования",
            "C-06 • заменённая плита","C-06 • смотровое окно"})
        {
            var assembly=coast.Find(label);
            Assert.IsNotNull(assembly,label);
            var parts=assembly.GetComponentsInChildren<MeshRenderer>();
            Assert.IsNotEmpty(parts,label);
            foreach(var piece in parts)
            {
                var bounds=piece.bounds;
                Assert.IsTrue(bounds.max.x < -3.9f || bounds.min.x > 6.1f,
                    $"{piece.name} intrudes into the workshop balcony");
            }
        }
    }

    [UnityTest]
    public IEnumerator PassingCloudFiltersSunButLeavesTaskLightAlone()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
        yield return new WaitForSeconds(1.2f);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var state=weather.Current;
        state.hour=17.7f;
        state.front=0;
        state.storm=state.fog=0;
        weather.SendMessage("Restore",state);
        yield return null;
        yield return null;
        var disc=RenderSettings.sun.cookie as RenderTexture;
        Assert.That(disc && disc.IsCreated());
        var tracer=System.Array.Find(Resources.FindObjectsOfTypeAll<Material>(),
            m=>m.shader.name=="Hidden/BORis/Cloud light" && !UnityEditor.EditorUtility.IsPersistent(m));
        Assert.IsNotNull(tracer);
        var volume=tracer.GetTexture("_CloudVolume");
        Assert.AreSame(weather.transform.Find("Ocean frontage/Dusk").GetComponent<MeshRenderer>()
            .sharedMaterial.GetTexture("_CloudVolume"),volume);

        var lamp=GameObject.Find("TaskLight").GetComponent<Light>();
        if(!lamp.isActiveAndEnabled)
            session.Opening.Interact(GameObject.Find("Workbench lamp switch").GetComponent<Collider>());
        yield return new WaitForSeconds(.52f);
        Assert.IsTrue(lamp.isActiveAndEnabled);
        var taskPower=lamp.intensity;
        var bounce=GameObject.Find("C-07 • свет у приёмки").GetComponent<Light>();
        var density=new Texture3D(2,2,2,TextureFormat.RGBA32,false);
        var pixels=new Color[8];
        var step=Time.captureDeltaTime;
        try
        {
            Time.captureDeltaTime=1f/30;
            tracer.SetTexture("_CloudVolume",density);
            // Controlled optical endpoints, independent of the current wind phase.
            IEnumerator Bank(Color colour)
            {
                System.Array.Fill(pixels,colour);
                density.SetPixels(pixels);
                density.Apply();
                for(int i=0;i<36;i++) yield return null;
                Assert.AreEqual(taskPower,lamp.intensity);
                Assert.IsTrue(session.Opening.MainLightOn);
            }
            yield return Bank(Color.black);
            float clear=bounce.color.r;
            Assert.Less(Shader.GetGlobalFloat("_BorisCloudShadow"),.06f);
            yield return Bank(Color.white);
            Assert.Greater(Shader.GetGlobalFloat("_BorisCloudShadow"),.78f);
            Assert.Less(bounce.color.r,clear-.15f);
            yield return Bank(Color.black);
            Assert.Less(Shader.GetGlobalFloat("_BorisCloudShadow"),.06f);
            Assert.Greater(bounce.color.r,clear-.04f);
        }
        finally
        {
            Time.captureDeltaTime=step;
            tracer.SetTexture("_CloudVolume",volume);
            Object.Destroy(density);
        }
    }

    [UnityTest]
    public IEnumerator GlassAndPolishedMetalFollowTheLightCircuits()
    {
        yield return null;
        var probe=GameObject.Find("C-07 • отражения мастерской").GetComponent<ReflectionProbe>();
        Assert.IsTrue(probe.boxProjection);
        var map=probe.customBakedTexture as Cubemap;
        Assert.IsNotNull(map);
        static float Peak(Color[] pixels)
        {
            float peak=0;
            foreach(var c in pixels) peak=Mathf.Max(peak,c.maxColorComponent);
            return peak;
        }
        // The off-axis strips are farther from the probe than the height
        // of the ceiling. The pendant above it starts switched off.
        Assert.AreEqual(0,Peak(map.GetPixels(CubemapFace.PositiveX)));
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var state=weather.Current;
        state.started=true;
        state.hour=22;
        state.front=0;
        state.storm=state.fog=0;
        weather.SendMessage("Restore",state);
        yield return new WaitForSeconds(1.3f);
        Assert.Greater(Peak(map.GetPixels(CubemapFace.PositiveX)),.45f);
        Assert.Greater(Peak(map.GetPixels(CubemapFace.PositiveZ)),.01f);

        var previous=view.targetTexture;
        var active=RenderTexture.active;
        var frame=RenderTexture.GetTemporary(512,256,24);
        var sample=new Texture2D(512,208,TextureFormat.RGBA32,false,true);
        try
        {
            void Look(float z,float yaw)
            {
                view.transform.SetPositionAndRotation(new(.71f,1.65f,z),Quaternion.Euler(0,yaw,0));
                view.targetTexture=frame;
                view.Render();
            }
            Look(1.3f,0);
            Assert.Greater(Shader.GetGlobalVector("_BorisReflectionRect").z,0);
            var glass=Shader.GetGlobalTexture("_BorisReflection") as RenderTexture;
            Assert.IsNotNull(glass);
            RenderTexture.active=glass;
            sample.ReadPixels(new Rect(0,0,512,208),0,0,false);
            Assert.Greater(Peak(sample.GetPixels()),.02f,"Workshop reflection is empty");
            RenderTexture.active=active;
            Look(4,180);
            Assert.Zero(Shader.GetGlobalVector("_BorisReflectionRect").z);
            view.targetTexture=previous;
            session.Opening.Interact(GameObject.Find("Curtain pull").GetComponent<Collider>());
            yield return new WaitForSeconds(1.3f);
            Look(1.3f,0);
            Assert.Zero(Shader.GetGlobalVector("_BorisReflectionRect").z);
        }
        finally
        {
            RenderTexture.active=active;
            view.targetTexture=previous;
            RenderTexture.ReleaseTemporary(frame);
            Object.Destroy(sample);
        }
    }

    [UnityTest]
    public IEnumerator MoonPathSamplesTheBankOnlyWhileTheMoonIsUpAtNight()
    {
        yield return OpenLineDay(237);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        const string path="_BorisLunarTransmission";
        IEnumerator At(float hour)
        {
            var state=weather.Current;
            state.hour=hour;
            weather.SendMessage("Restore",state);
            yield return null;
            yield return null;
        }
        yield return At(6.5f);
        var moon=Shader.GetGlobalVector("_BorisMoon");
        Assert.Greater(moon.w,.99f);
        Assert.That(moon.y,Is.InRange(.12f,.17f));
        Assert.Greater(Shader.GetGlobalVector("_BorisSky").y,.98f);
        var mask=Shader.GetGlobalTexture(path) as RenderTexture;
        if(SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8))
        {
            Assert.IsNotNull(mask);
            Assert.IsTrue(mask.IsCreated());
            Assert.AreEqual(FilterMode.Bilinear,mask.filterMode);
        }
        yield return At(12);
        Assert.Less(Shader.GetGlobalVector("_BorisMoon").y,0);
        Assert.AreEqual(Texture2D.whiteTexture,Shader.GetGlobalTexture(path));
        yield return At(6.75f);
        if(mask) Assert.AreSame(mask,Shader.GetGlobalTexture(path));
        weather.enabled=false;
        Assert.IsNull(Shader.GetGlobalTexture(path));
        weather.enabled=true;
    }

    [UnityTest]
    public IEnumerator WindowLightFollowsTheSkyAndCurtains()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
        yield return new WaitForSeconds(1.25f);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var side=GameObject.Find("C-07 • свет у приёмки").GetComponent<Light>();
        var solar=GameObject.Find("C-07 • свет через переплёт").GetComponent<Light>();
        var sill=GameObject.Find("C-07 • свет у порога").GetComponent<Light>();
        IEnumerator SetSky(float hour,int front=0,float strength=0)
        {
            var state=weather.Current;
            state.hour=hour;
            state.front=front;
            state.storm=strength;
            state.fog=front==6 ? 1 : 0;
            weather.SendMessage("Restore",state);
            yield return null;
            yield return null;
        }
        yield return SetSky(8.2f);
        Assert.IsTrue(side.enabled && sill.enabled);
        Assert.IsFalse(solar.enabled,"Morning sun lies behind the factory");
        Assert.Greater(side.color.b,side.color.r);
        float morning=side.intensity;
        yield return SetSky(13,1,.35f);
        Assert.Less(side.intensity,morning);
        yield return SetSky(18.76f);
        Assert.IsTrue(solar.enabled);
        Assert.Greater(side.color.r,side.color.b);
        yield return SetSky(9,6,.31f);
        Assert.IsFalse(solar.enabled);
        Assert.IsTrue(side.enabled && RenderSettings.fog);
        Assert.AreEqual(FogMode.Linear,RenderSettings.fogMode);
        Assert.Greater(RenderSettings.fogStartDistance,new Vector3(12,4,9.6f).magnitude);
        yield return SetSky(22.15f,4,1);
        Assert.IsFalse(solar.enabled);
        Assert.IsTrue(session.Opening.MainLightOn);
        session.Opening.Interact(GameObject.Find("Curtain pull").GetComponent<Collider>());
        yield return new WaitForSeconds(1.3f);
        yield return SetSky(18.76f);
        Assert.IsFalse(side.enabled || sill.enabled || solar.enabled);
        Assert.AreEqual(0,Shader.GetGlobalVector("_BorisRoom").z);
    }

    [UnityTest]
    public IEnumerator AssemblyAndInspectorFollowTheWorkpiece()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        yield return new WaitForSeconds(1.2f);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var life=weather.GetComponent<CoastLife>();
        var coast=weather.transform.Find("Ocean frontage");
        var lift=coast.Find("C-06 • заготовки");
        var tray=lift.Find("C-06 • кондуктор");
        var tool=coast.Find("C-06 • шпиндель");
        var clamp=coast.Find("C-06 • прижим");
        var robot=coast.Find("Seaward neighbours/C-08 • seam inspector");
        var shoe=robot.Find("Travelling gauge/Contact");
        var lamp=robot.Find("Gimballed work lamp");
        var hoist=GameObject.Find("C-08 • Hoist drive").GetComponent<AudioSource>();
        var press=GameObject.Find("C-06 • Assembly drive").GetComponent<AudioSource>();
        Assert.That(hoist.spatialBlend,Is.EqualTo(1));
        Assert.That(press.clip.samples,Is.GreaterThan(1000));

        IEnumerator Phase(float seconds,bool repaired=true,bool away=false)
        {
            var state=new CoastalWeather.State{started=true,hour=18.5f+(seconds-6)/115,
                works=new CoastalWeather.Works{inspectorReturned=repaired,newCover=repaired,inspectorAway=away}};
            weather.SendMessage("Restore",state);
            yield return null;
            yield return null;
        }
        float step=Time.captureDeltaTime;
        try
        {
            Time.captureDeltaTime=1f/30;
            yield return Phase(1.6f);
            float low=lift.position.y;
            Assert.That(life.InspectorStep,Is.EqualTo(1));
            Assert.That(Vector3.Distance(hoist.transform.position,robot.position),Is.LessThan(.001f));
            yield return Phase(6.2f);
            Assert.That(lift.position.y,Is.GreaterThan(low+.2f));
            float working=tool.position.y, holding=clamp.position.y;
            float first=tray.position.x;
            foreach(float t in new[]{6.2f,13.6f})
            {
                yield return Phase(t);
                var spot=Shader.GetGlobalVector("_BorisAssembly");
                Assert.That(spot.w,Is.GreaterThan(.95f));
                float sign=t<7 ? -1 : 1;
                Vector3 nut=tray.TransformPoint(new Vector3(.135f*sign,.096f,.226f));
                Assert.That(Vector3.Distance(nut,tool.TransformPoint(Vector3.up*.096f)),Is.LessThan(.001f));
                Assert.That(Vector3.Distance(nut,(Vector3)spot),Is.LessThan(.001f));
                Assert.That(clamp.position.y,Is.EqualTo(holding).Within(.001f));
            }
            Assert.That(first-tray.position.x,Is.EqualTo(.27f).Within(.001f));
            yield return Phase(9.6f);
            Assert.That(tool.position.y,Is.GreaterThan(working+.11f));
            Assert.That(clamp.position.y,Is.GreaterThan(holding+.09f));
            Assert.That(Shader.GetGlobalVector("_BorisAssembly").w,Is.Zero);
            Assert.That(life.InspectorStep,Is.EqualTo(3));
            Assert.That(life.ProbeTravel,Is.GreaterThan(.96f));
            var mark=Shader.GetGlobalVector("_BorisProbe");
            Assert.That(mark.w,Is.EqualTo(1));
            Assert.That(mark.y,Is.EqualTo(8.4f).Within(.001f));
            Assert.That(mark.z,Is.EqualTo(3.4f-4*Mathf.Tan(3*Mathf.Deg2Rad)).Within(.001f));
            Assert.That(Vector3.Distance(shoe.TransformPoint(Vector3.back*.19f),(Vector3)mark),Is.LessThan(.001f));
            Assert.That(Vector3.Dot(lamp.forward,((Vector3)mark-lamp.position).normalized),Is.GreaterThan(.999f));
            yield return Phase(9.6f,false);
            Assert.That(life.ProbeTravel,Is.LessThan(.71f));
            Assert.That(robot.Find("Service hatch").gameObject.activeSelf,Is.True);
            yield return Phase(12.6f);
            Assert.That(life.InspectorStep,Is.EqualTo(4));
            Assert.That(Shader.GetGlobalVector("_BorisProbe").w,Is.Zero);
            yield return Phase(15.3f);
            Assert.That(life.HoistDrive,Is.Positive);
            Assert.That(life.ProbeTravel,Is.Zero);
            yield return Phase(25,true,true);
            Assert.That(robot.gameObject.activeSelf,Is.False);
            Assert.That(hoist.volume,Is.Zero);
            Assert.That(Shader.GetGlobalVector("_BorisCarriage").w,Is.Zero);
            Assert.That(lift.position.y,Is.LessThan(low));
            yield return Phase(26);
            var recall=weather.Current;
            recall.storm=1;recall.front=4;
            weather.SendMessage("Restore",recall);
            for(int i=0;i<241;i++)
            {
                yield return null;
                if(life.HoistDrive>0) Assert.That(Shader.GetGlobalVector("_BorisProbe").w,Is.Zero);
                if(life.InspectorStep==0) break;
            }
            Assert.That(life.InspectorPosition.y,Is.EqualTo(42.4f).Within(.005f));
            // Late play holds the sky still. The second spindle must finish.
            weather.SendMessage("Restore",new CoastalWeather.State{started=true,hour=23.98f});
            for(int i=0;i<36;i++) yield return null;
            Assert.That(weather.Hour,Is.EqualTo(23.98f));
            Assert.That(Shader.GetGlobalVector("_BorisAssembly").w,Is.GreaterThan(.45f));
        }
        finally { Time.captureDeltaTime=step; }
    }

    [UnityTest]
    public IEnumerator StormRecallBrakesBeforeReversingAndDocksOnBothLines()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        yield return new WaitForSeconds(1.2f);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var life=weather.GetComponent<CoastLife>();
        var root=weather.transform.Find("Ocean frontage/Seaward neighbours");
        var sled=root.Find("C-08 • seam inspector");
        var hood=root.Find("C-08 • inspector hoist");
        var lines=new System.Collections.Generic.List<Transform>();
        foreach(Transform child in sled) if(child.name=="Suspension line") lines.Add(child);
        Assert.AreEqual(2,lines.Count);
        var step=Time.captureDeltaTime;
        try
        {
            // Contact, full-speed descent, the ordinary return above 5 m/s,
            // and the last metre where there is no room for a cruise phase.
            foreach(float phase in new[]{26f,-3.5f,70f,72.4f})
            {
                const int fps=30;
                Time.captureDeltaTime=1f/fps;
                weather.SendMessage("Restore",new CoastalWeather.State{
                    started=true,hour=18.5f+(phase-6)/115,storm=.77f,front=3});
                yield return null;
                float prev=life.InspectorPosition.y;
                yield return null;
                float y=life.InspectorPosition.y;
                float v=(y-prev)*fps, low=y, maxSpeed=0;
                if(phase<0) Assert.That(v,Is.LessThan(-4));
                if(phase==26) Assert.That(life.ProbeTravel,Is.Positive);
                var gust=weather.Current;
                gust.storm=1;gust.front=4;
                weather.SendMessage("Restore",gust);
                bool rising=false;
                for(int i=0;i<8*fps;i++)
                {
                    yield return null;
                    float h=life.InspectorPosition.y;
                    float velocity=(h-y)*fps;
                    // A drive that teleports to 5 m/s, reverses immediately or
                    // cuts out under the hood will exceed 10 m/s² at 30 Hz.
                    Assert.That(Mathf.Abs(velocity-v)*fps,Is.LessThan(10f),$"phase {phase}, tick {i}");
                    Assert.That(life.HoistDrive*6,Is.EqualTo(Mathf.Abs(velocity)).Within(.18f));
                    if(rising) Assert.That(h,Is.GreaterThanOrEqualTo(y-.0001f));
                    if(velocity>.01f) rising=true;
                    if(life.ProbeTravel>0 || Shader.GetGlobalVector("_BorisProbe").w>0)
                        Assert.That(velocity,Is.EqualTo(0).Within(.001f));
                    var centre=hood.InverseTransformPoint(sled.position);
                    Assert.That(centre.z,Is.InRange(.3799f,.446f));
                    if(h>41.75f) Assert.That(Mathf.Abs(centre.x),Is.LessThan(.045f));
                    for(int k=0;k<2;k++)
                    {
                        Vector3 anchor=hood.TransformPoint(new Vector3(k==0?-.35f:.35f,.86f,.275f));
                        Assert.That(Vector3.Distance(lines[k].TransformPoint(Vector3.up),anchor),Is.LessThan(.001f));
                    }
                    low=Mathf.Min(low,h);
                    maxSpeed=Mathf.Max(velocity,maxSpeed);
                    y=h;v=velocity;
                    if(life.InspectorStep==0) break;
                }
                if(phase<0) Assert.That(low,Is.InRange(23f,24.5f));
                if(phase==26) Assert.That(maxSpeed,Is.EqualTo(5).Within(.04f));
                Assert.That(life.InspectorStep,Is.Zero);
                Assert.That(y,Is.EqualTo(42.4f).Within(.001f));
                Assert.That(Mathf.Abs(v),Is.LessThan(.18f));
                Assert.That(life.HoistDrive,Is.Zero);
                Assert.That(Quaternion.Angle(sled.rotation,hood.rotation),Is.LessThan(.05f));
            }
        }
        finally { Time.captureDeltaTime=step; }
    }

    [UnityTest]
    public IEnumerator ServiceEquipmentClearsTheDecksAndReelsIn()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        yield return new WaitForSeconds(1.2f);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var coast=weather.transform.Find("Ocean frontage");
        var lift=coast.Find("C-06 • заготовки");
        foreach(var piece in lift.GetComponentsInChildren<MeshRenderer>(true))
        {
            // Only Y changes during the stroke. Check both faces of the recess.
            Assert.That(piece.transform.TransformPoint(piece.localBounds.min).z,Is.GreaterThan(3.0745f),piece.name);
            Assert.That(piece.transform.TransformPoint(piece.localBounds.max).z,Is.LessThan(3.382f),piece.name);
        }
        var pier=coast.Find("Passenger pier and factory gate");
        Assert.That(pier.GetComponent<MeshRenderer>().bounds.min.y,Is.LessThan(-5.48f));

        var life=weather.GetComponent<CoastLife>();
        var carriage=coast.Find("Seaward neighbours/C-08 • seam inspector");
        var lines=new System.Collections.Generic.List<Transform>();
        foreach(Transform child in carriage) if(child.name=="Suspension line")lines.Add(child);
        Assert.AreEqual(2,lines.Count);
        // Include the cage, brackets and guardrails, but not the shutter
        // below. Renderers are batched across both floors of the post.
        float rightEdge=float.NegativeInfinity;
        foreach(var part in coast.Find("C-08 • пост смены оборудования").GetComponentsInChildren<MeshFilter>())
        {
            using var data=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(part.sharedMesh);
            using var points=new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount,Unity.Collections.Allocator.Temp);
            data[0].GetVertices(points);
            foreach(var point in points)
            {
                var p=part.transform.TransformPoint(point);
                if(p.y>25 && p.y<30) rightEdge=Mathf.Max(rightEdge,p.x);
            }
        }
        Assert.That(rightEdge,Is.GreaterThan(12f));
        Vector3[] anchors=new Vector3[2];
        // From the lowest joint through the former collision at +27.12 m
        // and back under the weather hood. Drive the real coast clock.
        float[] phases={0,18,36,54,63.28f,65,69};
        float[] heights={8.4f,12.4f,16.4f,20.4f,27.12f,36.7f,42.4f};
        for(int k=0;k<phases.Length;k++)
        {
            var state=weather.Current;
            state.hour=18.5f+phases[k]/115;
            state.started=true;
            state.storm=0;
            state.front=0;
            weather.SendMessage("Restore",state);
            yield return null;
            Assert.That(life.InspectorPosition.y,Is.EqualTo(heights[k]).Within(k==4||k==5 ? 1f : .05f));
            Assert.That(carriage.Find("Travelling gauge").GetComponent<MeshRenderer>().bounds.min.x,
                Is.GreaterThan(rightEdge+.2f),"probe must clear the top landing");
            for(int i=0;i<2;i++)
            {
                var line=lines[i];
                Vector3 end=line.TransformPoint(Vector3.up);
                if(k==0)anchors[i]=end;
                Assert.That(end.y,Is.InRange(43.2f,43.3f));
                Assert.That(Vector3.Distance(anchors[i],end),Is.LessThan(.001f));
            }
        }
        Assert.That(lines[0].localScale.y,Is.LessThan(.4f));
    }

    [UnityTest]
    public IEnumerator OffshoreLightFollowsWeatherClockAndLeavesWorkshopDry()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        yield return new WaitForSeconds(.4f);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var day=typeof(WorkshopSession).GetProperty("Day");
        Vector4 Light() => Shader.GetGlobalVector("_BorisOptics");
        Vector4 Sea() => Shader.GetGlobalVector("_BorisOffshore");
        void Set(int date,float hour,float storm,int front,float bank=0)
        {
            day.SetValue(session,date);
            weather.SendMessage("Restore",new CoastalWeather.State{started=true,hour=hour,storm=storm,
                front=front,fog=front==6?1:0,snow=front==7?1:0,rainBank=bank});
        }

        Set(16,8,.35f,1);
        Assert.That(Light().x,Is.GreaterThan(.7f));
        Assert.That(Light().y,Is.InRange(.5f,Light().x));
        Assert.That(Sea().y,Is.GreaterThan(.7f));
        Assert.That(Shader.GetGlobalVector("_BorisRain").x,Is.Zero);
        var saved=weather.Current;
        var optics=Light();
        var water=Sea();
        Set(16,17,.35f,1,.24f);
        Assert.That(Light().x+Light().y,Is.Zero,"sun in front of the window");
        weather.SendMessage("Restore",saved);
        Assert.That(Light(),Is.EqualTo(optics));
        Assert.That(Sea(),Is.EqualTo(water));
        Set(60,8,.35f,1);
        Assert.That(Light().x,Is.GreaterThan(.3f));
        Assert.That(Light().y,Is.Zero);
        Set(22,16.55f,.2f,5);
        Assert.That(Light().z,Is.GreaterThan(.5f),"sun halo");
        Set(1,5,.2f,5);
        Assert.That(Light().z,Is.LessThan(-.5f),"moon halo");
        Set(5,17.6f,.2f,5,.12f);
        Assert.That(Light().w,Is.GreaterThan(.5f));
        Set(18,22.2697f,.35f,1);
        Assert.That(Sea().z,Is.GreaterThan(.6f));
        Assert.That(Shader.GetGlobalVector("_BorisAir").w,Is.Zero,"distant flash stays offshore");
        var flash=Sea();
        float speed=Time.timeScale;
        try
        {
            Time.timeScale=0;
            yield return null;
            Assert.That(Sea(),Is.EqualTo(flash));
        }
        finally { Time.timeScale=speed; }
        Set(331,23.98f,.35f,1);
        Assert.That(Sea().z,Is.Zero,"no luminous cloud frozen at end of shift");
        Set(98,23.98f,.35f,1);
        yield return new WaitForSeconds(3);
        Assert.That(Sea().z,Is.Zero,"no flash after the clock stops");
        Set(71,23.61f,.35f,1);
        Assert.That(Sea().w,Is.GreaterThan(.5f));
        Set(71,13,.35f,1);
        Assert.That(Sea().w,Is.Zero);
        foreach(int front in new[]{0,6,7,4})
        {
            Set(16,8,front==0?0:front==4?1:.35f,front);
            Assert.That(Light(),Is.EqualTo(Vector4.zero));
            Assert.That(Sea().y+Sea().z+Sea().w,Is.Zero);
        }
    }

    [UnityTest]
    public IEnumerator SeawardWorksAndSky()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
        yield return new WaitForSeconds(1.2f);
        Assert.That(session.Opening.CurtainProgress,Is.EqualTo(1f));
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var water=weather.GetComponent<TideCoast>();
        var harbour=weather.GetComponent<HarborModels>();
        Assert.That(harbour.Beam,Is.Zero);
        foreach(var label in new[]{"Old harbour light","Passenger pier and factory gate","Tidal shelf","Basalt inlet"})
        {
            var root=GameObject.Find(label);
            Assert.That(root,Is.Not.Null,label);
            var mesh=root.GetComponentInChildren<MeshFilter>().sharedMesh;
            Assert.That(mesh.vertexCount,Is.GreaterThan(100),label);
            if(label=="Old harbour light"||label=="Passenger pier and factory gate")
            {
                Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color),label);
                Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0),label);
            }
            Assert.That(root.GetComponentInChildren<MeshRenderer>().sharedMaterial.shader.isSupported,Is.True,label);
        }
        var works=new CoastalWeather.Works();
        for(int stage=0;stage<3;stage++)
        for(int pier=0;pier<3;pier++)
        {
            works.keeper=stage>=1; works.lantern=stage==2;
            works.pierFinishedDay=pier==0?0:pier==1?5:2;
            Assert.That(works.CanDock(5),Is.EqualTo(stage==2&&pier==2));
        }
        var pane=GameObject.Find("Sliding balcony door").GetComponent<BoxCollider>().bounds;
        Vector3 lens=Shader.GetGlobalVector("_BorisTower");
        Assert.That(lens,Is.EqualTo(GameObject.Find("Fresnel beam").transform.position));
        foreach(var eye in new[]{new Vector3(1,1.65f,-3.18f),new Vector3(1.1f,1.65f,-4.16f)})
        {
            var hit=Vector3.Lerp(eye,lens,(pane.center.z-eye.z)/(lens.z-eye.z));
            Assert.That(Mathf.Abs(hit.x-pane.center.x),Is.LessThan(.45f*pane.extents.x),
                "lighthouse must be clear of the rightmost pane's stiles as seen from the workbench");
        }
        var first=water.SeaLevel;
        Vector3 west=Shader.GetGlobalVector("_BorisSun");
        Assert.That(west.z,Is.GreaterThan(.8f));
        string folder=System.Environment.GetEnvironmentVariable("BORIS_SEAWARD_FRAMES");
        void Light(float hour,int front=0,float storm=0,float fog=0,float snow=0)
        {
            weather.SendMessage("Restore",new CoastalWeather.State {started=true,hour=hour,front=front,
                storm=storm,fog=fog,snow=snow,wet=storm,works=weather.Progress});
        }
        Shot("01-window",new(1.1f,1.65f,-4.16f),0,6);
        Shot("02-rail",new(4.56f,1.65f,5.86f),-112,5);
        Shot("03-c06",new(-3.5f,1.65f,6.19f),-108,0);
        Shot("04-c08",new(5.54f,1.65f,6.17f),100,0);
        Shot("05-up",new(1.1f,1.65f,6.1f),180,-63);
        Shot("06-sea",new(.98f,1.65f,6.06f),6,2);
        Light(13.08f);
        yield return null; yield return null;
        Assert.That(Mathf.Abs(water.SeaLevel-first),Is.GreaterThan(.04f));
        Shot("07-inlet",new(1.1f,1.65f,6.15f),0,41);
        Shot("08-noon",new(4.98f,1.65f,6.11f),86,6);
        Light(18.76f);
        yield return null; yield return null;
        Shot("09-gull",new(-.42f,1.65f,4.92f),25,11);
        Light(13,4,1);
        yield return new WaitForSeconds(1.12f);
        Shot("10-storm",new(1.1f,1.65f,5.1f),12,11);
        Shot("11-rain",new(1.1f,1.65f,-2.8f),0,3);
        works.plant=works.lamp=works.oakRail=works.bench=true;
        works.inspectorReturned=works.newCover=true;
        weather.SetWorks(works);
        Light(18.5f);
        yield return null;yield return null;
        Assert.That(GameObject.Find("Скамья мастера"),Is.Not.Null);
        Assert.That(weather.Current.works.newCover,Is.True);
        Shot("12-home",new(.49f,1.65f,5.93f),-113,17);
        Shot("13-inspector",new(5.1f,1.65f,6.15f),105,-31);
        Light(22);
        yield return null;yield return null;
        Shot("14-night",new(1.1f,1.65f,5.52f),10,0);
        Light(8,6,.31f,1);
        yield return null;yield return null;
        Shot("15-fog",new(4.72f,1.65f,6.12f),90,1);
        Light(10,7,.58f,0,1);
        yield return new WaitForSeconds(1.4f);
        Shot("16-snow",new(-2.91f,1.65f,5.82f),-99,3);
        Light(8);
        yield return null;yield return null;
        Shot("17-interior",new(3.89f,1.65f,1.57f),-144,10);
        Shot("18-dial",new(-4.35f,1.64f,1.6f),0,4);
        weather.SetWorks(default);
        yield return null;
        Assert.That(GameObject.Find("Скамья мастера"),Is.Null);

        // Optional same-lens light studies. No clock changes on a normal test run.
        if(!string.IsNullOrEmpty(folder))
        {
            foreach (var pose in new[] { ("19-predawn",6.1f),("20-morning",8.2f),("21-noon",13f),
                ("22-sunset",18.88f),("23-dusk",19.72f),("24-night",23f) })
            {
                Light(pose.Item2);
                yield return null; yield return null;
                Shot(pose.Item1,new(1.1f,1.65f,-4.16f),0,6);
            }
            Light(18.66f);
            yield return null; yield return null;
            Shot("25-shelf",new(4.26f,1.65f,6.15f),93,21);
            Shot("26-sill",new(4.48f,1.65f,5.99f),-107,10);
            Light(13,4,1);
            yield return new WaitForSeconds(1.15f);
            Shot("27-shower",new(1.1f,1.65f,-4.16f),0,6);
            Shot("28-rain-glass",new(4.33f,1.65f,2.72f),-17,6);
            // Separate the additional table lamp from the matched exposure series.
            session.Opening.Interact(GameObject.Find("Workbench lamp switch").GetComponent<Collider>());
            session.Opening.Interact(GameObject.Find("Main light switch").GetComponent<Collider>());
            foreach(var pose in new[] { ("29-amber",18.68f), ("30-blue",19.68f), ("31-late",23f) })
            {
                Light(pose.Item2);
                yield return new WaitForSeconds(.36f);
                Shot(pose.Item1,new(1.1f,1.65f,-4.16f),0,6);
            }
            Light(18.76f);
            yield return null; yield return null;
            Shot("32-perch",new(.15f,1.65f,5.56f),29,19);
            Shot("33-west",new(-.14f,1.65f,4.42f),0,2);
        }

        void Shot(string id,Vector3 pos,float yaw,float pitch)
        {
            if(string.IsNullOrEmpty(folder))return;
            Directory.CreateDirectory(folder);
            var previous=RenderTexture.active;
            var old=view.targetTexture;
            var tr=view.transform;
            var pose=new Pose(tr.position,tr.rotation);
            var target=RenderTexture.GetTemporary(1600,900,24,RenderTextureFormat.ARGB32);
            var copy=new Texture2D(1600,900,TextureFormat.RGB24,false);
            try
            {
                tr.SetPositionAndRotation(pos,Quaternion.Euler(pitch,yaw,0));
                view.targetTexture=target;
                view.Render();
                RenderTexture.active=target;
                copy.ReadPixels(new(0,0,1600,900),0,0);
                copy.Apply();
                File.WriteAllBytes(Path.Combine(folder,id+".png"),copy.EncodeToPNG());
            }
            finally
            {
                tr.SetPositionAndRotation(pose.position,pose.rotation);
                view.targetTexture=old;
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(copy);
            }
        }
    }
}
#endif
