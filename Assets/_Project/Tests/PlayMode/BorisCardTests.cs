#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class BorisCardTests
{
    const string Scene = "Assets/_Project/Scenes/BorisLife.unity";
    const float Rest = .292f;
    readonly InputTestFixture input = new();
    Mouse mouse;
    Keyboard keys;
    Camera camera;
    Transform card, palm;
    Vector3 home, offer;
    Renderer sensor, reply;
    Material idleSensor, idleReply;
    float previousStep;

    [UnitySetUp]
    public IEnumerator OpenCardTrial()
    {
        input.Setup();
        mouse = InputSystem.AddDevice<Mouse>();
        keys = InputSystem.AddDevice<Keyboard>();
        previousStep = Time.captureDeltaTime;
        Time.captureFramerate = 30;
        SessionState.SetBool(BorisLife.CardTrialKey, true);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var stand = Object.FindAnyObjectByType<BorisLife>().transform;
        camera = stand.GetComponentInChildren<Camera>();
        card = stand.Find("Card");
        home = card.position;
        palm = stand.Find("Grip");
        offer = palm.position + Vector3.down * .021f;
        sensor = stand.Find("Sensor").GetComponent<Renderer>();
        reply = stand.Find("Reply").GetComponent<Renderer>();
        idleSensor = sensor.sharedMaterial;
        idleReply = reply.sharedMaterial;
        if (SettingsMenu.ToggleHoldEnabled) yield return Tap(keys.tabKey);
    }

    [TearDown]
    public void CloseCardTrial()
    {
        SessionState.EraseBool(BorisLife.CardTrialKey);
        Time.captureDeltaTime = previousStep;
        input.TearDown();
    }

    static IEnumerator Tap(ButtonControl button)
    {
        PlayInput.Set(button, true);
        yield return null;
        PlayInput.Set(button, false);
        yield return null;
    }

    Vector2 At(Vector3 lip) => camera.WorldToScreenPoint(lip + Vector3.down * .19f);

    IEnumerator Take()
    {
        PlayInput.Move(mouse, At(card.position));
        PlayInput.Set(mouse.leftButton, true);
        yield return null;
    }

    IEnumerator MoveTo(Vector3 lip)
    {
        var from = At(card.position);
        for (int i = 1; i <= 9; i++)
        {
            PlayInput.Move(mouse, Vector2.Lerp(from, At(lip), i / 9f));
            yield return null;
        }
    }

    void OnMat()
    {
        Assert.That(card.position.y, Is.EqualTo(Rest).Within(.002f));
        Assert.That(sensor.sharedMaterial, Is.SameAs(idleSensor));
        Assert.That(reply.sharedMaterial, Is.SameAs(idleReply));
    }

    [UnityTest]
    public IEnumerator BothDetectTheEdgeButOnlyTheWorkingHandKeepsIt()
    {
        var pads = palm.GetComponentsInChildren<Transform>().Where(t=>t.name=="Tip").ToArray();
        Assert.That(pads.Length, Is.EqualTo(4));
        float rubberDepth = pads[0].localScale.z;
        foreach (bool healthy in new[] { false, true })
        {
            if (healthy) yield return Tap(keys.digit2Key);
            yield return Take();
            yield return MoveTo(offer);
            yield return new WaitForSeconds(.45f);
            var glove = card.parent.Find("Glove.R");
            Assert.That(glove.gameObject.activeInHierarchy);
            Assert.That(Vector3.Distance(glove.position,card.TransformPoint(.153f,-.217f,-.013f)),Is.LessThan(.17f));
            MainMenuFlowTests.SaveFrame(camera,card.parent.GetComponentInChildren<UnityEngine.UI.Text>(),
                healthy ? "master-card-fixed" : "master-card");
            foreach (var pad in pads) Assert.That(pad.localScale.z, Is.LessThan(rubberDepth));
            var land = card.Find("Thumb land");
            var heel = palm.Find("Opposition/Thumb/Distal/Heel");
            var contact = land.InverseTransformPoint(heel.TransformPoint(0,0,-.5f));
            Assert.That(contact.z, Is.EqualTo(.5f).Within(.001f));
            Assert.That(Mathf.Abs(contact.x), Is.LessThan(.5f));
            Assert.That(Mathf.Abs(contact.y), Is.LessThan(.5f));
            Assert.That(sensor.sharedMaterial, Is.Not.SameAs(idleSensor));
            Assert.That(reply.sharedMaterial != idleReply, Is.EqualTo(healthy));
            float height = card.position.y;
            PlayInput.Set(mouse.leftButton, false);
            yield return new WaitForSeconds(.2f);
            Assert.That(height - card.position.y, Is.EqualTo(.008f).Within(.001f));
            Assert.That(palm.position.y - card.position.y, Is.EqualTo(.021f).Within(.001f));
            yield return new WaitForSeconds(1.3f);
            Assert.That(glove.gameObject.activeSelf, Is.False);
            if (!healthy) OnMat();
        }
        Assert.That(card.position.y, Is.GreaterThan(Rest + .04f));
        yield return Tap(keys.spaceKey);
        yield return new WaitForSeconds(1);
        OnMat();
        foreach (var pad in pads) Assert.That(pad.localScale.z, Is.EqualTo(rubberDepth).Within(.0001f));
    }

    [UnityTest]
    public IEnumerator PartialOfferCanReverseCancelAndDropAwayFromFingers()
    {
        yield return Tap(keys.digit2Key);
        var support = home + Vector3.left * .07f;
        yield return Take();
        yield return MoveTo(support);
        PlayInput.Set(mouse.leftButton, false);
        yield return null;
        yield return Take();
        yield return MoveTo(offer);
        yield return null; // Withdraw while the fingers are still closing.
        float raised = card.position.y;
        Assert.That(raised, Is.GreaterThan(Rest + .02f));
        yield return MoveTo(Vector3.Lerp(home, offer, .35f));
        Assert.That(card.position.y, Is.LessThan(raised));
        Assert.That(sensor.sharedMaterial, Is.SameAs(idleSensor));
        yield return Tap(mouse.rightButton);
        PlayInput.Move(mouse, At(offer));
        yield return new WaitForSeconds(1);
        OnMat();
        Assert.That(card.position.x, Is.EqualTo(support.x).Within(.002f));
        PlayInput.Set(mouse.leftButton, false);
        yield return null;
        yield return Take();
        yield return MoveTo(Vector3.Lerp(home, offer, .5f));
        Assert.That(card.position.y, Is.GreaterThan(Rest + .02f));
        PlayInput.Set(mouse.leftButton, false);
        yield return new WaitForSeconds(1);
        OnMat();
    }

    [UnityTest]
    public IEnumerator TwoClicksCanHandOverAndTakeBackWithSoundOff()
    {
        yield return Tap(keys.digit2Key);
        yield return Tap(keys.mKey);
        foreach (var source in palm.root.GetComponentsInChildren<AudioSource>())
            Assert.That(source.mute, Is.True, source.name);
        yield return Tap(keys.tabKey);
        yield return PlayInput.Click(At(home));
        yield return MoveTo(offer);
        yield return new WaitForSeconds(.45f);
        yield return PlayInput.Click();
        PlayInput.Move(mouse, At(home));
        yield return new WaitForSeconds(1);
        Assert.That(reply.sharedMaterial, Is.Not.SameAs(idleReply));
        Assert.That(card.position.y, Is.GreaterThan(Rest + .04f));
        yield return PlayInput.Click(At(card.position));
        yield return MoveTo(home);
        yield return PlayInput.Click();
        yield return new WaitForSeconds(1);
        OnMat();
        Assert.That(card.position.x, Is.EqualTo(home.x).Within(.002f));
    }

    [UnityTest]
    public IEnumerator OpeningBeforeHandoverRebasesTheDragAtTheClampedCard()
    {
        foreach (bool toggle in new[] { false, true })
        {
            yield return Tap(keys.digit2Key);
            if (toggle)
            {
                yield return Tap(keys.tabKey);
                yield return PlayInput.Click(At(home));
            }
            else yield return Take();
            yield return MoveTo(offer);
            yield return new WaitForSeconds(.5f);
            Assert.That(reply.sharedMaterial, Is.Not.SameAs(idleReply));
            var clamped = card.position;
            Vector2 remote = toggle ? (Vector2)palm.root.Find("Hand controls/Test").position : At(home);
            PlayInput.Move(mouse, remote);
            yield return null;
            if (toggle) yield return PlayInput.Click();
            else yield return Tap(keys.spaceKey);
            Assert.That(reply.sharedMaterial, Is.SameAs(idleReply));
            float jump = Vector3.Distance(card.position,clamped);
            Assert.That(jump, Is.LessThan(.0001f));
            var delta = new Vector3(-.009f,.003f,0);
            PlayInput.Move(mouse, remote + (At(clamped+delta)-At(clamped)));
            yield return null;
            float error = Vector3.Distance(card.position,clamped+delta);
            TestContext.WriteLine($"Two clicks={toggle}, jump={jump*1000:F4} mm, next drag error={error*1000:F4} mm");
            Assert.That(error, Is.LessThan(.0002f));
            // The small motion above is still inside the on-screen test button.
            // Put the card down over the work area, away from that control.
            if (toggle) yield return PlayInput.Click(At(home));
            else PlayInput.Set(mouse.leftButton,false);
            yield return new WaitForSeconds(.65f);
            OnMat();
        }
    }

    [UnityTest]
    public IEnumerator ResetAndUnloadedStrokeLeaveNextBodyLaunchAlone()
    {
        yield return Take();
        yield return MoveTo(offer);
        yield return Tap(keys.rKey);
        PlayInput.Set(mouse.leftButton, false);
        yield return null;
        Assert.That(Vector3.Distance(card.position, home), Is.LessThan(.002f));
        var finger = palm.Find("Index");
        var open = finger.localRotation;
        yield return Tap(keys.spaceKey);
        yield return new WaitForSeconds(.3f);
        Assert.That(Quaternion.Angle(finger.localRotation, open), Is.GreaterThan(10));
        OnMat();
        yield return new WaitForSeconds(1);
        Assert.That(Quaternion.Angle(finger.localRotation, open), Is.LessThan(.1f));
        OnMat();
        Assert.That(SessionState.GetBool(BorisLife.CardTrialKey, false), Is.False);
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        var stand = Object.FindAnyObjectByType<BorisLife>().transform;
        Assert.That(stand.Find("Card"), Is.Null);
        Assert.That(stand.Find("Chassis/Neck"), Is.Not.Null);
    }
}
#endif
