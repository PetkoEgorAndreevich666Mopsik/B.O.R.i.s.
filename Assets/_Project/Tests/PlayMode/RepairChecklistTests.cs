using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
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
        // Use the player prefab's CanvasScaler in captures as in ordinary play.
        Canvas.ForceUpdateCanvases();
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

    void CheckVisibility(bool open)
    {
        Assert.That(hud.IsJournalOpen, Is.EqualTo(open));
        Assert.That(checklist.IsOpen, Is.EqualTo(open));
        Assert.That(checklist.gameObject.activeInHierarchy, Is.EqualTo(open));
        Assert.That(canvas.transform.Find("CurrentGoal"), Is.Null);
        if (open) Assert.That(canvas.transform.Find("RepairGuide").gameObject.activeInHierarchy, Is.False);
        Assert.That(canvas.transform.Find("AcceptedOrder").gameObject.activeInHierarchy, Is.False);
        Assert.That(canvas.GetComponentsInChildren<Button>().Any(b => b.name == "DiagnosisButton"), Is.False);
    }

    IEnumerator ToggleJournal(bool open, string expectedAction = null)
    {
        string goal = hud.CurrentGoal;
        string action = canvas.transform.Find("RepairGuide/Action").GetComponent<Text>().text;
        Assert.That(goal, Is.Not.Null.And.Not.Empty);
        keyboard.MakeCurrent();
        // Interaction is disabled here. Sample this simulated key and Show in
        // the same input update, even when the Editor skips a rendered frame.
        input.Press(keyboard.tabKey);
        InputSystem.Update();
        Assert.That(keyboard.tabKey.wasPressedThisFrame, Is.True);
        hud.Show(interaction);
        input.Release(keyboard.tabKey);
        InputSystem.Update();
        yield return Refresh();
        CheckVisibility(open);
        Assert.That(hud.CurrentGoal, Is.EqualTo(goal));
        if (!open) yield break;
        Assert.That(Label("Instruction").gameObject.activeInHierarchy, Is.True);
        Assert.That(Label("Instruction").text, Is.EqualTo(expectedAction ?? (string.IsNullOrEmpty(action) ? goal : action)));
        CheckLayout();
    }

    IEnumerator PressJournalButton(string name)
    {
        Canvas.ForceUpdateCanvases();
        var button = checklist.GetComponentsInChildren<Button>().Single(b => b.name == name);
        var target = (RectTransform)button.transform;
        var data = new PointerEventData(EventSystem.current)
        {
            button = PointerEventData.InputButton.Left,
            position = RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(target.rect.center))
        };
        var hits = new System.Collections.Generic.List<RaycastResult>();
        EventSystem.current.RaycastAll(data, hits);
        Assert.That(hits.Count, Is.Positive, name);
        Assert.That(hits[0].gameObject, Is.EqualTo(button.gameObject), name);
        ExecuteEvents.Execute(button.gameObject, data, ExecuteEvents.pointerClickHandler);
        yield return null;
        CheckLayout();
    }

    [UnityTest, Category("RepairChecklist")]
    public IEnumerator OpenJournalReflectsNewInputModeAndScaleWithoutChangingThePage()
    {
        using var previous = new SettingsSnapshot();
        yield return Load(Introduction());
        yield return ToggleJournal(true);
        yield return PressJournalButton("JournalTab3");
        foreach (var (scale, toggle) in new[] { (80, true), (150, false) })
        {
            PlayerPrefs.SetInt("BORis.Input.ToggleHold", toggle ? 1 : 0);
            GameplaySettings.UiScale = scale;
            RepairHUD.ShowControlHints = !toggle;
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return Refresh();
            Assert.That(Label("Heading").text, Is.EqualTo(toggle ? "Два нажатия" : "Удержание"));
            Assert.That(Label("CloseJournalText").text.Contains("Tab"), Is.EqualTo(!toggle));
            CheckLayout();
            Capture("journal-scale-" + scale);
        }
    }

    [UnityTest, Category("RepairChecklist")]
    public IEnumerator AdviceWithoutKeyPromptsKeepsTheObservedFacts()
    {
        const string key = "BORis.Input.ControlHints";
        bool existed = PlayerPrefs.HasKey(key);
        bool enabled = RepairHUD.ShowControlHints;
        try
        {
            var saved = Introduction();
            saved.introductionCleanZones = 7;
            saved.introductionCoverParked = true;
            saved.introductionRepair = new IntroductionRepair
                { drive = IntroductionDrive.Replacement, powerObserved = true, probe = ArmProbe.Silent };
            yield return Load(saved);
            yield return ToggleJournal(true);
            yield return PressJournalButton("JournalTab1");
            Assert.That(Label("Heading").text, Is.EqualTo("Нет новых заявок"));
            foreach (var field in new[] { "JournalRequest", "JournalObservations", "JournalSource", "JournalAdvice" })
                Assert.That(Label(field).text, Is.Empty, field);
            Assert.That(string.Join("\n", checklist.GetComponentsInChildren<Text>().Select(t => t.text)),
                Does.Not.Contain("Мира").And.Not.Contain("A-001").And.Not.Contain("Борис"));
            Assert.That(interaction.Session.ActiveOrder.OrderId, Is.EqualTo("boris-introduction"));
            Capture("08-queue");
            yield return PressJournalButton("JournalTab3");
            if (RepairHUD.ShowControlHints) yield return PressJournalButton("JournalHints");
            Assert.That(RepairHUD.ShowControlHints, Is.False);
            Capture("09-reference");
            yield return ToggleJournal(false);
            yield return ToggleJournal(true);
            string facts = Label("JournalObservations").text;
            Assert.That(Label("JournalSource").text, Does.Contain("ДОКУМЕНТАЦИЯ"));
            Assert.That(Label("JournalAdvice").text, Is.Empty);
            string[] prompts = { "Куда смотреть?", "Как проверить?", "Что сделать?" };
            for (int level = 1; level <= 3; ++level)
            {
                Assert.That(Label("JournalAskText").text, Is.EqualTo(prompts[level - 1]));
                yield return PressJournalButton("JournalAsk");
                Assert.That(Label("JournalObservations").text, Is.EqualTo(facts));
                if (level < 3) CheckNoSolution();
                else Assert.That(Label("JournalAdvice").text, Does.Contain("паяльником"));
                Assert.That(robot.JointFaultFound, Is.False);
                Capture("10-advice-" + level);
            }
        }
        finally
        {
            if (existed) RepairHUD.ShowControlHints = enabled;
            else { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }
        }
    }

    [UnityTest, Category("RepairChecklist")]
    public IEnumerator BenchFactsStayOffTheHudAndRemainAvailableOnDemand()
    {
        yield return Load(Introduction());
        Assert.That(hud.CurrentGoal, Is.EqualTo("На корпусе пыль"));
        CheckVisibility(false);
        Capture("14-clear-bench");
        yield return ToggleJournal(true);
        Assert.That(Label("Percentage").text, Is.EqualTo("0%"));
        Assert.That(VisibleTasks(), Is.Empty);
        yield return ToggleJournal(false);
        foreach (var patch in robot.DirtPatches.Where(p => !p.RequiresOpenCover))
            patch.CleanStroke(Vector2.zero, Vector2.one, 10f);
        yield return Refresh();
        CheckVisibility(false);
        Assert.That(hud.CurrentGoal, Is.EqualTo("Снаружи чисто"));
    }

    [UnityTest, Category("RepairChecklist")]
    public IEnumerator ConnectedTabletPreviewsBorisAndBlocksWalkingUntilEscape()
    {
        var data = new WorkshopProgress
        {
            version = 2, nextOrder = "boris-introduction",
            coast = new CoastalWeather.State { started = true, hour = 10f },
            arrival = new FirstArrival.State { visited = true, connected = true, messageSeen = true }
        };
        Assert.That(new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2).TryReset(data, out string reason), Is.True, reason);
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/CoastalWorkshop.unity");
        yield return null;
        player = Object.FindAnyObjectByType<PlayerController>();
        interaction = player.GetComponent<InteractionController>();
        hud = player.GetComponent<RepairHUD>();
        checklist = player.GetComponentInChildren<RepairChecklistView>(true);
        canvas = checklist.GetComponentInParent<Canvas>(true);
        yield return new WaitForSecondsRealtime(.4f);
        CheckVisibility(false);
        keyboard.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Tab));
        yield return null; yield return null;
        CheckVisibility(true);
        Vector3 before = player.transform.position;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
        yield return new WaitForSecondsRealtime(.2f);
        Assert.That(player.transform.position, Is.EqualTo(before));
        Assert.That(interaction.Session.ActiveOrder, Is.Null);
        Assert.That(Label("Heading").text, Is.EqualTo("Борис"));
        Assert.That(Label("JournalStatus").text, Is.EqualTo("ЗАЯВКА"));
        CheckLayout();
        Capture("11-preview");
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
        yield return null; yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null;
        CheckVisibility(false);
        Assert.That(interaction.Session.VisitorRobot, Is.Null);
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
        var guide = canvas.transform.Find("RepairGuide");
        Assert.That(guide.gameObject.activeInHierarchy, Is.True);
        Assert.That(guide.Find("Stage").GetComponent<Text>().text, Does.Contain("67%"));
        Assert.That(guide.Find("Count").GetComponent<Text>().text, Is.EqualTo("1/3"));
        Assert.That(guide.Find("Item0").GetComponent<Text>().text, Does.StartWith("✓"));
        Assert.That(guide.Find("Item1").GetComponent<Text>().text, Does.Contain("Снять крышку"));
        Assert.That(guide.Find("Action").GetComponent<Text>().text, Does.Contain("винты крышки"));
        Assert.That(guide.GetComponentsInChildren<Graphic>().Any(g => g.raycastTarget), Is.False);
        Capture("02-screws");
        yield return ToggleJournal(true);
        Assert.That(Label("Percentage").text, Is.EqualTo("67%"));
        Assert.That(Label("Surface").text, Is.EqualTo("Все видимые поверхности чистые"));
        Assert.That(hud.CurrentGoal, Is.EqualTo("Снаружи чисто"));
        Assert.That(hud.CurrentGoal, Does.Not.Contain("винт").IgnoreCase);
        CheckNoSolution();
        Capture("02-under-cover");
        yield return PressJournalButton("JournalAsk");
        Assert.That(Label("JournalAdvice").text, Does.Not.Contain("под крышкой").IgnoreCase);
        yield return PressJournalButton("JournalAsk");
        Assert.That(Label("JournalAdvice").text, Does.Contain("под крышкой").IgnoreCase);
        yield return ToggleJournal(false);
        foreach (var screw in robot.Cover.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(robot.Cover, false, out string reason), Is.True, reason);
        yield return Refresh();
        Assert.That(hud.CurrentGoal, Is.EqualTo("Внутри корпуса пыль"));
        foreach (var patch in robot.DirtPatches.Where(p => p.RequiresOpenCover))
            patch.CleanStroke(Vector2.zero, Vector2.one, 10f);
        yield return Refresh(.5f);
        Assert.That(robot.CheckCleaning(out _), Is.True);
        yield return ToggleJournal(true);
        Assert.That(Label("Percentage").text, Is.EqualTo("100%"));
        Assert.That(Label("Surface").text, Does.Contain("Очистка завершена"));
        Assert.That(Label("Percentage").gameObject.activeInHierarchy, Is.False);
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
        CheckVisibility(false);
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
        // A repeated measurement matters even when the underlying question has not changed.
        Assert.That(robot.RunTest(out string probeReason), Is.True, probeReason);
        yield return Refresh(.15f);
        CheckVisibility(false);
        yield return new WaitUntil(() => !robot.IsTesting, TimeSpan.FromSeconds(5), () => Assert.Fail("Probe timed out"));
        yield return Refresh();
        CheckVisibility(false);
        string visible = string.Join("\n", canvas.GetComponentsInChildren<Text>().Select(t => t.text));
        Assert.That(visible.ToLowerInvariant(), Does.Not.Contain("питание есть").And.Not.Contain("рука не отвечает"));
        Assert.That(hud.CurrentGoal, Is.EqualTo("Рука не отвечает"));
        Capture("probe-without-hud");
        Assert.That(robot.JointFaultFound, Is.False);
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
        Assert.That(hud.CurrentGoal, Is.EqualTo("Борис проснулся"));
        Assert.That(Label("JournalRequest").text, Is.EqualTo("Борис проснулся."));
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
        Assert.That(Label("JournalRequest").text, Does.Not.Contain("не отвечает"));
        Assert.That(VisibleTasks(), Has.Length.EqualTo(3));
        Assert.That(Label("Task1").text, Does.Not.StartWith("✓"));
        Assert.That(hud.CurrentGoal, Does.Contain("шов").IgnoreCase);
        Assert.That(Label("Percentage").gameObject.activeInHierarchy, Is.False);
        Capture("04-limbs");

        saved.introductionRepair.weldedLimbs = 1;
        yield return Load(saved);
        var guide = canvas.transform.Find("RepairGuide");
        Assert.That(guide.Find("Count").GetComponent<Text>().text, Is.EqualTo("1/4"));
        Assert.That(guide.Find("Item0").GetComponent<Text>().text, Does.StartWith("✓"));
        Assert.That(guide.Find("Item1").GetComponent<Text>().fontStyle, Is.EqualTo(FontStyle.Bold));
        Capture("05b-first-weld");
        yield return ToggleJournal(true);
        Assert.That(Label("Task1").text, Does.StartWith("✓"));
        Assert.That(Label("Task2").text, Does.Not.StartWith("✓"));
        Assert.That(Label("Task4").gameObject.activeInHierarchy, Is.False);
    }

#if UNITY_EDITOR
    [UnityTest, Category("RepairChecklist")]
    public IEnumerator ReceptionRecordsInternalAndPaidOrdersAndBorisRemembersTheSticker()
    {
        yield return Load(new WorkshopProgress
        {
            version = 2, nextOrder = "A-001", activeOrder = "A-001", activeReward = 100, completedOrders = 8,
            completedOrderIds = new[] { "A-001", "C", "E-001", "D-001", "B-001", "D-001", "E-001", "B-001" },
            activeInstance = Guid.NewGuid().ToString("N"), hasSolderingStation = true
        });
        yield return ToggleJournal(true);
        Assert.That(Label("JournalSource").text, Does.Contain("БОРИСА"));
        yield return PressJournalButton("JournalAsk");
        Assert.That(Label("JournalAdvice").text, Does.Contain("наклейку"));
        Capture("12-companion");
        yield return PressJournalButton("JournalTab2");
        Assert.That(Label("JournalRequest").text, Does.Contain("Борис").And.Contain("B-001"));
        Assert.That(Label("Heading").text, Does.Contain("8"));
        Assert.That(Label("JournalObservations").text, Does.Contain("Боб"));
        Capture("13-history");
    }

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
        var buttons = canvas.GetComponentsInChildren<Button>(true);
        void PressAdviceButton(string name)
        {
            var button = buttons.Single(b => b.name == name);
            Assert.That(button.gameObject.activeInHierarchy, Is.True, name);
            button.onClick.Invoke();
            hud.Show(interaction);
        }
        var panel = canvas.GetComponentsInChildren<Text>(true).Single(t => t.name == "DiagnosisText");
        void OpenObservations()
        {
            keyboard.MakeCurrent();
            input.Press(keyboard.hKey);
            InputSystem.Update();
            hud.Show(interaction);
            input.Release(keyboard.hKey);
            InputSystem.Update();
            Assert.That(panel.gameObject.activeInHierarchy, Is.True);
        }
        OpenObservations();
        string facts = panel.text;
        PressAdviceButton("DiagnosisHelpButton");
        Assert.That(panel.text, Does.Contain("наклейку"));
        PressAdviceButton("CloseDiagnosisButton");
        OpenObservations();
        Assert.That(panel.text, Is.EqualTo(facts));
        for (int i = 0; i < 3; ++i) PressAdviceButton("DiagnosisHelpButton");
        Assert.That(panel.text, Does.Contain("Борис 3/3"));
        var cover = robot.Cover;
        foreach (var screw in cover.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(cover, false, out string reason), Is.True, reason);
        foreach (var patch in robot.DirtPatches) patch.CleanStroke(Vector2.zero, Vector2.one, 10f);
        Assert.That(robot.CheckCleaning(out reason), Is.True, reason);
        yield return Refresh();
        Assert.That(hud.CurrentGoal, Is.EqualTo("Корпус открыт"));
        Assert.That(panel.text, Does.Contain("кораблик").And.Not.Contain("Борис 3/3"),
            "Cleaning reveals the boat, but a new goal needs a new advice request.");
        yield return ToggleJournal(true, "Верните крышку из лотка");
        Assert.That(Label("Percentage").text, Is.EqualTo("100%"));
        yield return ToggleJournal(false);

        Assert.That(robot.TryPlace(cover, true, out reason), Is.True, reason);
        Assert.That(RobotRepair.FullyTightened(cover), Is.False);
        yield return Refresh();
        Assert.That(hud.CurrentGoal, Is.EqualTo("Крышка не закреплена"));
        foreach (var screw in cover.Screws)
        {
            if (screw.IsRemoved) Assert.That(robot.TryInsertScrew(screw, out reason), Is.True, reason);
            robot.Turn(screw, 10000f);
        }
        Assert.That(robot.CanRunTest(out reason), Is.True, reason);
        yield return Refresh();
        Assert.That(hud.CurrentGoal, Is.EqualTo("Осмотрите чистое плечо"));
        yield return ToggleJournal(true);
        Assert.That(VisibleTasks().Any(task => task.Contains("Осмотреть плечо")), Is.True);
        yield return PressJournalButton("JournalTab1");
        Assert.That(Label("Heading").text, Does.Contain("Боб"));
        Assert.That(Label("JournalSource").text, Is.EqualTo("В ОЧЕРЕДИ"));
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
        Assert.That(checklist.GetComponentsInChildren<Graphic>(true)
            .All(g => !g.raycastTarget || g.GetComponent<Button>() != null || g.GetComponent<ScrollRect>() != null
                || g.GetComponentInParent<Scrollbar>(true) != null || g.transform == checklist.transform), Is.True,
            "Only journal controls can receive clicks.");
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
