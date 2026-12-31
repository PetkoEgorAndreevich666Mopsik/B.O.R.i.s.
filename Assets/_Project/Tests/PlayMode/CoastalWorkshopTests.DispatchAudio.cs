#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class CoastalWorkshopTests
{
    [UnityTest]
    public IEnumerator DispatchSoundsFollowTravelAndActualLoads()
    {
        var post = GameObject.Find("C-07 • Диспетчерская").transform;
        var hall = post.parent.Find("Переход А1/Пустой пролёт").GetComponent<AudioSource>();
        AudioSource Sound(string name) => post.Find(name).GetComponent<AudioSource>();
        void Use(string name)
        {
            var target = post.Find(name).GetComponent<Collider>();
            Assert.IsNotEmpty(session.Arrival.ActionFor(target), name);
            session.Arrival.Interact(target);
        }
        void Stand(float x, float z)
        {
            body.enabled = false;
            var spot = post.TransformPoint(x, 0, z);
            spot.y = body.transform.position.y;
            body.transform.position = spot;
            body.enabled = true;
            Physics.SyncTransforms();
        }

        var sources = post.GetComponentsInChildren<AudioSource>();
        Assert.AreEqual(20, sources.Length);
        foreach (var source in sources)
        {
            Assert.IsNotNull(source.clip, source.name);
            Assert.AreEqual(24000, source.clip.frequency);
            Assert.IsFalse(source.isPlaying);
        }
        yield return MainMenuFlowTests.PackAndRide(body.GetComponent<PlayerController>());
        yield return new WaitForSeconds(1f);
        Stand(-2.71f, -4.88f); // Alongside the glass, still outside.
        yield return null;
        float outside = hall.volume;
        Assert.Positive(outside);
        Stand(.54f, -1.18f);
        Use("Door");
        yield return new WaitForSeconds(.9f);
        Assert.IsTrue(Sound("DoorStop").isPlaying);
        Assert.AreEqual(outside, hall.volume, .001f);
        Stand(-2.71f, -1.24f);
        yield return new WaitForSeconds(.2f);
        Assert.AreEqual(.537f, hall.volume / outside, .01f);
        Assert.IsTrue(Sound("Clock").isPlaying);
        Assert.IsFalse(Sound("SupplyOn").isPlaying);
        Use("Shutter");
        yield return new WaitForSeconds(.7f);
        Assert.IsFalse(Sound("SwingOut").isPlaying);
        Assert.IsFalse(Sound("OpenStop").isPlaying);
        Assert.That(session.Arrival.ActionFor(post.Find("Shutter").GetComponent<Collider>()), Does.Contain("Шаг назад"));
        Use("Shutter");
        yield return new WaitForSeconds(.55f);
        Assert.IsTrue(Sound("Gasket").isPlaying);
        Assert.IsFalse(Sound("OpenStop").isPlaying);
        Stand(-2.71f, -1.59f);
        Use("Shutter");
        yield return new WaitForSeconds(.79f);
        Assert.IsTrue(Sound("OpenStop").isPlaying);

        // Exercise an installed extractor, independently of first-day progression.
        GameObject.Find("C-07 • ремонтная мастерская").SendMessage("SetWorkstationDressing",true);
        var vent = Object.FindAnyObjectByType<VentilationSwitch>();
        if (vent.IsOn) vent.Toggle();
        Use("Breaker2");
        yield return new WaitForSeconds(.14f);
        Use("Breaker2");
        yield return new WaitForSeconds(.14f);
        Assert.IsTrue(Sound("Toggle2").isPlaying);
        Assert.IsFalse(Sound("FanOn").isPlaying);
        vent.Toggle();
        Use("Breaker2");
        yield return new WaitForSeconds(.14f);
        Use("Breaker2");
        yield return new WaitForSeconds(.14f);
        Assert.IsTrue(Sound("FanOn").isPlaying);
        Use("Breaker1");
        yield return new WaitForSeconds(.14f);
        Use("Breaker1");
        yield return new WaitForSeconds(.14f);
        Assert.IsTrue(Sound("SupplyOn").isPlaying);
        Use("Breaker2");
        yield return null;
        Assert.IsFalse(Sound("FanOn").isPlaying);
        Assert.IsTrue(Sound("SupplyOn").isPlaying);

        var mix = WorkshopMix.Current;
        try
        {
            WorkshopMix.Apply(1, 1, 0, 1, 1);
            Assert.Positive(Sound("Clock").volume);
            Assert.Zero(Sound("Toggle1").volume);
            Assert.Zero(Sound("SupplyOn").volume);
            WorkshopMix.Apply(1, 1, 1, 0, 1);
            Assert.Zero(Sound("Clock").volume);
            Assert.Positive(Sound("Toggle1").volume);
            Assert.Positive(Sound("SupplyOn").volume);
        }
        finally { WorkshopMix.Apply(mix.master, mix.music, mix.effects, mix.ambience, mix.voices); }

        Stand(.54f, -7.5f);
        yield return null;
        Assert.IsFalse(Sound("Clock").isPlaying);
        Assert.IsFalse(Sound("Supply").isPlaying);
        Stand(-2.71f, -1.59f);
        yield return new WaitForSeconds(.3f);
        Assert.IsTrue(Sound("Clock").isPlaying);
        Assert.IsTrue(Sound("Supply").isPlaying);
        Assert.IsFalse(Sound("SupplyOn").isPlaying);
    }
}
#endif
