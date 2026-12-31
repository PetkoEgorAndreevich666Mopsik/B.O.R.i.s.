#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed partial class CoastalWorkshopTests
{
    [UnityTest]
    public IEnumerator WorkshopPowerFollowsLampCircuits()
    {
        var room = Object.FindAnyObjectByType<WorkshopAmbience>().transform;
        AudioSource Source(string name) => room.Find(name).GetComponent<AudioSource>();
        var power = Source("WorkshopPower");
        var bench = Source("BenchBallast");
        var mainSwitch = GameObject.Find("Main light switch").GetComponent<Collider>();
        var benchSwitch = GameObject.Find("Workbench lamp switch").GetComponent<Collider>();
        Assert.That(Source("BalconyWind").volume, Is.Zero);
        Assert.That(Source("DistantTraffic").volume, Is.Zero);
        foreach (var sound in new[] { power, bench })
        {
            Assert.That(sound.volume, Is.Zero);
            Assert.That(sound.clip.channels, Is.EqualTo(1));
            Assert.That(sound.loop, Is.True);
            Assert.That(sound.dopplerLevel, Is.Zero);
            Assert.That(sound.spatialBlend, Is.EqualTo(1));
        }
        session.Opening.Interact(mainSwitch);
        yield return new WaitForSecondsRealtime(.45f);
        Assert.That(power.isPlaying, Is.True);
        Assert.That(power.volume, Is.InRange(.04f, .05f));
        Assert.That(bench.volume, Is.Zero);
        session.Opening.Interact(benchSwitch);
        yield return new WaitForSecondsRealtime(.4f);
        Assert.That(bench.isPlaying, Is.True);
        Assert.That(bench.volume, Is.InRange(.025f, .04f));
        session.Opening.Interact(mainSwitch);
        yield return new WaitForSecondsRealtime(.45f);
        Assert.That(power.volume, Is.Zero);
        Assert.That(bench.volume, Is.Positive);
        session.Opening.Interact(benchSwitch);
        yield return new WaitForSecondsRealtime(.4f);
        Assert.That(bench.volume, Is.Zero);
    }

    [UnityTest]
    public IEnumerator ShiftAndWeather()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
        yield return new WaitForSeconds(1);
        var sky=Object.FindAnyObjectByType<CoastalWeather>();
        var surf = Object.FindAnyObjectByType<WorkshopAmbience>().transform.Find("BalconyWind").GetComponent<AudioSource>();
        float pitch = surf.pitch;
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
        Assert.That(sky.Current.front,Is.EqualTo(1),"first F6 advances one forecast");
        yield return KeyStroke(Key.F6);
        Assert.That(sky.Current.front,Is.EqualTo(2),"second F6 reaches the rain front");
        Assert.That(sky.Storm, Is.InRange(.001f,.85f), "Changing fronts should blend the rain in.");
        yield return new WaitForSeconds(1.3f);
        Assert.That(sky.Storm, Is.GreaterThan(.8f));
        Assert.That(surf.pitch, Is.EqualTo(pitch), "Storm strength must not speed up the surf loop.");
        var field=sky.transform.Find("Ocean frontage/C-07 • rain and runoff");
        Assert.IsNotNull(field);
        Assert.IsTrue(field.gameObject.activeInHierarchy);
        Assert.IsTrue(field.GetComponent<MeshRenderer>().enabled);
        Assert.That(field.GetComponent<MeshFilter>().sharedMesh.vertexCount,Is.Positive);
        Assert.That(Shader.GetGlobalVector("_BorisRain").x,Is.GreaterThan(.7f),
            "A rain front must bring falling drops to the workshop, beyond offshore rain and residual drips.");
        CaptureReferences(weather:"20-rain");
        if(!string.IsNullOrEmpty(directory)) yield return Sample("rain",new(1.1f,1.65f,5.6f),0,0);
        yield return KeyStroke(Key.F7);
        Assert.That(sky.Hour,Is.GreaterThan(21));
        var clock=GameObject.Find("Shift clock").GetComponentInChildren<UnityEngine.UI.Text>();
        Assert.That(clock.text, Does.StartWith("22:"));
        CaptureReferences(weather:"21-night");
        yield return KeyStroke(Key.N,1.35f);
        Assert.That(sky.Hour,Is.InRange(8,8.2f));
        Assert.That(clock.text, Does.StartWith("08:"));
        yield return KeyStroke(Key.F6);
        yield return KeyStroke(Key.F6);
        yield return KeyStroke(Key.F6);
        yield return new WaitForSeconds(1.25f);
        CaptureReferences(weather:"22-morning");
        var expected=sky.Current;
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        yield return null;
        var restored=Object.FindAnyObjectByType<CoastalWeather>().Current;
        Assert.That(restored.started, Is.True);
        Assert.That(restored.hour, Is.EqualTo(expected.hour).Within(.02f));
        Assert.That(restored.front, Is.EqualTo(expected.front));
        Assert.That(restored.elapsed, Is.EqualTo(expected.elapsed).Within(.6f));
        Assert.That(restored.storm, Is.EqualTo(expected.storm).Within(.04f));

        IEnumerator KeyStroke(Key key,float hold=.12f)
        {
            var button=Keyboard.current[key];
            // Use gameplay updates for both edges and the same clock as
            // the held N key, even when the editor is busy importing.
            PlayInput.Set(button,true);
            yield return new WaitForSeconds(hold);
            PlayInput.Set(button,false);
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

    [UnityTest]
    public IEnumerator FixturesAndGlazing()
    {
        yield return null;
        CheckWall("Main light switch", "Tool wall", Vector3.back, new(-3.66f,1.65f,-5.24f));
        CheckWall("Stock switch", "Tool wall", Vector3.back, new(-3.85f,1.65f,-5.25f));
        var table = Object.FindAnyObjectByType<Workbench>().transform;
        var lamp = GameObject.Find("Workbench lamp switch").GetComponent<Collider>();
        var placement = table.InverseTransformPoint(lamp.bounds.center);
        Assert.That(placement.y, Is.InRange(1.65f, 1.8f), "The switch must stay within seated reach");
        Assert.That(placement.x, Is.InRange(-1.45f, -.7f));
        var hanger = GameObject.Find("Suspended bench luminaire").transform;
        var fixture = hanger.Find("TaskPendant");
        var roof = GameObject.Find("Roof").GetComponent<Renderer>();
        var cord = roof.transform.parent.Find("Task light pull");
        Assert.That(lamp.transform.IsChildOf(cord), Is.True);
        Assert.That(fixture.position.y, Is.InRange(2.8f, 3f));
        Assert.That(cord.IsChildOf(hanger), Is.False);
        Assert.That(cord.position.y, Is.EqualTo(3.70f).Within(.001f));
        var rib = GameObject.Find("Crown_stone").GetComponent<Renderer>();
        Assert.Less(rib.bounds.min.y,roof.bounds.min.y);
        var socket = cord.Find("Ceiling cord socket").GetComponent<Renderer>();
        var cable = cord.Find("Cord pivot/Lamp cord").GetComponent<Renderer>();
        Assert.That(socket.bounds.max.y,Is.EqualTo(3.70f).Within(.002f));
        Assert.That(socket.bounds.min.x,Is.GreaterThan(.7f-.273f));
        Assert.That(socket.bounds.max.x,Is.LessThan(.7f+.273f));
        Assert.IsTrue(cord.Find("Cord guide").GetComponent<Renderer>().bounds.Intersects(cable.bounds));
        Assert.That(Vector3.Angle(cable.transform.up, Vector3.up), Is.LessThan(.1f));
        Assert.That(cable.bounds.Intersects(fixture.GetComponentInChildren<Renderer>().bounds), Is.False);
        var benchEye = table.TransformPoint(0, 1.65f, -2.05f);
        Toggle("Workbench lamp switch", benchEye);
        var diffuser = GameObject.Find("Work light").transform;
        var source = GameObject.Find("TaskLight").transform;
        Assert.That(Vector3.Distance(diffuser.position, fixture.position), Is.LessThan(.02f));
        Assert.That(Vector3.Distance(source.position, fixture.position), Is.LessThan(.1f));
        Toggle("Workbench lamp switch", benchEye);
        Assert.IsNull(GameObject.Find("Calibration station"));
        Assert.IsNull(GameObject.Find("Calibration switch"));
        Assert.IsNull(GameObject.Find("Stencil tools"));
        Assert.IsFalse(GameObject.Find("Ventilation switch").GetComponent<Collider>().enabled);
        CheckWall("Curtain pull", "East wall", Vector3.right, new(5.2f,1.65f,1.82f));
        CheckWall("Service window lamp switch", "Tool wall", Vector3.back, new(1.02f,1.65f,-5.18f));
        var signs=Object.FindAnyObjectByType<WorkshopSigns>();
        Assert.That(signs.Read("exit"), Is.EqualTo("ВЫХОД"));
        Assert.That(signs.Read("stock"), Does.Contain("СКЛАД"));
        signs.SetLanguage("en");
        Assert.That(signs.Read("exit"), Is.EqualTo("EXIT"));
        var stockLabel = GameObject.Find("Stencil stock").transform.Find("stock").GetComponent<UnityEngine.UI.Text>();
        Assert.That(stockLabel.gameObject.activeSelf, Is.False);
        Assert.That(stockLabel.text, Does.Contain("STOCK"));
        signs.SetLanguage("fr");
        Assert.That(stockLabel.text, Does.Contain("СКЛАД"));
        signs.SetLanguage("ru");
        foreach (var side in new[]{"West return","East return"})
        {
            var wall=GameObject.Find(side).GetComponent<Renderer>();
            Assert.That(wall.sharedMaterial, Is.EqualTo(GameObject.Find("East wall").GetComponent<Renderer>().sharedMaterial));
            Vector3 eye=wall.bounds.center-Vector3.forward*1.1f;
            Assert.That(Physics.Raycast(eye,Vector3.forward,out var surface,1.5f), Is.True,side);
            Assert.That(surface.collider.gameObject, Is.EqualTo(wall.gameObject),side+" covered by "+surface.collider.name);
        }
        Assert.That(RenderSettings.ambientLight.maxColorComponent, Is.LessThan(.15f));
        CaptureReferences(detail:"23-dark");
        CaptureReferences(detail:"30-curtains");
        CaptureReferences(detail:"31-clock-dark");
        Vector3 stock=new(-3.85f,1.65f,-5.25f);
        var station=GameObject.Find("Stock");
        var lights=station.GetComponentsInChildren<Light>(true);
        Assert.That(lights.Length, Is.EqualTo(2));
        foreach(bool on in new[]{true,false})
        {
            Assert.That(lights[0].enabled,Is.EqualTo(!on));
            Toggle("Stock switch",stock);
            yield return null;
            foreach(var light in lights) Assert.That(light.enabled, Is.EqualTo(on));
            Assert.That(station.transform.Find("Lit surfaces/Strip").gameObject.activeInHierarchy, Is.EqualTo(on));
            if(on) CaptureReferences(detail:"24-stock");
        }
        Toggle("Main light switch",stock);
        yield return null;
        CaptureReferences(detail:"26-main");
        CaptureReferences(detail:"27-entry");
        CaptureReferences(detail:"32-clock");
        CaptureReferences(detail:"33-curtains-lit");
        Toggle("Main light switch",stock);
        Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
        yield return new WaitForSeconds(.95f);
        Assert.That(session.Opening.CurtainProgress, Is.Zero);
        Assert.That(GameObject.Find("Diffuse daylight from glazing").GetComponent<Light>().enabled, Is.False);
        Assert.That(RenderSettings.ambientLight.maxColorComponent, Is.LessThan(.15f));
        Assert.That(GameObject.Find("Sliding balcony door").GetComponent<WorkshopDoor>().TryToggle(body), Is.False);
    }

    [UnityTest]
    public IEnumerator OpenReceptionRestoresDaylightAndLetsMasterUseBalcony()
    {
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        var saved = new WorkshopProgress
        {
            version = 2, nextOrder = "A-001", hasSolderingStation = true,
            lastDeliveredInstance = System.Guid.NewGuid().ToString("N")
        };
        Assert.That(store.TryReset(saved, out var reason), Is.True, reason);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        body = Object.FindAnyObjectByType<PlayerController>().GetComponent<CharacterController>();
        view = body.GetComponent<PlayerController>().View;
        Assert.That(session.Companion.Walk.AtCounter, Is.True);
        Assert.That(session.Opening.CurtainProgress, Is.EqualTo(1f));
        Toggle("Main light switch",new(-3.85f,1.65f,-5.25f));
        Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
        yield return new WaitForSeconds(.95f);
        Assert.That(session.Opening.CurtainProgress, Is.Zero);
        Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
        yield return new WaitForSeconds(.95f);
        Assert.That(RenderSettings.sun.enabled,Is.True);
        Assert.That(GameObject.Find("Diffuse daylight from glazing").GetComponent<Light>().enabled, Is.True);
        Assert.That(RenderSettings.ambientLight.maxColorComponent,Is.GreaterThan(.3f));
        CaptureReferences(detail:"28-daylight");
        var door=GameObject.Find("Sliding balcony door").GetComponent<WorkshopDoor>();
        Vector3 inside=new(4.15f,1.65f,1.57f);
        Vector3 outside=new(4.15f,1.65f,4.21f);
        var pin=door.transform.position;
        var pieces=door.GetComponentsInChildren<MeshRenderer>();
        var front=System.Array.Find(pieces,p=>p.name=="Grab" && p.transform.localPosition.z<0);
        var back=System.Array.Find(pieces,p=>p.name=="Grab" && p.transform.localPosition.z>0);
        Assert.IsNotNull(front);
        Assert.IsNotNull(back);
        var closed=System.Array.ConvertAll(pieces,p=>p.bounds.center);
        for(int i=0;i<2;i++)
        {
            Vector3 handle=front.bounds.center;
            Vector3 eye=i==0 ? inside : outside;
            Assert.That(Physics.Raycast(eye,handle-eye,out var hit,2.2f,~(1<<body.gameObject.layer)), Is.True);
            Assert.That(hit.collider.GetComponentInParent<WorkshopDoor>(), Is.EqualTo(door), hit.collider.name);
            Assert.That(door.TryToggle(body),Is.True);
            yield return new WaitForSeconds(1);
            Physics.SyncTransforms();
            for (int j=0;j<pieces.Length;++j)
            {
                var piece=pieces[j];
                Assert.That(piece.enabled, Is.True, piece.name + " must not be batched with the fixed glazing");
                var expected=pin+Quaternion.Euler(0,i==0 ? 90 : 0,0)*(closed[j]-pin);
                Assert.That(Vector3.Distance(piece.bounds.center,expected), Is.LessThan(.002f),piece.name);
            }
            if(i==0)
            {
                CaptureReferences(detail:"29-door");
                Assert.That(door.transform.position, Is.EqualTo(pin));
                Assert.That(front.bounds.center.z,Is.GreaterThan(5.1f));
                Assert.That(Physics.Raycast(outside,back.bounds.center-outside,out hit,2.2f),Is.True);
                Assert.That(hit.collider.GetComponentInParent<WorkshopDoor>(),Is.EqualTo(door),hit.collider.name);
                Assert.That(Physics.CheckBox(new Vector3(4.025f,1.2f,2.98f), new Vector3(1.05f,1.1f,.22f),
                    Quaternion.identity,~(1<<body.gameObject.layer), QueryTriggerInteraction.Ignore), Is.False);
            }
        }
        Assert.That(door.OpenFraction, Is.Zero);
        body.enabled=false;
        body.transform.position=new Vector3(4.6f,.04f,2);
        body.enabled=true;
        Physics.SyncTransforms();
        body.Move(Vector3.forward*2);
        Assert.That(body.transform.position.z, Is.LessThan(3));
        Assert.That(body.transform.position.z, Is.GreaterThan(2.4f),"Reach the closed leaf");
        Assert.That(door.TryToggle(body), Is.True);
        yield return new WaitForSeconds(1);
        Physics.SyncTransforms();
        Assert.AreEqual(1,door.OpenFraction);
        Assert.That(front.GetComponent<Collider>().bounds.min.x-body.transform.position.x,
            Is.GreaterThan(body.radius+body.skinWidth),"The open pull must clear the player's shoulder");
        body.Move(Vector3.forward*(door.transform.position.z-body.transform.position.z));
        Assert.That(body.transform.position.z,Is.EqualTo(door.transform.position.z).Within(.08f));
        // Deliberately use the door in the same frame as Move, before physics sync.
        Assert.That(door.TryToggle(body), Is.False, "Не закрывать дверь на игроке");
        body.Move(Vector3.forward*6);
        Assert.That(body.transform.position.z, Is.InRange(6.05f,6.6f));
        body.Move(Vector3.left*14);
        Assert.That(body.transform.position.x, Is.InRange(-3.9f,-3.3f));
        body.Move(Vector3.right*14);
        Assert.That(body.transform.position.x, Is.InRange(5.5f,6.1f));
        body.Move(Vector3.left*1.15f);
        body.Move(Vector3.back*4.45f);
        Assert.That(body.transform.position.z, Is.LessThan(2.85f));
    }

    void CheckWall(string name, string wall, Vector3 towardWall, Vector3 eye)
    {
        var control=GameObject.Find(name).GetComponent<Collider>();
        var center=control.bounds.center;
        Assert.That(Physics.Raycast(eye,center-eye,out var hit,3f,~(1<<body.gameObject.layer)), Is.True,name);
        Assert.That(hit.collider,Is.EqualTo(control),name+" obstructed by "+hit.collider.name);
        Assert.That(Physics.Raycast(center,towardWall,out var backing,.08f), Is.True,name+" detached");
        Assert.That(backing.collider.name,Is.EqualTo(wall),name);
        Assert.That(backing.distance,Is.EqualTo(Mathf.Abs(Vector3.Dot(control.bounds.extents,towardWall))).Within(.012f),name);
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
        session.Arrival?.SkipPrelude();
        yield return null;
        body = Object.FindAnyObjectByType<PlayerController>().GetComponent<CharacterController>();
        view = body.GetComponent<PlayerController>().View;
        Assert.That(session.IsIntroductionPending, Is.True, session.SaveStatus);
        Assert.That(body.transform.position.z, Is.LessThan(-11f));
        Assert.That(session.SavePath, Is.EqualTo(WorkshopProfiles.PathFor(1)));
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
        if (name == "Curtain pull" && session.Opening.AwaitingBoris)
            Assert.That(session.Opening.ActionFor(control), Is.Empty);
        else Assert.That(session.Opening.ActionFor(control), Is.Not.Empty);
        session.Opening.Interact(control);
    }

    [UnityTest]
    public IEnumerator LiftToBenchAndWater()
    {
        var door = session.Opening.EntryDoor;
        CaptureReferences(lift:true);
        yield return MainMenuFlowTests.PackAndRide(body.GetComponent<PlayerController>());
        body.Move(Vector3.forward * (door.transform.position.z - 1.32f - body.transform.position.z));
        Assert.That(body.transform.position.z, Is.InRange(-8.2f,-7.7f));
        Assert.That(door.TryToggle(body), Is.True);
        yield return new WaitForSeconds(.65f);
        body.Move(Vector3.forward * 2.88f);
        Assert.That(body.transform.position.z, Is.GreaterThan(-5.4f));
        Assert.That(session.Opening.HasStartedShift, Is.False);
        Assert.That(session.Opening.ActionFor(GameObject.Find("North pleated curtain").GetComponent<Collider>()),
            Is.Empty);
        CaptureReferences(arrival:true);
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Arrival.Interact(GameObject.Find("Suitcase stand").GetComponent<Collider>());
        yield return new WaitForSeconds(.7f);
        Assert.That(session.Arrival.Progress.casePlaced, Is.True);
        Toggle("Workbench lamp switch",Object.FindAnyObjectByType<Workbench>().transform.TransformPoint(0,1.65f,-2.05f));
        Toggle("Service window lamp switch",new(1.02f,1.65f,-5.18f));
        Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
        yield return new WaitForSeconds(.95f);
        var window = session.Window;
        Assert.That(window.TrySend(out string reason), Is.True, reason);
        yield return new WaitUntil(()=>window.BeltDirection>0, System.TimeSpan.FromSeconds(6), ()=>Assert.Fail("Belt stalled"));
        Assert.That(window.Robot.transform.position.z, Is.LessThan(-11.1f));
        CaptureReferences(belt:"15-tunnel");
        yield return new WaitUntil(()=>window.Robot.transform.position.z>-8.95f, System.TimeSpan.FromSeconds(9), ()=>Assert.Fail("No robot"));
        CaptureReferences(belt:"16-emerging");
        yield return new WaitUntil(()=>!window.IsBusy, System.TimeSpan.FromSeconds(15), ()=>Assert.Fail("Delivery timed out"));
        CaptureReferences(belt:"17-delivered");
        Assert.That(window.Talk(out reason), Is.True, reason);
        Assert.That(window.TryAcceptCard(out reason), Is.True, reason);
        Assert.That(session.Transport.TryPickUp(out reason), Is.True, reason);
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
        Assert.That(slider.TryToggle(body), Is.False, "Boris opens the view first");
        Assert.That(session.Opening.CurtainProgress, Is.Zero);

        string instance = session.ActiveOrderId;
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.IsProgressReady, Is.True, session.SaveStatus);
        Assert.That(session.ActiveOrderId, Is.EqualTo(instance));
        Assert.That(session.Opening.HasStartedShift, Is.True);
        Assert.That(session.Opening.CurtainProgress, Is.Zero);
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
        // The fixed camera frames the actual inspection pivot. The old orbit camera
        // targeted a point 20 cm above it. Keep the rack and the test button in frame too.
        Vector3 focus=view.WorldToViewportPoint(session.ActiveRobot.InspectionPivot.position);
        Assert.That(focus.z, Is.Positive);
        Assert.That(focus.x, Is.InRange(.45f,.55f));
        Assert.That(focus.y, Is.InRange(.45f,.55f));
        var mounts = session.ActiveRobot.GetComponentsInChildren<BorisMount>();
        Assert.That(mounts.Length, Is.EqualTo(3));
        foreach (var mount in mounts)
        {
            AssertVisible(mount.Handle, mount.Label);
            AssertVisible(mount.Point(0), mount.Label);
            AssertVisible(mount.Point(1), mount.Label);
        }
        AssertVisible(bench.TestButton.bounds.center, "Walk test");
        void AssertVisible(Vector3 world, string label)
        {
            var point = view.WorldToViewportPoint(world);
            Assert.That(point.z, Is.Positive, label);
            Assert.That(point.x, Is.InRange(.02f, .98f), label);
            Assert.That(point.y, Is.InRange(.02f, .98f), label);
        }
        CaptureReferences(repair:true);
        bench.Exit();
        Assert.That(lamp.forceRenderingOff, Is.False);
    }

    // Set BORIS_COASTAL_FRAMES in the Editor process to opt into the visual review.
    void CaptureReferences(bool arrival=false,bool repair=false,bool lift=false,string belt=null,string weather=null,string detail=null)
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
            if(detail!=null)
            {
                switch(detail)
                {
                    case "24-stock": Shot(detail,-2.02f,1.65f,-4.35f,-100,-2); break;
                    case "49-01": case "49-02": case "49-03": Shot(detail,4.69f,1.1f,-4.17f,90,10); break;
                    case "48-wall": Shot(detail,1.96f,1.61f,-2.10f,90,4); break;
                    case "27-entry": Shot(detail,-2.36f,1.65f,-3.65f,186,0); break;
                    case "29-door": Shot(detail,3.66f,1.65f,.71f,9,2); break;
                    case "30-curtains":
                    case "33-curtains-lit": Shot(detail,.7f,1.65f,-5.34f,0,-2); break;
                    case "31-clock-dark":
                    case "32-clock": Shot(detail,-2.72f,1.65f,-4.09f,180,-30); break;
                    default: Shot(detail,-2.91f,1.65f,-4.82f,49,-6); break;
                }
                return;
            }
            if(belt!=null)
            {
                Shot(belt,2.48f,1.56f,-3.33f,183,12);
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
            Shot("04b-pendant",.7f,1.65f,-4.65f,0,-4);
            Shot("05-ocean",1.1f,1.65f,3.8f,0,0);
            Shot("06-west",-2.3f,1.65f,6.16f,-94,-14);
            Shot("07-east",4.5f,1.65f,6.16f,94,-14);
            Shot("08-up",1.1f,1.65f,6.22f,166,-66);
            Shot("09-shore",16,1.1f,14,-113,-14);
            Shot("10-aerial",-29,22,36,132,22);
            Shot("11-reception",.4f,1.65f,2.4f,168,4);
            Shot("18-gallery",4.48f,1.65f,6.13f,127,-33);
            Shot("19-stock",-1.86f,1.65f,-1.94f,-117,5);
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
