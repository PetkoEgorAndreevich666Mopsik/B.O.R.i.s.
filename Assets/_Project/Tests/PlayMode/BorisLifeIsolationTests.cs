#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class BorisLifeTests
{
    IEnumerator OfferEarly(Transform panel,int sign)
    {
        yield return Tap(sign < 0 ? keys.leftArrowKey : keys.rightArrowKey);
        var start = At(panel);
        yield return Hold(true,start);
        PlayInput.Move(mouse,start-Vector2.right*(sign*.48f*camera.pixelHeight/(2*camera.orthographicSize)));
        yield return Hold(false);
        Assert.That(sign*panel.position.x,Is.EqualTo(1.165f).Within(.002f));
    }

    [UnityTest]
    public IEnumerator ReconnectingEitherFreeArmCannotShiftASuspendedStep()
    {
        yield return Tap(keys.cKey);
        var eye = face.Find("Eye").GetComponent<Renderer>();
        var heart = chest.Find("Heartbeat").GetComponent<Renderer>();
        var live = heart.sharedMaterial;
        foreach (int sign in new[] {-1,1})
        {
            var near = stand.Find(sign < 0 ? "Left of frame" : "Right of frame");
            var free = stand.Find(sign < 0 ? "Right of frame" : "Left of frame");
            var plug = chest.Find(sign < 0 ? "Right plug" : "Left plug");
            var toggle = sign < 0 ? keys.eKey : keys.qKey;
            var seated = plug.localPosition;
            yield return Tap(toggle);
            yield return OfferEarly(near.Find("Panel"),sign);
            var foot = near.Find("Foot");
            for (int i=0;i<240 && foot.position.y<.06f;i++) yield return null;
            Assert.That(foot.position.y,Is.GreaterThanOrEqualTo(.06f),"Step never lifted");

            // Test the same loaded pose first in a blackout, then with the
            // heart live but the head still asleep in service.
            yield return Tap(keys.gKey);
            Assert.That(heart.sharedMaterial,Is.Not.SameAs(live));
            var anchors = new[] {chest,free.Find("Elbow"),free.Find("Grip"),
                near.Find("Grip/Index/Middle/Distal/Tip"),near.Find("Knee"),foot};
            var poses = anchors.Select(p => new Pose(p.position,p.rotation)).ToArray();
            foreach (bool service in new[] {false,true})
            {
                if (service)
                {
                    yield return Tap(toggle);
                    yield return Tap(keys.sKey);
                    yield return Tap(keys.gKey);
                    Assert.That(heart.sharedMaterial,Is.SameAs(live));
                }
                Assert.That(Vector3.Distance(plug.localPosition,seated),Is.GreaterThan(.04f));
                yield return Tap(toggle);
                Assert.That(plug.localPosition,Is.EqualTo(seated));
                for (int frame=0;frame<12;frame++)
                {
                    Assert.That(eye.enabled,Is.False);
                    for (int i=0;i<anchors.Length;i++)
                    {
                        var part = anchors[i];
                        Assert.That(part.position,Is.EqualTo(poses[i].position),part.name);
                        Assert.That(part.rotation,Is.EqualTo(poses[i].rotation),part.name);
                    }
                    yield return null;
                }
            }
            yield return Tap(keys.rKey);
            yield return Tap(keys.sKey);
            yield return new WaitForSeconds(1.25f);
            Assert.That(eye.enabled);
        }
    }

    [UnityTest]
    public IEnumerator GripReadbackClearsWhileTheFingersAreStillReturning()
    {
        yield return Tap(keys.cKey);
        var live = chest.Find("Heartbeat").GetComponent<Renderer>().sharedMaterial;
        var sensor = chest.GetComponentsInChildren<Renderer>().Single(r =>
            r.name=="Grip readback" && r.transform.position.x>0);
        var pad = chest.GetComponentsInChildren<Renderer>().Single(r =>
            r.name=="Return" && r.transform.position.x>0);
        var palm = stand.Find("Right of frame/Grip");
        void ThumbInView()
        {
            foreach (int sign in new[] {-1,1})
            {
                var hand = stand.Find(sign<0 ? "Left of frame/Grip" : "Right of frame/Grip");
                var shell = hand.Find("Palm");
                var end = hand.Find("Opposition/Thumb/Distal/Thumb end");
                // Compare with the actual contour in the gameplay view, not the rotated bounding box.
                float Beyond(Vector3 point) => -sign*Vector3.Dot(point-shell.position,camera.transform.right);
                float edge = shell.GetComponent<MeshFilter>().sharedMesh.vertices.Max(v=>Beyond(shell.TransformPoint(v)));
                Assert.That(Beyond(end.position)-edge, Is.GreaterThan(.01f), hand.parent.name);
            }
        }
        ThumbInView();
        HandFrame(palm,new(.02f,.72f,-1),"hand-back");
        HandFrame(palm,new(-.62f,-1,-.33f),"hand-thumb");
        HandFrame(palm,new(-1,.2f,-.66f),"hand-base");
        var finger = palm.Find("Index");
        var thumb = palm.Find("Opposition/Thumb/Distal/Heel");
        float aperture = Vector3.Distance(thumb.position,finger.Find("Middle/Distal/Tip").position);
        var rest = finger.localRotation;
        yield return Tap(keys.spaceKey);
        yield return new WaitForSeconds(.42f);
        ThumbInView();
        ArmFrame(palm.parent,"right-probe",true);
        Frame("probe-both");
        HandFrame(palm,new(-.18f,.9f,-.84f),"hand-probe");
        // The extended fingers now curl toward the opposed thumb during the test.
        Assert.That(Vector3.Distance(thumb.position,finger.Find("Middle/Distal/Tip").position),
            Is.LessThan(aperture-.01f));
        var closed = finger.localRotation;
        Assert.That(sensor.sharedMaterial,Is.SameAs(live));
        Assert.That(pad.sharedMaterial,Is.SameAs(live));
        yield return new WaitForSeconds(.40f);
        Assert.That(Quaternion.Angle(closed,finger.localRotation),Is.GreaterThan(8));
        Assert.That(Quaternion.Angle(rest,finger.localRotation),Is.GreaterThan(1));
        Assert.That(sensor.sharedMaterial,Is.Not.SameAs(live));
        Assert.That(pad.sharedMaterial,Is.Not.SameAs(live));
        yield return new WaitForSeconds(.35f);
        Assert.That(Vector3.Distance(thumb.position,finger.Find("Middle/Distal/Tip").position),
            Is.EqualTo(aperture).Within(.0001f));
        Assert.That(Quaternion.Angle(rest,finger.localRotation),Is.LessThan(.1f));
    }

    [UnityTest]
    public IEnumerator ServiceKeepsThePanelButCancelsTheUnansweredCall()
    {
        var panel = stand.Find("Right of frame/Panel");
        var hand = stand.Find("Right of frame/Grip");
        var eye = face.Find("Eye").GetComponent<Renderer>();
        var voice = stand.Find("Bench controls/Voice").GetComponent<UnityEngine.UI.Text>();
        yield return OfferEarly(panel,1);
        var offered = panel.position;
        var rest = chest.InverseTransformPoint(hand.position);
        yield return Tap(keys.sKey);
        yield return Tap(keys.gKey);
        yield return Tap(keys.gKey);
        Assert.That(eye.enabled,Is.False);
        yield return Tap(keys.sKey);
        yield return new WaitForSeconds(1.25f);
        Assert.That(eye.enabled);
        // Cover the original turn, reply and reach deadlines after wake-up.
        for (int i=0;i<135;i++)
        {
            Assert.That(Mathf.Abs(face.forward.x),Is.LessThan(.1f));
            Assert.That(voice.text,Is.Empty);
            Assert.That(panel.position,Is.EqualTo(offered));
            Assert.That(Vector3.Distance(rest,chest.InverseTransformPoint(hand.position)),Is.LessThan(.001f));
            yield return null;
        }
        yield return Tap(keys.rightArrowKey);
        yield return new WaitForSeconds(1.9f);
        Assert.That(face.forward.x,Is.LessThan(-.45f));
    }
}
#endif
