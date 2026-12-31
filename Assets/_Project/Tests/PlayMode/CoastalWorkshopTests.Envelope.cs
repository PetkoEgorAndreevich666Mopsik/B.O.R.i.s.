#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class CoastalWorkshopTests
{
    [UnityTest]
    public IEnumerator ConcreteAndLocalExtractionFollowTheFittedTable()
    {
        yield return OpenLineDay(5);
        var shell = GameObject.Find("C-07 • ремонтная мастерская");
        Assert.IsNotNull(shell);
        foreach (Transform t in shell.transform.parent)
            if (t.name is "Column" or "Wall rib" or "Conduit" or "Overhead conduit" or "Roof truss" or "Floor joint")
                Assert.IsFalse(t.GetComponent<Renderer>().enabled,t.name);
        foreach (var id in new[]{"Floor","East wall","Service wall","Treads_urethane","Crown_plaster","LeftRibs_stone","RightRibs_stone"})
        {
            var r = GameObject.Find(id).GetComponent<Renderer>();
            var m = r.sharedMaterial;
            Assert.AreEqual("BORis/C07 concrete",m.shader.name,id);
            Assert.IsFalse(ShaderUtil.ShaderHasError(m.shader),id);
            Assert.IsTrue(m.shader.isSupported && r.enabled);
            foreach (string key in new[]{"_Relief","_Rough","_BaseMap"})
                Assert.IsNotNull(m.GetTexture(key),id+" "+key);
            if (!id.Contains("Ribs")) continue;
            Assert.That(r.bounds.size.z,Is.EqualTo(8.91f).Within(.003f));
            Assert.That(r.bounds.size.x,Is.EqualTo(1.858f).Within(.003f));
            Assert.That(r.bounds.min.y,Is.EqualTo(3.715f).Within(.003f));
        }
        var wall = GameObject.Find("Service wall").GetComponent<Renderer>().bounds;
        Bounds Piece(string name) => GameObject.Find(name).GetComponent<Renderer>().bounds;
        var socket = Piece("Feed_bone");
        var cap = Piece("Blind_iron");
        Assert.That(Piece("Feed_cast").min.x,Is.EqualTo(wall.max.x).Within(.002f));
        Assert.That(cap.center.z,Is.EqualTo(2.553f).Within(.002f));
        var fan = Object.FindAnyObjectByType<VentilationSwitch>();
        var button = fan.GetComponent<Collider>();
        Assert.IsFalse(button.enabled);
        Assert.IsNull(GameObject.Find("Dial_oxide"));
        shell.SendMessage("SetWorkstationDressing",true);
        yield return null;
        Assert.IsNull(GameObject.Find("Blind_iron"));
        Assert.AreEqual(socket,Piece("Feed_bone"));
        Assert.IsTrue(Piece("Fitout_alloy").Intersects(cap));
        Assert.IsTrue(button.enabled);
        Assert.That(button.bounds.Contains(Piece("Dial_oxide").center));
        var effect=GameObject.Find("Extractor intake particles").GetComponent<ParticleSystem>();
        var motor=Object.FindAnyObjectByType<WorkshopAmbience>().transform.Find("Ventilation").GetComponent<AudioSource>();
        var indicator=fan.transform.Find("Power indicator").GetComponent<Renderer>();
        Assert.Less(Vector3.Distance(motor.transform.position,effect.transform.position),.02f);
        Assert.IsFalse(fan.IsOn);
        // Bring the player from the aisle to the stool. The old eye point
        // (-3.54, 2.38) embedded the controller's shoulder in the pleats.
        foreach (bool open in new[]{true,false})
        {
            if (!open)
            {
                session.Opening.Interact(GameObject.Find("Curtain pull").GetComponent<Collider>());
                yield return new WaitForSeconds(1);
            }
            Assert.AreEqual(open ? 1f : 0f,session.Opening.CurtainProgress);
            body.enabled=false;
            body.transform.position=new Vector3(-2.63f,.04f,open ? 1.74f : 1.98f);
            body.enabled=true;
            yield return null;
            body.Move(Vector3.left*.74f);
            Assert.That(body.transform.position.x,Is.EqualTo(-3.37f).Within(.05f));
            MainMenuFlowTests.LookAt(body.GetComponent<PlayerController>(),button.bounds.center);
            yield return null;
            yield return null;
            var eye=view.transform;
            Assert.IsTrue(Physics.Raycast(eye.position,eye.forward,out var hit,1.9f,
                ~(1<<body.gameObject.layer),QueryTriggerInteraction.Ignore));
            Assert.AreSame(button,hit.collider,hit.collider.name);
            var before=fan.transform.rotation;
            PlayInput.Set(Mouse.current.leftButton,true);
            yield return null;
            yield return null;
            PlayInput.Set(Mouse.current.leftButton,false);
            yield return null;
            yield return null;
            Assert.AreEqual(open,fan.IsOn,"6A did not respond to the player");
            if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("BORIS_EVIDENCE")))
            {
                var hint=System.Array.Find(Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include), t => t.name=="Hint");
                MainMenuFlowTests.SaveFrame(view,hint,open ? "vent-on" : "vent-off");
            }
            Assert.Greater(Quaternion.Angle(before,fan.transform.rotation),60);
            Assert.AreEqual(open,indicator.enabled && indicator.gameObject.activeInHierarchy);
            Assert.AreEqual(open,effect.isPlaying);
            Assert.AreEqual(open,motor.isPlaying);
            if (open)
            {
                Assert.IsFalse(motor.mute);
                Assert.Greater(motor.volume,0f);
                Assert.IsNotNull(motor.clip);
            }
        }
        shell.SendMessage("SetWorkstationDressing",false);
        Assert.IsFalse(effect.isPlaying);
        Assert.IsFalse(button.enabled);
        Assert.IsNotNull(GameObject.Find("Blind_iron"));
    }
}
#endif
