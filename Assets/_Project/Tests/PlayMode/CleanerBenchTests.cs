#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed class CleanerBenchTests
{
    const string Mode = "BORis.Input.ToggleHold";
    readonly InputTestFixture input = new();
    int previousMode;
    Keyboard keyboard;
    Mouse mouse;
    CleanerBench bench;
    CleanerBenchView rig;
    Camera eye;

    [SetUp]
    public void Setup()
    {
        previousMode = PlayerPrefs.GetInt(Mode, -1);
        input.Setup();
        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
    }

    [TearDown]
    public void Restore()
    {
        if (previousMode == -1) PlayerPrefs.DeleteKey(Mode);
        else PlayerPrefs.SetInt(Mode, previousMode);
        input.TearDown();
    }

    IEnumerator Press(Key key)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        yield return null;
    }

    IEnumerator Point(Vector2 position, bool down = false)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState { position = position, buttons = (ushort)(down ? 1 : 0) });
        yield return null;
        yield return null;
    }

    IEnumerator Open(bool toggle)
    {
        PlayerPrefs.SetInt(Mode, toggle ? 1 : 0);
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
        yield return null;
        bench = Object.FindAnyObjectByType<CleanerBench>();
        Assert.That(bench, Is.Not.Null);
        if (!toggle) Capture("cleaner-00", Camera.main, Object.FindAnyObjectByType<Canvas>());
        yield return Press(Key.F9);
        Assert.That(bench.IsOpen, Is.True);
        rig = Object.FindAnyObjectByType<CleanerBenchView>();
        eye = rig.GetComponentInChildren<Camera>();
    }

    IEnumerator Stroke(Vector2 from, Vector2 to)
    {
        yield return Point(from, true);
        if (SettingsMenu.ToggleHoldEnabled) yield return Point(from);
        yield return Point(to, true);
        yield return Point(to);
    }

    [UnityTest]
    public IEnumerator CompareRemoveUnwindRetestAndReturnToUnchangedMenu()
    {
        var store = new WorkshopProgressStore(WorkshopProgressStore.DefaultPath);
        Assert.That(store.TrySave(NewGameProgressTests.OldProgress(), out _), Is.True);
        var saved = File.ReadAllBytes(store.FilePath);
        yield return Open(false);
        var hub = rig.transform.Find("Brush");
        Vector2 At(Vector3 offset) => eye.WorldToScreenPoint(hub.position + offset);
        yield return Stroke(At(Vector3.right), At(Vector3.forward));
        Assert.That(Mathf.Abs(bench.Left.Angle), Is.LessThan(18));
        yield return Stroke(eye.WorldToScreenPoint(hub.position + Vector3.right * 4.22f),
            eye.WorldToScreenPoint(hub.position + Vector3.right * 3.22f + Vector3.forward));
        Assert.That(Mathf.Abs(bench.Right.Angle), Is.GreaterThan(80));
        Capture("cleaner-01");
        yield return Stroke(At(Vector3.zero), At(Vector3.zero));
        Assert.That(bench.Left.Parked, Is.True);
        yield return Press(Key.Space);
        Assert.That(bench.Powered, Is.False);
        yield return new WaitUntil(() => !rig.Moving, TimeSpan.FromSeconds(3), () => Assert.Fail("Brush did not reach the tray"));
        var line = rig.GetComponentInChildren<LineRenderer>();
        Assert.That(line.enabled, Is.True);
        Capture("cleaner-02");
        Vector2 tip = eye.WorldToScreenPoint(line.GetPosition(line.positionCount - 1));
        yield return Point(tip, true);
        yield return Point(tip + Vector2.right * Screen.height * .09f, true);
        Capture("cleaner-02-pull");
        yield return Press(Key.Escape);
        yield return Point(tip);
        Assert.That(bench.IsOpen && line.enabled, Is.True);
        yield return Stroke(tip, tip + Vector2.right * Screen.height * .26f);
        Assert.That(bench.Left.Condition, Is.EqualTo(CleanerDrive.Fault.None));
        Assert.That(line.enabled, Is.False);
        Capture("cleaner-02-free");
        yield return Stroke(At(Vector3.zero), At(Vector3.zero));
        yield return new WaitUntil(() => !rig.Moving, TimeSpan.FromSeconds(3), () => Assert.Fail("Brush did not seat"));
        Assert.That(bench.Left.Parked, Is.False);
        yield return Stroke(At(Vector3.right), At(Vector3.forward));
        Assert.That(Mathf.Abs(bench.Left.Angle), Is.GreaterThan(75));
        yield return Press(Key.Escape);
        Assert.That(bench.IsOpen, Is.False);
        Assert.That(bench.GetComponent<MainMenu>().isActiveAndEnabled, Is.True);
        var settings = Object.FindAnyObjectByType<SettingsMenu>();
        settings.Open();
        yield return Press(Key.F9);
        Assert.That(bench.IsOpen, Is.False, "F9 must leave an open settings panel alone");
        settings.Close();
        yield return Press(Key.F9);
        Assert.That(bench.IsOpen && bench.Left.Condition == CleanerDrive.Fault.Snag, Is.True);
        yield return Press(Key.Space);
        yield return Press(Key.N);
        yield return new WaitForSecondsRealtime(.4f);
        var voices = rig.GetComponents<AudioSource>();
        Assert.That(voices.Any(s => s.volume > 0 && s.isPlaying), Is.True);
        yield return Press(Key.Escape);
        Assert.That(voices.All(s => !s.isPlaying), Is.True);
        yield return Press(Key.F9);
        Assert.That(Object.FindObjectsByType<CleanerBenchView>().Length, Is.EqualTo(1));
        Assert.That(bench.Powered || bench.Loaded, Is.False);
        Assert.That(voices.All(s => !s.isPlaying), Is.True);
        yield return Press(Key.R);
        yield return Press(Key.Escape);
        Assert.That(bench.GetComponent<MainMenu>().isActiveAndEnabled, Is.True);
        Assert.That(File.ReadAllBytes(store.FilePath), Is.EqualTo(saved));
        Assert.That(File.Exists(WorkshopProgressStore.CoastalPath), Is.False);
    }

    [UnityTest]
    public IEnumerator ToggleGripAndLoadingRevealSlipOnlyUnderPressure()
    {
        yield return Open(true);
        yield return Press(Key.Tab);
        var hub = rig.transform.Find("Brush");
        yield return Stroke(eye.WorldToScreenPoint(hub.position + Vector3.right),
            eye.WorldToScreenPoint(hub.position + Vector3.forward));
        Assert.That(Mathf.Abs(bench.Left.Angle), Is.GreaterThan(80));
        yield return Press(Key.Space);
        yield return new WaitUntil(() => bench.Left.Speed >= 256 && bench.Right.Speed >= 256,
            TimeSpan.FromSeconds(3), () => Assert.Fail("Both brushes must reach idle speed before the load test"));
        Assert.That(bench.Left.Speed, Is.EqualTo(bench.Right.Speed).Within(1));
        Assert.That(bench.Left.Speed, Is.GreaterThan(200));
        yield return Press(Key.N);
        yield return new WaitForSecondsRealtime(.6f);
        Assert.That(bench.Left.MotorSpeed, Is.EqualTo(bench.Right.MotorSpeed));
        Assert.That(bench.Left.Speed, Is.LessThan(bench.Right.Speed * .25f));
        var sources = rig.GetComponents<AudioSource>();
        Assert.That(sources.Any(s => s.clip.name == "Rubber" && s.volume > .06f), Is.True);
        Assert.That(sources.Count(s => s.clip.name == "Bristles" && s.volume > 0), Is.EqualTo(2));
        yield return new WaitForSecondsRealtime(.8f);
        Capture("cleaner-03");
        float shaft = bench.Left.Angle, motor = bench.Left.PulleyAngle, other = bench.Right.Angle;
        yield return new WaitForSecondsRealtime(.5f);
        Capture("cleaner-03-slip");
        Assert.That(bench.Left.Angle - shaft, Is.LessThan((bench.Left.PulleyAngle - motor) * .25f));
        Assert.That(bench.Right.Angle - other, Is.EqualTo(bench.Left.PulleyAngle - motor).Within(1));
        yield return Press(Key.Space);
        Vector2 roller = eye.WorldToScreenPoint(rig.transform.Find("Tensioner").position);
        Vector2 stop = roller - Vector2.right * Screen.height * .13f;
        yield return Point(roller, true);
        yield return Point(stop);
        Assert.That(bench.Left.Tensioned, Is.False, "Toggle mode needs a second press to commit the adjustment");
        yield return Point(stop, true);
        yield return Point(stop);
        Assert.That(bench.Left.Tensioned, Is.True);
        yield return Press(Key.Space);
        yield return Press(Key.N);
        yield return new WaitForSecondsRealtime(.6f);
        Assert.That(bench.Left.Speed, Is.EqualTo(bench.Right.Speed).Within(1));
        Assert.That(sources.Single(s => s.clip.name == "Rubber").volume, Is.Zero);
        yield return new WaitForSecondsRealtime(.8f);
        Capture("cleaner-04");
        yield return Press(Key.R);
        Assert.That(bench.Powered || bench.Left.Tensioned, Is.False);
        yield return Press(Key.Escape);
    }

    void Capture(string name) => Capture(name, eye, rig.GetComponentInChildren<Canvas>());

    static void Capture(string name, Camera eye, Canvas canvas)
    {
        string directory = Environment.GetEnvironmentVariable("BORIS_EVIDENCE");
        if (string.IsNullOrEmpty(directory)) return;
        int mask = eye.cullingMask;
        float size = eye.orthographicSize;
        float distance = canvas.planeDistance;
        var oldCamera = canvas.worldCamera;
        var frame = RenderTexture.GetTemporary(1280, 720, 24);
        var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            eye.targetTexture = frame;
            eye.cullingMask |= 1 << canvas.gameObject.layer;
            if (eye != Camera.main) eye.orthographicSize = 3.6f;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = eye;
            canvas.planeDistance = .5f;
            Canvas.ForceUpdateCanvases();
            eye.Render();
            RenderTexture.active = frame;
            pixels.ReadPixels(new(0, 0, 1280, 720), 0, 0);
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), pixels.EncodeToPNG());
        }
        finally
        {
            eye.targetTexture = null;
            eye.cullingMask = mask;
            eye.orthographicSize = size;
            canvas.planeDistance = distance;
            canvas.worldCamera = oldCamera;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.ForceUpdateCanvases();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(frame);
            Object.Destroy(pixels);
        }
    }
}
#endif
