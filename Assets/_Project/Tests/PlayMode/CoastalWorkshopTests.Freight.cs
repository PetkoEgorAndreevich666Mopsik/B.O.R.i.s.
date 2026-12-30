#if UNITY_EDITOR
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

public sealed partial class CoastalWorkshopTests
{
    AudioSource RideSound(string name)
    {
        var source = System.Array.Find(session.Arrival.GetComponents<AudioSource>(),
            s => s.clip && s.clip.name == name);
        Assert.IsNotNull(source, name);
        Assert.AreEqual(2, source.clip.channels, name);
        Assert.IsFalse(source.ignoreListenerPause, name);
        Assert.AreEqual(0f, source.spatialBlend, name);
        return source;
    }

    [UnityTest]
    public IEnumerator FreightTravelLoopsWithoutReplayingTheCutout()
    {
        var lift = RideSound("FreightLift");
        var air = RideSound("FreightShaft");
        Assert.IsTrue(lift.loop && air.loop);
        Assert.AreEqual(lift.clip.samples, air.clip.samples);
        Assert.That(lift.clip.length, Is.EqualTo(36 * 2.12f / 5.13f).Within(.0001f));
        yield return new WaitForSeconds(.25f);
        var mix = WorkshopMix.Current;
        try
        {
            WorkshopMix.Apply(1, 1, 0, 1, 1);
            Assert.Zero(lift.volume);
            Assert.Positive(air.volume);
            WorkshopMix.Apply(1, 1, 1, 0, 1);
            Assert.Zero(air.volume);
            Assert.Positive(lift.volume);
        }
        finally
        {
            WorkshopMix.Apply(mix.master, mix.music, mix.effects, mix.ambience, mix.voices);
        }
        var trip = RideSound("FreightTrip");
        var brake = RideSound("LiftBrake");
        yield return new WaitUntil(() => trip.isPlaying, System.TimeSpan.FromSeconds(9),
            () => Assert.Fail("Missing cutout"));
        yield return new WaitForSeconds(3.4f);
        float previous = lift.time;
        bool wrapped = false;
        float until = Time.realtimeSinceStartup + 11;
        while (Time.realtimeSinceStartup < until)
        {
            Assert.IsFalse(trip.isPlaying);
            Assert.IsFalse(brake.isPlaying);
            Assert.IsTrue(lift.isPlaying && air.isPlaying);
            float current = lift.time;
            if (current < previous) { wrapped = true; break; }
            previous = current;
            yield return null;
        }
        Assert.IsTrue(wrapped, "Waited past the last shaft bay without taking the case");
        yield return new WaitForSeconds(.25f);
        Assert.That(air.time, Is.EqualTo(lift.time).Within(.06f));
    }

    [UnityTest]
    public IEnumerator TakingCaseInDarknessCancelsRestart()
    {
        var arrival = session.Arrival;
        foreach (var name in new[] { "C-07 key", "Harbour print", "Lease" })
        {
            arrival.Interact(GameObject.Find(name).GetComponent<Collider>());
            yield return new WaitForSeconds(.73f);
            input.Press(Keyboard.current.enterKey, queueEventOnly: true);
            yield return null;
            input.Release(Keyboard.current.enterKey, queueEventOnly: true);
            yield return null;
            yield return new WaitForSeconds(.40f);
        }
        var works = RideSound("FreightFactory");
        yield return new WaitUntil(() => works.isPlaying, System.TimeSpan.FromSeconds(6),
            () => Assert.Fail("No ambient machinery in the dark"));
        var restart = RideSound("FreightRestart");
        var cabin = RideSound("FreightLift");
        var air = RideSound("FreightShaft");
        yield return new WaitForSeconds(.8f);
        arrival.Interact(GameObject.Find("Master's case").GetComponent<Collider>());
        yield return null;
        Assert.IsTrue(arrival.Progress.caseCarried);
        Assert.IsTrue(RideSound("LiftBrake").isPlaying);
        float until = Time.time + 3.6f;
        while (Time.time < until)
        {
            Assert.IsFalse(works.isPlaying || restart.isPlaying || cabin.isPlaying || air.isPlaying);
            yield return null;
        }
        Assert.IsFalse(RideSound("LiftBrake").isPlaying);
        Assert.IsNull(GameObject.Find("Lift gate"));
    }

    [UnityTest]
    public IEnumerator FreightButtonsReturnWithoutDivertingFirstShift()
    {
        var master=body.GetComponent<PlayerController>();
        var car=GameObject.Find("Lift cabin").transform;
        body.enabled=false;
        body.transform.position=car.TransformPoint(1.49f,.037f,-.49f);
        body.enabled=true;
        yield return null;
        for (int i=0; i<23; i++)
        {
            var button=car.Find(i<21 ? $"Площадка {(i==0?1:i*6):000}" : i==21 ? "Сброс" : "Ход");
            Assert.IsNotNull(button);
            var rest=button.localPosition;
            MainMenuFlowTests.LookAt(master,button.position);
            yield return null;
            input.Press(Mouse.current.leftButton,queueEventOnly:true);
            yield return null;
            yield return null;
            Assert.That(button.localPosition.z-rest.z,Is.EqualTo(.003f).Within(.0001f),button.name);
            input.Release(Mouse.current.leftButton,queueEventOnly:true);
            yield return null;
            yield return null;
            Assert.Less(Vector3.Distance(button.localPosition,rest),.0001f);
            Assert.IsTrue(car.Find("Выбранная площадка").gameObject.activeSelf);
        }
        Assert.IsFalse(session.Arrival.Progress.caseCarried);
    }

    [UnityTest]
    public IEnumerator FreightInterruptionStopsTheShaftAndCounterTogether()
    {
        var master = body.GetComponent<PlayerController>();
        var car = GameObject.Find("Lift cabin").transform;
        var structure = car.Find("Шахта/Связи");
        var lamp = car.Find("Шахта/Свет шахты");
        var dial = session.Opening.CorridorStart.Find("Needle");
        var drums = new System.Collections.Generic.List<Transform>();
        var keys = new System.Collections.Generic.List<Transform>();
        foreach(Transform child in car)
        {
            if (child.name=="Барабан") drums.Add(child);
            if (child.name.StartsWith("Площадка ") && !child.name.Contains("вызов")) keys.Add(child);
        }
        Assert.AreEqual(3,drums.Count);
        Assert.AreEqual(21,keys.Count);
        var steel=car.GetComponent<MeshRenderer>().sharedMaterial;
        var duct=GameObject.Find("Вытяжной канал C-08").GetComponent<AudioSource>();
        Assert.IsNotNull(duct.clip);
        Assert.IsFalse(duct.isPlaying);
        Assert.IsTrue(steel.shader.isSupported);
        Assert.AreEqual("BORis/Freight interior",steel.shader.name);
        var ceiling=car.Find("Canopy(Clone)").GetComponentInChildren<MeshRenderer>();
        Assert.AreEqual(steel,ceiling.sharedMaterial);
        Assert.That(ceiling.bounds.min.y,Is.InRange(2.58f,2.63f));
        Assert.AreEqual(4,structure.GetComponentsInChildren<MeshFilter>().Length,"Three bays plus the landing header");
        MainMenuFlowTests.LookAt(master,car.TransformPoint(0,1.32f,.92f));
        float DrawDepth()
        {
            float before=view.farClipPlane;
            float during=0;
            void ReadPlane(ScriptableRenderContext context,Camera camera)
            {
                if(camera==view)during=camera.farClipPlane;
            }
            RenderPipelineManager.beginCameraRendering+=ReadPlane;
            try { view.Render(); }
            finally { RenderPipelineManager.beginCameraRendering-=ReadPlane; }
            Assert.AreEqual(before,view.farClipPlane);
            return during;
        }
        Assert.That(DrawDepth(),Is.InRange(6.9f,7.1f));
        bool left=false, right=false;
        float until=Time.time+8.3f;
        while(lamp.gameObject.activeInHierarchy && Time.time<until)
        {
            var p=lamp.localPosition;
            if(p.y>.44f && p.y<1.81f && lamp.GetComponent<MeshRenderer>().enabled)
            {
                Assert.That(Mathf.Abs(p.x),Is.InRange(.32f,.5f));
                right|=p.x>0;
                left|=p.x<0;
            }
            yield return null;
        }
        Assert.IsTrue(right && left,"A fixture must pass each pane before the cutout");
        Assert.IsFalse(lamp.gameObject.activeInHierarchy);
        Assert.IsFalse(RideSound("FreightLift").isPlaying);
        Assert.IsFalse(RideSound("FreightShaft").isPlaying);
        Assert.IsTrue(RideSound("FreightTrip").isPlaying);
        Assert.IsTrue(RideSound("FreightFactory").isPlaying);
        var click = RideSound("FreightTorch");
        Assert.IsFalse(click.isPlaying);
        Assert.That(steel.GetFloat("_Supply"),Is.Zero);
        Assert.That(steel.GetFloat("_Torch"),Is.Zero);
        var still = structure.localPosition;
        var stopped = dial.localRotation;
        var digits = drums.ConvertAll(t=>t.localRotation);
        for (int i=0; i<3; i++)
        {
            var reading = Quaternion.Euler(-36 * (new[]{0,6,5})[i],0,0);
            Assert.Less(Quaternion.Angle(reading,digits[i]),.05f);
        }
        var beam=view.transform.Find("Фонарик").GetComponent<Light>();
        Assert.IsFalse(beam.enabled);
        yield return new WaitForSeconds(.79f);
        Assert.IsTrue(beam.enabled);
        Assert.IsTrue(click.isPlaying);
        foreach(bool expected in new[]{false,true})
        {
            input.Press(Keyboard.current.fKey,queueEventOnly:true);
            yield return null;
            input.Release(Keyboard.current.fKey,queueEventOnly:true);
            yield return null;
            Assert.AreEqual(expected,beam.enabled);
            Assert.IsTrue(click.isPlaying);
            Assert.AreEqual(expected ? 1f : 0f,steel.GetFloat("_Torch"));
        }
        Assert.AreEqual(still,structure.localPosition);
        Assert.AreEqual(stopped,dial.localRotation);
        for(int i=0;i<3;i++)Assert.AreEqual(digits[i],drums[i].localRotation);
        yield return new WaitUntil(()=>lamp.gameObject.activeInHierarchy,System.TimeSpan.FromSeconds(4),
            ()=>Assert.Fail("Power did not return"));
        yield return new WaitForSeconds(.151f);
        Assert.AreNotEqual(still,structure.localPosition);
        Assert.IsTrue(RideSound("FreightRestart").isPlaying);
        Assert.IsTrue(RideSound("FreightLift").isPlaying && RideSound("FreightShaft").isPlaying);
        Assert.AreNotEqual(stopped,dial.localRotation);
        Assert.IsFalse(beam.enabled);
        Assert.AreEqual(1f,steel.GetFloat("_Supply"));
        yield return MainMenuFlowTests.PackAndRide(master);
        yield return new WaitForSeconds(.8f);
        Assert.IsFalse(structure.gameObject.activeInHierarchy);
        Assert.That(DrawDepth(),Is.GreaterThan(43f));
        Assert.IsTrue(duct.isPlaying);
        Assert.IsTrue(duct.loop);
        Assert.AreEqual(Vector4.zero,steel.GetVector("_WellLamp"));
        Assert.IsFalse(car.Find("Выбранная площадка").gameObject.activeSelf);
        for(int i=0;i<3;i++)
            Assert.Less(Quaternion.Angle(Quaternion.Euler(i==2?-36:0,0,0),drums[i].localRotation),.05f);
        Assert.IsTrue(session.Arrival.Progress.caseCarried);
    }
}
#endif
