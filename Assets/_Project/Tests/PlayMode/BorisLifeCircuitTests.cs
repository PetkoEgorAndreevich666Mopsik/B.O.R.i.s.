#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed partial class BorisLifeTests
{
    [UnityTest]
    public IEnumerator BatteryIgnoresParkedBenchPlugAndReleasesOnlyTheHeadCatch()
    {
        yield return Tap(keys.cKey);
        var external = chest.Find("Bench plug");
        var supply = chest.Find("Heartbeat").GetComponent<Renderer>();
        var lit = supply.sharedMaterial;
        var plug = chest.Find("Head plug");
        var bolt = chest.Find("Behind flanges/Head interlock/Catch");
        var caption = stand.Find("Bench controls/Pack and controller/Label").GetComponent<Text>();
        var original = external.localPosition;
        yield return Tap(keys.bKey);
        var parked = external.localPosition;
        Assert.That(Vector3.Distance(parked,original),Is.GreaterThan(.03f));
        yield return PlayInput.Click(At(external));
        Assert.That(supply.sharedMaterial,Is.SameAs(lit));
        Assert.That(external.localPosition,Is.EqualTo(parked));
        Assert.That(bolt.gameObject.activeInHierarchy);

        PlayInput.Move(mouse,At(chest));
        yield return null;
        PlayInput.Set(keys.leftShiftKey,true);
        yield return new WaitForSeconds(.32f);
        PlayInput.Move(mouse,At(plug));
        yield return null;
        yield return null;
        var locked = bolt.localPosition;
        Assert.That(caption.text,Does.Contain("Стопор закрыт"));
        Frame("battery-locked");
        yield return Tap(keys.hKey);
        Assert.That(bolt.localPosition.x,Is.GreaterThan(locked.x+.02f));
        Assert.That(supply.sharedMaterial,Is.SameAs(lit));
        Assert.That(caption.text,Does.Contain("Стопор открыт"));
        Frame("battery-released");
        yield return PlayInput.Click(At(plug));
        yield return Tap(keys.hKey);
        PlayInput.Move(mouse,At(plug));
        yield return null;
        yield return null;
        Assert.That(caption.text,Does.Contain("До контакта   есть").And.Contain("После   нет"));
        Frame("battery-break");
        PlayInput.Set(keys.leftShiftKey,false);
        yield return new WaitForSeconds(.32f);
        yield return Tap(keys.bKey);
        Assert.That(external.localPosition,Is.EqualTo(original));
        yield return PlayInput.Click(At(external));
        Assert.That(supply.sharedMaterial,Is.Not.SameAs(lit));
    }

    [UnityTest]
    public IEnumerator BatteryLocksHeadPlugOnTheSupplySideOfTheGap()
    {
        yield return Tap(keys.cKey);
        var plug = chest.Find("Head plug");
        var seat = plug.localPosition;
        var fan = chest.Find("Cooling fan");
        var before = chest.Find("Head feed").GetComponent<LineRenderer>();
        var after = chest.Find("Collar feed").GetComponent<LineRenderer>();
        var live = before.sharedMaterial;
        yield return Tap(keys.gKey);
        var cold = before.sharedMaterial;
        Assert.That(cold,Is.Not.SameAs(live));

        yield return Tap(keys.bKey);
        yield return ClickBranch(plug,seat,true);
        Assert.That(before.sharedMaterial,Is.SameAs(live));
        Assert.That(after.sharedMaterial,Is.SameAs(live));
        yield return Tap(keys.hKey);
        Assert.That(before.sharedMaterial,Is.SameAs(cold));
        Assert.That(after.sharedMaterial,Is.SameAs(cold));
        yield return ClickBranch(plug,seat,false);
        var withdrawn = plug.localPosition;
        yield return Tap(keys.hKey);
        var angle = fan.localRotation;
        yield return PlayInput.Click(At(plug));
        Assert.That(plug.localPosition,Is.EqualTo(withdrawn));
        Assert.That(before.sharedMaterial,Is.SameAs(live));
        Assert.That(after.sharedMaterial,Is.SameAs(cold));
        Assert.That(Quaternion.Angle(fan.localRotation,angle),Is.GreaterThan(1f));
        Frame("battery-head-gap");

        yield return Tap(keys.hKey);
        yield return ClickBranch(plug,seat,true);
        Assert.That(after.sharedMaterial,Is.SameAs(cold));
        yield return Tap(keys.hKey);
        Assert.That(after.sharedMaterial,Is.SameAs(live));
        yield return Tap(keys.gKey);
        Assert.That(before.sharedMaterial,Is.SameAs(cold));
        yield return Tap(keys.gKey);
        Assert.That(after.sharedMaterial,Is.SameAs(live));
    }

    [UnityTest]
    public IEnumerator BatteryHeadIsolationKeepsHandsLiveAndDiscardsMissedCalls()
    {
        yield return Tap(keys.cKey);
        yield return Tap(keys.bKey);
        var plug = chest.Find("Head plug");
        var seat = plug.localPosition;
        var eye = face.Find("Eye").GetComponent<Renderer>();
        var voice = stand.Find("Bench controls/Voice").GetComponent<Text>();
        var left = stand.Find("Left of frame/Grip");
        var right = stand.Find("Right of frame/Grip");
        yield return Tap(keys.hKey);
        var pose = face.localRotation;
        Vector3 a = left.position, b = right.position;
        yield return Tap(keys.leftArrowKey);
        yield return Tap(keys.spaceKey);
        yield return new WaitForSeconds(.44f);
        Assert.That(eye.enabled,Is.False);
        Assert.That(plug.localPosition,Is.EqualTo(seat));
        Assert.That(Vector3.Distance(left.position,a),Is.GreaterThan(.15f));
        Assert.That(Vector3.Distance(right.position,b),Is.GreaterThan(.15f));
        Frame("battery-hands-only");
        yield return new WaitForSeconds(.8f);
        Assert.That(face.localRotation,Is.EqualTo(pose));

        yield return Tap(keys.hKey);
        yield return new WaitForSeconds(2.1f);
        Assert.That(eye.enabled);
        Assert.That(Mathf.Abs(face.forward.x),Is.LessThan(.01f));
        Assert.That(voice.text,Is.Empty);
        yield return Tap(keys.rightArrowKey);
        yield return new WaitForSeconds(2.1f);
        Assert.That(-face.forward.x,Is.GreaterThan(.45f));
        Assert.That(voice.text,Does.Contain("Мастер"));
        Frame("battery-new-call");
    }

    [UnityTest]
    public IEnumerator EveryCabinetBundleTerminatesOnItsTwoContacts()
    {
        yield return Tap(keys.cKey);
        var bay = chest.Find("Behind flanges");
        void Ends(string loomName,string from,string to)
        {
            var loom = bay.Find(loomName);
            var wires = loom.GetComponentsInChildren<MeshFilter>().Where(m=>m.name=="Insulated core").ToArray();
            Assert.That(wires.Length,Is.GreaterThanOrEqualTo(2),loomName);
            void End(bool start,string name)
            {
                var terminal = bay.Find(name);
                var collar = loom.Find(start ? "Start ferrule" : "End ferrule");
                Assert.That(Vector3.Distance(terminal.position,collar.position),Is.LessThan(.0001f),name);
                foreach (var wire in wires)
                {
                    var vertices = wire.sharedMesh.vertices;
                    // Eight vertices around a section, including both ends.
                    for (int j=0;j<8;j++)
                    {
                        var v = wire.transform.TransformPoint(vertices[start ? j : vertices.Length-8+j]);
                        Assert.That(Vector3.Distance(v,terminal.position),Is.LessThan(.5f*collar.localScale.x),name);
                    }
                }
            }
            End(true,from);
            End(false,to);
        }
        Ends("Isolator sense","Isolator tap","Sense input");
        Ends("Controller trunk","Hub tap","Controller input");
        Ends("Fan tachometer","Fan pickup","Tach input");
        Ends("Encoder and pickup","Encoder tap","Encoder input");
        Ends("Left driver loom","Left output","Left bus/Input comb");
        Ends("Right driver loom","Right output","Right bus/Input comb");
        Ends("Pelvic bus","Left bus/Pelvic link","Right bus/Pelvic link");
        var ribbon = chest.Find("Neck flex").GetComponent<LineRenderer>();
        var collar = chest.Find("Collar feed").GetComponent<LineRenderer>();
        var headPlug = chest.Find("Head plug");
        foreach (bool connected in new[]{true,false,true})
        {
            Assert.That(Vector3.Distance(EndOf(collar),ribbon.GetPosition(0)),Is.LessThan(.0001f));
            Assert.That(Vector3.Distance(collar.GetPosition(0),headPlug.localPosition+Vector3.up*.03f),Is.LessThan(.0001f));
            Assert.That(collar.sharedMaterial,Is.SameAs(ribbon.sharedMaterial));
            Assert.That(face.Find("Eye").GetComponent<Renderer>().enabled,Is.EqualTo(connected));
            yield return PlayInput.Click(At(headPlug));
        }
    }

    [UnityTest]
    public IEnumerator InspectionShowsRealTerminalsAndDriveBrakesWithoutRotatingTheFrame()
    {
        yield return Tap(keys.cKey);
        var bay = chest.Find("Behind flanges");
        var note = stand.Find("Bench controls/Pack and controller/Label").GetComponent<Text>();
        var fan = chest.Find("Cooling fan");
        var tracer = bay.Find("Fan tachometer/Insulated core").GetComponent<Renderer>();
        var jacket = tracer.sharedMaterial;
        var air = stand.Find("Blower airflow").GetComponent<AudioSource>();
        var small = air.pitch;
        PlayInput.Move(mouse,At(chest));
        yield return null;
        PlayInput.Set(keys.leftShiftKey,true);
        yield return new WaitForSeconds(.32f);
        PlayInput.Move(mouse,At(fan));
        yield return null;
        yield return null;
        Assert.That(note.text,Does.Contain("оборотов"));
        Assert.That(tracer.sharedMaterial,Is.Not.SameAs(jacket));
        Frame("fan-pickup");
        PlayInput.Move(mouse,camera.WorldToScreenPoint(chest.TransformPoint(.398f,.093f,-.365f)));
        yield return null;
        yield return null;
        Assert.That(note.text,Does.Contain("Флажок"));
        PlayInput.Move(mouse,camera.WorldToScreenPoint(chest.TransformPoint(.69f,.093f,-.365f)));
        yield return null;
        yield return null;
        Assert.That(note.text,Does.Not.Contain("Флажок"));
        Assert.That(tracer.sharedMaterial,Is.SameAs(jacket));
        Frame("vent-miss");
        PlayInput.Move(mouse,At(chest.Find("Memory socket")));
        yield return null;
        yield return null;
        Assert.That(note.text,Does.Contain("памяти"));
        Frame("memory-bus");
        var plug = chest.Find("Right plug");
        PlayInput.Move(mouse,At(plug));
        yield return null;
        yield return null;
        Assert.That(note.text,Does.Contain("Вилка руки"));
        yield return Tap(keys.spaceKey);
        yield return new WaitForSeconds(.35f);
        Assert.That(air.pitch,Is.GreaterThan(small));
        var brakes = bay.GetComponentsInChildren<Transform>().Where(t=>t.name=="Spring brake").ToArray();
        Assert.That(brakes.Length,Is.EqualTo(8));
        var arms = brakes.Where(t=>t.parent.name=="Shoulder drive" || t.parent.name=="Elbow drive").ToArray();
        Assert.That(arms.Length,Is.EqualTo(4));
        foreach (var brake in arms)
        {
            Assert.That(brake.localPosition.z,Is.GreaterThan(.055f));
            Assert.That(brake.Find("Compression spring").localScale.z,Is.LessThan(1f));
        }
        yield return Tap(keys.eKey);
        foreach (var brake in arms)
            Assert.That(brake.localPosition.z>.055f,Is.EqualTo(brake.position.x<0));
        yield return Tap(keys.gKey);
        Assert.That(air.isPlaying,Is.False);
        foreach (var brake in brakes)
        {
            var disc = brake.parent.Find("Motor shaft/Brake disc");
            var pad = brake.Find("Friction pad");
            float gap = Vector3.Distance(disc.position,pad.position)-disc.localScale.y-pad.localScale.y;
            Assert.That(gap,Is.Zero.Within(.0001f));
            Assert.That(brake.Find("Compression spring").localScale.z,Is.EqualTo(1f));
        }
        PlayInput.Set(keys.leftShiftKey,false);
        yield return new WaitForSeconds(.4f);
        var rails = bay.GetComponentsInChildren<Transform>().Where(t=>t.name=="Section lip").ToArray();
        Assert.That(rails.Length,Is.EqualTo(16));
        var pose = rails.Select(t=>new Pose(t.position,t.rotation)).ToArray();
        PlayInput.Move(mouse,At(stand.Find("Right of frame/Elbow")));
        yield return null;
        PlayInput.Set(keys.leftShiftKey,true);
        yield return new WaitForSeconds(.3f);
        Assert.That(camera.orthographicSize,Is.LessThan(.5f));
        for (int i=0;i<rails.Length;i++)
        {
            Assert.That(rails[i].position,Is.EqualTo(pose[i].position));
            Assert.That(rails[i].rotation,Is.EqualTo(pose[i].rotation));
        }
        Frame("brake-held");
    }

    [UnityTest]
    public IEnumerator LockedShaftsStayStillThroughIdleCarryAndLoadedRest()
    {
        yield return Tap(keys.cKey);
        var bay = chest.Find("Behind flanges");
        var shafts = bay.GetComponentsInChildren<Transform>().Where(t=>
            t.name=="Motor shaft" || t.name=="Output shaft").ToArray();
        Assert.That(shafts.Length,Is.EqualTo(16));
        IEnumerator CheckRest(bool unloaded)
        {
            float low=chest.position.y,high=low;
            var angles = shafts.Select(t=>t.localRotation).ToArray();
            float max = 0;
            for (int frame=0;frame<75;frame++)
            {
                yield return null;
                low = Mathf.Min(low,chest.position.y);
                high = Mathf.Max(high,chest.position.y);
                for (int i=0;i<shafts.Length;i++)
                {
                    var shaft = shafts[i];
                    Assert.That(shaft.parent.Find("Spring brake").localPosition.z,Is.EqualTo(.055f).Within(.0001f));
                    max = Mathf.Max(max,Quaternion.Angle(angles[i],shaft.localRotation));
                }
            }
            Debug.Log($"Locked drives idle={unloaded}, chassis travel {(high-low)*1000:F3} mm, shaft drift {max:F4} deg");
            Assert.That(max,Is.LessThan(.06f));
            if (unloaded) Assert.That(high-low,Is.GreaterThan(.009f));
            else Assert.That(high-low,Is.LessThan(.0001f));
        }
        yield return CheckRest(true);
        foreach (int sign in new[]{-1,1})
        {
            var near = stand.Find(sign<0 ? "Left of frame" : "Right of frame");
            yield return OfferEarly(near.Find("Panel"),sign);
            yield return new WaitForSeconds(7.8f);
            Assert.That(sign*chest.position.x,Is.GreaterThan(.075f));
            yield return CheckRest(false);
            yield return Tap(keys.rKey);

            var other = sign<0 ? keys.eKey : keys.qKey;
            yield return Tap(other);
            var far = stand.Find(sign<0 ? "Right of frame" : "Left of frame");
            var elbow = far.Find("Elbow");
            var palm = far.Find("Grip");
            var arm = shafts.Where(t=>t.position.x*sign<0 &&
                (t.parent.name=="Shoulder drive" || t.parent.name=="Elbow drive")).ToArray();
            Assert.That(arm.Length,Is.EqualTo(4));
            var locked = arm.Select(t=>t.localRotation).ToArray();
            var seat = chest.InverseTransformPoint(elbow.position);
            var wrist = chest.InverseTransformPoint(palm.position);
            yield return OfferEarly(near.Find("Panel"),sign);
            yield return new WaitForSeconds(3.5f);
            float drift = 0, turn = 0;
            var foot = near.Find("Foot");
            bool carried = false;
            for (int i=0;i<130;i++)
            {
                yield return null;
                drift = Mathf.Max(drift,Vector3.Distance(seat,chest.InverseTransformPoint(elbow.position)));
                drift = Mathf.Max(drift,Vector3.Distance(wrist,chest.InverseTransformPoint(palm.position)));
                for (int j=0;j<arm.Length;j++)
                    turn = Mathf.Max(turn,Quaternion.Angle(locked[j],arm[j].localRotation));
                if (!carried && foot.position.y>.075f)
                {
                    carried = true;
                    Assert.That(Mathf.Abs(chest.position.x-far.Find("Foot").position.x),Is.LessThan(.112f));
                    Frame(sign<0 ? "passive-load-left" : "passive-load-right");
                }
            }
            Debug.Log($"Passive arm {sign}, drift {drift*1000:F3} mm, rotation {turn:F4} deg");
            Assert.That(carried);
            Assert.That(drift,Is.LessThan(.0001f));
            Assert.That(turn,Is.LessThan(.06f));
            yield return Tap(other);
            yield return Tap(keys.rKey);
        }
    }

    [UnityTest]
    public IEnumerator ReadbackRequiresAllFiveContactsAndTheBrakesHoldAfterLanding()
    {
        yield return Tap(keys.cKey);
        var bay = chest.Find("Behind flanges");
        var live = chest.Find("Heartbeat").GetComponent<Renderer>().sharedMaterial;
        var right = stand.Find("Right of frame");
        var answer = bay.Cast<Transform>().Single(x=>x.name=="Grip sensor" && x.position.x>0)
            .Find("Grip readback").GetComponent<Renderer>();
        yield return OfferEarly(right.Find("Panel"),1);
        yield return new WaitForSeconds(8);
        Assert.That(answer.sharedMaterial,Is.SameAs(live));
        foreach (Transform gear in bay)
        {
            if (!gear.name.EndsWith(" drive")) continue;
            var motor = gear.Find("Motor shaft");
            var output = gear.Find("Output shaft");
            Assert.That(Vector3.Distance(motor.position,output.position),Is.EqualTo(.054f).Within(.0001f));
            Assert.That(gear.Find("Spring brake").localPosition.z,Is.EqualTo(.055f).Within(.0001f));
        }
        // Simulate a recessed tip on an otherwise closed gripper. The command
        // and grip phase stay unchanged while the physical contact is lost.
        var tips = right.Find("Grip").GetComponentsInChildren<Transform>().Where(t=>t.name is "Tip" or "Heel").ToArray();
        Assert.That(tips.Length,Is.EqualTo(5));
        foreach (var tip in tips)
        {
            var seated = tip.localPosition;
            tip.localPosition += Vector3.back*.004f;
            yield return null;
            Assert.That(answer.sharedMaterial,Is.Not.SameAs(live));
            tip.localPosition = seated;
            yield return null;
            Assert.That(answer.sharedMaterial,Is.SameAs(live));
        }
    }
}
#endif
