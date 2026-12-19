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
        Assert.That(Vector3.Distance(mira.transform.position, home), Is.LessThan(.001f));
        Assert.That(session.TrySaveNow(out reason), Is.True, reason);
        yield return Load();
        Assert.That(bench.HasRobot && !session.Transport.IsCarrying, Is.True);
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
