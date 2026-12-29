using UnityEngine;
using UnityEngine.InputSystem;

namespace BORis
{
    public sealed class RepairHUD : MonoBehaviour
    {
        [SerializeField] UnityEngine.UI.Text hint;
        [SerializeField] UnityEngine.UI.Text repairNotice;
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
        UnityEngine.UI.Text diagnosisHelpLabel;
        UnityEngine.UI.Button brushButton, tweezersButton;
        Transform brushKey, tweezersKey;
        ZhuzhaBench cleaner;
        RobotRepair.AdviceStage adviceContext;
        string adviceGoal;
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
            ApplyScale();
            GameplaySettings.ScaleChanged += ApplyScale;
            if (checklist != null) checklist.Configure();
            if (diagnosisButton != null) diagnosisButton.gameObject.SetActive(false);
            if (diagnosisHelpButton != null)
            {
                diagnosisHelpButton.onClick.AddListener(RevealDiagnosisHelp);
                diagnosisHelpLabel = diagnosisHelpButton.GetComponentInChildren<UnityEngine.UI.Text>(true);
            }
            if (closeDiagnosisButton != null) closeDiagnosisButton.onClick.AddListener(CloseDiagnosisPanel);
            if (toolsPanel != null) toolsGroup = toolsPanel.GetComponent<CanvasGroup>();
            if (toolSlots != null && toolSlots.Length > 2 && toolSlots[2] != null)
            {
                // This prefab predates the physical tools. Only the cleaning brush
                // still uses one of its original shortcuts.
                foreach (var slot in toolSlots)
                    if (slot) slot.gameObject.SetActive(slot == toolSlots[2]);
                brushButton = toolSlots[2].GetComponent<UnityEngine.UI.Button>();
                toolSlots[2].rectTransform.anchoredPosition = Vector2.zero;
                brushKey = toolSlots[2].transform.Find("Key");
            }
            if (cameraHints != null)
            {
                cameraHints.rectTransform.anchoredPosition = new Vector2(-18f, 8f);
                cameraHints.rectTransform.sizeDelta = new Vector2(370f, 40f);
            }
            StyleDiagnosis();
            Hide();
        }

        void ApplyScale()
        {
            if (hint != null) GameplaySettings.ScaleHud(hint.GetComponentInParent<UnityEngine.UI.CanvasScaler>(true));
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
            diagnosisText.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 312f);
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
                diagnosisHelpLevel = 0;
                showHelp = showDiagnosis = IsJournalOpen = false;
                cameraHintUntil = 0;
                // A resumed repair already demonstrates which gestures the player knows.
                if (robot != null && robot.IsIntroduction)
                {
                    taughtBrush = robot.CompletedIntroductionZones != 0;
                    taughtScrew = !robot.Cover.IsInstalled || !RobotRepair.FullyTightened(robot.Cover)
                        || robot.LastProbe != ArmProbe.None || robot.HasSpoken;
                    introducedCamera = taughtBrush || taughtScrew;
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
            ShowTools(!speaking && !IsJournalOpen, robot == null || !robot.IsTesting && !robot.IsOnDriveStand,
                interaction.BrushSelected);
            if (helpPanel != null) helpPanel.SetActive(false);
            bool introduction = interaction.Session != null && interaction.Session.IsIntroductionPending && robot != null;
            if (collapseButton != null) collapseButton.gameObject.SetActive(false);
            OrderDefinition order = interaction.ActiveOrder;
            bool cleaning = order != null && order.RequiresCleaning;
            bool clean = !cleaning || robot != null && robot.CheckCleaning(out _);
            if (introduction && !introducedCamera)
            {
                introducedCamera = true;
                cameraHintUntil = Time.time + 7f;
            }
            bool ready = robot != null && robot.TestResult == RobotTestResult.Passed && clean;

            if (symptom != null) symptom.gameObject.SetActive(false);
            float cleanliness = CleaningAmount(robot);
            if (introduction && cleanliness > .01f) taughtBrush = true;
            CurrentGoal = robot != null ? RepairChecklistView.GoalFor(robot, order, clean) : "";
            UpdateDiagnosis(interaction.Session, robot);
            if (checklist != null)
            {
                if (speaking || robot == null || showDiagnosis) checklist.Hide();
                else if (IsJournalOpen)
                    checklist.Read(interaction.Session, CurrentGoal, robot,
                        ShowBenchGuide(interaction, robot, clean, cleanliness));
                else
                {
                    if (checklist.IsOpen) checklist.Hide();
                    ShowBenchGuide(interaction, robot, clean, cleanliness);
                }
            }
            bool mira = robot != null && robot.ShelfDirt != null && checklist != null;
            bool guide = showHelp && !speaking && !showDiagnosis && !IsJournalOpen && !interaction.IsViewMoving;
            Transform nextTarget = guide ? NextHintTarget(interaction) : null;
            if (!mira || working || showDiagnosis || IsJournalOpen || interaction.IsViewMoving || cleanliness != lastClean || previousUnit != robot)
                idleSince = Time.time;
            previousUnit = robot;
            lastClean = cleanliness;
            DirtPatch glow = null;
            if (mira && !clean && (guide || ShowControlHints && Time.time-idleSince>7))
            {
                var target = nextTarget ?? NextHintTarget(interaction);
                if (target && target.TryGetComponent<DirtPatch>(out var area) && !area.IsClean) glow = area;
            }
            LightDust(glow);
            if (hintHighlight != null)
            {
                if (interaction.HeldLimb != null) hintHighlight.Show(interaction.HeldLimb.Seam, interaction.View, 8f);
                else if (introduction && showDiagnosis && diagnosisHelpLevel == 3
                    && adviceContext is RobotRepair.AdviceStage.Power or RobotRepair.AdviceStage.Signal)
                    hintHighlight.Show(robot.SolderJoint.transform, interaction.View, 8f);
                else if (guide && !glow && !(mira && (interaction.HeldPart || robot.IsTesting))) hintHighlight.Show(nextTarget, interaction.View);
                else hintHighlight.Hide();
            }
            if (assemblyState != null)
            {
                assemblyState.text = $"{Mathf.RoundToInt(cleanliness * 100f)}%";
                assemblyState.color = ready ? new Color(.65f,.89f,.8f) : Color.white;
            }
            if (cleaningProgress != null)
            {
                cleaningProgress.transform.parent.gameObject.SetActive(cleaning && checklist == null);
                cleaningProgress.fillAmount = Mathf.MoveTowards(cleaningProgress.fillAmount, cleanliness, Time.deltaTime * 1.2f);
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
                        contextText = robot.IsMira ? "ЛКМ · Осмотреть плечо"
                            : introduction && robot.TestResult == RobotTestResult.Passed ? "ЛКМ · Проверка хода"
                            : introduction && !robot.Cover.IsInstalled ? "ЛКМ · Проба руки" : "ЛКМ · Проверить руку";
                    else if (robot.IsTesting) contextText = "Идёт проверка…";
                    else if (feedback && interaction.Feedback == testReason)
                        contextText = testReason.StartsWith("Завершите очистку") ? "Очистка ещё не закончена" : testReason;
                    else contextText = "Проверка пока недоступна";
                }
                if (!working && interaction.PointedStand != null)
                    contextText = introduction && interaction.PointedStand.Part == null ? "Стенд привода" : interaction.PointedStand.Status;
                Transform cleaningTarget = null;
                if (robot != null && robot.IsMira)
                {
                    if (robot.IsTesting) contextText = "Мира осматривает плечо…";
                    else if ((interaction.Brush?.Target ?? interaction.PointedDirt) == robot.ShoulderDirt)
                    {
                        cleaningTarget = robot.ShoulderDirt.transform;
                        contextText = robot.ShoulderHint(interaction.BrushSelected);
                    }
                }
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
                    if (!working && !interaction.BrushSelected && interaction.PointedPart == robot.Cover
                        && interaction.PointedScrew == null && (robot.Cover.IsReleased || robot.LastCoverScrew()))
                    {
                        cleaningTarget = robot.Cover.transform;
                        contextText = SettingsMenu.ToggleHoldEnabled ? "ЛКМ · Взять за край, ещё раз — отпустить"
                            : "ЛКМ · Потяните за край крышки";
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
                    contextText = "ЛКМ · Осмотреть дорожку";
                }
                else if (joint != null && !joint.IsRepaired && !interaction.BrushSelected && interaction.SolderingAvailable
                    && (!introduction || !interaction.Session.IntroductionCheckpointPending))
                {
                    solderTarget = joint.transform;
                    solderProgress = joint.Progress;
                    contextText = robot.CanSolder(joint, interaction.Session, out string reason)
                        ? SolderHint(interaction.Soldering, joint)
                        : !introduction || feedback && interaction.Feedback == reason ? reason : "Дорожка контакта";
                }
                bool welding = introduction && interaction.Welder != null && interaction.Welder.IsActive;
                if (welding)
                {
                    var welder = interaction.Welder;
                    solderTarget = welder.Target.Seam;
                    solderProgress = welder.Target.Progress;
                    contextText = welder.IsApproaching ? "Подносим горелку к шву"
                        : !welder.Contact ? "Нет контакта · верните горелку на шов"
                        : $"{welder.Target.Label} · шов {Mathf.RoundToInt(solderProgress * 100f)}%";
                }
                else if (introduction && !working && interaction.LimbFeedback.Length > 0)
                    contextText = interaction.LimbFeedback;
                if (!working && interaction.Session != null && interaction.Session.CheckpointWarning.Length > 0)
                {
                    contextText = interaction.Session.CheckpointWarning;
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
                    if (robot != null && robot.IsMira && cleaningTarget == robot.ShoulderDirt.transform)
                        contextText = robot.StickerLifted ? "Уголок отошёл · прижмите рукой"
                            : !robot.ShoulderDirt.IsClean ? "Кораблик под пылью"
                            : robot.TestResult != RobotTestResult.Passed && robot.CanRunTest(out _)
                                ? "Осмотреть плечо" : "Наклейка держится";
                    if (contextText.Contains("ЛКМ") || contextText.Contains("ESC") || contextText.Contains("1 ·")
                        || contextText.Contains("1:") || contextText.Contains("1 —"))
                        contextText = solderProgress >= 0f ? $"Шов   {Mathf.RoundToInt(solderProgress * 100f)}%"
                            : interaction.PointedStand != null ? interaction.PointedStand.IsTesting ? "Проверка вращения…" : "Стенд привода"
                            : interaction.PointedConnector != null ? "Разъём"
                            : interaction.PointedDirt != null ? interaction.PointedDirt.DisplayName : "";
                }
                if (context != null)
                {
                    if (showDiagnosis || IsJournalOpen) context.Hide();
                    else if (mira && !feedback && string.IsNullOrEmpty(interaction.Session?.CheckpointWarning) && !interaction.PointedLamp)
                        context.Hide();
                    else if (speaking) context.PresentSpeech(robot.VisibleSubtitle);
                    else if (contextText?.StartsWith("Борис · ", System.StringComparison.Ordinal) == true) context.PresentSpeech(contextText);
                    else if (interaction.IsViewMoving) context.Hide();
                    else context.Present(contextText, solderTarget ?? cleaningTarget,
                        solderProgress >= 0f ? solderProgress
                            : interaction.BrushSelected && interaction.Brush.IsActive && interaction.Brush.Target != null
                                ? interaction.Brush.Target.Cleanliness : -1f,
                        working || feedback, atBench: true,
                        clearDriveStand: interaction.HeldPart != null && interaction.HeldPart.Kind == RepairPartKind.Drive);
                }
                else hint.text = speaking ? robot.VisibleSubtitle : contextText;
            }
            if (cameraHints != null)
            {
                cameraHints.gameObject.SetActive(!mira && ShowControlHints && robot != null && !IsJournalOpen && !showDiagnosis && !working && !speaking
                    && (Time.time < cameraHintUntil || showHelp));
                cameraHints.text = interaction.HeldPart != null
                    ? "ПКМ — вращать деталь · Колесо — зум · R — сброс"
                    : "ПКМ — вращать объект · Колесо — зум · R — сброс";
            }
        }

        static readonly string[] limbs = { "Вторая рука", "Левая нога", "Правая нога", "Проверка хода" };
        static readonly string[] introTasks = { "Очистка", "Ремонт руки", "Сборка корпуса", "Проверка руки" };
        static readonly string[] miraTasks = { "Очистка", "Сборка корпуса", "Осмотр плеча" };
        static readonly string[] serviceTasks = { "Ремонт узла", "Сборка корпуса", "Проверка руки" };
        static readonly string[] cleaningTasks = { "Очистка", "Сборка корпуса", "Проверка руки" };
        static readonly string[] luggage = { "Фотография", "Договор", "Ключ C-07" };
        static readonly string[] dust = { "Очистить корпус", "Снять крышку", "Убрать пыль внутри" };
        readonly string[] miraOrder = { "", "Очистить кораблик", "Снять крышку", "Смести песок с полки", "Очистить фильтр", "Закрепить крышку", "Проверить плечо" };
        DirtPatch litDust;
        RobotRepair previousUnit;
        float idleSince, lastClean;

        void LightDust(DirtPatch patch)
        {
            if (litDust == patch) return;
            if (litDust) litDust.GuidePulse(false);
            litDust = patch;
            if (patch) patch.GuidePulse(true);
        }

        void ShowTools(bool visible, bool available, bool brushing, ZhuzhaBench station = null)
        {
            if (!toolsPanel || !brushButton) return;
            if (!visible) { toolsPanel.SetActive(false); return; }
            if (!toolsPanel.activeSelf || cleaner != station)
            {
                // Leave the centre clear for dialogue and stack above the brush
                // so that the adjacent context hint never covers a button.
                var dock = (RectTransform)toolsPanel.transform;
                bool atLeft = station || previousRobot && previousRobot.IsIntroduction;
                dock.anchorMin = dock.anchorMax = new Vector2(atLeft ? 0f : .5f, 0f);
                dock.anchoredPosition = new Vector2(station ? 50f : atLeft ? dock.rect.width * .5f : 0f, 24f);
                toolsPanel.SetActive(true);
            }
            cleaner = station;
            if (toolsGroup) toolsGroup.alpha = available ? 1f : .4f;
            bool hints = ShowControlHints;
            Apply(brushButton, brushKey, brushing);
            bool hasTweezers = station && station.TweezersAvailable;
            if (hasTweezers && !tweezersButton)
            {
                tweezersButton = Instantiate(brushButton, toolsPanel.transform, false);
                tweezersButton.name = "TweezersSlot";
                var slot = tweezersButton.transform;
                ((RectTransform)slot).anchoredPosition = Vector2.up * (brushButton.image.rectTransform.rect.height + 8f);
                slot.Find("Icon").GetComponent<UnityEngine.UI.Image>().sprite = Resources.Load<Sprite>("TweezersIcon");
                tweezersKey = slot.Find("Key");
                tweezersKey.GetComponent<UnityEngine.UI.Text>().text = "3";
                // The cloned Button also inherited the prefab's ToggleBrush event.
                tweezersButton.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
                tweezersButton.onClick.AddListener(() => { if (cleaner) cleaner.ToggleTool(false); });
            }
            if (tweezersButton) tweezersButton.gameObject.SetActive(hasTweezers);
            if (hasTweezers) Apply(tweezersButton, tweezersKey, station.UsingTweezers);

            void Apply(UnityEngine.UI.Button button, Transform key, bool selected)
            {
                button.interactable = available;
                button.image.raycastTarget = !station || available;
                if (key) key.gameObject.SetActive(hints);
                button.image.color = selected ? new Color(.24f, .49f, .44f, .96f) : new Color(.055f, .105f, .13f, .94f);
            }
        }

        internal bool OverBrush(Vector2 point) => brushButton && brushButton.isActiveAndEnabled
            && brushButton.interactable && RectTransformUtility.RectangleContainsScreenPoint(
                brushButton.image.rectTransform, point);

        internal bool OverGuide(Vector2 point)
        {
            if (checklist != null && checklist.OverGuide(point)) return true;
            // Passing over a disabled slot must not cancel an ongoing drag or pull.
            if (!cleaner || cleaner.CarryingPart || cleaner.CarryingSand || cleaner.ToolActive) return false;
            return Over(brushButton) || Over(tweezersButton);

            bool Over(UnityEngine.UI.Button button) => button && button.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)button.transform, point);
        }

        internal void ShowZhuzhaGuide(ZhuzhaBench station, string advice, string keys, string notice, string hover)
        {
            if (IsJournalOpen) return;
            ShowTools(true, station.CanSelectTool, station.Brushing, station);
            if (checklist == null) return;
            var state = station.State;
            var items = RepairChecklistView.ZhuzhaTasks(state,out int done);
            CurrentGoal = state.Goal;
            checklist.Guide("Жужа",advice ?? "",(float)done/items.Length,keys,items,(1<<done)-1);
            if (!context) return;
            if (!string.IsNullOrEmpty(notice) && notice[0]=='«')
                context.PresentSpeech("Жужа · " + notice.Trim('«','»'));
            else if (!string.IsNullOrEmpty(notice)) context.Present(notice,immediate:true,bottom:true);
            else if (!string.IsNullOrEmpty(hover)) context.Present(hover,immediate:true,atBench:true);
            else context.Hide();
        }

        internal void HideZhuzhaGuide()
        {
            cleaner = null;
            if (toolsPanel) toolsPanel.SetActive(false);
            if (checklist != null) checklist.HideGuide();
            if (context) context.Hide(true);
        }

        internal void ShowBobGuide(BobBenchState state, string task, string keys, string notice)
        {
            if (checklist == null || IsJournalOpen) return;
            var items = RepairChecklistView.BobTasks(state, out int done);
            CurrentGoal = state.Finished ? "Боб готов к выдаче" : items[done];
            checklist.Guide("Боб", task, (float)done/items.Length, keys, items, (1<<done)-1);
            if (context == null) return;
            if (string.IsNullOrEmpty(notice)) context.Hide(immediate:true);
            else context.PresentSpeech("Боб · " + notice.Trim('«', '»'));
        }

        internal void HideBobGuide()
        {
            if (checklist != null) checklist.HideGuide();
            if (context != null) context.Hide();
        }

        string ShowBenchGuide(InteractionController input, RobotRepair unit, bool clean, float amount)
        {
            bool hints = ShowControlHints || showHelp;
            string keys = hints ? (showHelp ? "F1  Скрыть" : "F1  Подсказка")
                + (input.Session == null || input.Session.TabletConnected ? "     Tab  Журнал" : "") : "";
            var cover = unit.Cover;
            var drive = unit.InstalledDrive;
            bool passed = unit.TestResult == RobotTestResult.Passed;
            bool assembled = cover.IsInstalled && RobotRepair.FullyTightened(cover);
            bool serviced = unit.IsFunctional && clean;
            bool washing = input.ActiveOrder != null && input.ActiveOrder.RequiresCleaning;
            var items = unit.IsIntroduction ? introTasks : unit.IsMira ? miraTasks : washing ? cleaningTasks : serviceTasks;
            int done = passed ? items.Length : !clean ? 0 : serviced && assembled ? items.Length-1
                : serviced ? items.Length-2 : unit.IsIntroduction ? 1 : 0;
            int maskDone = (1<<done)-1;
            string title = unit.IsIntroduction ? "Борис" : input.ActiveOrder?.ClientName ?? "Ремонт";
            float progress = (float)done/items.Length;
            string task;
            if (unit.IsTesting) task = CurrentGoal;
            else if (unit.IsOnDriveStand) task = hints ? unit.ActiveDriveStand.Status : CurrentGoal;
            else if (unit.HasSpoken)
            {
                var mount = unit.NextMount;
                int welded = 0;
                for (int mask = unit.WeldedLimbs; mask > 0; mask >>= 1) welded += mask & 1;
                items = limbs;
                maskDone = unit.WeldedLimbs | (unit.Leaving ? 8 : 0);
                progress = unit.Leaving ? 1 : (welded + (mount?.Progress ?? 0)) / 4f;
                task = mount == null ? "Проверьте ход на пульте" : input.HeldLimb != null ? "Совместите деталь с опорой"
                    : mount.Seated ? "Проведите по шву горелкой" : "Возьмите деталь слева";
                if (mount != null && hints) keys = (SettingsMenu.ToggleHoldEnabled ? "ЛКМ  Начать" : "Держите ЛКМ") + "    F1  Помощь";
            }
            else if (unit.CanTalk) task = "Поговорите с Борисом · нажмите на голову";
            else if (passed)
            {
                progress = 1;
                task = unit.StickerLifted ? "Прижмите уголок наклейки" : "Отнесите робота к окну выдачи";
                if (hints) keys = "Esc  Встать из-за верстака";
            }
            else if (input.SeatingPart) task = "Деталь встаёт на место";
            else if (unit.IsIntroduction && input.HeldPart == cover)
                task = input.DropAnchor ? "Отверстия совпали" : cover.IsInstalled ? "Проверьте ход крышки" : "Совместите полозья с пазами";
            else if (input.HeldPart != null) task = input.DropAnchor == null ? "Подведите деталь к гнезду или лотку"
                : SettingsMenu.ToggleHoldEnabled ? "Нажмите ещё раз для установки" : "Отпустите деталь";
            else if (!clean)
            {
                progress = amount;
                title = $"Очистка    {Mathf.RoundToInt(amount*100)}%";
                bool outsideClean = true, hasInside = false, insideClean = true;
                foreach (var patch in unit.DirtPatches)
                {
                    if (patch == null || patch == unit.ShoulderDirt) continue;
                    if (patch.RequiresOpenCover)
                    {
                        hasInside = true;
                        insideClean &= patch.IsClean;
                    }
                    else outsideClean &= patch.IsClean;
                }
                bool shoulderClean = !unit.IsMira || unit.ShoulderDirt.IsClean;
                bool inside = outsideClean && shoulderClean;
                if (hasInside)
                {
                    items = dust;
                    maskDone = (outsideClean ? 1 : 0) | (!cover.IsInstalled || insideClean ? 2 : 0) | (insideClean ? 4 : 0);
                }
                task = inside && cover.IsInstalled ? cover.IsReleased ? "Снимите крышку" : "Выкрутите винты крышки"
                    : unit.ShelfDirt ? !outsideClean ? unit.NextBodyDust == unit.PlinthDirt
                        ? "Смахните пыль с панели 07" : "Сметите пыль с крышки и рамки"
                        : !shoulderClean ? "Очистите плечо от центра к краям"
                        : !unit.ShelfDirt.IsClean ? "Проведите щёткой под блоками"
                        : "Пройдите вдоль складок на обороте крышки"
                    : inside ? "Смахните пыль внутри корпуса" : "Очистите крышку и боковины";
                if (hints && !showHelp) keys = (inside && cover.IsInstalled
                    ? input.BrushSelected ? "1  Убрать щётку" : SettingsMenu.ToggleHoldEnabled || cover.IsReleased ? "ЛКМ  Нажать" : "Удерживайте ЛКМ"
                    : !input.BrushSelected ? "1  Взять щётку" : SettingsMenu.ToggleHoldEnabled ? "ЛКМ  Начать мазок" : "Удерживайте ЛКМ") + "    F1  Помощь";
            }
            else if (input.BrushSelected) task = hints ? "Уберите щётку клавишей 1" : "Уберите щётку";
            else if (unit.IsMira && unit.StickerLifted) task = "Прижмите уголок наклейки";
            else if (unit.IsMira && assembled) task = "Нажмите на плечо для осмотра";
            else if (cover.IsInstalled)
                task = !serviced && (unit.IsIntroduction || unit.TestResult == RobotTestResult.Faulty || !assembled)
                    ? cover.IsReleased ? "Снимите крышку" : "Выкрутите винты крышки"
                    : assembled ? "Проверьте руку · треугольник на пульте" : "Закрепите крышку";
            else if (drive == null) task = unit.MissingDriveHint ?? "Установите привод из лотка";
            else if (drive.WasInitiallyInstalled && (unit.DriveFaultFound || unit.IsIntroduction && !unit.Connector.IsConnected))
                task = unit.Connector.IsConnected ? "Отключите жёлтый разъём" : drive.IsReleased ? "Снимите привод" : "Освободите винты привода";
            else if (!RobotRepair.FullyTightened(drive)) task = "Затяните винты привода";
            else if (unit.SolderJoint != null && !unit.SolderJoint.IsRepaired &&
                (unit.JointFaultFound || unit.IsIntroduction && unit.LastProbe == ArmProbe.Silent))
                task = unit.Connector.IsConnected ? "Отключите жёлтый разъём" : unit.JointFaultFound ? "Проведите паяльником по разрыву" : "Осмотрите дорожку под приводом";
            else if (!unit.Connector.IsConnected) task = "Подключите жёлтый разъём";
            else if (unit.IsIntroduction && drive.WasInitiallyInstalled && unit.LastProbe == ArmProbe.NoPower) task = "Отключите разъём для проверки привода";
            else if (unit.IsIntroduction && unit.LastProbe != ArmProbe.Response) task = "Проба руки · треугольник на пульте";
            else task = serviced ? "Установите крышку" : "Осмотрите привод и контакты";
            if (unit.ShelfDirt)
            {
                int body = (unit.DirtPatches[0].IsClean ? 1 : 0) + (unit.DirtPatches[2].IsClean ? 1 : 0) + (unit.PlinthDirt.IsClean ? 1 : 0);
                miraOrder[0] = $"Очистить корпус     {body}/3";
                items = miraOrder;
                maskDone = (body==3 ? 1 : 0) | (unit.ShoulderDirt.IsClean ? 2 : 0)
                    | (!cover.IsInstalled || unit.ShelfDirt.IsClean && unit.FilterDirt.IsClean ? 4 : 0)
                    | (unit.ShelfDirt.IsClean ? 8 : 0) | (unit.FilterDirt.IsClean ? 16 : 0)
                    | (clean && assembled ? 32 : 0) | (passed ? 64 : 0);
                title = passed ? "Мира готова" : $"Очистка   {Mathf.RoundToInt(amount*100)}%";
                int tight = 0;
                foreach (var screw in cover.Screws) if (screw.IsTight) tight++;
                progress = amount;
                bool open = !clean && body==3 && unit.ShoulderDirt.IsClean && cover.IsInstalled;
                bool brushing = !clean && !open;
                bool fastening = cover.IsInstalled && (open && !cover.IsReleased || clean && !assembled);
                bool toggle = SettingsMenu.ToggleHoldEnabled;
                string key = toggle ? "ЛКМ  Нажать" : "ЛКМ";
                if (unit.IsTesting) { task = "Мира осматривает плечо"; key = ""; }
                else if (passed && !unit.StickerLifted) { task = "Отнесите Миру к окну выдачи"; key = "Esc  Встать"; }
                else if (input.SeatingPart) key = "";
                else if (input.HeldPart) key = toggle ? "ЛКМ  Установить" : "Отпустите ЛКМ";
                else if (brushing)
                {
                    if (unit.NextBodyDust == unit.DirtPatches[0]) task = "Сметите пыль с крышки";
                    else if (unit.NextBodyDust == unit.DirtPatches[2]) task = "Пройдите по верхней рамке";
                    else if (!unit.ShoulderDirt.IsClean && body==3) task = "От центра к краям наклейки";
                    else if (unit.ShelfDirt.IsClean && body==3) task = "Фильтр на крышке слева";
                    key = !input.BrushSelected ? "1  Взять щётку" : toggle ? "ЛКМ  Начать мазок" : "Держите ЛКМ";
                }
                else if (input.BrushSelected)
                {
                    task = open ? "Выкрутите четыре винта" : assembled ? "Осмотрите плечо" : "Пора собрать корпус";
                    key = "1  Убрать щётку";
                }
                else if (fastening)
                {
                    int removed = 0;
                    foreach (var screw in cover.Screws) if (screw.IsRemoved) removed++;
                    task = open ? $"Выкрутите винты   {removed}/4" : $"Затяните винты   {tight}/4";
                    key = toggle ? "ЛКМ  Вращать" : "Держите ЛКМ";
                }
                else if (clean && !cover.IsInstalled && serviced && unit.Connector.IsConnected)
                {
                    task = "Верните крышку из лотка";
                    key = toggle ? "ЛКМ  Взять" : "Держите ЛКМ";
                }
                else if (assembled && !unit.StickerLifted) task = "Нажмите на кораблик";
                keys = !hints ? "" : key + (passed || unit.IsTesting ? "" : showHelp ? "    F1  Скрыть" : "    F1  Помощь");
            }
            if (!IsJournalOpen) checklist.Guide(title,task,progress,keys,items,maskDone);
            return task;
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
                    ? $"\n\n<color=#FFBF63>{(session?.Companion != null ? "Борис" : "Техдокументация")} {diagnosisHelpLevel}/3</color>  {AdviceFor(robot, session, diagnosisHelpLevel)}" : "");
            if (diagnosisHelpLabel != null) diagnosisHelpLabel.text = diagnosisHelpLevel switch
            {
                0 => "Куда смотреть?",
                1 => "Как проверить?",
                2 => "Что сделать?",
                _ => "Вернуться"
            };
        }

        // CanvasScaler may change wrapping after the workbench update, including while resizing Game.
        void FitDiagnosis()
        {
            if (!showDiagnosis || diagnosisText == null || !diagnosisText.isActiveAndEnabled) return;
            float height = Mathf.Max(40f, Mathf.Ceil(diagnosisText.preferredHeight) + 3f);
            diagnosisText.rectTransform.sizeDelta = new Vector2(312f, height);
            if (diagnosisPanel != null) ((RectTransform)diagnosisPanel.transform).sizeDelta = new Vector2(344f, height + 76f);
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
            if (robot.IsMira)
            {
                if (robot.StickerLifted) return level == 1 ? "На плече отошёл уголок."
                    : level == 2 ? "А если разгладить его рукой?" : "Уберите щётку и нажмите на кораблик.";
                if (!robot.ShoulderDirt.IsClean) return level == 1 ? "Мира просила поберечь наклейку на плече."
                    : level == 2 ? "Куда поведёшь щётку, чтобы не задеть край?"
                    : "Сметайте пыль от центра наклейки к краям.";
                if (robot.TestResult == RobotTestResult.Passed) return "Мира довольна. Можно нести её к окну.";
                if (robot.NextBodyDust is { } body)
                    return level == 1 ? "После смены на складе пыль забилась в швы."
                        : level == 2 ? "Осмотри края панелей и места у винтов."
                        : $"Возьмите щётку. Осталась пыль на участке «{body.DisplayName}».";
                if (robot.ShelfDirt && !robot.ShelfDirt.IsClean)
                    return level == 1 ? "Мира говорила, что песок попал под крышку."
                        : level == 2 ? "Где осядет песок, если робота трясёт на ходу?"
                        : robot.Cover.IsInstalled ? "Выкрутите четыре винта и снимите крышку. Посмотрите под блоками."
                        : "Проведите щёткой вдоль нижней полки под блоками. Сами блоки снимать не нужно.";
                if (!robot.FilterDirt.IsClean)
                {
                    if (level == 1) return "Мира говорила, что песок попал под крышку.";
                    if (level == 2) return "Посмотри, где воздух проходит сквозь панель.";
                    return robot.Cover.IsInstalled ? "Выкрутите четыре винта и снимите крышку. На обороте есть фильтр."
                        : "Очистите щёткой складки фильтра на обороте снятой крышки.";
                }
                if (robot.CheckCleaning(out _)) return level == 1 ? "Чисто. Как там её кораблик?"
                    : level == 2 ? "Проверим, как держится наклейка на собранном плече?"
                    : "Соберите корпус и рукой нажмите на кораблик или треугольник.";
            }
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
                if (robot.IsOnDriveStand) return level == 1 ? "На стенде виден вал привода."
                    : level == 2 ? "Стенд питает привод отдельно от платы. Вал вращается без рывков?"
                    : "Щёлкните по стенду. Сравните вращение обоих приводов.";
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
                if (toolsPanel) toolsPanel.SetActive(false);
                if (context != null) context.Hide();
                WorkshopAudio.Play(WorkshopSound.UiClick, .12f);
            }
            CurrentGoal = session.RoomGoal;
            checklist.Read(session, CurrentGoal);
            return true;
        }

        internal void ShowAcceptedOrder(string name)
        {
            if (checklist != null && isActiveAndEnabled) checklist.ShowAcceptedOrder(name);
        }

        internal void ShowRoom(InteractionController interaction, string message, bool dialogue = false)
        {
            if (context != null && dialogue) context.PresentSpeech(message);
            else if (context != null) context.Present(message);
            else if (hint != null) hint.text = message;
            if (checklist == null) return;
            checklist.FadeAcceptedOrder();
            var session = interaction.Session;
            if (session == null || !session.IsProgressReady || session.Window == null || dialogue
                || session.Arrival?.BlocksInput == true || interaction.ReadingCard || session.IsBorisWalking)
            {
                checklist.HideGuide();
                if (hintHighlight != null) hintHighlight.Hide();
                return;
            }
            if (Keyboard.current?.f1Key.wasPressedThisFrame == true) showHelp = !showHelp;
            bool hints = ShowControlHints || showHelp;
            var window = session.Window;
            string task = "";
            string keys = hints && session.TabletConnected ? "Tab  Журнал" : "";
            string title = session.ActiveOrder?.ClientName ?? (session.IsIntroductionPending ? "Мастерская" : $"Сдано заказов   {session.CompletedOrders}");
            float progress = 0;
            string[] items = null;
            int maskDone = 0;
            if (session.Epilogue != null)
            {
                title = "Первая смена";
                task = session.RoomGoal;
                if (session.Epilogue.Carrying) keys = "";
            }
            else if (session.ParcelPending) task = window.ParcelStatus;
            else if (window.IsBusy) task = session.RoomGoal;
            else if (session.VisitorRobot != null)
                task = window.CardAvailable ? "Откройте карточку у окна" : "Поговорите с клиентом у окна";
            else if (session.ActiveOrder != null)
            {
                bool bobOnTable = session.OnWorkbench && session.BobState != null;
                bool ready = session.IsRepairComplete && !(bobOnTable && session.BobState.table.raised);
                bool sending = ready && session.Transport.IsAtDelivery;
                progress = ready ? .75f : session.OnWorkbench ? .5f : .25f;
                title += ready ? "    /    Выдача" : session.OnWorkbench ? "    /    Ремонт" : "    /    Приём";
                task = sending ? "Нажмите кнопку отправки у окна" : ready ? "Отнесите робота на ленту"
                    : bobOnTable ? session.RoomGoal
                    : session.OnWorkbench ? "Начните работу за верстаком" : "Поставьте робота на коврик верстака";
                if (hints && !session.Transport.IsCarrying)
                    keys = sending || session.OnWorkbench && !ready ? "ЛКМ  Взаимодействовать"
                        : SettingsMenu.ToggleHoldEnabled ? "ЛКМ  Поднять робота" : "Держите ЛКМ для переноса";
            }
            else if (session.IsIntroductionPending && session.Arrival != null)
            {
                var arrival = session.Arrival;
                var state = arrival.Progress;
                if (!state.caseCarried && !state.casePlaced)
                {
                    int packed = (state.photoTaken ? 1 : 0) + (state.leaseTaken ? 1 : 0) + (state.keyTaken ? 1 : 0);
                    title = "Чемодан";
                    items = luggage;
                    maskDone = (state.photoTaken ? 1 : 0) | (state.leaseTaken ? 2 : 0) | (state.keyTaken ? 4 : 0);
                    progress = packed / 3f;
                    task = !state.photoTaken ? "Осмотрите фото на чемодане" : !state.leaseTaken ? "Прочитайте договор"
                        : !state.keyTaken ? "Заберите ключ" : "Возьмите чемодан";
                }
                else if (arrival.Goal.Length > 0)
                    task = !state.unlocked ? "Откройте дверь C-07" : !session.Opening.HasStartedShift ? "Включите свет в мастерской"
                        : state.caseCarried ? "Поставьте чемодан на тележку слева от входа" : !state.tabletTaken ? "Достаньте планшет из чемодана"
                        : !state.connected ? "Подключите планшет к сети C-07" : !state.messageSeen ? "Откройте письмо Миры"
                        : "Вызовите Бориса кнопкой у окна";
                if (hints) keys = state.tabletTaken && !state.messageSeen ? "Tab  Планшет" : "ЛКМ  Взаимодействовать";
            }
            else if (window.CanCallVisitor) task = session.EquipmentOfferPending
                ? "Проверьте предложение на терминале" : "Вызовите клиента у окна";
            if (hintHighlight != null)
            {
                Transform target = null;
                if (showHelp && !window.IsBusy && !session.ParcelPending)
                {
                    if (session.Epilogue != null) target = session.Epilogue.GuideTarget;
                    else if (session.ActiveOrder != null)
                        target = session.IsRepairComplete ? session.Transport.IsAtDelivery ? window.SendButton.transform
                            : session.Transport.DeliveryZone.transform : session.BenchTarget;
                    else if (window.CardAvailable) target = window.SendButton.transform;
                    else if (session.IsIntroductionPending && session.Arrival != null) target = session.Arrival.GuideTarget;
                    if (target == null && window.CanCallVisitor && !session.EquipmentOfferPending) target = window.SendButton.transform;
                }
                if (target != null) hintHighlight.Show(target, interaction.View, 6);
                else hintHighlight.Hide();
            }
            if (hints && !session.Transport.IsCarrying && !window.IsBusy && !session.ParcelPending)
                keys += showHelp ? "    F1  Скрыть" : "    F1  Помощь";
            if (task.Length == 0) checklist.HideGuide();
            else checklist.Guide(title,task,progress,keys,items,maskDone);
        }

        static string SolderHint(SolderingTool tool, SolderJoint joint)
        {
            if (!tool.IsActive) return SettingsMenu.ToggleHoldEnabled
                ? "ЛКМ · Начать пайку, ещё раз — остановить" : "Зажмите ЛКМ и ведите по шву";
            if (tool.IsApproaching) return "Подносим паяльник к шву";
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
                if (input.SeatingPart) return "";
                var part = input.HeldPart;
                if (part == robot.Cover && part.IsInstalled)
                    return robot.LastCoverScrew() ? "Край удерживает винт" : "Крышка в пазах";
                if (part == robot.Cover && input.DropAnchor == null && robot.CanPlace(part, true, out _))
                    return input.PlacementContact.HasValue ? "Край упирается" : "Латунные полозья · вход в пазы";
                if (input.DropAnchor != null && input.DriveStand != null && input.DropAnchor == input.DriveStand.Socket)
                    return !ShowControlHints ? "Стенд привода" : SettingsMenu.ToggleHoldEnabled
                        ? "ЛКМ · Поставить на стенд" : "Отпустите ЛКМ · поставить на стенд";
                if (!robot.CanPlace(part, true, out string reason)) return reason;
                if (input.DropAnchor != null) return ShowControlHints && SettingsMenu.ToggleHoldEnabled
                    ? "ЛКМ · Установить в гнездо" : "Гнездо совпадает";
                return !ShowControlHints ? "" : SettingsMenu.ToggleHoldEnabled
                    ? "Выберите отмеченное гнездо" : "Перетащите деталь в отмеченное гнездо";
            }
            if (input.HeldLimb != null)
            {
                target = input.HeldLimb.Seam;
                if (input.HeldLimb.Landing) return "";
                if (input.HeldLimb.Blocked && input.PointedMount == input.HeldLimb) return "Опора занята";
                if (input.LimbFits) return SettingsMenu.ToggleHoldEnabled ? "ЛКМ · Установить" : "Отпустите ЛКМ · установить";
                return input.PointedMount != null ? "Другая опора" : input.HeldLimb.Label + " · совместите метки";
            }
            if (robot.CanAttachLimb)
            {
                if (input.PointedBoris) { target = robot.TalkAnchor; return "ЛКМ · Повторить реплику"; }
                var mount = input.PointedMount;
                if (mount == null) return "";
                target = mount.Seated ? mount.Seam : mount.Part;
                if (mount.Welded) return mount.Label + " · шов готов";
                if (!mount.Seated && !ShowControlHints) return mount.Label;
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
                if (screw.IsRemoved) return robot.CanInsertScrew(screw, out _) ? "ЛКМ · Вставить винт" : "Гнездо винта";
                if (!robot.CanTurn(screw, out _)) return "Винт";
                return screw.IsTight ? "Винт затянут · ЛКМ — выкрутить"
                    : screw.IsTightening ? "Затяните винт до упора" : "Выкрутите винт до конца";
            }
            if (input.PointedConnector != null)
            {
                target = input.PointedConnector.transform;
                if (!robot.CanToggleConnection(input.PointedConnector, out _)) return "Разъём";
                return robot.Connector.IsConnected ? "ЛКМ · Отключить разъём" : "ЛКМ · Подключить разъём";
            }
            if (input.PointedPart is RepairPart drive && drive.Kind == RepairPartKind.Drive && !drive.IsInstalled)
            {
                target = drive.transform;
                return drive.DriveIdentity;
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
            LightDust(null);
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

        void OnEnable() => Canvas.preWillRenderCanvases += FitDiagnosis;

        void OnDisable()
        {
            LightDust(null);
            Canvas.preWillRenderCanvases -= FitDiagnosis;
            Hide();
            if (context != null) context.Hide();
        }

        void OnDestroy()
        {
            GameplaySettings.ScaleChanged -= ApplyScale;
            if (diagnosisHelpButton != null) diagnosisHelpButton.onClick.RemoveListener(RevealDiagnosisHelp);
            if (closeDiagnosisButton != null) closeDiagnosisButton.onClick.RemoveListener(CloseDiagnosisPanel);
        }
    }
}
