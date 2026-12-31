#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class CoastalWorkshopTests
{
    [UnityTest]
    public IEnumerator NookGrowsWithCompletedRepairs()
    {
        const string first = "01 • Первые вещи", collection = "02 • Коллекция находок", pier = "03 • Личный причал";
        Assert.IsNull(GameObject.Find("Calibration station"));
        Assert.IsNull(GameObject.Find("Calibration switch"));
        Assert.IsNull(GameObject.Find(first));
        Assert.IsNotNull(GameObject.Find("В процессе работы"));
        var clock = GameObject.Find("Shift panel").transform;
        Assert.That(clock.position.x, Is.EqualTo(-2.72f).Within(.01f));
        foreach (string item in new[] { "Shift clock", "Stencil shift" })
        {
            var canvas = GameObject.Find(item).transform;
            Assert.That(clock.InverseTransformPoint(canvas.position).z, Is.InRange(.133f,.15f));
            Assert.That(Vector3.Dot(canvas.forward,clock.forward), Is.LessThan(-.99f));
        }
        // Restoring a later day without paid orders should still show just the crate.
        yield return OpenLineDay(5);
        var boris = session.Companion;
        Assert.IsNotNull(boris);
        var root = GameObject.Find("Уголок Бориса • 49").transform;
        var toy = GameObject.Find("Бумажный кораблик").transform;
        var lantern = root.Find(first).GetComponentInChildren<Light>();
        var sconce = root.Find(pier).GetComponentInChildren<Light>(true);
        Assert.IsTrue(lantern.isActiveAndEnabled);
        Assert.IsFalse(sconce.isActiveAndEnabled);
        Assert.IsNull(GameObject.Find(collection));
        Assert.IsNull(GameObject.Find(pier));
        Assert.That(toy.localPosition.y, Is.EqualTo(.542f).Within(.001f));
        var finish = root.Find(first).GetComponent<Renderer>().sharedMaterial;
        foreach (string layer in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap" })
            Assert.IsNotNull(finish.GetTexture(layer),layer);
        CaptureReferences(detail:"49-01");

        var orders = typeof(WorkshopSession).GetProperty(nameof(WorkshopSession.CompletedOrders));
        orders.SetValue(session,1);
        yield return null;
        Assert.IsNotNull(GameObject.Find(collection));
        Assert.IsNull(GameObject.Find(pier));
        Assert.IsTrue(lantern.isActiveAndEnabled);
        Assert.That(toy.localPosition.y, Is.EqualTo(.542f).Within(.001f));
        CaptureReferences(detail:"49-02");

        orders.SetValue(session,3);
        yield return null;
        Assert.IsNotNull(GameObject.Find(pier));
        Assert.That(GameObject.Find("Бумажный кораблик").transform, Is.SameAs(toy));
        Assert.That(toy.localPosition.y, Is.EqualTo(1.049f).Within(.001f));
        Assert.IsFalse(lantern.isActiveAndEnabled);
        Assert.IsTrue(sconce.isActiveAndEnabled);
        Assert.AreSame(boris,session.Companion);
        Assert.IsTrue(boris.Walk.AtCounter);
        var wheel = GameObject.Find("Гребное колесо").transform;
        var angle = wheel.localRotation;
        yield return new WaitForSeconds(.14f);
        Assert.That(Quaternion.Angle(wheel.localRotation,angle), Is.GreaterThan(1f));
        CaptureReferences(detail:"49-03");
        CaptureReferences(detail:"48-wall");

        // Isolation affects the electrical sconce, not the portable lantern.
        var feeds = typeof(WorkshopOpening).GetMethod("RestoreFeeds",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        feeds.Invoke(session.Opening,new object[] { false,true });
        yield return null;
        Assert.IsFalse(sconce.isActiveAndEnabled);
        Assert.IsFalse(lantern.isActiveAndEnabled);
        feeds.Invoke(session.Opening,new object[] { true,true });
        yield return null;
        Assert.IsTrue(sconce.isActiveAndEnabled);
        foreach (var solid in root.GetComponentsInChildren<Collider>())
        {
            Assert.That(solid.bounds.max.z,Is.LessThan(-3f),solid.name);
            Assert.That(solid.bounds.min.x,Is.GreaterThan(5.9f),solid.name);
            Assert.IsFalse(solid.bounds.Contains(boris.InspectionPivot.position));
        }
    }
}
#endif
