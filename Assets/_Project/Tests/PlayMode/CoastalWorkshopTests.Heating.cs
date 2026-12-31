#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class CoastalWorkshopTests
{
    [UnityTest]
    public IEnumerator WinterHeatRunsWithAllLocalFeedsIsolated()
    {
        yield return MainMenuFlowTests.PackAndRide(body.GetComponent<PlayerController>());
        yield return new WaitForSeconds(.62f);
        var post = GameObject.Find("C-07 • Диспетчерская").transform;
        Collider Target(string path) => post.Find(path).GetComponent<Collider>();
        void Use(string path)
        {
            var target = Target(path);
            Assert.IsNotEmpty(session.Arrival.ActionFor(target), path);
            session.Arrival.Interact(target);
        }
        var cover = Target("Shutter");
        var breaker = Target("Breaker0");
        yield return new WaitUntil(() => !string.IsNullOrEmpty(session.Arrival.ActionFor(cover)),
            System.TimeSpan.FromSeconds(5), () => Assert.Fail("Cabinet unavailable"));
        Use("Shutter");
        yield return new WaitUntil(() => !string.IsNullOrEmpty(session.Arrival.ActionFor(breaker)),
            System.TimeSpan.FromSeconds(5), () => Assert.Fail("Cover did not clear the breakers"));
        var fan = GameObject.Find("C-07 • Обогрев").GetComponent<AudioSource>();
        // Exercise an installed extractor, independently of first-day progression.
        GameObject.Find("C-07 • ремонтная мастерская").SendMessage("SetWorkstationDressing",true);
        var extractor = Object.FindAnyObjectByType<VentilationSwitch>();
        var panel = GameObject.Find("North pleated curtain").GetComponent<MeshFilter>();
        var rest = panel.sharedMesh.vertices;
        Assert.AreNotSame(panel.sharedMesh, GameObject.Find("South pleated curtain").GetComponent<MeshFilter>().sharedMesh);
        Assert.IsFalse(fan.isPlaying);
        Assert.IsNotNull(fan.clip);
        Assert.IsTrue(fan.loop);
        Assert.Greater(fan.transform.position.y, 3.8f);

        // A cold day without precipitation, before the local light starts the shift clock.
        var day = typeof(WorkshopSession).GetProperty("Day");
        day.SetValue(session, 275);
        yield return new WaitForSeconds(1);
        float starting = fan.volume;
        Assert.IsTrue(fan.isPlaying);
        Assert.Greater(starting, 0);
        if (!extractor.IsOn) extractor.Toggle();
        Assert.IsTrue(extractor.IsOn);
        Use("Breaker0");
        Use("Breaker1");
        Use("Breaker2");
        yield return new WaitForSeconds(2.4f);
        Assert.AreEqual(7, session.Arrival.Progress.isolatedFeeds);
        Assert.IsFalse(extractor.IsOn);
        Assert.Greater(fan.volume, starting);
        Assert.IsFalse(fan.mute);
        var blown = panel.sharedMesh.vertices;
        int top = 0, hem = 0;
        for (int i = 1; i < rest.Length; i++)
        {
            if (rest[i].y > rest[top].y) top = i;
            if (rest[i].y < rest[hem].y) hem = i;
        }
        Assert.AreEqual(rest[top], blown[top]);
        Assert.That(blown[hem].x - rest[hem].x, Is.InRange(.001f, .037f));
        Assert.Zero(session.Opening.CurtainProgress);
        day.SetValue(session, 1);
        yield return new WaitForSeconds(3.3f);
        Assert.IsFalse(fan.isPlaying);
        Assert.Zero(fan.volume);
        CollectionAssert.AreEqual(rest, panel.sharedMesh.vertices);
    }
}
#endif
