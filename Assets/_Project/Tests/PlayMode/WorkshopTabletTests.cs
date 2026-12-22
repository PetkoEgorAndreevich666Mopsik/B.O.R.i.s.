using System;
using System.Collections;
using System.IO;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class WorkshopTabletTests
{
    readonly InputTestFixture input = new();

    [UnityTest, Category("RepairChecklist")]
    public IEnumerator FolioFitsNarrowAndUltrawideViewsWithoutClosingTheJournal()
    {
        input.Setup();
        var keyboard = InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        const string id = "boris-introduction";
        var data = new WorkshopProgress
        {
            version = 2, nextOrder = id, activeOrder = id, activeInstance = Guid.NewGuid().ToString("N"),
            hasSolderingStation = true, introductionAtWorkbench = true, introductionCleanZones = 7,
            introductionCoverParked = true, arrival = new FirstArrival.State { visited = true, connected = true },
            introductionRepair = new IntroductionRepair
                { drive = IntroductionDrive.Replacement, powerObserved = true, probe = ArmProbe.Silent }
        };
        Assert.That(new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2)
            .TryReset(data, out string reason), Is.True, reason);
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/CoastalWorkshop.unity");
        yield return null;
        var player = Object.FindAnyObjectByType<PlayerController>();
        keyboard.MakeCurrent();
        PlayInput.Set(keyboard[Key.Tab], true);
        yield return null;
        yield return null;
        PlayInput.Set(keyboard[Key.Tab], false);
        Assert.That(player.GetComponent<RepairHUD>().IsJournalOpen, Is.True);
        var journal = player.GetComponentInChildren<RepairChecklistView>();
        var casing = journal.GetComponentsInChildren<WorkshopTablet>().Single(t => t.name == "Leather folio");
        Assert.That(casing.mainTexture, Is.Not.Null);
        yield return CheckPanel(player.View, (RectTransform)journal.transform, "tablet", casing);
        var content = (RectTransform)journal.transform.Find("JournalScroll/JournalContent");
        Assert.That(content, Is.Not.Null);
        for (int page = 0; page < 4; page++)
        {
            journal.GetComponentsInChildren<Button>(true).Single(b => b.name == "JournalTab" + page).onClick.Invoke();
            if (page == 0)
            {
                Assert.That(content.Find("JournalObservations").gameObject.activeInHierarchy, Is.False);
                journal.GetComponentsInChildren<Button>().Single(b => b.name == "JournalNotes").onClick.Invoke();
                Assert.That(content.Find("JournalObservations").gameObject.activeInHierarchy, Is.True);
            }
            Canvas.ForceUpdateCanvases();
            foreach (var name in new[] { "JournalRequest", "JournalObservations", "JournalAdvice" })
            {
                var label = content.GetComponentsInChildren<Text>(true).Single(t => t.name == name);
                if (!label.gameObject.activeInHierarchy || string.IsNullOrEmpty(label.text)) continue;
                Assert.That(label.rectTransform.rect.height, Is.GreaterThanOrEqualTo(label.preferredHeight - 1), name);
                float bottom = -label.rectTransform.anchoredPosition.y + label.rectTransform.rect.height;
                Assert.That(content.rect.height, Is.GreaterThanOrEqualTo(bottom - 1), name);
            }
        }
        Assert.That(player.GetComponent<RepairHUD>().IsJournalOpen, Is.True);
    }

    internal static IEnumerator CheckPanel(Camera view, RectTransform page, string name, WorkshopTablet casing = null)
    {
        using var preferences = new SettingsSnapshot();
        var canvas = page.GetComponentInParent<Canvas>().rootCanvas;
        var scaler = canvas.GetComponent<CanvasScaler>();
        var mode = canvas.renderMode;
        var camera = canvas.worldCamera;
        var distance = canvas.planeDistance;
        var sort = canvas.sortingOrder;
        var cameraData = view.GetComponent("UniversalAdditionalCameraData");
        var effects = cameraData?.GetType().GetProperty("renderPostProcessing");
        var originalEffects = effects?.GetValue(cameraData);
        var previous = view.targetTexture;
        try
        {
            // Match the HUD's Expand scaler to each render target while the page stays up.
            scaler.enabled = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            // Preserve overlay ordering over the in-world service window display.
            canvas.sortingOrder = 500;
            effects?.SetValue(cameraData, false);
            canvas.worldCamera = view;
            canvas.planeDistance = view.nearClipPlane + .05f;
            foreach (var (width, height) in new[] { (1024, 768), (1280, 720), (2520, 1080) })
            {
                var target = RenderTexture.GetTemporary(width, height, 24);
                try
                {
                    view.targetTexture = target;
                    view.aspect = (float)width / height;
                    float original = 0f;
                    foreach (int percent in new[] { 100, 150 })
                    {
                        GameplaySettings.UiScale = percent;
                        canvas.scaleFactor = Mathf.Min(width / 1280f, height / 720f) * percent / 100f;
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        view.Render();
                        SaveFrame(target, name, percent);
                        var corners = new Vector3[4];
                        page.GetWorldCorners(corners);
                        var bounds = new Rect(0, 0, width, height);
                        foreach (var corner in corners)
                            Assert.That(bounds.Contains((Vector2)view.WorldToScreenPoint(corner)), Is.True, name);
                        float size = view.WorldToScreenPoint(corners[2]).x - view.WorldToScreenPoint(corners[0]).x;
                        if (percent == 100) original = size;
                        else Assert.That(size, Is.GreaterThan(original * 1.02f), $"{name}, {width} × {height}");
                        foreach (var button in page.GetComponentsInChildren<Button>())
                        {
                            ((RectTransform)button.transform).GetWorldCorners(corners);
                            foreach (var corner in corners)
                                Assert.That(bounds.Contains((Vector2)view.WorldToScreenPoint(corner)), Is.True, button.name);
                        }
                        if (casing) CheckFolio(casing, view, width, height);
                        if (name == "card") Assert.That(size, Is.LessThan(width / 2f));
                    }
                }
                finally
                {
                    view.targetTexture = previous;
                    RenderTexture.ReleaseTemporary(target);
                }
            }
        }
        finally
        {
            view.ResetAspect();
            effects?.SetValue(cameraData, originalEffects);
            canvas.sortingOrder = sort;
            canvas.renderMode = mode;
            canvas.worldCamera = camera;
            canvas.planeDistance = distance;
            scaler.enabled = true;
        }
    }

    // The photo, tabs and pen extend past the screen in both layouts.
    static void CheckFolio(WorkshopTablet casing, Camera view, int width, int height)
    {
        var bounds = new Rect(0, 0, width, height);
        var vertices = casing.canvasRenderer.GetMesh().vertices;
        Assert.That(vertices, Is.Not.Empty);
        float left = width, right = 0, bottom = height, top = 0;
        foreach (var vertex in vertices)
        {
            Vector2 point = view.WorldToScreenPoint(casing.transform.TransformPoint(vertex));
            Assert.That(bounds.Contains(point), Is.True, $"Folio clipped at {point} in {width} × {height}");
            left = Mathf.Min(left, point.x);
            right = Mathf.Max(right, point.x);
            bottom = Mathf.Min(bottom, point.y);
            top = Mathf.Max(top, point.y);
        }
        Assert.That(Mathf.Max((right - left) / width, (top - bottom) / height), Is.GreaterThan(.89f));
    }

    static void SaveFrame(RenderTexture target, string name, int percent)
    {
        string path = Environment.GetEnvironmentVariable("BORIS_EVIDENCE") ??
            Environment.GetEnvironmentVariable("BORIS_CHECKLIST_FRAMES");
        if (string.IsNullOrEmpty(path)) return;
        Directory.CreateDirectory(path);
        var previous = RenderTexture.active;
        var frame = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = target;
            frame.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            var suffix = percent == 100 ? "" : $"-{percent}";
            File.WriteAllBytes(Path.Combine(path, $"{name}-{target.width}x{target.height}{suffix}.png"), frame.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            Object.Destroy(frame);
        }
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        var old = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(SceneManager.CreateScene("Tablet cleanup"));
        yield return SceneManager.UnloadSceneAsync(old);
        input.TearDown();
    }
}
