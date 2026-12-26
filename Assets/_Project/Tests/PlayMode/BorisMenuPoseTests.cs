using System.Collections;
using System.Linq;
using System.Reflection;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class BorisMenuPoseTests
{
    [UnityTest]
    public IEnumerator IdleKeepsBothFeetPlantedAndClearsTheServiceWindow()
    {
        MenuWorkshopViewTests.Seed(18.75f, .86f);
        yield return SceneManager.LoadSceneAsync("main_menu");
        yield return MenuWorkshopViewTests.WaitForRoom();
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        var boris = session.Companion;
        var body = boris.InspectionPivot;
        var arm = body.Find("Left shoulder mount").GetComponent<BorisMount>().Part;
        var other = body.Find("ShoulderPivot");
        var view = Camera.main;
        view.aspect = 16f / 9;
        yield return null;
        var parts = arm.GetComponentsInChildren<Renderer>();
        var feet = body.GetComponentsInChildren<Transform>().Where(f => f.name == "Foot").ToArray();
        Assert.That(feet.Length, Is.EqualTo(2));
        var planted = feet.Select(f => new Pose(f.position, f.rotation)).ToArray();
        // C-07 hides the old conveyor cabinet. Measure the active counter's
        // collision boundary at Boris's station, not the previous window mesh.
        var counter = GameObject.Find("Рабочее место приёмщика").GetComponent<BoxCollider>();
        Assert.That(counter.enabled, Is.True);
        Assert.That(arm.position.z, Is.InRange(counter.bounds.min.z, counter.bounds.max.z));
        float edge = counter.bounds.max.x;

        // Sample both looks, including the greeting, without waiting on real frame timing.
        var sample = (System.Action<float>)typeof(BorisWalk)
            .GetMethod("PoseInMenu", BindingFlags.Instance | BindingFlags.NonPublic)
            .CreateDelegate(typeof(System.Action<float>), boris.Walk);
        sample(0);
        var start = new Pose(body.position, body.rotation);
        var gaze = boris.TalkAnchor.rotation;
        var left = arm.localRotation;
        var right = other.localRotation;
        float gap = float.PositiveInfinity;
        var label = GameObject.Find("MenuCanvas").GetComponentInChildren<Text>();
        for (int frame = 0; frame <= 19 * 30; frame++)
        {
            sample(frame / 30f);
            foreach (var part in parts) gap = Mathf.Min(gap, part.bounds.min.x - edge);
            for (int i = 0; i < feet.Length; i++)
            {
                Assert.That(Vector3.Distance(feet[i].position, planted[i].position), Is.LessThan(.0001f));
                Assert.That(Quaternion.Angle(feet[i].rotation, planted[i].rotation), Is.LessThan(.1f));
            }
            if (frame == 46)
            {
                Assert.That(Quaternion.Angle(other.localRotation, right), Is.GreaterThan(90));
                MainMenuFlowTests.SaveFrame(view, label, "boris-greeting", true);
            }
            if (frame == 150)
            {
                Assert.That(Quaternion.Angle(boris.TalkAnchor.rotation, gaze), Is.InRange(35f, 40f));
                Assert.That(Vector3.Distance(body.position, start.position), Is.GreaterThan(.03f));
                MainMenuFlowTests.SaveFrame(view, label, "boris-shift", true);
            }
            if (frame == 342)
            {
                Assert.That(Quaternion.Angle(arm.localRotation, left), Is.GreaterThan(15));
                MainMenuFlowTests.SaveFrame(view, label, "boris-grip", true);
            }
        }
        Debug.Log($"Minimum clearance from Boris to the C-07 counter collider: {gap * 100:F1} cm.");
        Assert.That(gap, Is.GreaterThan(.05f));
        Assert.That(Vector3.Distance(body.position, start.position), Is.LessThan(.0001f));
        Assert.That(Quaternion.Angle(body.rotation, start.rotation), Is.LessThan(.1f));

        var raisedArm = other.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
        Assert.That(raisedArm, Is.Not.Empty);
        foreach (float aspect in new[] { 5f / 4, 4f / 3, 16f / 10, 16f / 9, 21f / 9 })
        {
            view.aspect = aspect;
            yield return null;
            float rightEdge = 0;
            for (int frame = 0; frame <= 96; frame++)
            {
                sample(frame / 30f);
                foreach (var part in raisedArm)
                    rightEdge = Mathf.Max(rightEdge, ProjectRightEdge(view, part));
            }
            Assert.That(rightEdge, Is.LessThan(.99f), $"Hand clipped at aspect {aspect:F3}");
        }
        view.ResetAspect();
    }

    static float ProjectRightEdge(Camera view, Renderer part)
    {
        var bounds = part.localBounds;
        float edge = 0;
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                (i & 2) == 0 ? bounds.min.y : bounds.max.y, (i & 4) == 0 ? bounds.min.z : bounds.max.z);
            edge = Mathf.Max(edge, view.WorldToViewportPoint(part.transform.TransformPoint(corner)).x);
        }
        return edge;
    }
}
