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
    public IEnumerator FreightCarHasUsableAislesAndClosedGates()
    {
        var cabin = GameObject.Find("Lift cabin").transform;
        var start = body.transform.position;
        Vector3 Here() => cabin.InverseTransformPoint(body.transform.position);
        void Walk(float x, float z)
        {
            var delta = Vector3.ProjectOnPlane(cabin.TransformPoint(x,0,z)-body.transform.position,Vector3.up);
            int steps = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude/.08f));
            for (int i=0; i<steps; i++) body.Move(delta/steps);
        }
        Physics.SyncTransforms();
        var trolley=GameObject.Find("Porter's trolley").transform;
        Assert.That(cabin.InverseTransformPoint(trolley.position).x, Is.LessThan(-1.2f));
        var bag=GameObject.Find("Master's case").transform;
        float deck=trolley.GetComponent<BoxCollider>().bounds.max.y;
        Assert.That(deck, Is.InRange(.17f,.26f));
        Assert.That(bag.position.y, Is.EqualTo(deck).Within(.003f));
        Walk(0,-4);
        Assert.That(Here().z, Is.InRange(-3.05f,-2.8f));
        foreach (int sign in new[]{-1,1})
        {
            Walk(sign*3f,-2.72f);
            float limit = 2.05f-body.radius;
            Assert.That(Here().x*sign, Is.EqualTo(limit).Within(body.skinWidth+.015f));
            Walk(0,-2.72f);
            // Round the handle of the angled low trolley before testing the
            // same outer point on the left leaf as on the right one.
            if(sign<0)
            {
                Walk(-.50f,-1.97f);
                Walk(-.50f,.38f);
                Walk(-1.05f,.38f);
            }
            else Walk(1.05f,-1.97f);
            Walk(sign*1.05f,1.46f);
            Assert.That(Here().x, Is.EqualTo(sign*1.05f).Within(.05f));
            Assert.That(Here().z, Is.InRange(.50f,.76f), "Closed leaf must stop the player");
            Walk(0,.38f);
            Walk(0,-2.72f);
        }
        var home=cabin.InverseTransformPoint(start);
        Walk(home.x,home.z);
        Assert.Less(Vector3.ProjectOnPlane(body.transform.position-start,Vector3.up).magnitude,.04f);
        yield return null;
    }

    [UnityTest]
    public IEnumerator CrossDispatchWithCaseAndRestorePower()
    {
        var master = body.GetComponent<PlayerController>();
        yield return MainMenuFlowTests.PackAndRide(master);
        yield return new WaitForSeconds(.6f);
        Assert.IsTrue(session.Arrival.Progress.caseCarried);
        var post = GameObject.Find("C-07 • Диспетчерская").transform;
        void Walk(float x, float z)
        {
            Physics.SyncTransforms();
            var stop = post.TransformPoint(x,0,z);
            var travel = Vector3.ProjectOnPlane(stop-body.transform.position,Vector3.up);
            int steps = Mathf.CeilToInt(travel.magnitude/.08f);
            for(int i=0;i<steps;i++)body.Move(travel/steps);
            Assert.Less(Vector3.ProjectOnPlane(stop-body.transform.position,Vector3.up).magnitude,.05f,
                $"Path blocked on the way to {stop} at {body.transform.position}");
        }
        void Use(string path)
        {
            var expected=post.Find(path).GetComponent<Collider>();
            Physics.SyncTransforms();
            var o=view.transform.position;
            Assert.IsTrue(Physics.Raycast(o,expected.bounds.center-o,out var hit,2.8f,
                ~(1<<body.gameObject.layer),QueryTriggerInteraction.Ignore),path);
            Assert.AreEqual(expected,hit.collider,$"Blocked {path} from {o} by {hit.collider.name}");
            Assert.IsNotEmpty(session.Arrival.ActionFor(expected),path);
            session.Arrival.Interact(expected);
        }
        // Traverse both new bays with the case, including the old wall and gate lines.
        float entryX = post.InverseTransformPoint(session.Opening.CorridorStart.position).x+.08f;
        Walk(entryX,-5.11f);
        foreach (int sign in new[] { 1, -1 })
        {
            Walk(entryX + (sign > 0 ? 2.14f : -5.77f), -5.11f);
            Physics.SyncTransforms();
            Assert.IsTrue(Physics.Raycast(body.transform.position + Vector3.up, Vector3.right*sign,
                out var stop, .85f, ~(1<<body.gameObject.layer), QueryTriggerInteraction.Ignore));
            Assert.AreEqual(sign>0 ? "Восточная решётка" : "Западная решётка",stop.collider.name);
        }
        // Both locked covers must still be reachable on the new east wall.
        Walk(entryX+1.94f,-4.88f);
        foreach (float z in new[] { -1.965f, -.940f })
        {
            Walk(entryX+1.94f,z);
            // Give the case and the camera a frame to follow the controller after
            // crossing the hall. Test the sight line a player uses to aim at the lid.
            MainMenuFlowTests.LookAt(master,post.parent.TransformPoint(3.363f,1.462f,z));
            yield return null;
            Physics.SyncTransforms();
            Assert.IsTrue(Physics.Raycast(view.transform.position,view.transform.forward,out var panel,1.6f,
                ~(1<<body.gameObject.layer),QueryTriggerInteraction.Ignore));
            Assert.AreEqual("Проверить крышку",session.Arrival.ActionFor(panel.collider),
                $"At {view.transform.position} hit {panel.collider.name} at {panel.point} while testing cover {z}");
            session.Arrival.Interact(panel.collider);
        }
        Walk(.54f,-3.73f);
        Walk(.54f,-1.17f);
        Use("Door");
        yield return new WaitForSeconds(.91f);
        // Pass the bevel of the desk before stepping into the gap beside the chair.
        Walk(-2.46f,-1.17f);
        Walk(-2.46f,-1.50f);
        Use("Shutter");
        yield return new WaitForSeconds(.85f);
        for(int i=0;i<3;i++)
        {
            Use("Breaker"+i);
            Assert.AreEqual((1<<(i+1))-1,session.Arrival.Progress.isolatedFeeds);
        }
        for(int i=2;i>=0;i--)Use("Breaker"+i);
        Assert.AreEqual(0,session.Arrival.Progress.isolatedFeeds);
        var apron = post.Find("Apron");
        MainMenuFlowTests.LookAt(master,apron.TransformPoint(0,.086f,-.188f));
        yield return null;
        IEnumerator Stroke(bool erase)
        {
            var keyboard=Keyboard.current;
            if(erase)PlayInput.Set(keyboard.leftShiftKey,true);
            PlayInput.Set(keyboard.mKey,true);
            yield return null;
            yield return null;
            PlayInput.Set(keyboard.mKey,false);
            if(erase)PlayInput.Set(keyboard.leftShiftKey,false);
            yield return new WaitForSeconds(.74f);
        }
        yield return Stroke(false);
        Assert.IsNotEmpty(session.Arrival.Progress.panelInk);
        yield return Stroke(true);
        Assert.IsEmpty(session.Arrival.Progress.panelInk);
        Use("Shutter");
        yield return new WaitForSeconds(.87f);
        Walk(-2.46f,-1.17f);
        Walk(.54f,-1.17f);
        Use("Door");
        yield return new WaitForSeconds(.92f);
        Assert.Less(Quaternion.Angle(post.Find("Door").localRotation,Quaternion.identity),1);
        Walk(entryX,-1.36f);
        session.Arrival.Interact(session.Opening.EntryDoor.GetComponent<Collider>());
        yield return new WaitForSeconds(1.89f);
        Assert.IsTrue(session.Arrival.Progress.unlocked);
        Walk(entryX,1.95f);
        Walk(entryX,-1.37f);
        Assert.IsTrue(session.Opening.EntryDoor.TryToggle(body));
        yield return new WaitForSeconds(.7f);
        Assert.Less(session.Opening.EntryDoor.OpenFraction,.01f);
    }

    [UnityTest]
    public IEnumerator PowerIsolationSurvivesReloadAndCanBeRestored()
    {
        var arrival=session.Arrival;
        var main=GameObject.Find("Main light switch").GetComponent<Collider>();
        var post=GameObject.Find("C-07 • Диспетчерская").transform;
        void Use(string path)
        {
            var target=post.Find(path).GetComponent<Collider>();
            Assert.IsNotEmpty(arrival.ActionFor(target),path);
            arrival.Interact(target);
        }
        yield return MainMenuFlowTests.PackAndRide(body.GetComponent<PlayerController>());
        yield return new WaitForSeconds(.62f);
        Use("Shutter");
        yield return new WaitForSeconds(.84f);
        session.Opening.Interact(main);
        Assert.IsTrue(session.Opening.MainLightOn);
        var vent=Object.FindAnyObjectByType<VentilationSwitch>();
        if (!vent.IsOn) vent.Toggle();
        Use("Breaker0");
        Use("Breaker1");
        Assert.IsTrue(vent.IsOn);
        Use("Breaker2");
        Assert.IsFalse(vent.IsOn);
        Assert.IsFalse(session.Opening.MainLightOn);
        session.Opening.Interact(main);
        Assert.IsFalse(session.Opening.MainLightOn);
        Assert.AreEqual(7,arrival.Progress.isolatedFeeds);
        Assert.AreNotEqual(0,arrival.Progress.suspendedLights & 1);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        session=Object.FindAnyObjectByType<WorkshopSession>();
        Assert.IsTrue(session.IsProgressReady,session.SaveStatus);
        arrival=session.Arrival;
        post=GameObject.Find("C-07 • Диспетчерская").transform;
        Assert.AreEqual(7,arrival.Progress.isolatedFeeds);
        Assert.IsFalse(session.Opening.MainLightOn);
        vent=Object.FindAnyObjectByType<VentilationSwitch>();
        Assert.IsFalse(vent.IsOn);
        Assert.That(arrival.ActionFor(GameObject.Find("TerminalHousing").GetComponent<Collider>()),
            Does.Contain("обесточен"));
        Use("Shutter");
        yield return new WaitForSeconds(.84f);
        Use("Breaker1");
        Assert.AreEqual(5,arrival.Progress.isolatedFeeds);
        Assert.IsFalse(session.Opening.MainLightOn);
        Use("Breaker0");
        Assert.IsTrue(session.Opening.MainLightOn);
        Assert.IsFalse(vent.IsOn);
        Use("Breaker2");
        Assert.AreEqual(0,arrival.Progress.isolatedFeeds);
        Assert.IsTrue(vent.IsOn);
    }

    [UnityTest]
    public IEnumerator RoundTopHasNoRectangularOverhang()
    {
        yield return null;
        var bench=Object.FindAnyObjectByType<Workbench>().transform;
        Physics.SyncTransforms();
        bool Surface(float x,float z)
        {
            var start=bench.TransformPoint(x,1.45f,z);
            foreach(var hit in Physics.RaycastAll(start,Vector3.down,.63f))
                if(hit.collider.transform.IsChildOf(bench) && hit.collider.name is "TableTop" or "ServiceMat")
                    return true;
            return false;
        }
        Assert.IsFalse(Surface(1.65f,.92f));
        Assert.IsTrue(Surface(0,1.55f));
        Assert.IsTrue(Surface(0,0));
        var island = GameObject.Find("Верстак 03 • круглый дуб").transform;
        Assert.That(Vector3.Distance(bench.position,island.position),Is.LessThan(.001f));
        Bounds Finish(string part,string texture)
        {
            var renderer = island.Find("Island_"+part).GetComponent<MeshRenderer>();
            Assert.IsTrue(renderer.enabled);
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                var material = renderer.sharedMaterial;
                Assert.IsTrue(material.shader.isSupported,part);
                Assert.AreEqual(texture,material.GetTexture("_BaseMap").name);
            }
            return renderer.bounds;
        }
        var oak = Finish("dark","BenchOak");
        var rubber = Finish("workmat","BenchMat");
        var column = Finish("steelbody","BenchSteel");
        Assert.AreEqual(3.51f,oak.size.x,.002f);
        Assert.AreEqual(1.101f,oak.max.y-bench.position.y,.002f);
        Assert.AreEqual(.002f,rubber.max.y-oak.max.y,.001f);
        Assert.AreEqual(bench.position.x,column.center.x,.002f);
        Assert.AreEqual(bench.position.z,column.center.z,.002f);
        Assert.IsFalse(bench.Find("Joinery/A-02").gameObject.activeInHierarchy);
    }
}
#endif
