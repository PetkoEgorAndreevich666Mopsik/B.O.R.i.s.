#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class CoastalWorkshopTests
{
    [UnityTest]
    public IEnumerator ShiftAndWeather()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        Toggle("Curtain pull",new(4.5f,1.65f,2.4f));
        yield return new WaitForSeconds(1);
        var sky=Object.FindAnyObjectByType<CoastalWeather>();
        Assert.That(sky.Hour, Is.GreaterThan(18.5f));
        string directory=System.Environment.GetEnvironmentVariable("BORIS_COASTAL_FRAMES");
        if(!string.IsNullOrEmpty(directory))
        {
            System.IO.File.WriteAllText(System.IO.Path.Combine(directory,"timing.csv"),
                "camera,frames,median_ms,p95_ms,resolution,gpu,device\n");
            yield return Sample("sunset_room",new(-3.8f,1.65f,-5.86f),38,0);
            yield return Sample("sunset_gallery",new(4.5f,1.65f,6.1f),117,-28);
        }
        yield return KeyStroke(Key.F6);
        yield return KeyStroke(Key.F6);
        yield return new WaitForSeconds(1.3f);
        Assert.That(sky.Storm, Is.GreaterThan(.8f));
        Assert.That(sky.GetComponentInChildren<ParticleSystem>().particleCount,Is.Positive);
        CaptureReferences(weather:"20-rain");
        if(!string.IsNullOrEmpty(directory)) yield return Sample("rain",new(1.1f,1.65f,5.6f),0,0);
        yield return KeyStroke(Key.F7);
        Assert.That(sky.Hour,Is.GreaterThan(21));
        CaptureReferences(weather:"21-night");
        yield return KeyStroke(Key.N,1.35f);
        Assert.That(sky.Hour,Is.InRange(8,8.2f));
        yield return KeyStroke(Key.F6);
        yield return KeyStroke(Key.F6);
        yield return KeyStroke(Key.F6);
        yield return new WaitForSeconds(1.25f);
        CaptureReferences(weather:"22-morning");

        IEnumerator KeyStroke(Key key,float hold=.12f)
        {
            var button=Keyboard.current[key];
            input.Press(button,queueEventOnly:true);
            yield return new WaitForSecondsRealtime(hold);
            input.Release(button,queueEventOnly:true);
            yield return null;
            yield return null;
        }
        IEnumerator Sample(string label,Vector3 eye,float yaw,float pitch)
        {
            var previous=view.targetTexture;
            var target=RenderTexture.GetTemporary(1600,900,24,RenderTextureFormat.ARGB32);
            var samples=new float[120];
            try
            {
                view.targetTexture=target;
                for(int i=-24;i<samples.Length;i++)
                {
                    yield return null;
                    view.transform.SetPositionAndRotation(eye,Quaternion.Euler(pitch,yaw,0));
                    if(i>=0) samples[i]=Time.unscaledDeltaTime*1000;
                }
                System.Array.Sort(samples);
                string row=System.FormattableString.Invariant(
                    $"{label},120,{samples[59]:F2},{samples[113]:F2},1600x900,{SystemInfo.graphicsDeviceName},{SystemInfo.graphicsDeviceType}\n");
                System.IO.File.AppendAllText(System.IO.Path.Combine(directory,"timing.csv"),row);
            }
            finally
            {
                view.targetTexture=previous;
                RenderTexture.ReleaseTemporary(target);
                view.transform.localPosition=Vector3.up*1.65f;
            }
        }
    }

    const string ScenePath = "Assets/_Project/Scenes/CoastalWorkshop.unity";
    WorkshopSession session;
    CharacterController body;
    Camera view;
    readonly InputTestFixture input = new();

    [UnitySetUp]
    public IEnumerator Load()
    {
        input.Setup();
        InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        body = Object.FindAnyObjectByType<PlayerController>().GetComponent<CharacterController>();
        view = body.GetComponent<PlayerController>().View;
        Assert.That(session.IsIntroductionPending, Is.True, session.SaveStatus);
        Assert.That(body.transform.position.z, Is.LessThan(-11f));
        Assert.That(session.SavePath, Does.EndWith(".coastal.json"));
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/main_menu.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        input.TearDown();
    }

    void Toggle(string name, Vector3 eye)
    {
        var control = GameObject.Find(name).GetComponent<Collider>();
        Vector3 aim = control.bounds.center - eye;
        Assert.That(Physics.Raycast(eye, aim, out var hit, 3f, ~(1 << body.gameObject.layer),
            QueryTriggerInteraction.Ignore), Is.True, name);
        Assert.That(hit.collider, Is.EqualTo(control), name+" blocked by "+hit.collider.name);
        Assert.That(session.Opening.ActionFor(control), Is.Not.Empty);
        session.Opening.Interact(control);
    }

    [UnityTest]
    public IEnumerator LiftToBenchAndWater()
    {
        var door = session.Opening.EntryDoor;
        CaptureReferences(lift:true);
        body.Move(Vector3.forward * 4.38f);
        Assert.That(body.transform.position.z, Is.InRange(-8.2f,-7.7f));
        Assert.That(door.TryToggle(body), Is.True);
        yield return new WaitForSeconds(.65f);
        body.Move(Vector3.forward * 2.88f);
        Assert.That(body.transform.position.z, Is.GreaterThan(-5.4f));
        Assert.That(session.Opening.HasStartedShift, Is.False);
        Assert.That(session.Opening.ActionFor(GameObject.Find("North pleated curtain").GetComponent<Collider>()),
            Is.EqualTo("Открыть шторы"));
        CaptureReferences(arrival:true);
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        Toggle("Workbench lamp switch",new(1.83f,1.65f,-5.12f));
        Toggle("Service window lamp switch",new(-3.85f,1.65f,-.33f));
        Toggle("Curtain pull",new(4.5f,1.65f,2.4f));
        yield return new WaitForSeconds(.95f);
        var window = session.Window;
        Assert.That(window.TrySend(out string reason), Is.True, reason);
        yield return new WaitUntil(()=>window.BeltDirection>0, System.TimeSpan.FromSeconds(6), ()=>Assert.Fail("Belt stalled"));
        Assert.That(window.Robot.transform.position.x, Is.LessThan(-9.8f));
        CaptureReferences(belt:"15-tunnel");
        yield return new WaitUntil(()=>window.Robot.transform.position.x>-7.65f, System.TimeSpan.FromSeconds(9), ()=>Assert.Fail("No robot"));
        CaptureReferences(belt:"16-emerging");
        yield return new WaitUntil(()=>!window.IsBusy, System.TimeSpan.FromSeconds(15), ()=>Assert.Fail("Delivery timed out"));
        CaptureReferences(belt:"17-delivered");
        Assert.That(window.Talk(out reason), Is.True, reason);
        Assert.That(window.TryTakeVisitor(out reason), Is.True, reason);
        var bench = Object.FindAnyObjectByType<Workbench>();
        var mat = bench.transform.Find("ServiceMat").GetComponent<Collider>();
        Assert.That(session.Transport.TryDrop(new Ray(mat.bounds.center + Vector3.up, Vector3.down), 2), Is.True);
        Assert.That(bench.RobotOnTable, Is.True);
        Assert.That(session.ActiveRobot.IsIntroduction, Is.True);
        yield return null;
        CaptureReferences();
        body.enabled=false;
        body.transform.position=new Vector3(4.6f,.04f,2);
        body.enabled=true;
        var slider = GameObject.Find("Sliding balcony door").GetComponent<WorkshopDoor>();
        body.Move(Vector3.forward*2);
        Assert.That(body.transform.position.z, Is.LessThan(3));
        Assert.That(slider.TryToggle(body), Is.True);
        yield return new WaitForSeconds(.65f);
        body.Move(Vector3.forward*6);
        Assert.That(body.transform.position.z, Is.InRange(6.05f,6.6f));
        body.Move(Vector3.left*14);
        Assert.That(body.transform.position.x, Is.InRange(-3.9f,-3.3f));
        body.Move(Vector3.right*14);
        Assert.That(body.transform.position.x, Is.InRange(5.5f,6.1f));
        body.Move(Vector3.left*1.15f);
        body.Move(Vector3.back*4.45f);
        Assert.That(body.transform.position.z, Is.LessThan(2.85f));

        string instance = session.ActiveOrderId;
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.IsProgressReady, Is.True, session.SaveStatus);
        Assert.That(session.ActiveOrderId, Is.EqualTo(instance));
        Assert.That(session.Opening.HasStartedShift, Is.True);
        var player = Object.FindAnyObjectByType<PlayerController>();
        Assert.That(player.transform.position.x, Is.GreaterThan(-3.9f));
        bench = Object.FindAnyObjectByType<Workbench>();
        Assert.That(bench.HasRobot, Is.True, session.SaveStatus);
        view = player.View;
        body=player.GetComponent<CharacterController>();
        body.enabled=false;
        body.transform.SetPositionAndRotation(bench.transform.position+new Vector3(0,.04f,-1.7f),Quaternion.identity);
        body.enabled=true;
        Physics.SyncTransforms();
        yield return null;
        yield return WorkshopTestInput.Interact(1.5f);
        Assert.That(bench.IsOccupied, Is.True);
        var lamp = GameObject.Find("Work light").GetComponent<Renderer>();
        Assert.That(lamp.forceRenderingOff, Is.True, "Pendant blocks the repair camera");
        // Workbench.WorkAreaCameraPose aims 20 cm above the robot pivot.
        Vector3 focus=view.WorldToViewportPoint(session.ActiveRobot.InspectionPivot.position + bench.transform.up*.2f);
        Assert.That(focus.z, Is.Positive);
        Assert.That(focus.x, Is.InRange(.45f,.55f));
        Assert.That(focus.y, Is.InRange(.45f,.55f));
        CaptureReferences(repair:true);
        bench.Exit();
        Assert.That(lamp.forceRenderingOff, Is.False);
    }

    // Set BORIS_COASTAL_FRAMES in the Editor process to opt into the visual review.
    void CaptureReferences(bool arrival=false,bool repair=false,bool lift=false,string belt=null,string weather=null)
    {
        string path=System.Environment.GetEnvironmentVariable("BORIS_COASTAL_FRAMES");
        if (string.IsNullOrEmpty(path)) return;
        var camera=new GameObject("Review").AddComponent<Camera>();
        camera.CopyFrom(view);
        camera.enabled=false;
        var previous=RenderTexture.active;
        var target=RenderTexture.GetTemporary(1600,900,24,RenderTextureFormat.ARGB32);
        var image=new Texture2D(1600,900,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture=target;
            camera.aspect=16f/9;
            if(belt!=null)
            {
                Shot(belt,-2.69f,1.65f,-1.55f,-90,3);
                return;
            }
            if(weather!=null)
            {
                Shot(weather,3.8f,1.65f,6.12f,105,-14);
                return;
            }
            if(lift)
            {
                camera.transform.SetPositionAndRotation(view.transform.position,view.transform.rotation);
                Save("12-lift");
                return;
            }
            if(arrival)
            {
                Shot("13-entry",-2.7f,1.65f,-5.69f,23,0);
                return;
            }
            if(repair)
            {
                camera.transform.SetPositionAndRotation(view.transform.position,view.transform.rotation);
                Save("14-repair");
                return;
            }
            Shot("01-window",.7f,1.65f,-5.59f,0,-2);
            Shot("02-left",-3.96f,1.65f,-5.86f,38,1);
            Shot("03-right",5.65f,1.65f,-5.65f,-37,1);
            Shot("04-bench",.7f,1.78f,-3.07f,0,9);
            Shot("05-ocean",1.1f,1.65f,3.8f,0,0);
            Shot("06-west",-2.3f,1.65f,6.16f,-94,-14);
            Shot("07-east",4.5f,1.65f,6.16f,94,-14);
            Shot("08-up",1.1f,1.65f,6.22f,166,-66);
            Shot("09-shore",16,1.1f,14,-113,-14);
            Shot("10-aerial",-29,22,36,132,22);
            Shot("11-reception",.4f,1.65f,2.4f,-131,4);
            Shot("18-gallery",4.48f,1.65f,6.13f,127,-33);
            Shot("19-stock",3.41f,1.65f,1.82f,-136,1);
        }
        finally
        {
            RenderTexture.active=previous;
            camera.targetTexture=null;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(image);
            Object.Destroy(camera.gameObject);
        }
        void Shot(string name,float x,float y,float z,float yaw,float pitch)
        {
            camera.transform.SetPositionAndRotation(new(x,y,z),Quaternion.Euler(pitch,yaw,0));
            Save(name);
        }
        void Save(string name)
        {
            camera.Render();
            RenderTexture.active=target;
            image.ReadPixels(new Rect(0,0,1600,900),0,0);
            image.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(path,name+".png"),image.EncodeToPNG());
        }
    }
}
#endif
