using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
#if UNITY_EDITOR
using BORis;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#endif

internal static class LampGesture
{
    // Replay the player's stroke, including the return before release.
    // A click alone or a second crossing must not change the contact.
    internal static IEnumerator Pull(Vector2 point)
    {
        var lamp = GameObject.Find("TaskLight").GetComponent<Light>();
        var handle = GameObject.Find("Workbench lamp switch").transform;
        var source = lamp.transform.position;
        bool before = lamp.enabled;
        yield return PlayInput.Gesture(true,point);
        Assert.AreEqual(before,lamp.enabled);
        float height = handle.position.y;
        PlayInput.Move(Mouse.current,point - Vector2.up * (.015f * Screen.height));
        yield return null;
        yield return null;
        Assert.AreEqual(before,lamp.enabled);
        Assert.Less(handle.position.y,height);
        PlayInput.Move(Mouse.current,point - Vector2.up * (.065f * Screen.height));
        yield return null;
        yield return null;
        Assert.AreNotEqual(before,lamp.enabled);
        Assert.AreEqual(source,lamp.transform.position);
        PlayInput.Move(Mouse.current,point);
        yield return null;
        yield return null;
        PlayInput.Move(Mouse.current,point - Vector2.up * (.065f * Screen.height));
        yield return null;
        yield return null;
        Assert.AreNotEqual(before,lamp.enabled);
        yield return PlayInput.Gesture(false);
        Assert.AreNotEqual(before,lamp.enabled);
    }
}

#if UNITY_EDITOR
public sealed partial class CoastalWorkshopTests
{
    [UnityTest]
    public IEnumerator GamepadPullInAisleCancelsOnPauseAndSwitchesOncePerHold()
    {
        yield return OpenLineDay(5);
        var player = body.GetComponent<PlayerController>();
        var bench = Object.FindAnyObjectByType<Workbench>().transform;
        var handle = GameObject.Find("Workbench lamp switch").GetComponent<Collider>();
        var lamp = GameObject.Find("TaskLight").GetComponent<Light>();
        var pad = InputSystem.AddDevice<Gamepad>();
        var restore = PlayInput.UseHoldMode();
        try
        {
            body.enabled = false;
            body.transform.position = bench.TransformPoint(0,.04f,-2.15f);
            body.enabled = true;
            yield return null;
            MainMenuFlowTests.LookAt(player,handle.bounds.center);
            yield return null;
            Assert.IsTrue(Physics.Raycast(view.transform.position,view.transform.forward,out var hit,3f,
                ~(1 << body.gameObject.layer),QueryTriggerInteraction.Ignore));
            Assert.AreSame(handle,hit.collider);
            Assert.IsFalse(lamp.enabled);

            // A tap is too short. Pausing partway through a second pull
            // must discard it even if the same button stays down on resume.
            PlayInput.Set(pad.buttonNorth,true);
            yield return null;
            PlayInput.Set(pad.buttonNorth,false);
            yield return null;
            Assert.IsFalse(lamp.enabled);
            float home = handle.transform.position.y;
            PlayInput.Set(pad.buttonNorth,true);
            yield return null;
            yield return null;
            Assert.Less(handle.transform.position.y,home);
            for (int i = 0; i < 2; i++)
            {
                PlayInput.Set(Keyboard.current.pKey,true);
                yield return null;
                PlayInput.Set(Keyboard.current.pKey,false);
                yield return null;
                Assert.AreEqual(i == 0,Time.timeScale == 0);
                Assert.AreEqual(home,handle.transform.position.y,.001f);
            }
            yield return new WaitForSecondsRealtime(.3f);
            Assert.IsFalse(lamp.enabled);
            PlayInput.Set(pad.buttonNorth,false);
            yield return null;
            foreach (bool on in new[]{true,false})
            {
                MainMenuFlowTests.LookAt(player,handle.bounds.center);
                PlayInput.Set(pad.buttonNorth,true);
                yield return new WaitUntil(() => lamp.enabled == on,System.TimeSpan.FromSeconds(3),
                    () => Assert.Fail("Holding Interact did not reach the lamp detent"));
                yield return new WaitForSecondsRealtime(.34f);
                Assert.AreEqual(on,lamp.enabled,"A held button must not repeat");
                PlayInput.Set(pad.buttonNorth,false);
                yield return null;
                yield return new WaitForSecondsRealtime(.24f);
                Assert.AreEqual(on,lamp.enabled);
            }
        }
        finally
        {
            restore();
            InputSystem.RemoveDevice(pad);
        }
    }

    [UnityTest]
    public IEnumerator SixPassageLightsShareEntryAndKeepTheWorktopIndependent()
    {
        var lights = session.Opening.GetComponentsInChildren<Light>(true);
        var ceiling = System.Array.FindAll(lights,l => l.name is "Ceiling downlight" or "Main ceiling light");
        var entry = GameObject.Find("Свет порога").GetComponent<Light>();
        var shelf = GameObject.Find("Under-shelf fixture").GetComponent<Light>();
        var task = GameObject.Find("TaskLight").GetComponent<Light>();
        var handle = GameObject.Find("Workbench lamp switch").GetComponent<Collider>();
        var main = GameObject.Find("Main light switch").GetComponent<Collider>();
        var stock = GameObject.Find("Stock switch").GetComponent<Collider>();
        var socket = GameObject.Find("Ceiling cord socket").GetComponent<Renderer>();
        var guide = GameObject.Find("Cord guide").GetComponent<Renderer>();
        var cord = GameObject.Find("Lamp cord").GetComponent<Renderer>();
        var dome = GameObject.Find("Купол • 57/02").GetComponent<Renderer>();
        Assert.AreEqual(6,ceiling.Length);
        Assert.That(socket.bounds.max.y,Is.EqualTo(3.70f).Within(.002f));
        Assert.That(dome.bounds.size.x,Is.InRange(.75f,.78f));
        Assert.IsNotNull(dome.sharedMaterial.GetTexture("_BaseMap"));
        Assert.IsTrue(guide.bounds.Intersects(cord.bounds));
        Assert.IsTrue(cord.bounds.Intersects(handle.bounds));
        Assert.That(Vector3.ProjectOnPlane(socket.bounds.center-task.transform.position,Vector3.up).magnitude,
            Is.LessThan(.001f));
        Assert.IsFalse(entry.enabled || shelf.enabled || task.enabled);
        session.Opening.Interact(main);
        yield return null;
        Assert.IsTrue(entry.isActiveAndEnabled);
        foreach (float x in new[] {-4.04f,5.44f})
        foreach (float z in new[] {-4.74f,-1.8f,1.14f})
        {
            var at = new Vector3(x,3.605f,z);
            var source = System.Array.Find(ceiling,l => Vector3.Distance(l.transform.position,at)<.002f);
            Assert.IsNotNull(source,at.ToString());
            Assert.IsTrue(source.isActiveAndEnabled);
        }
        session.Opening.Interact(main);
        Assert.IsFalse(entry.enabled || shelf.enabled || task.enabled);
        session.Opening.Interact(handle);
        Assert.IsTrue(task.enabled);
        Assert.IsFalse(shelf.enabled);
        session.Opening.Interact(stock);
        Assert.IsTrue(shelf.isActiveAndEnabled);
        session.Opening.Interact(handle);
        Assert.IsFalse(task.enabled);
        Assert.IsTrue(shelf.isActiveAndEnabled);
        Assert.IsNotNull(GameObject.Find("Shelf diffuser"));
        Assert.IsNotNull(GameObject.Find("Купол • 57/02"));
        Assert.IsNull(GameObject.Find("Work light"));
    }

    [UnityTest]
    public IEnumerator IsolatedPendantAndStockKeepDifferentSwitchStatesAcrossReload()
    {
        yield return MainMenuFlowTests.PackAndRide(body.GetComponent<PlayerController>());
        yield return new WaitForSeconds(.62f);
        void Use(string path)
        {
            var target = GameObject.Find("C-07 • Диспетчерская").transform.Find(path).GetComponent<Collider>();
            Assert.IsNotEmpty(session.Arrival.ActionFor(target),path);
            session.Arrival.Interact(target);
        }
        Use("Shutter");
        yield return new WaitForSeconds(.84f);
        var handle = GameObject.Find("Workbench lamp switch").GetComponent<Collider>();
        session.Opening.Interact(handle);
        Use("Breaker0");
        Assert.IsFalse(GameObject.Find("TaskLight").GetComponent<Light>().enabled);
        Assert.That(session.Opening.ActionFor(handle),Does.Contain("Нет питания"));
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.IsTrue(session.IsProgressReady,session.SaveStatus);
        Use("Shutter");
        yield return new WaitForSeconds(.84f);
        var task = GameObject.Find("TaskLight").GetComponent<Light>();
        var shelf = GameObject.Find("Under-shelf fixture").GetComponent<Light>();
        Assert.IsFalse(task.enabled || shelf.enabled);
        Use("Breaker0");
        Assert.IsTrue(task.isActiveAndEnabled);
        Assert.IsFalse(shelf.enabled);
    }
}
#endif
