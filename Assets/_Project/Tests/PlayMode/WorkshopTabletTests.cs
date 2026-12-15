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
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Tab));
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        Assert.That(player.GetComponent<RepairHUD>().IsJournalOpen, Is.True);
        var journal = player.GetComponentInChildren<RepairChecklistView>();
        var casing = journal.GetComponentsInChildren<WorkshopTablet>().Single(t => t.name == "Leather folio");
        Assert.That(casing.mainTexture, Is.Not.Null);
        var view = player.View;
        var canvas = casing.canvas.rootCanvas;
        var scaler = canvas.GetComponent<CanvasScaler>();
        var mode = canvas.renderMode;
        var camera = canvas.worldCamera;
        var distance = canvas.planeDistance;
        var previous = view.targetTexture;
        try
        {
            // The Editor Game view keeps its own dimensions. Match the player
            // prefab's width-based scaler to each target while the page stays up.
            scaler.enabled = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = view;
            canvas.planeDistance = view.nearClipPlane + .05f;
            foreach (var (width, height) in new[] { (1024, 768), (2520, 1080) })
            {
                var target = RenderTexture.GetTemporary(width, height, 24);
                try
                {
                    view.targetTexture = target;
                    view.aspect = (float)width / height;
                    canvas.scaleFactor = width / scaler.referenceResolution.x;
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    view.Render();
                    SaveFrame(target);

                    // The photograph, index tabs and pen all protrude beyond the
                    // display. Checking just the four RectTransform corners misses them.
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
            canvas.renderMode = mode;
            canvas.worldCamera = camera;
            canvas.planeDistance = distance;
            scaler.enabled = true;
        }
    }

    static void SaveFrame(RenderTexture target)
    {
        string path = Environment.GetEnvironmentVariable("BORIS_CHECKLIST_FRAMES");
        if (string.IsNullOrEmpty(path)) return;
        Directory.CreateDirectory(path);
        var previous = RenderTexture.active;
        var frame = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = target;
            frame.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            File.WriteAllBytes(Path.Combine(path, $"tablet-{target.width}x{target.height}.png"), frame.EncodeToPNG());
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
