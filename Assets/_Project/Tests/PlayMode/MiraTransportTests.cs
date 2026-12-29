using System;
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class MiraServiceTests
{
    [UnityTest]
    public IEnumerator MiraHoverOnlySeatsOnSecondClickAndCanBeSaved()
    {
        PlayerPrefs.SetInt(HoldModeKey, 1);
        var transport = session.Transport;
        var home = mira.transform.position;
        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        var view = player.View;
        var walkFov = view.fieldOfView;
        var controller = player.GetComponent<CharacterController>();
        var mat = bench.transform.Find("ServiceMat").GetComponent<Collider>();
        controller.enabled = false;
        player.transform.position = bench.transform.TransformPoint(0, .035f, -2.15f);
        controller.enabled = true;
        MainMenuFlowTests.LookAt(player, mat.bounds.center);
        transport.ReceiveRobot();
        Assert.That(transport.TryPickUp(out var reason), Is.True, reason);
        yield return new WaitForSeconds(1.25f);
        Assert.That(transport.IsAimingAtSupport, Is.True);
        Assert.That(transport.IsCarrying && !bench.HasRobot, Is.True);
        Assert.That(Vector3.Distance(mira.transform.position, home + Vector3.up * .085f), Is.LessThan(.02f));
        yield return PlayInput.Click();
        yield return new WaitUntil(() => !transport.IsCarrying, TimeSpan.FromSeconds(2), () => Assert.Fail("Landing stalled"));
        Assert.That(bench.HasRobot, Is.True);
        Assert.That(view.fieldOfView, Is.EqualTo(walkFov).Within(.001f));
        Assert.That(Vector3.Distance(mira.transform.position, home), Is.LessThan(.001f));
        Assert.That(session.TrySaveNow(out reason), Is.True, reason);
        yield return Load();
        Assert.That(bench.HasRobot && !session.Transport.IsCarrying, Is.True);
    }

    [UnityTest]
    public IEnumerator CrossingTheLampSwitchKeepsMiraReachableWithoutAnotherPickup()
    {
        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        player.GetComponent<InteractionController>().enabled = false;
        player.GetComponent<CharacterController>().enabled = false;
        var view = player.View;
        var transport = session.Transport;
        var home = mira.transform.position;
        var face = Array.Find(mira.InspectionPivot.GetComponentsInChildren<MeshRenderer>(), r => r.name == "Head");
        var mat = bench.transform.Find("ServiceMat").GetComponent<Collider>().bounds;
        var lamp = bench.transform.Find("TaskLight");
        var walkFov = view.fieldOfView;
        int prior = Time.captureFramerate;
        void Aim(Vector3 eye, Vector3 heading)
        {
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(heading));
            transport.PreviewDrop(new Ray(eye, heading), 3f);
            transport.Follow(view);
            Assert.That(view.fieldOfView, Is.EqualTo(walkFov).Within(.001f));
        }
        try
        {
            Time.captureFramerate = 40;
            foreach (var (offset, height) in new[] { (1.12f, .65f), (.7f, .65f), (0f, .65f), (1.12f, 1.65f) })
            {
                transport.ReceiveRobot();
                Assert.That(transport.TryPickUp(out var reason), Is.True, reason);
                var window = session.Window.transform;
                var start = transport.Reception.position + window.TransformDirection(1.25f, height, 1.65f);
                var facing = Quaternion.Euler(0, 41, 0) * -window.forward;
                var end = home + new Vector3(offset, 1.65f, -2.15f);
                for (int i = 0; i < 109; i++)
                {
                    Vector3 eye = Vector3.Lerp(start, end, (i - 8) / 58f);
                    Aim(eye, Vector3.Slerp(facing, Vector3.forward, i / 40f));
                    yield return null;
                    Assert.That(face.bounds.max.y, Is.LessThan(lamp.position.y - .1f));
                }
                Assert.That(Mathf.Abs(face.bounds.center.x - end.x), Is.LessThan(.6f), "Caught on the switch");
                for (int i = 0; i < 22; i++)
                {
                    Aim(end, lamp.position - end);
                    yield return null;
                    Assert.That(face.bounds.max.y, Is.LessThan(lamp.position.y - .1f));
                }
                var close = new Vector3(end.x, end.y, home.z - 1.6f);
                for (int i = 0; i < 54; i++)
                {
                    Aim(close, mat.center - close);
                    yield return null;
                }
                Assert.That(transport.IsAimingAtSupport, Is.True);
                Assert.That(Vector3.Distance(mira.transform.position, home + Vector3.up * .085f), Is.LessThan(.02f));
                transport.CancelCarry();
                Assert.That(view.fieldOfView, Is.EqualTo(walkFov).Within(.001f));
            }
        }
        finally
        {
            Time.captureFramerate = prior;
            transport.CancelCarry();
        }
    }

    [UnityTest]
    public IEnumerator MiraClawBlocksLandingEvenWithClearMatAndFreeCentre()
    {
        var transport = session.Transport;
        var claw = mira.InspectionPivot.GetComponentsInChildren<MeshRenderer>();
        var tip = Array.Find(claw, mesh => mesh.name == "OuterL");
        Assert.That(tip, Is.Not.Null);
        var home = mira.transform.position;
        var mat = bench.transform.Find("ServiceMat").GetComponent<Collider>();
        var ray = new Ray(mat.bounds.center + Vector3.up * .5f, Vector3.down);
        var obstruction = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstruction.transform.localScale = Vector3.one * .04f;
        obstruction.transform.position = tip.bounds.center;
        transport.ReceiveRobot();
        var start = mira.transform.position;
        Assert.That(transport.TryPickUp(out var reason), Is.True, reason);
        Physics.SyncTransforms();
        Assert.That(transport.PreviewDrop(ray, 1), Is.Null);
        Assert.That(transport.Blocked, Is.True);
        Assert.That(transport.TryDrop(ray, 1), Is.False);
        Assert.That(mira.transform.position, Is.EqualTo(start));
        Assert.That(transport.IsAtDelivery, Is.False);
        obstruction.SetActive(false);
        UnityEngine.Object.Destroy(obstruction);
        Assert.That(transport.TryPickUp(out reason), Is.True, reason);
        Assert.That(transport.PreviewDrop(ray, 1), Is.EqualTo(bench.transform));
        Assert.That(transport.TryDrop(ray, 1), Is.True);
        Assert.That(mira.transform.position, Is.EqualTo(home));
        yield return null;
    }
}
