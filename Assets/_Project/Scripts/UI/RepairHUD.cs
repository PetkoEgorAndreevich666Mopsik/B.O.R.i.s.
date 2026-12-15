using UnityEngine;
using UnityEngine.InputSystem;

namespace BORis
{
    public sealed class RepairHUD : MonoBehaviour
    {
        [SerializeField] UnityEngine.UI.Text hint;
        [SerializeField] UnityEngine.UI.Text repairNotice;
        float noticeUntil;
        RobotTestResult previousTest;
        [SerializeField] UnityEngine.UI.Text assemblyState;
        [SerializeField] UnityEngine.UI.Image cleaningProgress;
        [SerializeField] UnityEngine.UI.Text symptom;
        [SerializeField] UnityEngine.UI.Text controls;
        [SerializeField] GameObject questPanel;
        [SerializeField] RepairChecklistView checklist;
        [SerializeField] ContextHintView context;
        [SerializeField] GameObject toolsPanel;
        [SerializeField] UnityEngine.UI.Image[] toolSlots;
        [SerializeField] UnityEngine.UI.Text cameraHints;
        [SerializeField] UnityEngine.UI.Button collapseButton;
        [SerializeField] GameObject helpPanel;
        [SerializeField] RepairHintView hintHighlight;
        [SerializeField] UnityEngine.UI.Button diagnosisButton;
        [SerializeField] GameObject diagnosisPanel;
        [SerializeField] UnityEngine.UI.Text diagnosisText;
        [SerializeField] UnityEngine.UI.Button diagnosisHelpButton;
        [SerializeField] UnityEngine.UI.Button closeDiagnosisButton;
        CanvasGroup toolsGroup;
        bool showHelp;
        string previousFeedback;
        Transform feedbackTarget;
        RobotRepair previousRobot;
        UnityEngine.UI.Text diagnosisHelpLabel, diagnosisLabel;
        Transform brushKey;
        RobotRepair.AdviceStage adviceContext;
        string adviceGoal;
        int displayedProbes;
        int diagnosisHelpLevel;
        bool showDiagnosis;
        bool introducedCamera, taughtScrew, taughtBrush;
        float cameraHintUntil;
        const string HintsKey = "BORis.Input.ControlHints";
        public static bool ShowControlHints
        {
            get => PlayerPrefs.GetInt(HintsKey, 1) != 0;
            set { PlayerPrefs.SetInt(HintsKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
        public bool IsHelpOpen => showHelp;
        public bool IsJournalOpen { get; private set; }
        public string CurrentGoal { get; private set; } = "";
        internal bool BlocksWorkbench => IsJournalOpen ||
            checklist != null && UnityEngine.InputSystem.Keyboard.current?.tabKey.wasPressedThisFrame == true;

        void Awake()
        {
            if (checklist != null) checklist.Configure();
            if (diagnosisButton != null)
            {
                diagnosisButton.onClick.AddListener(ToggleDiagnosis);
                diagnosisLabel = diagnosisButton.GetComponentInChildren<UnityEngine.UI.Text>(true);
            }
            if (diagnosisHelpButton != null)
            {
                diagnosisHelpButton.onClick.AddListener(RevealDiagnosisHelp);
                diagnosisHelpLabel = diagnosisHelpButton.GetComponentInChildren<UnityEngine.UI.Text>(true);
            }
            if (closeDiagnosisButton != null) closeDiagnosisButton.onClick.AddListener(CloseDiagnosisPanel);
            if (toolsPanel != null) toolsGroup = toolsPanel.GetComponent<CanvasGroup>();
            if (toolSlots != null && toolSlots.Length > 2 && toolSlots[2] != null)
                brushKey = toolSlots[2].transform.Find("Key");
            if (cameraHints != null)
            {
                cameraHints.rectTransform.anchoredPosition = new Vector2(-18f, 8f);
                cameraHints.rectTransform.sizeDelta = new Vector2(370f, 40f);
            }
            StyleDiagnosis();
            Hide();
        }

        void StyleDiagnosis()
        {
            if (diagnosisPanel == null || diagnosisText == null) return;
            var panel = (RectTransform)diagnosisPanel.transform;
            panel.anchoredPosition = new Vector2(-24f, -66f);
            if (panel.TryGetComponent<UnityEngine.UI.Image>(out var paper))
                paper.color = new Color(.04f, .12f, .13f, .97f);
            diagnosisText.color = new Color(1f, .96f, .84f);
            diagnosisText.fontSize = 17;
            diagnosisText.fontStyle = FontStyle.Bold;
            diagnosisText.supportRichText = true;
            if (closeDiagnosisButton != null)
            {
                var close = closeDiagnosisButton.GetComponentInChildren<UnityEngine.UI.Text>(true);
                if (close != null) close.color = diagnosisText.color;
            }
            if (diagnosisHelpButton == null || diagnosisHelpLabel == null) return;
            var button = (RectTransform)diagnosisHelpButton.transform;
            button.sizeDelta = new Vector2(164f, 32f);
            if (diagnosisHelpButton.image != null) diagnosisHelpButton.image.color = new Color(1f, .72f, .32f);
            diagnosisHelpLabel.color = new Color(.04f, .09f, .09f);
            diagnosisHelpLabel.fontSize = 16;
            diagnosisHelpLabel.fontStyle = FontStyle.Bold;
        }

        public void Show(InteractionController interaction)
        {
            RobotRepair robot = interaction.Robot;
            if (previousRobot != robot)
            {
                previousRobot = robot;
                previousTest = RobotTestResult.NotTested;
                noticeUntil = 0f;
                diagnosisHelpLevel = 0;
                showHelp = showDiagnosis = IsJournalOpen = false;
                displayedProbes = robot != null ? robot.CompletedProbes : 0;
                cameraHintUntil = 0;
                // A resumed repair already demonstrates which gestures the player knows.
                if (robot != null && robot.IsIntroduction)
                {
                    taughtBrush = robot.CompletedIntroductionZones != 0;
                    taughtScrew = !robot.Cover.IsInstalled || !RobotRepair.FullyTightened(robot.Cover)
                        || robot.LastProbe != ArmProbe.None || robot.HasSpoken;
                    introducedCamera = taughtBrush || taughtScrew;
                }
                if (toolsPanel != null)
                {
                    // Keep the entire screw tray visible, including its front row.
                    var dock = (RectTransform)toolsPanel.transform;
                    bool atLeft = robot != null && robot.IsIntroduction;
                    dock.anchorMin = dock.anchorMax = new Vector2(atLeft ? 0f : .5f, 0f);
                    dock.anchoredPosition = new Vector2(atLeft ? dock.rect.width * .5f : 0f, 24f);
                }
                if (cleaningProgress != null) cleaningProgress.fillAmount = CleaningAmount(robot);
            }

            if (controls != null) controls.gameObject.SetActive(false);
            bool speaking = robot != null && robot.IsIntroduction && !string.IsNullOrEmpty(robot.BorisSubtitle);
            bool working = interaction.BusyAtBench;
            // The standalone repair bench has no arrival, orders or tablet pairing.
            bool connected = interaction.Session == null || interaction.Session.TabletConnected;
            if (working || speaking || robot == null || checklist == null || checklist.CloseRequested) IsJournalOpen = false;
            else if (Keyboard.current?.tabKey.wasPressedThisFrame == true)
            {
                if (!connected) interaction.Session?.Arrival?.TryTablet();
                else IsJournalOpen = !IsJournalOpen;
                showHelp = showDiagnosis = false;
                if (connected) WorkshopAudio.Play(WorkshopSound.UiClick, .12f);
            }
            if (Keyboard.current?.f1Key.wasPressedThisFrame == true)
            { showHelp = !showHelp; showDiagnosis = IsJournalOpen = false; WorkshopAudio.Play(WorkshopSound.Hint, .12f); }
            if (!working && !speaking && Keyboard.current?.hKey.wasPressedThisFrame == true) ToggleDiagnosis();
            if (toolsPanel != null) toolsPanel.SetActive(!speaking && !IsJournalOpen);
            if (helpPanel != null) helpPanel.SetActive(false);
            bool introduction = interaction.Session != null && interaction.Session.IsIntroductionPending && robot != null;
            if (diagnosisButton != null)
            {
                bool companion = interaction.Session != null && interaction.Session.Companion != null;
                diagnosisButton.gameObject.SetActive((introduction || companion) && !speaking && !working && !IsJournalOpen);
                if (diagnosisLabel != null)
                    diagnosisLabel.text = companion ? ShowControlHints ? "H  ·  Спросить Бориса" : "Спросить Бориса"
                        : ShowControlHints ? "H  ·  Наблюдения и совет" : "Наблюдения и совет";
            }
            if (collapseButton != null) collapseButton.gameObject.SetActive(false);
            OrderDefinition order = interaction.ActiveOrder;
            bool cleaning = order != null && order.RequiresCleaning;
            bool clean = !cleaning || robot != null && robot.CheckCleaning(out _);
            if (introduction && !introducedCamera)
            {
                introducedCamera = true;
                cameraHintUntil = Time.unscaledTime + 7f;
            }
            bool ready = robot != null && robot.TestResult == RobotTestResult.Passed && clean;
            if (toolsGroup != null) toolsGroup.alpha = robot != null && (robot.IsTesting || robot.IsOnDriveStand) ? .4f : 1f;

            if (symptom != null) symptom.gameObject.SetActive(false);
            if (questPanel != null) questPanel.SetActive(checklist == null && cleaning && !introduction);
            bool newProbe = robot != null && displayedProbes != robot.CompletedProbes;
            if (newProbe || robot != null && robot.TestResult == RobotTestResult.Faulty && previousTest != RobotTestResult.Faulty)
                noticeUntil = Time.unscaledTime + 2.8f;
            displayedProbes = robot != null ? robot.CompletedProbes : 0;
            if (robot != null && robot.IsTesting) noticeUntil = 0;
            previousTest = robot != null ? robot.TestResult : RobotTestResult.NotTested;
            if (repairNotice != null)
            {
                repairNotice.gameObject.SetActive(checklist == null && !showDiagnosis && robot != null && (robot.IsTesting
                    || Time.unscaledTime < noticeUntil && (introduction || robot.TestResult == RobotTestResult.Faulty)));
                repairNotice.text = robot != null && robot.IsTesting ? "Проверка…"
                    : introduction ? "Проба · " + robot.ProbeReading : "Рука не прошла тест";
                repairNotice.color = ready ? new Color(.65f, .89f, .8f) : Color.white;
            }
            float cleanliness = CleaningAmount(robot);
            if (brushKey != null) brushKey.gameObject.SetActive(ShowControlHints);
            if (introduction && cleanliness > .01f) taughtBrush = true;
            CurrentGoal = robot != null ? RepairChecklistView.GoalFor(robot, order, clean) : "";
            UpdateDiagnosis(interaction.Session, robot);
            if (checklist != null)
            {
                if (speaking || robot == null) checklist.Hide();
                else if (IsJournalOpen) checklist.Read(interaction.Session, CurrentGoal, robot);
                else if (working || showDiagnosis || showHelp) checklist.Hide();
                else checklist.ShowGoal(CurrentGoal, connected, clean ? -1 : Mathf.RoundToInt(cleanliness * 100f),
                    newProbe ? "Проба · " + robot.ProbeReading : null);
            }
            bool guide = showHelp && !speaking && !showDiagnosis && !IsJournalOpen && !interaction.IsViewMoving;
            Transform nextTarget = guide ? NextHintTarget(interaction) : null;
            if (hintHighlight != null)
            {
                if (interaction.HeldLimb != null) hintHighlight.Show(interaction.HeldLimb.Seam, interaction.View, 8f);
                else if (introduction && showDiagnosis && diagnosisHelpLevel == 3
                    && adviceContext is RobotRepair.AdviceStage.Power or RobotRepair.AdviceStage.Signal)
                    hintHighlight.Show(robot.SolderJoint.transform, interaction.View, 8f);
                else if (guide) hintHighlight.Show(nextTarget, interaction.View);
                else hintHighlight.Hide();
            }
            if (assemblyState != null)
            {
                assemblyState.text = $"{Mathf.RoundToInt(cleanliness * 100f)}%";
                assemblyState.color = ready ? new Color(.65f,.89f,.8f) : Color.white;
            }
            if (cleaningProgress != null)
            {
                cleaningProgress.transform.parent.gameObject.SetActive(cleaning);
                cleaningProgress.fillAmount = Mathf.MoveTowards(cleaningProgress.fillAmount, cleanliness, Time.unscaledDeltaTime * 1.2f);
                cleaningProgress.rectTransform.anchorMax = new Vector2(cleaningProgress.fillAmount, 1f);
            }

            if (hint != null)
            {
                string contextText = "";
                Transform target = ContextTarget(interaction);
                if (previousFeedback != interaction.Feedback)
                {
                    previousFeedback = interaction.Feedback;
                    feedbackTarget = target;
                }
                bool feedback = interaction.Feedback.Length > 0 && feedbackTarget == target;
                if (feedback && !working && (interaction.Feedback.StartsWith("Сначала") || interaction.Feedback.Contains("недоступ")
                    || interaction.Feedback.StartsWith("Освободите"))) contextText = interaction.Feedback;
                if (!working && interaction.PointedLamp != null)
                    contextText = (ShowControlHints ? "ЛКМ · " : "") + interaction.Session.Opening.ActionFor(interaction.PointedLamp);
                if (!working && interaction.PointedTestButton && robot != null)
                {
                    if (robot.CanRunTest(out string testReason))
                        contextText = introduction && robot.TestResult == RobotTestResult.Passed ? "ЛКМ · Проверка хода"
                            : introduction && !robot.Cover.IsInstalled ? "ЛКМ · Проба руки" : "ЛКМ · Проверить руку";
                    else contextText = !clean && testReason.StartsWith("Завершите очистку")
                        ? "Очистка ещё не закончена" : testReason;
                }
                if (!working && interaction.PointedStand != null) contextText = interaction.PointedStand.Status;
                Transform cleaningTarget = null;
                if (!introduction && !working && contextText.Length == 0)
                {
                    Transform pointed = interaction.PointedScrew != null && showHelp ? interaction.PointedScrew.transform
                        : interaction.PointedConnector != null ? interaction.PointedConnector.transform
                        : interaction.PointedPart != null && interaction.PointedPart.IsReleased ? interaction.PointedPart.transform : null;
                    contextText = RepairHintTarget.Describe(robot, pointed, interaction.BrushSelected);
                    if (contextText.Length > 0) cleaningTarget = pointed;
                }
                if (introduction)
                {
                    if (interaction.Screwdriver != null && interaction.Screwdriver.Target != null
                        && interaction.Screwdriver.ActionProgress > .1f) taughtScrew = true;
                    DirtPatch patch = interaction.Brush?.Target ?? interaction.PointedDirt;
                    if (patch != null && (interaction.BrushSelected || !working && !patch.IsClean))
                    {
                        cleaningTarget = patch.transform;
                        contextText = !robot.CanClean(patch, out string reason) ? reason
                            : patch.IsClean ? $"{patch.DisplayName} · чисто"
                            : interaction.Brush != null && interaction.Brush.IsActive ? $"{patch.DisplayName} · осталась пыль"
                            : taughtBrush && !guide ? $"{patch.DisplayName} · пыль"
                            : interaction.BrushSelected ? SettingsMenu.ToggleHoldEnabled
                                ? "ЛКМ · Начните мазок, ведите по пыли" : "Удерживайте ЛКМ и ведите по пыли"
                            : $"{patch.DisplayName} · пыль · 1: взять щётку";
                    }
                    if (!working && interaction.PointedScrew != null && !interaction.BrushSelected && !taughtScrew
                        && robot.CanTurn(interaction.PointedScrew, out _))
                    {
                        cleaningTarget = interaction.PointedScrew.transform;
                        contextText = SettingsMenu.ToggleHoldEnabled ? "ЛКМ · Начать вращение, повторное нажатие остановит"
                            : "Удерживайте ЛКМ, пока винт не окажется в лотке";
                    }
                    if (!working && !interaction.BrushSelected && interaction.PointedPart == robot.Cover && robot.Cover.IsReleased)
                    {
                        cleaningTarget = robot.Cover.transform;
                        contextText = "ЛКМ · Снять крышку на опору";
                    }
                    if (!working && contextText.Length == 0 && !clean && (interaction.BrushSelected || guide))
                    {
                        bool exteriorClean = !System.Array.Exists(robot.DirtPatches, p => !p.RequiresOpenCover && !p.IsClean);
                        if (guide) contextText = exteriorClean ? robot.Cover.IsInstalled
                            ? "Снаружи чисто. Что под крышкой?" : "Снаружи чисто. Осталась пыль внутри."
                            : "Щётка · 1   /   Осмотрите крышку и боковины";
                        else if (exteriorClean && robot.Cover.IsInstalled) contextText = "Снаружи чисто · 1 — убрать щётку";
                    }
                    if (!robot.IsTesting && !robot.IsOnDriveStand && clean && contextText.Length == 0)
                        contextText = IntroductionContext(interaction, robot, ref cleaningTarget);
                    if (!working && feedback && (interaction.Feedback.StartsWith("Мимо гнезда")
                        || interaction.Feedback.StartsWith("Место занято")))
                        contextText = interaction.Feedback;
                }
                float solderProgress = -1f;
                Transform solderTarget = null;
                var joint = interaction.Soldering != null && interaction.Soldering.IsActive
                    ? interaction.Soldering.Target : interaction.PointedJoint;
                if (joint != null && introduction && !robot.JointFaultFound && !interaction.BrushSelected && !working)
                {
                    cleaningTarget = joint.transform;
                    contextText = !robot.Connector.IsConnected && !SettingsMenu.ToggleHoldEnabled
                        ? "ЛКМ · Осмотреть, удерживать и вести для пайки" : "ЛКМ · Осмотреть дорожку";
                }
                else if (joint != null && !joint.IsRepaired && !interaction.BrushSelected && interaction.SolderingAvailable
                    && (!introduction || !interaction.Session.IntroductionCheckpointPending))
                {
                    solderTarget = joint.transform;
                    solderProgress = joint.Progress;
                    contextText = robot.CanSolder(joint, interaction.Session, out string reason)
                        ? SolderHint(interaction.Soldering, joint)
                        : reason;
                }
                bool welding = introduction && interaction.Welder != null && interaction.Welder.IsActive;
                if (welding)
                {
                    var welder = interaction.Welder;
                    solderTarget = welder.Target.Seam;
                    solderProgress = welder.Target.Progress;
                    contextText = !welder.Contact ? "Нет контакта · верните горелку на шов"
                        : $"Сварка · {welder.Target.Label} · {Mathf.RoundToInt(solderProgress * 100f)}%";
                }
                else if (introduction && !working && interaction.LimbFeedback.Length > 0)
                    contextText = interaction.LimbFeedback;
                if (introduction && !working && interaction.Session.IntroductionCheckpointPending)
                {
                    contextText = interaction.Session.SaveStatus;
                    cleaningTarget = null;
                }
                bool finishedSurface = cleaningTarget != null && cleaningTarget.TryGetComponent<DirtPatch>(out var finishedPatch)
                    && finishedPatch.IsClean;
                if (guide && (contextText.Length == 0 || finishedSurface))
                {
                    contextText = RepairHintTarget.Describe(robot, nextTarget, interaction.BrushSelected);
                    if (!clean && robot != null && robot.Cover.IsInstalled
                        && !System.Array.Exists(robot.DirtPatches, p => !p.RequiresOpenCover && !p.IsClean))
                        contextText = interaction.BrushSelected ? "Снаружи чисто · 1: убрать щётку"
                            : "Снаружи чисто. Что под крышкой?";
                    cleaningTarget = nextTarget;
                }
                if (!ShowControlHints && !guide)
                {
                    if (contextText.Contains("ЛКМ") || contextText.Contains("ESC") || contextText.Contains("1 ·")
                        || contextText.Contains("1:") || contextText.Contains("1 —"))
                        contextText = solderProgress >= 0f ? $"Шов   {Mathf.RoundToInt(solderProgress * 100f)}%"
                            : interaction.PointedStand != null ? interaction.PointedStand.IsTesting ? "Проверка вращения…" : "Стенд привода"
                            : interaction.PointedConnector != null ? robot.PowerStatus
                            : interaction.PointedDirt != null ? interaction.PointedDirt.DisplayName : "";
                }
                if (context != null)
                {
                    if (speaking) context.Present(robot.BorisSubtitle, immediate: true, bottom: true);
                    else if (interaction.IsViewMoving || showDiagnosis || IsJournalOpen) context.Hide();
                    else context.Present(contextText, solderTarget ?? cleaningTarget,
                        solderProgress >= 0f ? solderProgress
                            : interaction.BrushSelected && interaction.Brush.IsActive && interaction.Brush.Target != null
                                ? interaction.Brush.Target.Cleanliness : -1f,
                        working || feedback, atBench: true);
                }
                else hint.text = speaking ? robot.BorisSubtitle : contextText;
            }
            if (toolSlots != null)
                for (int i = 0; i < toolSlots.Length; i++)
                    if (toolSlots[i] != null)
                    {
                        toolSlots[i].gameObject.SetActive(i == 2);
                        if (i == 2) toolSlots[i].rectTransform.anchoredPosition = Vector2.zero;
                        var button = toolSlots[i].GetComponent<UnityEngine.UI.Button>();
                        if (button != null) button.interactable = robot == null || !robot.IsTesting && !robot.IsOnDriveStand;
                        bool selected = i == 2 ? interaction.BrushSelected : interaction.SolderingSelected;
                        toolSlots[i].color = selected ? new Color(.24f, .49f, .44f, .96f) : new Color(.055f, .105f, .13f, .94f);
                    }
            if (cameraHints != null)
            {
                cameraHints.gameObject.SetActive(ShowControlHints && robot != null && !IsJournalOpen && !showDiagnosis && !working
                    && Time.unscaledTime < cameraHintUntil);
                cameraHints.text = interaction.HeldPart != null
                    ? "ПКМ — вращать деталь · Колесо — зум · R — сброс"
                    : "ПКМ — вращать объект · Колесо — зум · R — сброс";
            }
        }

        void UpdateDiagnosis(WorkshopSession session, RobotRepair robot)
        {
            if (diagnosisPanel != null) diagnosisPanel.SetActive(showDiagnosis);
            // The original workshop lets the player resume a partial hint after Esc.
            // A requested solution must never reveal an answer for another step.
            if (diagnosisHelpLevel > 0 && (robot == null || adviceGoal != CurrentGoal
                || robot.IsIntroduction && adviceContext != robot.CurrentAdviceStage
                || !showDiagnosis && (session?.UsesIntroductionProfile == true || diagnosisHelpLevel == 3)))
                diagnosisHelpLevel = 0;
            if (!showDiagnosis || diagnosisText == null) return;
            diagnosisText.text = ObservationsFor(robot, session?.ActiveOrder)
                + (diagnosisHelpLevel > 0 && robot != null
                    ? $"\n\n<color=#FFBF63>{(session?.Companion != null ? "Борис" : "Совет")} {diagnosisHelpLevel}/3</color>  {AdviceFor(robot, session, diagnosisHelpLevel)}" : "");
            float height = Mathf.Max(40f, diagnosisText.preferredHeight);
            diagnosisText.rectTransform.sizeDelta = new Vector2(312f, height);
            if (diagnosisPanel != null) ((RectTransform)diagnosisPanel.transform).sizeDelta = new Vector2(344f, height + 76f);
            if (diagnosisHelpLabel != null) diagnosisHelpLabel.text = diagnosisHelpLevel switch
            {
                0 => "Что видно?",
                1 => "Как проверить?",
                2 => "Решение",
                _ => "Вернуться"
            };
        }

        internal static string ObservationsFor(RobotRepair robot, OrderDefinition order)
        {
            if (robot == null) return "Мастер ещё не приступил к осмотру.";
            string facts = robot.Findings;
            return order != null && order.RequiresCleaning && facts == "Причина пока неизвестна."
                ? "Результатов проверок пока нет." : facts;
        }

        internal static string AdviceFor(RobotRepair robot, WorkshopSession session, int level)
        {
            if (robot.IsIntroduction)
            {
                if (robot.HasSpoken && robot.NextMount != null)
                {
                    var mount = robot.NextMount;
                    if (level == 1) return mount.Label + (mount.Seated ? " на опоре. Шов ещё не замкнут." : " ждёт в лотке слева.");
                    if (level == 2) return mount.Seated ? "Сравните цвет двух участков на стыке. Где прервался след?"
                        : "Сравните метки на детали и на опоре. Они совпадают по форме?";
                    return mount.Seated ? "Проведите горелкой вдоль незакрытого участка, касаясь шва."
                        : "Установите деталь на опору с той же меткой и заварите стык.";
                }
                if (!robot.CheckCleaning(out string surface))
                {
                    if (level == 1) return "Пыль остаётся даже там, где её не видно сверху.";
                    if (level == 2) return "Осмотрите боковины и пространство под крышкой. Сверьтесь со шкалой очистки.";
                    return surface + ". Проведите щёткой по пыли с разных сторон.";
                }
                if (robot.IsOnDriveStand) return "Стенд питает привод отдельно от платы. Сравните вращение обоих приводов.";
            }
            if (session == null || session.Companion == null || session.ActiveOrder == null)
                return robot.DiagnosisHelp(level);
            if (robot.TestResult == RobotTestResult.Passed && session.IsRepairComplete)
                return "Рука слушается. Можно возвращать клиента к окну.";
            if (session.ActiveOrder.RequiresCleaning)
            {
                if (robot.CheckCleaning(out string area))
                    return level == 1 ? "Пыли больше не видно." : level == 2 ? "Проверим, свободно ли движется рука?"
                        : "Подключите питание, установите крышку, затяните винты и нажмите треугольник.";
                return level == 1 ? "Мира просила поберечь наклейку на плече. Это подарок."
                    : level == 2 ? "А если повернуть корпус? Пыль часто прячется по краям и под крышкой."
                    : area + ". Пройдитесь щёткой по оставшейся пыли.";
            }
            if (level == 1 && robot.DriveFaultFound) return "Помнишь, на стенде вал вращался с перебоями?";
            if (level == 1 && robot.JointFaultFound) return "Мы уже осмотрели дорожку. Что изменилось с тех пор?";
            return robot.DiagnosisHelp(level);
        }

        internal bool HandleRoomJournal(InteractionController interaction)
        {
            var session = interaction.Session;
            if (session == null || !session.TabletConnected || checklist == null) return false;
            bool toggle = Keyboard.current?.tabKey.wasPressedThisFrame == true;
            if (!toggle && !IsJournalOpen) return false;
            if (IsJournalOpen && (toggle || Keyboard.current?.escapeKey.wasPressedThisFrame == true || checklist.CloseRequested))
            {
                Hide();
                WorkshopAudio.Play(WorkshopSound.UiClick, .12f);
                return true;
            }
            if (!IsJournalOpen)
            {
                IsJournalOpen = true;
                if (context != null) context.Hide();
                WorkshopAudio.Play(WorkshopSound.UiClick, .12f);
            }
            CurrentGoal = session.RoomGoal;
            checklist.Read(session, CurrentGoal);
            return true;
        }

        internal void ShowRoom(InteractionController interaction, string message, bool bottom = false)
        {
            if (context != null) context.Present(message, bottom: bottom);
            else if (hint != null) hint.text = message;
            var session = interaction.Session;
            if (session == null || checklist == null || !session.IsProgressReady) return;
            // The lift and corridor teach through the key, the door and the light switch.
            // The journal retains the current state even when the room needs no reminder.
            CurrentGoal = session.RoomGoal;
            if (bottom || session.Transport != null && session.Transport.IsCarrying
                || session.IsIntroductionPending && session.ActiveOrder == null && session.VisitorRobot == null)
                checklist.Hide();
            else checklist.ShowGoal(CurrentGoal, session.TabletConnected);
        }

        static string SolderHint(SolderingTool tool, SolderJoint joint)
        {
            if (!tool.IsActive) return SettingsMenu.ToggleHoldEnabled
                ? "ЛКМ · Начать пайку, ещё раз — остановить" : "Зажмите ЛКМ и ведите по шву";
            if (!tool.HasContact) return SettingsMenu.ToggleHoldEnabled
                ? "Верните жало на шов · ЛКМ — остановить" : "Нет касания · верните жало на шов";
            if (!tool.IsHeating) return "Пайка · касание · ведите жало вдоль шва";
            return $"Пайка  {Mathf.RoundToInt(joint.Progress * 100f)}%";
        }

        static string IntroductionContext(InteractionController input, RobotRepair robot, ref Transform target)
        {
            if (input.BrushSelected) return "Чисто · 1 — убрать щётку";
            if (input.HeldPart != null)
            {
                var part = input.HeldPart;
                if (!robot.CanPlace(part, true, out string reason)) return reason;
                return input.DropAnchor == null ? "Перетащите деталь в отмеченное гнездо" : "Гнездо совпадает";
            }
            if (input.HeldLimb != null)
            {
                target = input.HeldLimb.Seam;
                if (input.LimbFits) return SettingsMenu.ToggleHoldEnabled ? "ЛКМ · Установить" : "Отпустите ЛКМ · установить";
                return input.PointedMount != null ? "Другая опора" : input.HeldLimb.Label + " · совместите метки";
            }
            if (robot.CanTalk && robot.HasSpoken)
            {
                if (input.PointedBoris) { target = robot.TalkAnchor; return "ЛКМ · Повторить реплику"; }
                var mount = input.PointedMount;
                if (mount == null) return "";
                target = mount.Seated ? mount.Seam : mount.Part;
                if (mount.Welded) return mount.Label + " · шов готов";
                if (!mount.Seated) return SettingsMenu.ToggleHoldEnabled
                    ? mount.Label + " · ЛКМ взять, ещё раз — поставить" : mount.Label + " · перетащите из лотка в опору";
                if (robot.WeldedLimbs != 0) return mount.Label + " · сварите стык";
                return SettingsMenu.ToggleHoldEnabled ? "ЛКМ · ведите горелку по шву, ещё раз — стоп"
                    : "Сварка · зажмите ЛКМ и ведите по шву";
            }
            if (robot.CanTalk)
            {
                target = robot.TalkAnchor;
                return input.PointedBoris && !robot.HasSpoken ? "ЛКМ · Поговорить" : "";
            }
            var screw = input.Screwdriver?.Target ?? input.PointedScrew;
            if (screw != null)
            {
                target = screw.transform;
                if (screw.IsRemoved) return robot.CanInsertScrew(screw, out string why) ? "Вставьте винт в силуэт" : why;
                if (!robot.CanTurn(screw, out string reason)) return reason;
                return screw.IsTight ? "Винт затянут · ЛКМ — выкрутить"
                    : screw.IsTightening ? "Затяните винт до упора" : "Выкрутите винт до конца";
            }
            if (input.PointedConnector != null)
            {
                target = input.PointedConnector.transform;
                if (!robot.CanToggleConnection(input.PointedConnector, out string reason)) return reason;
                if (robot.HasDrivePower) return robot.PowerStatus + "\nЛКМ · Отключить разъём";
                return robot.Connector.IsConnected ? "ЛКМ · Отключить разъём" : "Питание отключено · ЛКМ — подключить";
            }
            if (input.PointedJoint != null && input.PointedJoint.IsRepaired) return "Контакт восстановлен";
            if (input.PointedPart is RepairPart drive && drive.Kind == RepairPartKind.Drive && !drive.IsInstalled)
            {
                target = drive.transform;
                return robot.CanPlace(drive, true, out string reason) ? drive.DriveIdentity + " · перетащите в гнездо" : reason;
            }
            return "";
        }

        public static float CleaningAmount(RobotRepair robot)
        {
            float total = 0f;
            int count = 0;
            if (robot != null)
                foreach (DirtPatch patch in robot.DirtPatches)
                    if (patch != null) { total += patch.Cleanliness; count++; }
            return count == 0 ? 0f : total / count;
        }

        static Transform NextHintTarget(InteractionController interaction)
        {
            var bench = interaction.Robot != null ? interaction.Robot.GetComponentInParent<Workbench>() : null;
            return RepairHintTarget.Resolve(interaction.Robot, interaction.ActiveOrder, interaction.HeldPart,
                interaction.DriveStand, bench != null ? bench.TestButton.transform : null);
        }
        void ToggleDiagnosis() { showDiagnosis = !showDiagnosis; showHelp = IsJournalOpen = false; }
        void RevealDiagnosisHelp()
        {
            if (previousRobot == null) return;
            if (diagnosisHelpLevel >= 3) { CloseDiagnosisPanel(); return; }
            adviceGoal = CurrentGoal;
            if (previousRobot.IsIntroduction) adviceContext = previousRobot.CurrentAdviceStage;
            diagnosisHelpLevel++;
            WorkshopAudio.Play(WorkshopSound.Hint, .12f);
        }
        void CloseDiagnosisPanel() => showDiagnosis = false;
        public bool CloseOverlay()
        {
            if (!showDiagnosis && !showHelp && !IsJournalOpen) return false;
            IsJournalOpen = false;
            showDiagnosis = false;
            showHelp = false;
            if (hintHighlight != null) hintHighlight.Hide();
            return true;
        }

        static Transform ContextTarget(InteractionController interaction)
        {
            if (interaction.PointedScrew != null) return interaction.PointedScrew.transform;
            if (interaction.PointedJoint != null) return interaction.PointedJoint.transform;
            if (interaction.PointedDirt != null) return interaction.PointedDirt.transform;
            if (interaction.PointedConnector != null) return interaction.PointedConnector.transform;
            if (interaction.PointedPart != null) return interaction.PointedPart.transform;
            return interaction.PointedObject;
        }

        public void ShowShop(string message, bool bottom = false)
        {
            Hide();
            if (context != null) context.Present(message, bottom: bottom);
            else if (hint != null) hint.text = message;
        }

        public void Hide()
        {
            IsJournalOpen = false;
            if (checklist != null) checklist.Hide();
            if (repairNotice != null) repairNotice.gameObject.SetActive(false);
            if (questPanel != null) questPanel.SetActive(false);
            if (controls != null) controls.gameObject.SetActive(false);
            if (toolsPanel != null) toolsPanel.SetActive(false);
            if (cameraHints != null) cameraHints.gameObject.SetActive(false);
            if (helpPanel != null) helpPanel.SetActive(false);
            if (hintHighlight != null) hintHighlight.Hide();
            if (diagnosisPanel != null) diagnosisPanel.SetActive(false);
            if (diagnosisButton != null) diagnosisButton.gameObject.SetActive(false);
            showDiagnosis = false;
            showHelp = false;
            if (assemblyState != null) assemblyState.text = "";
            if (symptom != null) symptom.text = "";
        }

        void OnDisable()
        {
            Hide();
            if (context != null) context.Hide();
        }

        void OnDestroy()
        {
            if (diagnosisButton != null) diagnosisButton.onClick.RemoveListener(ToggleDiagnosis);
            if (diagnosisHelpButton != null) diagnosisHelpButton.onClick.RemoveListener(RevealDiagnosisHelp);
            if (closeDiagnosisButton != null) closeDiagnosisButton.onClick.RemoveListener(CloseDiagnosisPanel);
        }
    }
}
