#if UNITY_EDITOR
using System.Collections;
using System.IO;
using BORis;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed partial class BorisLifeTests
{
    readonly InputTestFixture input = new();
    Mouse mouse;
    Keyboard keys;
    Transform stand, chest, face;
    Camera camera;
    Text hint;
    float captureStep;
    string save;
    byte[] original;

    [UnitySetUp]
    public IEnumerator OpenStand()
    {
        input.Setup();
        mouse = InputSystem.AddDevice<Mouse>();
        keys = InputSystem.AddDevice<Keyboard>();
        captureStep = Time.captureDeltaTime;
        Time.captureDeltaTime = 1f / 30;
        save = WorkshopProgressStore.DefaultPath;
        original = File.Exists(save) ? File.ReadAllBytes(save) : null;
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/BorisLife.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        stand = Object.FindAnyObjectByType<BorisLife>().transform;
        chest = stand.Find("Chassis");
        face = chest.Find("Neck");
        camera = stand.GetComponentInChildren<Camera>();
        hint = stand.Find("Bench controls/Action").GetComponent<Text>();
        if (SettingsMenu.ToggleHoldEnabled) yield return Tap(keys.tabKey);
        foreach (var voice in stand.GetComponentsInChildren<AudioSource>())
            Assert.That(voice.clip, Is.Not.Null, voice.name);
        Assert.That(Object.FindAnyObjectByType<WorkshopSession>(), Is.Null);
    }

    [UnityTearDown]
    public IEnumerator CloseStand()
    {
        Time.captureDeltaTime = captureStep;
        input.TearDown();
        yield return null;
        Assert.That(File.Exists(save) ? File.ReadAllBytes(save) : null, Is.EqualTo(original));
    }

    void Frame(string name) => MainMenuFlowTests.SaveFrame(camera, hint, name, true);
    Vector2 At(Transform panel) => camera.WorldToScreenPoint(panel.position);

    // The stand changes input locally. Don't write global preferences or rely
    // on the workshop's current hold setting when simulating a button edge.
    IEnumerator Hold(bool pressed, Vector2? at = null)
    {
        if (at.HasValue) PlayInput.Move(mouse, at.Value);
        PlayInput.Set(mouse.leftButton, pressed);
        yield return null;
        yield return null;
    }

    static IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl button)
    {
        PlayInput.Set(button,true);
        yield return null;
        PlayInput.Set(button,false);
        yield return null;
    }

    [UnityTest]
    public IEnumerator PanelCanPauseReverseCancelRegripAndReset()
    {
        var panel = stand.Find("Left of frame/Panel");
        Vector2 start = At(panel);
        Vector2 half = start + Vector2.right * (.21f * camera.pixelHeight / (2 * camera.orthographicSize));
        yield return PlayInput.Click(stand.Find("Bench controls/←   Окликнуть слева").position);
        yield return Hold(true, At(chest));
        PlayInput.Move(mouse, half);
        yield return null;
        yield return Hold(false);
        Assert.That(At(panel).x, Is.EqualTo(start.x).Within(.1f));
        yield return Hold(true,start);
        PlayInput.Move(mouse, half);
        yield return null;
        yield return Hold(false);
        PlayInput.Move(mouse, start);
        yield return null;
        Assert.That(At(panel).x, Is.EqualTo(half.x).Within(.1f));
        Frame("half");
        yield return Hold(true,half);
        PlayInput.Move(mouse, start);
        yield return null;
        Assert.That(At(panel).x, Is.EqualTo(start.x).Within(.1f));
        PlayInput.Move(mouse, start + (half-start)*3);
        yield return null;
        yield return Tap(mouse.rightButton);
        yield return Hold(false);
        Assert.That(At(panel).x, Is.EqualTo(half.x).Within(.1f));
        yield return Tap(keys.rKey);
        Assert.That(At(panel).x, Is.EqualTo(start.x).Within(.1f));
        Assert.That(chest.position.x, Is.Zero);
    }

    [UnityTest]
    public IEnumerator FollowsTheCarriageOnPickupPauseAndReversal()
    {
        var eye = face.Find("Eye");
        var loop = chest.Find("Neck flex").GetComponent<LineRenderer>();
        foreach (int sign in new[] {-1, 1})
        {
            yield return Tap(sign < 0 ? keys.leftArrowKey : keys.rightArrowKey);
            yield return new WaitForSeconds(4);
            var limb = stand.Find(sign < 0 ? "Left of frame" : "Right of frame");
            var panel = limb.Find("Panel");
            var start = At(panel);
            var travel = Vector2.left * (sign * camera.pixelHeight / (2 * camera.orthographicSize));
            var rest = eye.localPosition;
            yield return Hold(true,start);
            Assert.That(eye.localPosition.y,Is.LessThan(rest.y-.01f));
            Assert.That(face.forward.y,Is.LessThan(.1f), "Eyes lead the neck");
            yield return new WaitForSeconds(.7f);
            var outer = eye.localPosition;
            float yaw = face.forward.x;
            PlayInput.Move(mouse,start+.39f*travel);
            yield return new WaitForSeconds(.8f);
            var inner = eye.localPosition;
            Assert.That((outer.x-inner.x)*sign,Is.GreaterThan(.03f));
            Assert.That(inner.y,Is.LessThan(outer.y-.01f));
            Assert.That((face.forward.x-yaw)*sign,Is.GreaterThan(.12f));
            Assert.That(face.forward.y,Is.GreaterThan(.25f));
            CheckRig(loop,limb);
            PlayInput.Move(mouse,start+.39f*travel+Vector2.up*100);
            yield return new WaitForSeconds(.35f);
            Assert.That(Vector3.Distance(inner,eye.localPosition),Is.LessThan(.001f));
            PlayInput.Move(mouse,start);
            yield return new WaitForSeconds(.8f);
            Assert.That(Vector3.Distance(outer,eye.localPosition),Is.LessThan(.001f));
            Assert.That(face.forward.x,Is.EqualTo(yaw).Within(.01f));
            yield return Tap(mouse.rightButton);
            yield return Hold(false);
            yield return new WaitForSeconds(.8f);
            Assert.That(Vector3.Distance(rest,eye.localPosition),Is.LessThan(.001f));
            Assert.That(face.forward.y,Is.Zero.Within(.01f));
            Assert.That(chest.position.x,Is.Zero);
        }
    }

    [UnityTest]
    public IEnumerator CancellingASecondPickupPreservesTheEarlyOffer()
    {
        yield return Tap(keys.tabKey);
        yield return Tap(keys.rightArrowKey);
        var panel = stand.Find("Right of frame/Panel");
        var start = At(panel);
        yield return PlayInput.Click(start);
        var stop = start - Vector2.right * (.47f * camera.pixelHeight / (2 * camera.orthographicSize));
        yield return PlayInput.Click(stop);
        Assert.That(hint.text, Does.Contain("упора"));
        yield return PlayInput.Click(At(panel));
        PlayInput.Move(mouse, start);
        yield return null;
        yield return Tap(mouse.rightButton);
        Assert.That(panel.position.x, Is.EqualTo(1.165f).Within(.002f));
        Assert.That(hint.text, Does.Contain("упора"));
        yield return new WaitUntil(() => chest.position.x < -.14f, System.TimeSpan.FromSeconds(12),
            () => Assert.Fail("Boris did not take the offered edge after his reply"));
    }

    static void CheckRig(LineRenderer loop, Transform limb)
    {
        float length = 0;
        for (int i = 1; i < loop.positionCount; i++)
            length += Vector3.Distance(loop.GetPosition(i-1), loop.GetPosition(i));
        Assert.That(length, Is.EqualTo(.476f).Within(.001f));
        Assert.That(limb.Find("Leg").localScale.y, Is.EqualTo(.326f).Within(.0001f));
        Assert.That(limb.Find("Upper arm").localScale.y, Is.EqualTo(.313f).Within(.0001f));
    }

    static void CheckFreeHand(Renderer[] pieces, Bounds stop, bool carrying)
    {
        // The rear pad can sit behind the stop in the idle pose. Once carrying,
        // require separation even without depth, including the landing dip.
        foreach (var piece in pieces)
        {
            var box = piece.bounds;
            var gap = Vector3.Max(Vector3.zero, Vector3.Max(box.min-stop.max, stop.min-box.max));
            if (carrying) gap.z = 0;
            Assert.That(gap.magnitude,Is.GreaterThan(.01f),piece.name);
        }
    }

    [UnityTest]
    public IEnumerator LookingUnderTheCoverPreservesTheGestureAndShowsItsReturn()
    {
        var door = chest.Find("Service door");
        Assert.That(door.gameObject.activeSelf);
        var panel = stand.Find("Right of frame/Panel");
        var hand = stand.Find("Right of frame/Grip");
        var signals = chest.GetComponentsInChildren<Renderer>();
        Renderer Marker(string id, int sign) => System.Array.Find(signals,
            r=>r.name == id && r.transform.localPosition.x*sign > 0);
        var request = Marker("Request",1);
        var response = Marker("Return",1);
        var off = request.sharedMaterial;
        var cyan = chest.Find("Heartbeat").GetComponent<Renderer>().sharedMaterial;

        yield return Tap(keys.rightArrowKey);
        var start = At(panel);
        yield return Hold(true,start);
        var travel = Vector2.left*camera.pixelHeight/(2*camera.orthographicSize);
        PlayInput.Move(mouse,start+.21f*travel);
        yield return null;
        float midway = panel.position.x;
        yield return Tap(keys.cKey);
        Assert.That(door.gameObject.activeSelf,Is.False);
        Assert.That(panel.position.x,Is.EqualTo(midway).Within(.001f));
        Assert.That(hint.text,Does.Contain("ПКМ"));
        Assert.That(request.sharedMaterial,Is.SameAs(off));
        PlayInput.Move(mouse,start+.46f*travel);
        yield return Hold(false);
        yield return new WaitUntil(()=>request.sharedMaterial!=off,System.TimeSpan.FromSeconds(10),
            ()=>Assert.Fail("Missing command"));
        Assert.That(response.sharedMaterial,Is.SameAs(off));
        Frame("command");
        yield return new WaitUntil(()=>response.sharedMaterial==cyan,System.TimeSpan.FromSeconds(10),
            ()=>Assert.Fail("Missing return"));
        Assert.That(Marker("Return",-1).sharedMaterial,Is.SameAs(off));
        // The free arm counterbalances the grip without claiming contact.
        Assert.That(Marker("Request",-1).sharedMaterial,Is.SameAs(Trace("Grip command",-1).sharedMaterial));
        Assert.That(Marker("Request",-1).sharedMaterial,Is.Not.SameAs(off));
        Frame("feedback");
        var contact = hand.position-panel.position;
        yield return PlayInput.Click(stand.Find("Bench controls/C   Под крышкой").position);
        Assert.That(door.gameObject.activeSelf);
        Assert.That((hand.position-panel.position-contact).magnitude,Is.LessThan(.0001f));
        yield return Tap(keys.rKey);
        Assert.That(response.sharedMaterial,Is.SameAs(off));
        Assert.That(request.sharedMaterial,Is.SameAs(off));
    }

    [UnityTest]
    public IEnumerator BothSidesRepeatFromCallToPlantedStep()
    {
        var loop = chest.Find("Neck flex").GetComponent<LineRenderer>();
        var eye = face.Find("Eye");
        float rest = eye.localPosition.x;
        var slack = loop.GetPosition(12);
        Frame("00-rest");
        var caption = stand.Find("Bench controls/Voice").GetComponent<Text>();
        for (int trial=0; trial<10; trial++)
        {
            yield return Tap(trial%4 < 2 ? keys.digit2Key : keys.digit1Key);
            bool left = trial%2 == 0;
            string prefix = left ? "L" : "R";
            int sign = left ? -1 : 1;
            var near = stand.Find(left ? "Left of frame" : "Right of frame");
            var far = stand.Find(left ? "Right of frame" : "Left of frame");
            var foot = near.Find("Foot");
            var anchor = far.Find("Foot");
            var freeHand = far.Find("Grip").GetComponentsInChildren<Renderer>();
            var stop = far.Find("Stop").GetComponent<Renderer>().bounds;
            Assert.That(freeHand,Is.Not.Empty);
            var panel = near.Find("Panel");
            var pad = near.Find("Grip/Index/Middle/Distal/Tip");
            var lip = panel.Find("Lip").GetComponent<Renderer>();
            var arm = near.Find("Forearm").GetComponent<Renderer>();
            var bridge = near.Find("Grip/Palm contact").GetComponent<Renderer>();
            var heelPad = near.Find("Grip/Opposition/Thumb/Distal/Heel").GetComponent<Renderer>();
            // The centred wrist approaches over the top and then behind the lip.
            // Measure separation along the actual surfaces as the sleeve turns.
            var sleeve = new Envelope(arm);
            var edge = new Envelope(lip);
            float Clearance()
            {
                sleeve.Read();
                edge.Read();
                return sleeve.Gap(edge);
            }
            if (trial == 5)
            {
                yield return Tap(keys.tabKey);
                yield return Tap(keys.mKey);
            }
            yield return Tap(left ? keys.leftArrowKey : keys.rightArrowKey);
            Assert.That(stand.Find("MasterCall").GetComponent<AudioSource>().panStereo*sign, Is.GreaterThan(.6f));
            foreach (var voice in stand.GetComponentsInChildren<AudioSource>())
                Assert.That(voice.mute, Is.EqualTo(trial >= 5));
            var planted = anchor.position;
            var home = foot.position;
            bool looking = false, turned = false, spoke = false;
            // captureDeltaTime fixes simulation time even when the GPU stalls to save a frame.
            int limit = Time.frameCount + 30*6;
            while (!spoke || caption.text != "")
            {
                CheckRig(loop,near);
                CheckFreeHand(freeHand,stop,false);
                Assert.That(Time.frameCount, Is.LessThan(limit), "Missing answer");
                if (!looking && (eye.localPosition.x-rest)*sign > .065f)
                {
                    Assert.That(Mathf.Abs(face.forward.x), Is.LessThan(.001f));
                    looking = true;
                    if (trial < 2) Frame(prefix+"1-eyes");
                }
                if (!turned && -face.forward.x*sign > .47f)
                {
                    Assert.That(looking);
                    Assert.That(Vector3.Distance(slack,loop.GetPosition(12)),Is.GreaterThan(.022f));
                    turned = true;
                    if (trial < 2) Frame(prefix+"2-turn");
                }
                if (!spoke && caption.text.Contains("Мастер"))
                {
                    Assert.That(turned);
                    spoke = true;
                    if (trial < 2) Frame(prefix+"3-voice");
                }
                Assert.That(foot.position, Is.EqualTo(home));
                yield return null;
            }

            Vector2 start = At(panel);
            if (trial < 5) yield return Hold(true,start);
            else yield return PlayInput.Click(start);
            Assert.That(hint.text, Does.Contain("ПКМ"),
                $"Pass {trial+1}: pickup at {start}, actual {mouse.position.ReadValue()}, held={mouse.leftButton.isPressed}");
            for (int i=1; i<=12; i++)
            {
                PlayInput.Move(mouse,start-Vector2.right*(sign*i*.04f*camera.pixelHeight/(2*camera.orthographicSize)));
                yield return null;
                CheckFreeHand(freeHand,stop,false);
            }
            Assert.That(panel.position.x*sign,Is.EqualTo(1.165f).Within(.002f),
                $"Pass {trial+1}: {hint.text}, {mouse.position.ReadValue()}, held={mouse.leftButton.isPressed}");
            if (trial < 5) yield return Hold(false);
            else yield return PlayInput.Click();
            bool contact = false, loaded = false, toeOff = false, up = false, heelDown = false;
            Vector3 grip = default;
            limit = Time.frameCount + 30*5;
            while (hint.text != "Окликните Бориса слева или справа")
            {
                CheckRig(loop,near);
                CheckFreeHand(freeHand,stop,contact);
                Assert.That(far.Find("Forearm").localScale.y,Is.EqualTo(.313f).Within(.0001f));
                Assert.That(Time.frameCount, Is.LessThan(limit), "Step did not finish");
                Assert.That(Clearance(), Is.GreaterThan(.005f), "Forearm must clear the lip throughout the reach and step");
                Assert.That(anchor.position,Is.EqualTo(planted));
                Assert.That(anchor.rotation,Is.EqualTo(Quaternion.identity));
                var toe = foot.TransformPoint(0,0,-.219f);
                var heel = foot.TransformPoint(0,0,.121f);
                float clearance = Mathf.Min(toe.y,heel.y);
                Assert.That(clearance, Is.InRange(-.0001f,.10f), "Sole clearance");
                if (!contact && chest.position.x*sign < -.01f)
                {
                    grip = pad.position-panel.position;
                    Assert.That(grip.z+pad.localScale.z*.5f,Is.EqualTo(-.0545f).Within(.001f), "Rubber meets enamel");
                    Assert.That(Mathf.Abs(grip.x), Is.LessThan(.29f));
                    contact = true;
                    if (trial < 2) Frame(prefix+"4-contact");
                }
                if (contact)
                {
                    Assert.That(Vector3.Distance(pad.position-panel.position,grip), Is.LessThan(.0002f));
                    Assert.That(bridge.bounds.min.y,Is.EqualTo(lip.bounds.max.y).Within(.0002f));
                    Assert.That(heelPad.bounds.min.z,Is.EqualTo(lip.bounds.max.z).Within(.0002f));
                }
                if (!loaded && chest.position.x*sign < -.145f)
                {
                    Assert.That(foot.position, Is.EqualTo(home));
                    loaded = true;
                    if (trial < 2) Frame(prefix+"5-load");
                }
                if (!toeOff && heel.y > .015f && toe.y < .001f)
                {
                    Assert.That(loaded);
                    Assert.That(Vector3.Distance(toe,home+Vector3.back*.219f),Is.LessThan(.001f));
                    toeOff = true;
                }
                if (!up && clearance > .075f)
                {
                    Assert.That(toeOff);
                    up = true;
                    if (trial < 2) Frame(prefix+"6-step");
                }
                if (up && heel.y < .0001f && toe.y > .02f)
                {
                    Assert.That(heel.z,Is.EqualTo(-.004f).Within(.001f));
                    heelDown = true;
                }
                yield return null;
            }
            Assert.That(heelDown);
            CheckFreeHand(freeHand,stop,true);
            Assert.That(Clearance(),Is.GreaterThan(.005f));
            Assert.That(foot.rotation,Is.EqualTo(Quaternion.identity));
            Assert.That(foot.position.y,Is.Zero.Within(.0001f));
            Assert.That((foot.position.x-home.x)*sign, Is.GreaterThan(.17f));
            Assert.That(anchor.position,Is.EqualTo(planted));
            if (trial < 2 || trial == 9) Frame(prefix+"7-land-"+(trial+1));
        }
    }
}
#endif
