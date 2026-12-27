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

    [UnityTest]
    public IEnumerator SeawardScheduledPass()
    {
        // A fresh second morning, not the player-gated crossing at the end of day 1.
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
        var store=new WorkshopProgressStore(WorkshopProgressStore.CoastalPath,2);
        var data=new WorkshopProgress
        {
            version=2, day=2, nextOrder="A-001", hasSolderingStation=true,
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
        Assert.That(session.Day,Is.EqualTo(2),session.SaveStatus);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var life=weather.GetComponent<CoastLife>();
        var player=Object.FindAnyObjectByType<PlayerController>();
        view=player.View;
        body=player.GetComponent<CharacterController>();
        body.enabled=false;
        body.transform.SetPositionAndRotation(new(1.1f,.04f,5.38f),Quaternion.identity);
        body.enabled=true;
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
