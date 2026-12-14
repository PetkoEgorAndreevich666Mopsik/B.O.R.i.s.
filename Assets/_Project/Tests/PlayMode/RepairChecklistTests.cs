using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class RepairChecklistTests
{
    readonly InputTestFixture input = new();
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    Workbench bench;
    RobotRepair robot;
    PlayerController player;
    InteractionController interaction;
    RepairHUD hud;
    RepairChecklistView checklist;

    [SetUp]
    public void SetUp()
    {
        input.Setup();
        InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
    }

    static WorkshopProgress Introduction() => new()
    {
        version = 2, nextOrder = "boris-introduction", activeOrder = "boris-introduction",
        activeInstance = Guid.NewGuid().ToString("N"), hasSolderingStation = true, introductionAtWorkbench = true
    };

    IEnumerator Load(WorkshopProgress progress)
    {
        if (bench != null)
        {
            bench.Exit();
            var old = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Between checklist states"));
            yield return SceneManager.UnloadSceneAsync(old);
            bench = null;
        }
        Assert.That(new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2).TryReset(progress, out string reason), Is.True, reason);
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/CoastalWorkshop.unity");
        yield return null;
        player = Object.FindAnyObjectByType<PlayerController>();
        interaction = player.GetComponent<InteractionController>();
        interaction.enabled = false;
        bench = Object.FindAnyObjectByType<Workbench>();
        robot = bench.Robot;
        if (!bench.RobotOnTable) bench.PositionRobot(null);
        typeof(InteractionController).GetField("activeWorkbench", Fields).SetValue(interaction, bench);
        typeof(InteractionController).GetField("robot", Fields).SetValue(interaction, robot);
        hud = player.GetComponent<RepairHUD>();
        checklist = (RepairChecklistView)typeof(RepairHUD).GetField("checklist", Fields).GetValue(hud);
        Assert.That(checklist, Is.Not.Null);
        Assert.That(bench.Enter(player.View), Is.True);
        yield return Refresh(1.4f);
    }

    IEnumerator Refresh(float duration = .05f)
    {
        for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
        {
            bench.UpdateView(Vector2.zero, 0f);
            hud.Show(interaction);
            yield return null;
        }
    }

    Text Label(string name) => checklist.GetComponentsInChildren<Text>(true).Single(t => t.name == name);

    [UnityTest, Category("RepairChecklist")]
    public IEnumerator CleaningShowsHiddenSurfaceThenCompletesWithoutDuplicateHud()
    {
        yield return Load(Introduction());
        Assert.That(Label("Percentage").text, Is.EqualTo("0%"));
        Capture("01-dirty");
        foreach (var patch in robot.DirtPatches.Where(p => !p.RequiresOpenCover))
            patch.CleanStroke(Vector2.zero, Vector2.one, 10f);
        yield return Refresh(.8f);
        Assert.That(Label("Percentage").text, Is.EqualTo("67%"));
        Assert.That(Label("Surface").text, Does.Contain("Под крышкой"));
        Assert.That(Label("Instruction").text, Does.Contain("винт"));
        Capture("02-under-cover");
        foreach (var screw in robot.Cover.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(robot.Cover, false, out string reason), Is.True, reason);
        foreach (var patch in robot.DirtPatches.Where(p => p.RequiresOpenCover))
            patch.CleanStroke(Vector2.zero, Vector2.one, 10f);
        yield return Refresh(.5f);
        Assert.That(Label("Percentage").text, Is.EqualTo("100%"));
        Assert.That(Label("Surface").text, Is.EqualTo("Все поверхности чистые"));
        var old = (GameObject)typeof(RepairHUD).GetField("questPanel", Fields).GetValue(hud);
        Assert.That(old.activeSelf, Is.False);
        CheckLayout();
        hud.Hide();
        Assert.That(checklist.gameObject.activeSelf, Is.False);
    }

    [UnityTest, Category("RepairChecklist")]
    public IEnumerator CompletedRepairLeadsToConversationThenLimbAssembly()
    {
        var saved = Introduction();
        saved.introductionCleanZones = 7;
        saved.introductionRepair = new IntroductionRepair
            { drive = IntroductionDrive.Replacement, soldered = true, tested = true, powerObserved = true };
        yield return Load(saved);
        Assert.That(Label("Instruction").text, Does.Contain("Поговорить"));
        Assert.That(checklist.GetComponentsInChildren<Text>().Where(t => t.name.StartsWith("Task")).All(t => t.text.StartsWith("✓")), Is.True);
        Capture("03-repaired");
        bench.Exit();
        saved.introductionRepair.spoken = true;
        saved.introductionRepair.seatedLimbs = 1;
        yield return Load(saved);
        Assert.That(Label("Task1").text, Does.Contain("Вторая рука"));
        Assert.That(Label("Task4").text, Does.Contain("Проверить ход"));
        Assert.That(Label("Instruction").text, Does.Contain("шву"));
        Assert.That(Label("Percentage").gameObject.activeInHierarchy, Is.False);
        Capture("04-limbs");
        CheckLayout();
    }

    [UnityTest, Category("RepairChecklist")]
    public IEnumerator RegularOrdersShowTheirRequirementsWithoutRevealingDiagnosis()
    {
#if UNITY_EDITOR
        foreach (string name in new[] { "MaintenanceOrder", "DriveRepairOrder", "SolderingOrder", "IndependentContactOrder", "IndependentDriveOrder" })
        {
            if (bench != null) bench.Exit();
            var order = UnityEditor.AssetDatabase.LoadAssetAtPath<OrderDefinition>($"Assets/_Project/Orders/{name}.asset");
            yield return Load(new WorkshopProgress
            {
                version = 2, nextOrder = order.OrderId, activeOrder = order.OrderId,
                activeInstance = Guid.NewGuid().ToString("N"), activeReward = order.Reward, hasSolderingStation = true
            });
            Assert.That(Label("Percentage").gameObject.activeInHierarchy, Is.EqualTo(order.RequiresCleaning), name);
            Assert.That(Label("Heading").text, Does.Contain(order.ClientName));
            if (order.IndependentDiagnosis) Assert.That(Label("Task1").text, Does.Contain("Найти неисправность"));
            Capture("order-" + name);
            CheckLayout();
        }
#endif
    }

    void CheckLayout()
    {
        Assert.That(checklist.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget), Is.True);
        var panel = (RectTransform)checklist.transform;
        Assert.That(panel.anchorMax, Is.EqualTo(Vector2.one));
        var canvas = checklist.GetComponentInParent<Canvas>().GetComponent<RectTransform>();
        var corners = new Vector3[4]; panel.GetWorldCorners(corners);
        foreach (var point in corners) Assert.That(canvas.rect.Contains(canvas.InverseTransformPoint(point)), Is.True);
        foreach (var text in checklist.GetComponentsInChildren<Text>())
            Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 1f), text.name + ": " + text.text);
    }

    void Capture(string name)
    {
        string directory = Environment.GetEnvironmentVariable("BORIS_CHECKLIST_FRAMES");
        if (string.IsNullOrEmpty(directory)) return;
        Directory.CreateDirectory(directory);
        var canvas = checklist.GetComponentInParent<Canvas>();
        var scaler = canvas.GetComponent<CanvasScaler>();
        bool scaling = scaler.enabled;
        float scale = canvas.scaleFactor;
        var mode = canvas.renderMode; var camera = canvas.worldCamera; float distance = canvas.planeDistance;
        var target = RenderTexture.GetTemporary(1280, 720, 24);
        var previous = RenderTexture.active; var original = player.View.targetTexture;
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            player.View.targetTexture = target; canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = player.View; canvas.planeDistance = player.View.nearClipPlane + .05f;
            scaler.enabled = false; canvas.scaleFactor = 1f;
            foreach (var text in canvas.GetComponentsInChildren<Text>()) text.SetAllDirty();
            Canvas.ForceUpdateCanvases(); player.View.Render(); RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
        }
        finally
        {
            player.View.targetTexture = original; canvas.renderMode = mode; canvas.worldCamera = camera; canvas.planeDistance = distance;
            canvas.scaleFactor = scale; scaler.enabled = scaling;
            RenderTexture.active = previous; RenderTexture.ReleaseTemporary(target); Object.Destroy(image);
        }
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (bench != null) bench.Exit();
        var scene = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(SceneManager.CreateScene("Checklist cleanup"));
        yield return SceneManager.UnloadSceneAsync(scene);
        input.TearDown();
    }
}
