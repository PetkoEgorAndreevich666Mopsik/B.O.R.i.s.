using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class MenuWorkshopViewTests
{
    const string Mira = "A-001";

    internal static string Seed(float hour, float storm)
    {
        string path = WorkshopProfiles.PathFor(2);
        var snapshot = new WorkshopProgress
        {
            version = 2, day = 3, playSeconds = 172, hasSolderingStation = true,
            nextOrder = Mira, activeOrder = Mira, activeReward = 100,
            activeInstance = Guid.NewGuid().ToString("N"),
            coast = new CoastalWeather.State { hour = hour, storm = storm, started = true },
            customer = new CustomerRepair { location = CustomerLocation.Workbench, stickerLifted = true }
        };
        Assert.That(new WorkshopProgressStore(path, 2).TryReset(snapshot, out var reason), Is.True, reason);
        Assert.That(WorkshopProfiles.TrySelect(2, out reason), Is.True, reason);
        return path;
    }

    internal static IEnumerator WaitForRoom()
    {
        yield return new WaitUntil(() => Object.FindAnyObjectByType<MenuWorkshopView>()?.Ready == true,
            TimeSpan.FromSeconds(20), () => Assert.Fail("The live menu did not load"));
        yield return new WaitForSecondsRealtime(.6f);
    }

    [UnityTest]
    public IEnumerator RestoredCounterIsReadOnlyAndKeepsThePlayersMouse()
    {
        foreach (bool evening in new[] { true, false })
        {
            float hour = evening ? 18.75f : 9.25f, storm = evening ? .86f : 0;
            string file = Seed(hour, storm);
            var original = File.ReadAllBytes(file);
            yield return SceneManager.LoadSceneAsync("main_menu");
            yield return WaitForRoom();
            var session = Object.FindAnyObjectByType<WorkshopSession>();
            var weather = Object.FindAnyObjectByType<CoastalWeather>();
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("main_menu"));
            Assert.That(session.enabled || session.TrySaveNow(out _), Is.False);
            Assert.That(session.PlaySeconds, Is.EqualTo(172));
            Assert.That(session.Companion.Walk.AtCounter, Is.True);
            Assert.That(session.ActiveOrder.OrderId, Is.EqualTo(Mira));
            Assert.That(weather.Hour, Is.EqualTo(hour));
            Assert.That(weather.Storm, Is.EqualTo(storm));
            Assert.That(Object.FindObjectsByType<AudioListener>(), Has.Length.EqualTo(1));
            Assert.That(Object.FindObjectsByType<EventSystem>(), Has.Length.EqualTo(1));
            Assert.That(Object.FindAnyObjectByType<InteractionController>(), Is.Null);
            Assert.That(Cursor.visible && Cursor.lockState == CursorLockMode.None, Is.True);
            var view = Camera.main;
            var head = session.Companion.TalkAnchor;
            var projected = view.WorldToViewportPoint(head.position);
            Assert.That(projected.z, Is.Positive);
            Assert.That(projected.x, Is.InRange(.42f, .94f));
            Assert.That(projected.y, Is.InRange(.24f, .97f));
            MainMenuFlowTests.SaveFrame(view, GameObject.Find("MenuCanvas").GetComponentInChildren<Text>(),
                evening ? "title-rain" : "title-morning", true);
            var intro = new WorkshopProgress { version = 2, day = 1, nextOrder = "boris-introduction", hasSolderingStation = true };
            Assert.That(new WorkshopProgressStore(WorkshopProfiles.PathFor(1), 2).TryReset(intro, out _));
            Assert.That(WorkshopProfiles.TrySelect(1, out _));
            yield return SceneManager.LoadSceneAsync("main_menu");
            CollectionAssert.AreEqual(original, File.ReadAllBytes(file));
            Assert.That(GameObject.Find("Illustration").GetComponent<RawImage>().texture.name, Is.EqualTo("case"));
            Assert.That(Object.FindAnyObjectByType<WorkshopSession>(), Is.Null);
        }
    }

#if UNITY_EDITOR
    [UnityTest]
    public IEnumerator LockedWorkshopCanRetryThenFadeIntoTheSameRoom()
    {
        var file = Seed(9.25f, 0);
        yield return SceneManager.LoadSceneAsync("main_menu");
        yield return WaitForRoom();
        var menu = Object.FindAnyObjectByType<MainMenu>();
        var preview = Object.FindAnyObjectByType<MenuWorkshopView>();
        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
            menu.ContinueIntroduction();
        yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("main_menu"));
        Assert.That(preview.Ready, Is.True);
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        var camera = Camera.main;
        var music = GameObject.Find("MenuBackdrop").GetComponent<AudioSource>();
        Assert.That(music.isPlaying && music.clip.name == "BeforeTheShift", Is.True);
        var eye = camera.transform.position;
        menu.ContinueIntroduction();
        yield return null;
        var cover = GameObject.Find("Transition").GetComponent<Image>();
        float previous = 0;
        int closing = 0, opening = 0;
        bool dark = false;
        float deadline = Time.realtimeSinceStartup + 15;
        while (cover)
        {
            Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "Fade did not end");
            float alpha = cover.color.a;
            Assert.That(Mathf.Abs(alpha - previous), Is.LessThan(.19f));
            if (alpha == 1) dark = true;
            if (alpha < previous) { Assert.That(dark); opening++; }
            if (alpha > previous) { Assert.That(!dark || alpha == 1); closing++; }
            if (!dark) Assert.That(camera.transform.position, Is.EqualTo(eye));
            previous = alpha;
            yield return null;
        }
        Assert.That(closing, Is.GreaterThan(6));
        Assert.That(opening, Is.GreaterThan(6));
        Assert.That(previous, Is.LessThan(.05f));
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("CoastalWorkshop"));
        Assert.That(SceneManager.sceneCount, Is.EqualTo(1));
        Assert.That(Object.FindAnyObjectByType<WorkshopSession>(), Is.SameAs(session));
        Assert.That(Object.FindObjectsByType<AudioListener>(), Has.Length.EqualTo(1));
        Assert.That(Object.FindObjectsByType<EventSystem>(), Has.Length.EqualTo(1));
        Assert.That(session.Arrival.Connected && session.Window.enabled && session.enabled, Is.True);
        Assert.That(session.Companion.Walk.AtCounter, Is.True);
        Assert.That(session.SavePath, Is.EqualTo(file));
        var wind = Object.FindAnyObjectByType<WorkshopAmbience>().transform.Find("BalconyWind").GetComponent<AudioSource>();
        Assert.That(music == null, Is.True, "Menu music must end with the title scene");
        Assert.That(wind.clip.name, Is.EqualTo("Surf"));
        var factory = wind.transform.parent.Find("DistantTraffic").GetComponent<AudioSource>();
        Assert.That(factory.clip.name, Is.EqualTo("Factory"));
        Assert.That(factory.loop && factory.isPlaying, Is.True);
        Assert.That(wind.loop && wind.isPlaying, Is.True);
        Assert.That(session.TrySaveNow(out var reason), Is.True, reason);
        Assert.That(new WorkshopProgressStore(file, 2).TryLoad(out var data, out reason), Is.True, reason);
        Assert.That(data.activeOrder, Is.EqualTo(Mira));
        Assert.That(data.customer.stickerLifted, Is.True);
        Assert.That(data.playSeconds, Is.GreaterThan(172));
        Assert.That(data.coast.hour, Is.GreaterThan(9.25f));
        Assert.That(data.arrival.connected, Is.True);
    }

    [UnityTest]
    public IEnumerator ChangingSlotDuringFadeCancelsWithoutWritingAndAllowsRetry()
    {
        string other = WorkshopProfiles.PathFor(1);
        Assert.That(new WorkshopProgressStore(other, 2).TryReset(new WorkshopProgress
            { version = 2, day = 1, nextOrder = "boris-introduction", hasSolderingStation = true }, out _));
        var file = Seed(9.25f, 0);
        var before = File.ReadAllBytes(file);
        var neighbour = File.ReadAllBytes(other);
        yield return SceneManager.LoadSceneAsync("main_menu");
        yield return WaitForRoom();
        var menu = Object.FindAnyObjectByType<MainMenu>();
        menu.ContinueIntroduction();
        Assert.That(WorkshopProfiles.TrySelect(1, out _));
        yield return new WaitUntil(() => !Object.FindAnyObjectByType<WorkshopTransition>(),
            TimeSpan.FromSeconds(10), () => Assert.Fail("Failed to cancel"));
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("main_menu"));
        Assert.That(GameObject.Find("MenuCanvas").GetComponent<GraphicRaycaster>().enabled);
        Assert.That(GameObject.Find("ContinueButton").GetComponent<Button>().IsInteractable());
        CollectionAssert.AreEqual(before, File.ReadAllBytes(file));
        CollectionAssert.AreEqual(neighbour, File.ReadAllBytes(other));
        menu.ContinueIntroduction();
        yield return new WaitUntil(() => !Object.FindAnyObjectByType<WorkshopTransition>(),
            TimeSpan.FromSeconds(10), () => Assert.Fail("Could not retry"));
        Assert.That(Object.FindAnyObjectByType<WorkshopSession>().SavePath, Is.EqualTo(file));
        CollectionAssert.AreEqual(neighbour, File.ReadAllBytes(other));
    }

    [UnityTest]
    public IEnumerator ChangedFileWhileMenuIsOpenReloadsFromDisk()
    {
        var store = new WorkshopProgressStore(Seed(9.25f, 0), 2);
        yield return SceneManager.LoadSceneAsync("main_menu");
        yield return WaitForRoom();
        var staged = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(store.TryLoad(out var data, out _));
        data.balance = 419;
        Assert.That(store.TrySave(data, out _));
        Object.FindAnyObjectByType<MainMenu>().ContinueIntroduction();
        yield return new WaitUntil(() => !Object.FindAnyObjectByType<WorkshopTransition>(),
            TimeSpan.FromSeconds(20), () => Assert.Fail("Continue did not complete"));
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(staged == null, Is.True);
        Assert.That(session.Balance, Is.EqualTo(419));
    }

    // Batch mode has no visible Game view. Draw a real 720p frame including the
    // menu/HUD, then read a pixel to include graphics completion in the interval.
    sealed class OffscreenView : IDisposable
    {
        readonly RenderTexture output = RenderTexture.GetTemporary(1280, 720, 24);
        readonly Texture2D pixel = new(1, 1, TextureFormat.RGB24, false);
        Camera camera;
        Canvas canvas;
        RenderTexture previous;
        RenderMode mode;
        Camera previousCamera;
        float distance;

        public void Draw()
        {
            if (!camera || !camera.isActiveAndEnabled)
            {
                camera = Camera.main;
                previous = camera.targetTexture;
                camera.targetTexture = output;
                canvas = GameObject.Find(camera.gameObject.scene.name == "main_menu" ? "MenuCanvas" : "PrototypeHUD")
                    .GetComponent<Canvas>();
                mode = canvas.renderMode;
                previousCamera = canvas.worldCamera;
                distance = canvas.planeDistance;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = camera.nearClipPlane + .05f;
                Canvas.ForceUpdateCanvases();
            }
            var active = RenderTexture.active;
            try
            {
                camera.Render();
                RenderTexture.active = output;
                pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
            }
            finally { RenderTexture.active = active; }
        }

        public void Dispose()
        {
            if (canvas)
            {
                canvas.renderMode = mode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = distance;
            }
            if (camera) camera.targetTexture = previous;
            RenderTexture.ReleaseTemporary(output);
            Object.Destroy(pixel);
        }
    }

    [UnityTest]
    public IEnumerator MeasureContinueWithStagedRoom()
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            Assert.Ignore("The transition benchmark requires graphics.");
        var rows = new List<string> { "run,mode,menuToRoomMs,clickToActiveMs,frame,elapsedMs,frameMs,phase,clickToVisibleMs" };
        int run = 0;
        Seed(18.75f, .86f);
        while (run < 4)
        {
            double menuStart = Time.realtimeSinceStartupAsDouble;
            yield return SceneManager.LoadSceneAsync("main_menu");
            yield return new WaitUntil(() => Object.FindAnyObjectByType<MenuWorkshopView>()?.Ready == true,
                TimeSpan.FromSeconds(20), () => Assert.Fail("No preview"));
            double background = (Time.realtimeSinceStartupAsDouble - menuStart) * 1000;
            yield return new WaitForSecondsRealtime(.7f);
            var staged = Object.FindAnyObjectByType<WorkshopSession>();
            var menu = Object.FindAnyObjectByType<MainMenu>();
            var frames = new List<double>(512);
            using var output = new OffscreenView();
            output.Draw();
            yield return null;
            output.Draw();
            double start = Time.realtimeSinceStartupAsDouble;
            menu.ContinueIntroduction();
            do
            {
                yield return null;
                output.Draw();
                var elapsed = Time.realtimeSinceStartupAsDouble - start;
                frames.Add(elapsed * 1000);
                if (elapsed > 20) Assert.Fail("Could not enter the workshop");
            } while (SceneManager.GetActiveScene().name != "CoastalWorkshop"
                || Object.FindAnyObjectByType<WorkshopSession>()?.IsProgressReady != true);
            Assert.That(Object.FindObjectsByType<WorkshopSession>(), Has.Length.EqualTo(1));
            Assert.That(Object.FindAnyObjectByType<InteractionController>(), Is.Not.Null);
            Assert.That(Object.FindAnyObjectByType<WorkshopSession>().ActiveOrder.OrderId, Is.EqualTo(Mira));
            double total = frames[^1];
            Assert.That(Object.FindAnyObjectByType<WorkshopSession>(), Is.SameAs(staged));
            string mode = "fade";
            run++;
            yield return new WaitUntil(() => !Object.FindAnyObjectByType<WorkshopTransition>(),
                TimeSpan.FromSeconds(20), () => Assert.Fail("Transition did not finish"));
            double visible = (Time.realtimeSinceStartupAsDouble - start) * 1000;
            for (int i = 0; i < frames.Count; i++)
            {
                double dt = frames[i] - (i > 0 ? frames[i - 1] : 0);
                string phase = i == frames.Count - 1 ? "activation" : "transition";
                rows.Add(FormattableString.Invariant($"{run},{mode},{background:F3},{total:F3},{i + 1},{frames[i]:F3},{dt:F3},{phase},{visible:F3}"));
            }
            Debug.Log($"Menu trial {run} {mode}: {background:F1} ms to preview, {total:F1} ms to activate, {visible:F1} ms to full visibility.");
        }
        string directory = Environment.GetEnvironmentVariable("BORIS_EVIDENCE");
        if (!string.IsNullOrEmpty(directory))
            File.WriteAllLines(Path.Combine(directory, "transitions.csv"), rows);
    }
#endif
}
