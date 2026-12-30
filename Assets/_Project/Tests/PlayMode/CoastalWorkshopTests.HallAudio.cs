#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

public sealed partial class CoastalWorkshopTests
{
    [UnityTest]
    public IEnumerator HallAudioFollowsTheMasterAcrossBothSills()
    {
        var model = GameObject.Find("Переход А1").transform;
        var master = body.GetComponent<PlayerController>();
        AudioSource Sound(string name) => model.Find(name).GetComponent<AudioSource>();
        var west = Sound("Западная галерея");
        var span = Sound("Пустой пролёт");
        var steel = Sound("Шаг по стали");
        var concrete = Sound("Шаг по бетону");
        var echoes = Sound("Отражение шагов");
        var loops = new[] { west, span, Sound("Воздух у кабины"), Sound("Решётка C-08"), Sound("Вытяжной канал C-08") };
        foreach (var source in loops)
        {
            Assert.IsFalse(source.isPlaying, source.name);
            Assert.IsTrue(source.clip && source.loop && !source.ignoreListenerPause, source.name);
        }

        yield return MainMenuFlowTests.PackAndRide(master);
        foreach (var source in loops) Assert.IsTrue(source.isPlaying, source.name);
        float inside = span.volume;
        Assert.Positive(inside);
        Assert.IsFalse(steel.isPlaying);

        var key = Keyboard.current.wKey;
        PlayInput.Set(key, true);
        bool tread = false, slab = false;
        float deadline = Time.time + 3;
        while (model.InverseTransformPoint(body.transform.position).z < -5 && Time.time < deadline)
        {
            yield return null;
            tread |= steel.isPlaying;
            slab |= concrete.isPlaying;
        }
        PlayInput.Set(key, false);
        yield return null;
        Assert.IsTrue(tread && slab, "Walk out of the car with W, steel first and concrete beyond the sill");
        Assert.Greater(span.volume, inside);
        Assert.IsTrue(echoes.isPlaying);
        var mix = WorkshopMix.Current;
        try
        {
            WorkshopMix.Apply(1, 1, 0, 1, 1);
            Assert.Zero(concrete.volume);
            Assert.Zero(echoes.volume);
            Assert.Positive(span.volume);
            WorkshopMix.Apply(1, 1, 1, 0, 1);
            Assert.Positive(concrete.volume);
            Assert.Positive(echoes.volume);
            foreach (var source in loops) Assert.Zero(source.volume);
        }
        finally
        {
            WorkshopMix.Apply(mix.master, mix.music, mix.effects, mix.ambience, mix.voices);
        }

        yield return new WaitForSeconds(.89f);
        Assert.IsFalse(concrete.isPlaying);
        Assert.IsTrue(echoes.isPlaying, "Stopping must leave a reverberant tail");
        float pan = west.panStereo;
        MainMenuFlowTests.LookAt(master, view.transform.position - Vector3.forward);
        yield return null;
        Assert.Less(west.panStereo * pan, 0, "Turning must exchange the sides of the gallery");
        Assert.IsFalse(concrete.isPlaying, "Turning in place must not trigger a footfall");

        void Place(float z)
        {
            body.enabled = false;
            body.transform.position = model.TransformPoint(0, .04f, z);
            body.enabled = true;
            Physics.SyncTransforms();
        }
        Place(1.7f);
        yield return null;
        foreach (var source in loops) Assert.IsFalse(source.isPlaying, source.name);
        Assert.IsFalse(echoes.isPlaying);
        Place(-4.88f);
        yield return null;
        foreach (var source in loops) Assert.IsTrue(source.isPlaying, source.name);
        Assert.IsFalse(concrete.isPlaying, "Restoring the player must not create a step");
        Assert.IsFalse(Sound("Отражение створок").isPlaying);
    }
}
#endif
