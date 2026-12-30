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
    public IEnumerator CrosswindDriftsAndSpurClearsBeforeStorm()
    {
        Toggle("Main light switch",new(-3.66f,1.65f,-5.24f));
        session.Opening.SendMessage("CompleteIntroduction");
        yield return new WaitForSeconds(.4f);
        var sky=Object.FindAnyObjectByType<CoastalWeather>();
        var root=sky.transform.Find("Ocean frontage/Seaward neighbours");
        var wind=root.Find("Crosswind");
        var first=wind.GetChild(0);
        var second=wind.GetChild(1);
        var rock=root.Find("Shore cormorant");
        var feet=root.Find("Webbed feet on basalt");
        var near=root.Find("Herring gull");
        var day=typeof(WorkshopSession).GetProperty("Day");
        float prior=Time.captureDeltaTime, scale=Time.timeScale;
        var block=new MaterialPropertyBlock();
        Vector4 Pose(Transform target)
        {
            target.GetComponent<MeshRenderer>().GetPropertyBlock(block);
            return block.GetVector("_Remiges");
        }
        void Set(int date,float seconds,int front=0,float storm=0)
        {
            day.SetValue(session,date);
            sky.SendMessage("Restore",new CoastalWeather.State{
                started=true,hour=seconds/115f,front=front,storm=storm});
        }
        try
        {
            Time.captureDeltaTime=.05f;
            Set(8,1593,5,.2f);
            yield return null;
            yield return null;
            var common=first.GetComponent<MeshFilter>().sharedMesh;
            Assert.AreSame(common,second.GetComponent<MeshFilter>().sharedMesh);
            Assert.AreEqual(1,common.subMeshCount);
            var shader=first.GetComponent<MeshRenderer>().sharedMaterial.shader;
            Assert.IsTrue(shader.isSupported && !UnityEditor.ShaderUtil.ShaderHasError(shader));
            var start=first.position;
            float maxGap=0,minGap=100,stroke=0;
            for(int i=0;i<200;i++)
            {
                var p=first.position;
                yield return null;
                Assert.IsTrue(first.gameObject.activeInHierarchy && second.gameObject.activeInHierarchy);
                float gap=Vector3.Distance(first.position,second.position);
                minGap=Mathf.Min(minGap,gap);
                maxGap=Mathf.Max(maxGap,gap);
                Assert.That(first.position.y,Is.GreaterThan(6));
                Assert.That(Vector3.Distance(p,first.position),Is.InRange(.18f,.53f));
                stroke=Mathf.Max(stroke,Mathf.Abs(Pose(first).x-Pose(second).x));
            }
            Assert.That(first.position.x-start.x,Is.GreaterThan(50));
            Assert.That(minGap,Is.GreaterThan(2));
            Assert.That(maxGap-minGap,Is.GreaterThan(.6f));
            Assert.That(stroke,Is.GreaterThan(.35f));
            Assert.That(near.GetComponentInChildren<Renderer>(true).sharedMaterial.GetFloat("_ShoreSpecies"),Is.Zero);
            var save=sky.Current;
            var point=first.position;
            var wing=Pose(first);
            Time.timeScale=0;
            yield return null;
            yield return null;
            Assert.AreEqual(point,first.position);
            Assert.AreEqual(wing,Pose(first));
            Time.timeScale=scale;
            Set(9,1390);
            yield return null;
            yield return null;
            Assert.IsTrue(first.gameObject.activeInHierarchy);
            Assert.IsFalse(second.gameObject.activeInHierarchy);
            day.SetValue(session,8);
            sky.SendMessage("Restore",save);
            yield return null;
            yield return null;
            Assert.That(Vector3.Distance(point,first.position),Is.LessThan(1.25f));
            Set(8,2453);
            yield return null;
            yield return null;
            Assert.IsFalse(wind.gameObject.activeInHierarchy);
            Set(10,1523,1,.35f);
            yield return null;
            yield return null;
            var updraught=first.position;
            for(int i=0;i<34;i++) yield return null;
            Assert.IsTrue(first.gameObject.activeInHierarchy);
            Assert.That(Vector3.Distance(first.position,updraught),Is.LessThan(2.7f));
            Set(7,1489);
            yield return null;
            yield return null;
            var planted=rock.position;
            var dry=Pose(rock);
            for(int i=0;i<40;i++) yield return null;
            Assert.IsTrue(rock.gameObject.activeInHierarchy && feet.gameObject.activeInHierarchy);
            Assert.AreEqual(planted,rock.position);
            Assert.Greater(planted.y,sky.GetComponent<TideCoast>().SeaLevel);
            Assert.AreNotEqual(dry,Pose(rock));
            string resting=JsonUtility.ToJson(sky.Current);
            Set(9,1390);
            yield return null;
            yield return null;
            day.SetValue(session,7);
            sky.SendMessage("Restore",JsonUtility.FromJson<CoastalWeather.State>(resting));
            yield return null;
            yield return null;
            Assert.IsTrue(rock.gameObject.activeInHierarchy && feet.gameObject.activeInHierarchy);
            Assert.AreEqual(planted,rock.position);
            Set(7,sky.Hour*115,4,.92f);
            float lowestHip=1;
            for(int i=0;i<38;i++)
            {
                yield return null;
                rock.GetComponent<MeshRenderer>().GetPropertyBlock(block);
                if(feet.gameObject.activeInHierarchy)
                {
                    lowestHip=Mathf.Min(lowestHip,block.GetVector("_ShorePelvis").y);
                    Assert.That(block.GetVector("_ShoreWeb").y,Is.EqualTo(.011f).Within(.0001f));
                }
            }
            Assert.Less(lowestHip,.126f,"compress before the push");
            Assert.Less(block.GetVector("_ShoreWeb").x,-.12f,"trail feet in flight");
            Assert.IsTrue(rock.gameObject.activeInHierarchy,"take off without disappearing");
            Assert.IsFalse(feet.gameObject.activeInHierarchy);
            Assert.Greater(rock.position.y,planted.y+.40f);
            for(int i=0;i<245;i++) yield return null;
            Assert.IsFalse(rock.gameObject.activeInHierarchy);
            Set(7,sky.Hour*115);
            yield return null;
            yield return null;
            Assert.IsFalse(rock.gameObject.activeInHierarchy,"no replay after the front");
            string cleared=JsonUtility.ToJson(sky.Current);
            Set(9,1390);
            yield return null;
            yield return null;
            day.SetValue(session,7);
            sky.SendMessage("Restore",JsonUtility.FromJson<CoastalWeather.State>(cleared));
            yield return null;
            yield return null;
            Assert.IsFalse(rock.gameObject.activeInHierarchy,"no replay after loading a cleared coast");
            Assert.IsFalse(feet.gameObject.activeInHierarchy);
        }
        finally { Time.captureDeltaTime=prior; Time.timeScale=scale; }
    }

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
