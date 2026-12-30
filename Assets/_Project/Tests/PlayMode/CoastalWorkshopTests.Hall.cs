#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

public sealed partial class CoastalWorkshopTests
{
    [UnityTest]
    public IEnumerator GalleryEndStaysVisibleAndBothCoversStayLocked()
    {
        var master=body.GetComponent<PlayerController>();
        yield return MainMenuFlowTests.PackAndRide(master);
        yield return new WaitForSeconds(.62f);
        var model=GameObject.Find("Переход А1").transform;
        void Stand(Vector3 local,Vector3 aim)
        {
            body.enabled=false;
            body.transform.position=model.TransformPoint(local);
            body.enabled=true;
            Physics.SyncTransforms();
            MainMenuFlowTests.LookAt(master,model.TransformPoint(aim));
        }

        // The hall uses its own draw distance only for this camera pass.
        // Looking down the aisle must never reveal the coastal skybox.
        Stand(new(2.19f,.04f,-4.88f),new(-42,1.5f,-4.88f));
        yield return null;
        var gallery=model.Find("WestGallery").GetComponent<MeshRenderer>();
        float before=view.farClipPlane;
        float during=0;
        void Inspect(ScriptableRenderContext context,Camera cam)
        {
            if(cam==view) during=cam.farClipPlane;
        }
        RenderPipelineManager.beginCameraRendering+=Inspect;
        try
        {
            view.Render();
        }
        finally
        {
            RenderPipelineManager.beginCameraRendering-=Inspect;
        }
        Assert.Greater(during,view.transform.position.x-gallery.bounds.min.x);
        Assert.AreEqual(before,view.farClipPlane);

        var pin=new Vector3(-.04f,0,.39f);
        foreach (float z in new[]{-1.965f,-.940f})
        {
            Stand(new(1.995f,.04f,z),new(3.363f,1.462f,z));
            yield return null;
            Assert.IsTrue(Physics.Raycast(view.transform.position,view.transform.forward,out var hit,1.65f,
                ~(1<<body.gameObject.layer),QueryTriggerInteraction.Ignore));
            Assert.AreEqual("Проверить крышку",session.Arrival.ActionFor(hit.collider));
            var lid=hit.collider.transform;
            Assert.AreEqual(1,lid.GetComponents<Collider>().Length,
                "Every ray must hit the same interaction target on a cover");
            var start=lid.position;
            var hinge=lid.TransformPoint(pin);
            var mouse=Mouse.current.leftButton;
            input.Press(mouse,queueEventOnly:true);
            yield return null;
            input.Release(mouse,queueEventOnly:true);
            float deflection=0;
            float until=Time.time+.46f;
            do
            {
                yield return null;
                deflection=Mathf.Max(deflection,Vector3.Distance(start,lid.position));
                Assert.Less(Vector3.Distance(hinge,lid.TransformPoint(pin)),.00002f);
            } while(Time.time<until);
            Assert.That(deflection,Is.InRange(.0001f,.005f));
            Assert.Less(Vector3.Distance(start,lid.position),.00001f);
            Assert.IsTrue(session.Arrival.Progress.caseCarried);
        }
    }

    [UnityTest]
    public IEnumerator DispatchHasAThroughAisleWithBothDoorsOpen()
    {
        var master=body.GetComponent<PlayerController>();
        yield return MainMenuFlowTests.PackAndRide(master);
        yield return new WaitForSeconds(.62f);
        var post=GameObject.Find("C-07 • Диспетчерская").transform;
        var shutter=post.Find("Shutter");
        var cover=post.Find("Apron");
        var entry=post.Find("Door");
        var chair=post.Find("Chair").GetComponent<Renderer>().bounds;
        var board=post.Find("Box");
        Assert.Greater(board.position.x-chair.max.x,.9f);
        void Walk(float x,float z)
        {
            Physics.SyncTransforms();
            var destination=post.TransformPoint(x,0,z);
            var delta=Vector3.ProjectOnPlane(destination-body.transform.position,Vector3.up);
            int steps=Mathf.Max(1,Mathf.CeilToInt(delta.magnitude/.045f));
            for(int i=0;i<steps;i++)body.Move(delta/steps);
            var here=post.InverseTransformPoint(body.transform.position);
            Assert.Less(Vector2.Distance(new(here.x,here.z),new(x,z)),.045f,
                $"Passage to {x},{z} obstructed at {here}");
        }
        void Reach(Transform target,bool use, Collider part=null)
        {
            var c=part ? part : target.GetComponent<Collider>();
            Physics.SyncTransforms();
            var eye=view.transform.position;
            Assert.IsTrue(Physics.Raycast(eye,c.bounds.center-eye,out var hit,1.85f,
                ~(1<<body.gameObject.layer),QueryTriggerInteraction.Ignore),target.name);
            Assert.AreEqual(c,hit.collider,target.name);
            Assert.IsNotEmpty(session.Arrival.ActionFor(hit.collider));
            if(use)session.Arrival.Interact(hit.collider);
        }
        Walk(1.17f,-4.88f);
        Walk(.48f,-1.24f);
        yield return null;
        Reach(entry,true);
        yield return new WaitForSeconds(.89f);
        Walk(-2.71f,-1.24f);
        MainMenuFlowTests.LookAt(master,board.position);
        yield return null;
        Reach(shutter,true);
        yield return new WaitForSeconds(.82f);
        var leaf=shutter.GetComponent<Collider>();
        Assert.That(Quaternion.Angle(shutter.localRotation,Quaternion.identity),Is.InRange(1f,100f));
        Assert.That(session.Arrival.ActionFor(leaf),Does.Contain("Шаг назад"));
        Assert.IsFalse(Physics.ComputePenetration(leaf,shutter.position,shutter.rotation,
            body,body.transform.position,body.transform.rotation,out _,out _));
        session.Arrival.Interact(leaf);
        yield return new WaitForSeconds(.82f);
        Assert.Less(Quaternion.Angle(shutter.localRotation,Quaternion.identity),.1f);
        Reach(shutter,true);
        yield return new WaitForSeconds(.82f);
        // Moving back resumes the same swing, with no extra click or camera warp.
        Walk(-2.71f,-1.59f);
        yield return new WaitForSeconds(.84f);
        Assert.That(Quaternion.Angle(shutter.localRotation,Quaternion.identity),Is.EqualTo(165f).Within(.1f));
        for(int i=0;i<3;i++)Reach(post.Find("Breaker"+i),false);
        // The four rails and two side stiles must all work, both while
        // installed and after the plate has parked to the left of the box.
        var rails=cover.GetComponents<Collider>();
        Assert.AreEqual(6,rails.Length);
        var installed=cover.localPosition;
        foreach(var rail in rails)
        {
            Reach(cover,true,rail);
            yield return new WaitForSeconds(.82f);
            Assert.Less(cover.localPosition.x,board.localPosition.x-.9f);
            for(int i=0;i<3;i++)Reach(post.Find("Breaker"+i),false);
            Reach(cover,true,rail);
            yield return new WaitForSeconds(.82f);
            Assert.Less(Vector3.Distance(cover.localPosition,installed),.001f);
        }
        Walk(-2.71f,-1.24f);
        Walk(.47f,-1.24f);
        Walk(-2.71f,-1.24f);
        Walk(-2.71f,-1.59f);
        yield return null;
        Reach(shutter,true);
        yield return new WaitForSeconds(.84f);
        Assert.Less(Quaternion.Angle(shutter.localRotation,Quaternion.identity),.1f);
        Assert.IsTrue(session.Arrival.Progress.caseCarried);
    }
}
#endif
