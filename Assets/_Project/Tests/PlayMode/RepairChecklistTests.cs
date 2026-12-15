using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class RepairChecklistTests
{
    readonly InputTestFixture input = new();
    const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
    Keyboard keyboard;
    Canvas canvas;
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
        keyboard = InputSystem.AddDevice<Keyboard>();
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
        canvas = checklist.GetComponentInParent<Canvas>(true);
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BORIS_CHECKLIST_FRAMES")))
        {
            // Measure text at the same scale used for all frames, including the closed journal.
            canvas.GetComponent<CanvasScaler>().enabled = false;
            canvas.scaleFactor = 1f;
            Canvas.ForceUpdateCanvases();
        }
        Assert.That(bench.Enter(player.View), Is.True);
        yield return Refresh(1.4f);
        CheckVisibility(false);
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

    void CheckVisibility(bool open, bool atBench = true)
    {
        Assert.That(hud.IsJournalOpen, Is.EqualTo(open));
        Assert.That(checklist.IsOpen, Is.EqualTo(open));
        Assert.That(checklist.gameObject.activeInHierarchy, Is.EqualTo(open));
        var strip = (RectTransform)canvas.transform.Find("CurrentGoal");
        Assert.That(strip.gameObject.activeInHierarchy, Is.EqualTo(atBench && !open));
        if (!strip.gameObject.activeInHierarchy) return;
        var text = strip.Find("CurrentGoalText").GetComponent<Text>();
        Assert.That(text.text, Is.EqualTo(hud.CurrentGoal));
        Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 1f));
        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(canvas.transform, strip);
        Assert.That(bounds.max.x, Is.LessThan(0f), "The goal must leave the middle of the workbench clear.");
        Assert.That(bounds.min.y, Is.GreaterThan(0f));
    }

    IEnumerator ToggleJournal(bool open)
    {
        string goal = hud.CurrentGoal;
        Assert.That(goal, Is.Not.Null.And.Not.Empty);
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Tab));
        yield return null;
        hud.Show(interaction);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        yield return Refresh();
        CheckVisibility(open);
        Assert.That(hud.CurrentGoal, Is.EqualTo(goal));
        if (!open) yield break;
        Assert.That(Label("Instruction").text, Does.Contain(goal));
        CheckLayout();
    }

    string[] VisibleTasks() => checklist.GetComponentsInChildren<Text>()
        .Where(t => t.name.StartsWith("Task")).Select(t => t.text).ToArray();

    void CheckNoSolution()
    {
        string visible = hud.CurrentGoal + "\n" + string.Join("\n", checklist.GetComponentsInChildren<Text>()
            .Where(t => !t.text.StartsWith("✓")).Select(t => t.text));
        Assert.That(visible.ToLowerInvariant(), Does.Not.Contain("разрыв").And.Not.Contain("паяль")
            .And.Not.Contain("пайк").And.Not.Contain("восстановить контакт").And.Not.Contain("заменить привод")
            .And.Not.Contain("восстановите контакт").And.Not.Contain("замените привод"));
        Assert.That(robot.JointFaultFound, Is.False);
    }

    [UnityTest, Category("RepairChecklist")]
    public IEnumerator CleaningShowsHiddenSurfaceThenCompletesWithoutDuplicateHud()
    {
        yield return Load(Introduction());
        Capture("00-goal");
        yield return ToggleJournal(true);
        CheckNoSolution();
        Assert.That(Label("JournalRequest").text, Does.Contain("На вызов не отвечает"));
        Assert.That(Label("Percentage").text, Is.EqualTo("0%"));
        Capture("01-dirty");
        yield return ToggleJournal(false);
        foreach (var patch in robot.DirtPatches.Where(p => !p.RequiresOpenCover))
            patch.CleanStroke(Vector2.zero, Vector2.one, 10f);
        yield return Refresh(.8f);
        yield return ToggleJournal(true);
        Assert.That(Label("Percentage").text, Is.EqualTo("67%"));
        Assert.That(Label("Surface").text, Does.Contain("Под крышкой"));
        Assert.That(hud.CurrentGoal, Does.Not.Contain("винт").IgnoreCase);
        CheckNoSolution();
        Capture("02-under-cover");
        yield return ToggleJournal(false);
        foreach (var screw in robot.Cover.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(robot.Cover, false, out string reason), Is.True, reason);
        foreach (var patch in robot.DirtPatches.Where(p => p.RequiresOpenCover))
            patch.CleanStroke(Vector2.zero, Vector2.one, 10f);
        yield return Refresh(.5f);
        Assert.That(robot.CheckCleaning(out _), Is.True);
        yield return ToggleJournal(true);
        Assert.That(Label("Percentage").text, Is.EqualTo("100%"));
        Assert.That(Label("Surface").text, Is.EqualTo("Все поверхности чистые"));
        CheckNoSolution();
        var old = (GameObject)typeof(RepairHUD).GetField("questPanel", Fields).GetValue(hud);
        Assert.That(old.activeSelf, Is.False);

        yield return ToggleJournal(false);
        var drive = robot.InstalledDrive;
        Assert.That(drive.WasInitiallyInstalled, Is.True);
        Assert.That(robot.ToggleConnection(robot.Connector, out reason), Is.True, reason);
        Assert.That(robot.Connector.IsConnected, Is.False);
        robot.Turn(drive.Screws[0], -10000f);
        Assert.That(drive.Screws.Count(s => s.IsRemoved), Is.EqualTo(1));
        yield return Refresh();
        Assert.That(hud.CurrentGoal.ToLowerInvariant(), Does.Not.Contain("закрепите").And.Not.Contain("затяните"));
        yield return ToggleJournal(true);
        hud.Hide();
        CheckVisibility(false, atBench: false);
    }

    [UnityTest, Category("RepairChecklist")]
    public IEnumerator ResumedSilentProbeShowsTheMeasurementAndOnlyInspectionAddsTheBreak()
    {
        var saved = Introduction();
        saved.introductionCleanZones = 7;
        saved.introductionCoverParked = true;
        saved.introductionRepair = new IntroductionRepair
            { drive = IntroductionDrive.Replacement, powerObserved = true, probe = ArmProbe.Silent };
        yield return Load(saved);
        Assert.That(robot.HasDrivePower, Is.True);
        Assert.That(robot.LastProbe, Is.EqualTo(ArmProbe.Silent));
        yield return ToggleJournal(true);
        CheckNoSolution();
        Assert.That(Label("JournalObservations").text, Does.Contain(robot.ProbeReading).IgnoreCase);
        Assert.That(VisibleTasks().Any(t => t.StartsWith("✓") && t.Contains("привод")), Is.True);
        Capture("06-probe");
        yield return ToggleJournal(false);
        Assert.That(robot.InspectJoint(robot.SolderJoint), Is.True);
        yield return Refresh();
        yield return ToggleJournal(true);
        Assert.That(Label("JournalObservations").text, Does.Contain("разрыв").IgnoreCase);
        Assert.That(robot.SolderJoint.Progress, Is.Zero);
        Assert.That(robot.CanTalk, Is.False);
        Capture("07-inspected");

        yield return ToggleJournal(false);
        Assert.That(robot.ToggleConnection(robot.Connector, out string reason), Is.True, reason);
        var drive = robot.InstalledDrive;
        foreach (var screw in drive.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(drive, false, out reason), Is.True, reason);
        yield return Refresh(.5f);
        yield return ToggleJournal(true);
        Assert.That(VisibleTasks().Any(t => t.StartsWith("✓") && t.Contains("привод")), Is.False);
        Assert.That(Label("JournalObservations").text, Does.Contain(robot.ProbeReading).IgnoreCase);
    }

    [UnityTest, Category("RepairChecklist")]
    public IEnumerator CompletedRepairLeadsToConversationThenLimbAssembly()
    {
        var saved = Introduction();
        saved.introductionCleanZones = 7;
        saved.introductionRepair = new IntroductionRepair
            { drive = IntroductionDrive.Replacement, soldered = true, tested = true, powerObserved = true };
        yield return Load(saved);
        yield return ToggleJournal(true);
        Assert.That(hud.CurrentGoal, Does.Contain("поговор").IgnoreCase);
        var tasks = VisibleTasks();
        Assert.That(tasks, Is.Not.Empty);
        foreach (string task in tasks) Assert.That(task, Does.StartWith("✓"));
        Capture("03-repaired");
        saved.introductionRepair.spoken = true;
        saved.introductionRepair.seatedLimbs = 1;
        yield return Load(saved);
        Capture("05-assembly-goal");
        yield return ToggleJournal(true);
        Assert.That(Label("Task1").text, Does.Contain("Вторая рука"));
        Assert.That(Label("Task4").text, Does.Contain("Проверить ход"));
        Assert.That(Label("Task1").text, Does.Not.StartWith("✓"));
        Assert.That(hud.CurrentGoal, Does.Contain("шов").IgnoreCase);
        Assert.That(Label("Percentage").gameObject.activeInHierarchy, Is.False);
        Capture("04-limbs");

        saved.introductionRepair.weldedLimbs = 1;
        yield return Load(saved);
        yield return ToggleJournal(true);
        Assert.That(Label("Task1").text, Does.StartWith("✓"));
        Assert.That(Label("Task2").text, Does.Not.StartWith("✓"));
        Assert.That(Label("Task4").text, Does.Not.StartWith("✓"));
    }

#if UNITY_EDITOR
    IEnumerator LoadOrder(string name)
    {
        var order = UnityEditor.AssetDatabase.LoadAssetAtPath<OrderDefinition>($"Assets/_Project/Orders/{name}.asset");
        return Load(new WorkshopProgress
        {
            version = 2, nextOrder = order.OrderId, activeOrder = order.OrderId,
            activeInstance = Guid.NewGuid().ToString("N"), activeReward = order.Reward, hasSolderingStation = true
        });
    }

    [UnityTest, Category("RepairChecklist")]
    public IEnumerator MaintenanceGoalsFollowCleaningReplacingCoverAndFasteningScrews()
    {
        yield return LoadOrder("MaintenanceOrder");
        Assert.That(interaction.ActiveOrder.OrderId, Is.EqualTo("A-001"));
        var cover = robot.Cover;
        foreach (var screw in cover.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(cover, false, out string reason), Is.True, reason);
        foreach (var patch in robot.DirtPatches) patch.CleanStroke(Vector2.zero, Vector2.one, 10f);
        Assert.That(robot.CheckCleaning(out reason), Is.True, reason);
        yield return Refresh();
        Assert.That(hud.CurrentGoal, Does.Contain("Соберите корпус").IgnoreCase);
        yield return ToggleJournal(true);
        Assert.That(Label("Percentage").text, Is.EqualTo("100%"));
        yield return ToggleJournal(false);

        Assert.That(robot.TryPlace(cover, true, out reason), Is.True, reason);
        Assert.That(RobotRepair.FullyTightened(cover), Is.False);
        yield return Refresh();
        Assert.That(hud.CurrentGoal, Does.Contain("Закрепите крышку").IgnoreCase);
        foreach (var screw in cover.Screws)
        {
            if (screw.IsRemoved) Assert.That(robot.TryInsertScrew(screw, out reason), Is.True, reason);
            robot.Turn(screw, 10000f);
        }
        Assert.That(robot.CanRunTest(out reason), Is.True, reason);
        yield return Refresh();
        Assert.That(hud.CurrentGoal.ToLowerInvariant(), Does.Contain("проверьте").And.Contain("рук"));
        yield return ToggleJournal(true);
    }

    [UnityTest, Category("RepairChecklist")]
    public IEnumerator RegularOrdersShowTheirRequirementsWithoutRevealingDiagnosis()
    {
        string firstDiagnosis = null;
        foreach (string name in new[] { "MaintenanceOrder", "DriveRepairOrder", "SolderingOrder", "IndependentContactOrder", "IndependentDriveOrder" })
        {
            yield return LoadOrder(name);
            var order = interaction.ActiveOrder;
            Assert.That(order.name, Is.EqualTo(name));
            yield return ToggleJournal(true);
            Assert.That(Label("Percentage").gameObject.activeInHierarchy, Is.EqualTo(order.RequiresCleaning), name);
            Assert.That(Label("Heading").text, Does.Contain(order.ClientName));
            string request = Label("JournalRequest").text;
            Assert.That(request, Does.Contain(order.Symptom));
            if (!string.IsNullOrWhiteSpace(order.PersonalRemark))
                Assert.That(request, Does.Contain(order.PersonalRemark));
            if (order.IndependentDiagnosis)
            {
                CheckNoSolution();
                Assert.That(Label("Task1").text, Does.Contain("Найти неисправность"));
                string guidance = hud.CurrentGoal + "\n" + string.Join("\n", VisibleTasks());
                if (firstDiagnosis == null) firstDiagnosis = guidance;
                else Assert.That(guidance, Is.EqualTo(firstDiagnosis), "Identical symptoms must not disclose hidden faults.");
            }
            Capture("order-" + name);
        }
    }
#endif

    void CheckLayout()
    {
        Assert.That(checklist.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget), Is.True);
        var panel = (RectTransform)checklist.transform;
        var area = (RectTransform)canvas.transform;
        var corners = new Vector3[4]; panel.GetWorldCorners(corners);
        foreach (var point in corners) Assert.That(area.rect.Contains(area.InverseTransformPoint(point)), Is.True);
        foreach (var text in checklist.GetComponentsInChildren<Text>())
            Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 1f), text.name + ": " + text.text);
    }

    void Capture(string name)
    {
        string directory = Environment.GetEnvironmentVariable("BORIS_CHECKLIST_FRAMES");
        if (string.IsNullOrEmpty(directory)) return;
        Directory.CreateDirectory(directory);
        var mode = canvas.renderMode; var camera = canvas.worldCamera; float distance = canvas.planeDistance;
        var target = RenderTexture.GetTemporary(1280, 720, 24);
        var previous = RenderTexture.active; var original = player.View.targetTexture;
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            player.View.targetTexture = target; canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = player.View; canvas.planeDistance = player.View.nearClipPlane + .05f;
            foreach (var text in canvas.GetComponentsInChildren<Text>()) text.SetAllDirty();
            Canvas.ForceUpdateCanvases(); player.View.Render(); RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
        }
        finally
        {
            player.View.targetTexture = original; canvas.renderMode = mode; canvas.worldCamera = camera; canvas.planeDistance = distance;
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
