#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class CoastalWorkshopTests
{
    [UnityTest]
    public IEnumerator GullBrakesPlantsBothFeetAndPushesOff()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        Toggle("Curtain pull",new(5.2f,1.65f,1.82f));
        yield return new WaitForSeconds(1.2f);
        var weather=Object.FindAnyObjectByType<CoastalWeather>();
        var life=weather.GetComponent<CoastLife>();
        var gull=life.transform.Find("Ocean frontage/Seaward neighbours/Herring gull");
        var chest=gull.Find("Silver mantle");
        var wing=chest.Find("Port primaries").GetComponent<MeshFilter>().sharedMesh;
        var soles=gull.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Palmate toes").ToArray();
        Assert.That(soles.Length,Is.EqualTo(2));
        Assert.That(chest.GetComponentInChildren<Renderer>(true).sharedMaterial.shader.isSupported,Is.True);
        Assert.That(wing.isReadable,Is.True);
        float prior=Time.captureDeltaTime;
        try
        {
            Time.captureDeltaTime=1f/30;
            var state=weather.Current;
            state.started=true;
            const float epoch=18.75f-13.4167f/115;
            state.hour=epoch-5.2f/115;
            state.front=0;
            state.storm=0;
            weather.SendMessage("Restore",state);
            yield return null;
            Assert.IsFalse(gull.gameObject.activeSelf);
            var feathers=chest.GetComponentInChildren<Renderer>(true).sharedMaterial;
            for(int f=0;f<10;f++) yield return null;
            Assert.IsTrue(life.GullFlying);
            Assert.That(life.GullPosition.z,Is.GreaterThan(80));
            Assert.That(feathers.GetFloat("_AirCoverage"),Is.Zero);
            state.hour=epoch-3f/115;
            weather.SendMessage("Restore",state);
            yield return null;
            Assert.That(feathers.GetFloat("_AirCoverage"),Is.InRange(.3f,.7f));
            state.hour=epoch+2.75f/115;
            weather.SendMessage("Restore",state);
            yield return null;
            Assert.That(feathers.GetFloat("_AirCoverage"),Is.EqualTo(1));
            Assert.IsTrue(life.GullFlying);
            Assert.That(life.GullPosition.z,Is.GreaterThan(6.75f));
            Assert.That(wing.bounds.size.z,Is.GreaterThan(.45f));
            int frame=0;
            while(!life.GullPerched && frame++<50) yield return null;
            Assert.IsTrue(life.GullPerched);
            Assert.That(wing.bounds.size.y,Is.GreaterThan(.4f),"braking over the rail");
            var perch=new Vector3(.78f,1.05f,6.57f);
            var planted=soles.Select(t=>t.position).ToArray();
            Assert.That(Vector3.Distance(planted[0],planted[1]),Is.GreaterThan(.04f));
            foreach(var toe in planted) Assert.That(toe.y,Is.InRange(1.05f,1.054f));
            float lowest=float.PositiveInfinity;
            for(int f=0;f<41;f++)
            {
                Assert.That(Vector3.Distance(life.GullPosition,perch),Is.LessThan(.0001f));
                for(int j=0;j<2;j++)
                    Assert.That(Vector3.Distance(soles[j].position,planted[j]),Is.LessThan(.0001f));
                lowest=Mathf.Min(lowest,chest.TransformPoint(.018f,.133f,0).y);
                yield return null;
            }
            Assert.That(lowest,Is.LessThan(1.15f),"absorb landing with legs");
            Assert.That(wing.bounds.size.z,Is.LessThan(.15f),"fold after settling");
            var works=weather.Progress;
            works.oakRail=true;
            weather.SetWorks(works);
            yield return null;
            Assert.IsTrue(life.GullPerched);
            foreach(var toe in soles) Assert.That(toe.position.y,Is.EqualTo(1.0865f).Within(.001f));

            // A fast approach should load the legs before the first downstroke.
            body.enabled=false;
            body.transform.position=new(.78f,.04f,5.9f);
            body.enabled=true;
            Physics.SyncTransforms();
            for(int f=0;f<6;f++) yield return null;
            Assert.That(life.GullPerched,Is.True);
            Assert.That(chest.TransformPoint(.018f,.133f,0).y,Is.LessThan(1.20f));
            for(int f=0;f<11;f++) yield return null;
            Assert.IsTrue(life.GullFlying);
            Assert.That(life.GullPosition.y,Is.GreaterThan(1.26f));
            Assert.That(life.GullPosition.z,Is.GreaterThan(6.6f));
            foreach(var toe in soles) Assert.That(toe.position.y,Is.GreaterThan(1.2f));
            for(int f=0;f<35;f++)yield return null;
            Assert.That(life.GullPosition.z,Is.GreaterThan(9));
            Assert.That(life.GullPosition.x,Is.LessThan(0));
            Time.captureDeltaTime=.1f;
            int remaining=150;
            float previous=1;
            bool fading=false;
            while(life.GullFlying && --remaining>0)
            {
                float now=feathers.GetFloat("_AirCoverage");
                Assert.That(previous-now,Is.InRange(0,.03f));
                if(now<1 && now>0) fading=true;
                previous=now;
                yield return null;
            }
            Assert.IsTrue(fading);
            Assert.IsFalse(gull.gameObject.activeSelf);
            Assert.That(previous,Is.Zero);
        }
        finally {Time.captureDeltaTime=prior;}
    }
}
#endif
