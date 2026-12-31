#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class CoastalWorkshopTests
{
    [UnityTest]
    public IEnumerator PanoramaHasThreeFixedPanesAndOneSafeSeawardLeaf()
    {
        yield return OpenLineDay(5);
        // RestorePosition rotates the Transform. The first fixed tick may
        // still be pending when the room finishes loading.
        Physics.SyncTransforms();
        var door = GameObject.Find("Sliding balcony door").GetComponent<WorkshopDoor>();
        var panel = door.GetComponent<BoxCollider>();
        Assert.AreEqual(1, door.OpenFraction, "Resume at the saved open stop");
        Assert.That(Vector3.Angle(door.transform.forward,Vector3.right),Is.LessThan(.1f));
        Assert.That(panel.bounds.min.z,Is.GreaterThan(3f));
        Assert.That(panel.bounds.max.z,Is.GreaterThan(5.3f));
        Assert.That(panel.bounds.center.x,Is.EqualTo(5.168f).Within(.002f));
        var openBounds = panel.bounds;
        int fixedCount = 0;
        foreach (Transform item in door.transform.parent)
        {
            if (!item.gameObject.activeInHierarchy || item.name != "Pane") continue;
            var bounds = item.GetComponent<Collider>().bounds;
            Assert.AreEqual(3f,bounds.center.z,.001f);
            if (bounds.center.x < 0) Assert.That(bounds.size.x,Is.InRange(2.4f,2.5f));
            else if (bounds.center.x < 3) Assert.That(bounds.size.x,Is.InRange(3.9f,4f));
            else Assert.That(bounds.size.x,Is.InRange(.54f,.58f));
            Assert.AreSame(item.GetComponent<Renderer>().sharedMaterial,
                door.transform.Find("Sliding pane").GetComponent<Renderer>().sharedMaterial);
            fixedCount++;
        }
        Assert.AreEqual(3,fixedCount);
        Assert.IsTrue(Physics.Raycast(new Vector3(1.39f,1.3f,1.88f),Vector3.forward,out var central,2f));
        Assert.AreEqual("Pane",central.collider.name,"No intermediate post in the centre pane");

        var control = session.Opening.GetComponent<CoastReveal>();
        Assert.AreSame(GameObject.Find("Curtain pull").GetComponent<Collider>(),control.Pendant);
        Assert.IsNull(GameObject.Find("Curtain pendant"));
        Assert.That(Vector3.Distance(control.Button,new Vector3(6.62f,1.24f,2.21f)),Is.LessThan(.01f));
        CheckWall("Curtain pull","East wall",Vector3.right,new Vector3(5.2f,1.65f,1.82f));
        var panelMesh = GameObject.Find("North pleated curtain").GetComponent<MeshFilter>().sharedMesh;
        Assert.AreEqual(panelMesh.vertexCount,panelMesh.uv.Length);

        void Stand(float x, float z)
        {
            body.enabled = false;
            body.transform.position = new Vector3(x,.04f,z);
            body.enabled = true;
            Physics.SyncTransforms();
        }

        void CheckReach(bool outer)
        {
            var handle = System.Array.Find(door.GetComponentsInChildren<BoxCollider>(),
                part => part.name == "Grab" && (part.transform.localPosition.z > 0) == outer);
            Assert.IsNotNull(handle);
            var eye = body.transform.position + Vector3.up*1.61f;
            Assert.IsTrue(Physics.Raycast(eye,handle.bounds.center-eye,out var hit,2.2f,
                ~(1 << body.gameObject.layer),QueryTriggerInteraction.Ignore));
            Assert.AreSame(handle,hit.collider,"The grip must be reachable from outside the swept sector");
        }

        // Occupy the middle of the swept sector away from both end stops.
        Stand(4.05f,4.19f);
        Assert.IsTrue(door.TryToggle(body));
        yield return new WaitForSeconds(1.1f);
        Assert.That(door.OpenFraction,Is.InRange(.45f,.9f));
        var stopped = door.OpenFraction;
        yield return new WaitForSeconds(.2f);
        Assert.AreEqual(stopped,door.OpenFraction);
        Assert.IsTrue(door.TryToggle(body),"Back away from a blocked closing swing");
        yield return new WaitForSeconds(1.1f);
        Assert.AreEqual(1,door.OpenFraction);
        Stand(4.05f,5.92f);
        CheckReach(false);
        Assert.IsTrue(door.TryToggle(body));
        yield return new WaitForSeconds(1.1f);
        Physics.SyncTransforms();
        Assert.AreEqual(0,door.OpenFraction);
        Assert.That(Vector3.Angle(door.transform.forward,Vector3.forward),Is.LessThan(.1f));
        Assert.That(panel.bounds.center.z,Is.EqualTo(3f).Within(.002f));
        Assert.That(door.transform.Find("Grab").position.x,Is.LessThan(3.1f));
        Stand(2.31f,4.18f);
        CheckReach(true);
        Assert.IsTrue(door.TryToggle(body));
        yield return new WaitForSeconds(1.1f);
        Physics.SyncTransforms();
        Assert.AreEqual(1,door.OpenFraction,"Even from the terrace the leaf opens outwards");
        Assert.That(Vector3.Angle(door.transform.forward,Vector3.right),Is.LessThan(.1f));
        Assert.That(Vector3.Distance(openBounds.center,panel.bounds.center),Is.LessThan(.002f));
    }
}
#endif
