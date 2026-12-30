#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed partial class CoastalWorkshopTests
{
    [UnityTest]
    public IEnumerator EntryBoltReversesClearsTheOpeningAndSurvivesReload()
    {
        var centre = new Vector3(-2.72f,0,-6.7f);
        void Stand(float x,float z)
        {
            body.enabled = false;
            body.transform.position = centre + new Vector3(x,.02f,z);
            body.enabled = true;
            Physics.SyncTransforms();
        }
        Collider Grip() => GameObject.Find("Шпингалет 09").GetComponent<Collider>();
        float Angle() => Quaternion.Angle(GameObject.Find("Ось малой створки").transform.localRotation,Quaternion.identity);
        yield return MainMenuFlowTests.PackAndRide(body.GetComponent<PlayerController>());
        var arrival = session.Arrival;
        var door = session.Opening.EntryDoor;
        Assert.IsEmpty(arrival.ActionFor(Grip()));
        Stand(.1f,-1.36f);
        arrival.Interact(door.GetComponent<Collider>());
        yield return new WaitForSeconds(2);
        Assert.IsTrue(arrival.Progress.unlocked);
        Stand(-.45f,1.32f);
        Assert.IsTrue(door.TryToggle(body));
        yield return new WaitForSeconds(.8f);
        var handle = Grip();
        MainMenuFlowTests.LookAt(body.GetComponent<PlayerController>(),handle.bounds.center);
        yield return null;
        Assert.IsTrue(Physics.Raycast(view.transform.position,view.transform.forward,out var hit,2f));
        Assert.AreEqual(handle,hit.collider);
        Assert.IsNotEmpty(arrival.ActionFor(handle));
        arrival.Interact(handle);
        yield return new WaitForSeconds(.42f);
        Assert.That(Angle(),Is.InRange(.5f,87.5f));
        var upper = GameObject.Find("Верхняя тяга").transform;
        Assert.That(upper.localPosition.y,Is.LessThan(-.04f));
        arrival.Interact(handle);
        yield return new WaitForSeconds(1);
        Assert.That(Angle(),Is.LessThan(.1f));
        Assert.That(upper.localPosition.y,Is.Zero.Within(.001f));
        Assert.That(door.OpenFraction,Is.LessThan(.01f));
        arrival.Interact(handle);
        yield return new WaitForSeconds(1);
        Assert.That(Angle(),Is.EqualTo(88).Within(.1f));

        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        body = Object.FindAnyObjectByType<PlayerController>().GetComponent<CharacterController>();
        Assert.IsTrue(session.IsProgressReady, session.SaveStatus);
        arrival = session.Arrival;
        Assert.IsTrue(arrival.Progress.serviceWingOpen);
        Assert.That(Angle(),Is.EqualTo(88).Within(.1f));
        // Walk into a clear passage. With the main door closed the controller
        // is pushed out of the sweep before the small leaf starts to move.
        door = session.Opening.EntryDoor;
        Stand(.05f,-1.36f);
        if (door.OpenFraction < .01f) Assert.IsTrue(door.TryToggle(body));
        yield return new WaitForSeconds(.8f);
        Assert.That(door.OpenFraction,Is.GreaterThan(.99f));
        Stand(-.205f,-.115f);
        yield return null;
        Assert.That((body.transform.position-centre).x,Is.EqualTo(-.205f).Within(.04f));
        arrival.Interact(Grip());
        Assert.IsFalse(arrival.Progress.serviceWingOpen);
        yield return new WaitForSeconds(1);
        Assert.That(Angle(),Is.GreaterThan(1),
            $"The leaf must stop before touching the player at {body.transform.position-centre} (r={body.radius})");
        Assert.That((body.transform.position-centre).x,Is.EqualTo(-.205f).Within(.04f),"Do not push the player");
        Stand(-.45f,1.32f);
        yield return new WaitForSeconds(1);
        Assert.That(Angle(),Is.LessThan(.1f));
    }
}
#endif
