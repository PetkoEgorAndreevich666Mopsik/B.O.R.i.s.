#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed partial class BorisLifeTests
{
    [UnityTest]
    public IEnumerator BothProfilesClearTheStopDuringLocalTestAndPassiveCarry()
    {
        foreach (int sign in new[] {-1,1})
        foreach (bool slim in new[] {false,true})
        {
            yield return Tap(keys.rKey);
            yield return Tap(slim ? keys.digit2Key : keys.digit1Key);
            var left = new ArmSweep(stand.Find("Left of frame"),chest.Find("Right shoulder"));
            var right = new ArmSweep(stand.Find("Right of frame"),chest.Find("Left shoulder"));
            var other = sign < 0 ? keys.eKey : keys.qKey;
            var panel = stand.Find(sign < 0 ? "Left of frame/Panel" : "Right of frame/Panel");
            Time.captureDeltaTime = 1f/120;
            yield return Tap(keys.spaceKey);
            for (int i=0; i<136; i++)
            {
                left.Sample(i/120f);
                right.Sample(i/120f);
                yield return null;
            }
            yield return Tap(other);
            yield return Tap(sign < 0 ? keys.leftArrowKey : keys.rightArrowKey);
            var start = At(panel);
            yield return Hold(true,start);
            PlayInput.Move(mouse,start-Vector2.right*(sign*.48f*camera.pixelHeight/(2*camera.orthographicSize)));
            yield return Hold(false);
            yield return new WaitForSeconds(3.7f);
            for (int i=0; i<444; i++)
            {
                left.Sample(i/120f);
                right.Sample(i/120f);
                if (i==226 && slim) Frame(sign < 0 ? "passive-right" : "passive-left");
                yield return null;
            }
            Assert.That(chest.position.x*sign,Is.GreaterThan(.075f));
            Debug.Log($"Local and passive arm clearance side={sign} slim={slim} stop mm L={left.brass*1000:F2} R={right.brass*1000:F2}");
            yield return Tap(other);
        }
    }

    [UnityTest]
    public IEnumerator UnpluggedHandWatchesThePanelWithoutTakingIt()
    {
        yield return Tap(keys.cKey);
        yield return Tap(keys.mKey);
        var rotor = chest.Find("Cooling fan");
        var heart = chest.Find("Heartbeat").GetComponent<Renderer>();
        var live = heart.sharedMaterial;
        foreach (int sign in new[] {-1,1})
        {
            if (sign == 1) yield return Tap(keys.tabKey);
            var arm = stand.Find(sign < 0 ? "Left of frame" : "Right of frame");
            var panel = arm.Find("Panel");
            var hand = arm.Find("Grip");
            var plug = chest.Find(sign < 0 ? "Left plug" : "Right plug");
            var original = plug.localPosition;
            yield return PlayInput.Click(At(plug));
            Assert.That((plug.localPosition.x-original.x)*sign,Is.GreaterThan(.04f));
            yield return Tap(sign < 0 ? keys.leftArrowKey : keys.rightArrowKey);
            yield return new WaitForSeconds(4);
            var start = At(panel);
            var home = hand.position;
            if (sign < 0) yield return Hold(true,start);
            else yield return PlayInput.Click(start);
            PlayInput.Move(mouse,start - sign*Vector2.right*(.48f*camera.pixelHeight/(2*camera.orthographicSize)));
            yield return null;
            if (sign < 0) yield return Hold(false);
            else yield return PlayInput.Click();
            yield return new WaitForSeconds(1.2f);
            Assert.That(panel.position.x*sign,Is.EqualTo(1.165f).Within(.002f));
            Assert.That(face.forward.y,Is.GreaterThan(.25f));
            Assert.That(hand.position,Is.EqualTo(home));
            Assert.That(heart.sharedMaterial,Is.SameAs(live));
            var main = chest.Find("Bench plug");
            yield return PlayInput.Click(At(main));
            var stopped = rotor.rotation;
            yield return Tap(sign < 0 ? keys.rightArrowKey : keys.leftArrowKey);
            yield return new WaitForSeconds(1.5f);
            Assert.That(rotor.rotation,Is.EqualTo(stopped));
            Assert.That(heart.sharedMaterial,Is.Not.SameAs(live));
            Assert.That(hand.position,Is.EqualTo(home));
            yield return PlayInput.Click(At(main));
            Assert.That(heart.sharedMaterial,Is.SameAs(live));
            Assert.That(hand.position,Is.EqualTo(home));
            yield return PlayInput.Click(At(plug));
            Assert.That(plug.localPosition,Is.EqualTo(original));
            yield return new WaitForSeconds(1.3f);
            Assert.That(Vector3.Distance(hand.position,home),Is.GreaterThan(.3f));
            Frame(sign < 0 ? "live-left" : "live-right");
            yield return Tap(keys.rKey);
        }
    }

    [UnityTest]
    public IEnumerator InterruptedCheckCannotWakeTheHeadOnReconnectOrReset()
    {
        yield return Tap(keys.sKey);
        var eyes = face.Find("Eye").GetComponent<Renderer>();
        var branch = stand.Find("Bench controls/Left plug");
        var main = stand.Find("Bench controls/Main plug");
        var button = stand.Find("Bench controls/Service");
        for (int pass=0; pass<10; pass++)
        {
            var plug = pass%2 == 0 ? branch : main;
            yield return PlayInput.Click(button.position);
            yield return PlayInput.Click(plug.position);
            yield return Tap(keys.sKey);
            yield return PlayInput.Click(plug.position);
            yield return new WaitForSeconds(1.3f);
            Assert.That(eyes.enabled,Is.False,"Interrupted check "+pass);
            yield return Tap(keys.rKey);
            Assert.That(eyes.enabled,Is.False);
        }
        yield return PlayInput.Click(button.position);
        yield return new WaitForSeconds(1.2f);
        Assert.That(eyes.enabled);
    }

    [UnityTest]
    public IEnumerator CutAtTheLipHoldsContactAndStopsTheStep()
    {
        yield return Tap(keys.cKey);
        yield return Tap(keys.leftArrowKey);
        var arm = stand.Find("Left of frame");
        var panel = arm.Find("Panel");
        var finger = arm.Find("Grip/Index/Middle/Distal/Tip");
        var foot = arm.Find("Foot");
        var home = foot.position;
        var start = At(panel);
        yield return Hold(true,start);
        PlayInput.Move(mouse,start + Vector2.right*(.48f*camera.pixelHeight/(2*camera.orthographicSize)));
        yield return Hold(false);
        yield return new WaitForSeconds(5);
        yield return Tap(keys.qKey);
        var contact = finger.position;
        var pose = chest.position;
        Assert.That(foot.position,Is.EqualTo(home));
        yield return Tap(keys.rightArrowKey);
        yield return new WaitForSeconds(2);
        Assert.That(face.forward.x,Is.LessThan(-.45f));
        Assert.That(finger.position,Is.EqualTo(contact));
        Assert.That(chest.position,Is.EqualTo(pose));
        Assert.That(foot.position,Is.EqualTo(home));
        yield return Tap(keys.gKey);
        yield return Tap(keys.sKey);
        yield return Tap(keys.gKey);
        yield return Tap(keys.qKey);
        yield return new WaitForSeconds(2.2f);
        Assert.That(finger.position,Is.EqualTo(contact));
        Assert.That(foot.position,Is.EqualTo(home));
        Assert.That(face.Find("Eye").GetComponent<Renderer>().enabled,Is.False);
    }

    [UnityTest]
    public IEnumerator OneArmStopsMidStrokeThenMainCutsTheCallerResponse()
    {
        yield return Tap(keys.cKey);
        var left = stand.Find("Left of frame/Grip");
        var right = stand.Find("Right of frame/Grip");
        var eye = face.Find("Eye").GetComponent<Renderer>();
        var rightHome = right.position;
        var leftHome = left.position;
        yield return Tap(keys.spaceKey);
        yield return new WaitForSeconds(.11f);
        yield return Tap(keys.eKey);
        var stopped = right.position;
        Assert.That(Vector3.Distance(rightHome, stopped), Is.GreaterThan(.02f));
        yield return Tap(keys.rightArrowKey);
        yield return new WaitForSeconds(.32f);
        Assert.That(Vector3.Distance(left.position, leftHome), Is.GreaterThan(.15f));
        Assert.That(right.position, Is.EqualTo(stopped));
        Frame("power-01-isolated");
        yield return new WaitForSeconds(1.8f);
        Assert.That(eye.enabled);
        Assert.That(face.forward.x, Is.LessThan(-.45f));
        Assert.That(right.position, Is.EqualTo(stopped));
        Assert.That(Vector3.Distance(left.position, leftHome), Is.LessThan(.012f));
        Frame("power-02-reply");
        yield return Tap(keys.gKey);
        Assert.That(eye.enabled, Is.False);
        var frozen = face.rotation;
        yield return Tap(keys.leftArrowKey);
        yield return new WaitForSeconds(2.1f);
        Assert.That(Quaternion.Angle(frozen,face.rotation), Is.LessThan(.01f));
        Assert.That(right.position,Is.EqualTo(stopped));
        Assert.That(stand.Find("BorisRecognition").GetComponent<AudioSource>().isPlaying, Is.False);
        Frame("power-03-off");
        yield return Tap(keys.sKey);
        yield return Tap(keys.eKey);
        yield return Tap(keys.gKey);
        yield return Tap(keys.leftArrowKey);
        yield return new WaitForSeconds(1.4f);
        Assert.That(eye.enabled, Is.False);
        Assert.That(Quaternion.Angle(frozen,face.rotation), Is.LessThan(.01f));
        Assert.That(Vector3.Distance(right.position,rightHome), Is.LessThan(.012f));
        yield return Tap(keys.spaceKey);
        yield return new WaitForSeconds(.42f);
        Assert.That(Vector3.Distance(right.position,rightHome), Is.GreaterThan(.15f));
        Assert.That(eye.enabled,Is.False);
        Frame("power-04-service");
        yield return new WaitForSeconds(.8f);
        yield return Tap(keys.sKey);
        Assert.That(eye.enabled,Is.False);
        yield return new WaitForSeconds(1.2f);
        Assert.That(eye.enabled);
        var caption = stand.Find("Bench controls/Voice").GetComponent<UnityEngine.UI.Text>();
        var voice = stand.Find("BorisRecognition").GetComponent<AudioSource>();
        Assert.That(caption.text,Is.Empty);
        Assert.That(voice.isPlaying,Is.False);
        Assert.That(face.Find("Voice").localScale.y,Is.EqualTo(.023f));
        Frame("power-05-awake");
        yield return Tap(keys.leftArrowKey);
        yield return new WaitForSeconds(.6f);
        yield return Tap(keys.gKey);
        yield return Tap(keys.gKey);
        yield return new WaitForSeconds(1.6f);
        Assert.That(caption.text,Is.Empty);
        Assert.That(voice.isPlaying,Is.False);
        yield return Tap(keys.leftArrowKey);
        yield return new WaitForSeconds(2.1f);
        Assert.That(caption.text,Does.Contain("Мастер"));
        Frame("power-06-fresh");
    }
}
#endif
