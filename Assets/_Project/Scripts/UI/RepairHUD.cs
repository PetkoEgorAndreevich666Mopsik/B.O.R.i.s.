using UnityEngine;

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
        UnityEngine.UI.Text diagnosisHelpLabel;
        int diagnosisHelpLevel;
        bool showDiagnosis;
        bool introducedCamera, taughtScrew;
        float cameraHintUntil;
        Transform suggestedTarget;
        float progressAt, previousCleaning;
        public bool IsHelpOpen => showHelp;

        void Awake()
        {
            if (diagnosisButton != null) diagnosisButton.onClick.AddListener(ToggleDiagnosis);
            if (diagnosisHelpButton != null) diagnosisHelpButton.onClick.AddListener(RevealDiagnosisHelp);
            if (diagnosisHelpButton != null) diagnosisHelpLabel = diagnosisHelpButton.GetComponentInChildren<UnityEngine.UI.Text>();
            if (closeDiagnosisButton != null) closeDiagnosisButton.onClick.AddListener(CloseDiagnosisPanel);
            if (toolsPanel != null) toolsGroup = toolsPanel.GetComponent<CanvasGroup>();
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
                showHelp = showDiagnosis = false;
                suggestedTarget = null;
                progressAt = Time.unscaledTime;
                cameraHintUntil = Time.unscaledTime + 6f;
                if (cleaningProgress != null) cleaningProgress.fillAmount = CleaningAmount(robot);
            }

            if (controls != null) controls.gameObject.SetActive(false);
            bool speaking = robot != null && robot.IsIntroduction && !string.IsNullOrEmpty(robot.BorisSubtitle);
            if (toolsPanel != null) toolsPanel.SetActive(!speaking);
            if (UnityEngine.InputSystem.Keyboard.current?.f1Key.wasPressedThisFrame == true)
            { showHelp = !showHelp; showDiagnosis = false; WorkshopAudio.Play(WorkshopSound.Hint, .12f); }
            if (UnityEngine.InputSystem.Keyboard.current?.hKey.wasPressedThisFrame == true) ToggleDiagnosis();
            if (helpPanel != null) helpPanel.SetActive(false);
            if (diagnosisButton != null) diagnosisButton.gameObject.SetActive(false);
            if (collapseButton != null) collapseButton.gameObject.SetActive(false);
            OrderDefinition order = interaction.ActiveOrder;
            if (diagnosisPanel != null) diagnosisPanel.SetActive(showDiagnosis);
            if (diagnosisText != null && showDiagnosis)
            {
                diagnosisText.text = (robot != null ? robot.Findings : "Нет робота")
                    + (diagnosisHelpLevel > 0 && robot != null ? "\n\n" + robot.DiagnosisHelp(diagnosisHelpLevel) : "");
                float height = Mathf.Max(40f, diagnosisText.preferredHeight);
                diagnosisText.rectTransform.sizeDelta = new Vector2(312f, height);
                if (diagnosisPanel != null) ((RectTransform)diagnosisPanel.transform).sizeDelta = new Vector2(344f, height + 76f);
            }
            if (diagnosisHelpButton != null)
            {
                diagnosisHelpButton.interactable = diagnosisHelpLevel < 3;
                if (diagnosisHelpLabel != null) diagnosisHelpLabel.text = "Подсказка";
            }
            bool cleaning = order != null && order.RequiresCleaning;
            bool clean = !cleaning || robot != null && robot.CheckCleaning(out _);
            bool introduction = interaction.Session != null && interaction.Session.IsIntroductionPending && robot != null;
            if (introduction && !introducedCamera)
            {
                introducedCamera = true;
                cameraHintUntil = Time.unscaledTime + 7f;
            }
            bool ready = robot != null && robot.TestResult == RobotTestResult.Passed && clean;
            if (toolsGroup != null) toolsGroup.alpha = robot != null && (robot.IsTesting || robot.IsOnDriveStand) ? .4f : 1f;

            if (symptom != null) symptom.gameObject.SetActive(false);
            if (questPanel != null) questPanel.SetActive(checklist == null && cleaning && !introduction);
            if (robot != null && robot.TestResult == RobotTestResult.Faulty && previousTest != RobotTestResult.Faulty)
                noticeUntil = Time.unscaledTime + 2.8f;
            previousTest = robot != null ? robot.TestResult : RobotTestResult.NotTested;
            if (repairNotice != null)
            {
                repairNotice.gameObject.SetActive(robot != null && (checklist == null && robot.IsTesting
                    || Time.unscaledTime < noticeUntil && robot.TestResult == RobotTestResult.Faulty));
                repairNotice.text = robot != null && robot.IsTesting ? "Проверка…" : "Рука не прошла тест";
                repairNotice.color = ready ? new Color(.65f, .89f, .8f) : Color.white;
            }
            float cleanliness = CleaningAmount(robot);
            Transform nextTarget = NextHintTarget(interaction);
            if (checklist != null) checklist.Present(interaction, nextTarget, speaking);
            bool manipulating = interaction.HeldPart != null || interaction.HeldLimb != null
                || interaction.Screwdriver != null && interaction.Screwdriver.IsTurning
                || interaction.Soldering != null && interaction.Soldering.IsActive
                || interaction.Welder != null && interaction.Welder.IsActive
                || interaction.Brush != null && interaction.Brush.IsActive
                    && interaction.Brush.Target != null && !interaction.Brush.Target.IsClean;
            if (nextTarget != suggestedTarget || Mathf.Abs(cleanliness - previousCleaning) > .001f
                || interaction.IsViewMoving || manipulating)
                progressAt = Time.unscaledTime;
            suggestedTarget = nextTarget;
            previousCleaning = cleanliness;
            bool guide = !speaking && !showDiagnosis && !interaction.IsViewMoving
                && (showHelp || !manipulating && Time.unscaledTime - progressAt >= 4f);
            if (hintHighlight != null)
            {
                if (interaction.HeldLimb != null) hintHighlight.Show(interaction.HeldLimb.Seam, interaction.View, 8f);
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
                bool working = robot != null && robot.IsTesting || interaction.HeldPart != null
                    || interaction.HeldLimb != null || interaction.Welder != null && interaction.Welder.IsActive
                    || interaction.Screwdriver != null && interaction.Screwdriver.IsTurning
                    || interaction.Brush != null && interaction.Brush.IsActive
                    || interaction.Soldering != null && interaction.Soldering.IsActive;
                if (feedback && !working && (interaction.Feedback.StartsWith("Сначала") || interaction.Feedback.Contains("недоступ")
                    || interaction.Feedback.StartsWith("Освободите"))) contextText = interaction.Feedback;
                if (!working && interaction.PointedTestButton && robot != null)
                    contextText = !robot.CanRunTest(out string testReason) ? testReason
                        : introduction && robot.TestResult == RobotTestResult.Passed ? "ЛКМ · Проверка хода" : "ЛКМ · Проверить руку";
                if (!working && interaction.PointedStand != null) contextText = interaction.PointedStand.Status;
                Transform cleaningTarget = null;
                if (!introduction && !working && contextText.Length == 0)
                {
                    Transform pointed = interaction.PointedScrew != null ? interaction.PointedScrew.transform
                        : interaction.PointedConnector != null ? interaction.PointedConnector.transform
                        : interaction.PointedPart != null && interaction.PointedPart.IsReleased ? interaction.PointedPart.transform : null;
                    contextText = RepairHintTarget.Describe(robot, pointed, interaction.BrushSelected);
                    if (contextText.Length > 0) cleaningTarget = pointed;
                }
                if (introduction)
                {
                    if (interaction.Screwdriver != null && interaction.Screwdriver.Target != null) taughtScrew = true;
                    DirtPatch patch = interaction.Brush?.Target ?? interaction.PointedDirt;
                    if (patch != null && (interaction.BrushSelected || !working && !patch.IsClean))
                    {
                        cleaningTarget = patch.transform;
                        contextText = !robot.CanClean(patch, out string reason) ? reason
                            : patch.IsClean ? $"{patch.DisplayName} · чисто"
                            : interaction.Brush != null && interaction.Brush.IsActive ? $"{patch.DisplayName} · осталась пыль"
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
                    if (!working && contextText.Length == 0 && !clean)
                    {
                        bool exteriorClean = !System.Array.Exists(robot.DirtPatches, p => !p.RequiresOpenCover && !p.IsClean);
                        contextText = exteriorClean ? robot.Cover.IsInstalled
                            ? interaction.BrushSelected
                                ? "Снаружи чисто. Осталась пыль под крышкой. 1 — убрать щётку."
                                : "Осталась пыль под крышкой. Выкрутите винты."
                            : "Снаружи чисто. Уберите пыль под крышкой."
                            : interaction.BrushSelected ? "Проверьте пыль на крышке и левой боковине" : "1 · Взять щётку и очистить корпус";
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
                if (joint != null && !joint.IsRepaired && !interaction.BrushSelected && interaction.SolderingAvailable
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
                        contextText = interaction.BrushSelected ? "Под крышкой ещё пыль · 1: убрать щётку"
                            : "Под крышкой ещё пыль · выкрутите винты";
                    cleaningTarget = nextTarget;
                }
                if (context != null)
                {
                    if (checklist != null && !working && !feedback && !speaking) contextText = "";
                    if (speaking) context.Present(robot.BorisSubtitle, interaction.View, immediate: true);
                    else if (interaction.IsViewMoving || showDiagnosis) context.Hide();
                    else context.Present(contextText, interaction.View, solderTarget ?? cleaningTarget,
                        solderProgress >= 0f ? solderProgress
                            : interaction.BrushSelected && interaction.Brush.IsActive && interaction.Brush.Target != null
                                ? interaction.Brush.Target.Cleanliness : -1f,
                        working || feedback, gap: welding ? 190f : 110f);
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
                cameraHints.gameObject.SetActive(robot != null && Time.unscaledTime < cameraHintUntil);
                cameraHints.text = interaction.HeldPart != null
                    ? "ПКМ — вращать деталь · Колесо — зум · R — сброс"
                    : "ПКМ — вращать объект · Колесо — зум · R — сброс";
            }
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
                return input.DropAnchor == null ? "Перетащите деталь в отмеченное гнездо"
                    : "Отпустите ЛКМ · установить";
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
                var mount = input.PointedMount ?? robot.NextMount;
                if (mount == null) { target = NextHintTarget(input); return robot.AssemblyPrompt; }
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
                return input.PointedBoris && !robot.HasSpoken ? "ЛКМ · Поговорить" : robot.IntroductionHint;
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
                if (drive.Faulty) return "Старый привод · неисправен";
                return robot.CanPlace(drive, true, out string reason) ? "Запасной привод · перетащите в гнездо" : reason;
            }
            target = NextHintTarget(input);
            return robot.IntroductionHint;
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
        void ToggleDiagnosis() { showDiagnosis = !showDiagnosis; showHelp = false; }
        void RevealDiagnosisHelp() => diagnosisHelpLevel = Mathf.Min(3, diagnosisHelpLevel + 1);
        void CloseDiagnosisPanel() => showDiagnosis = false;
        public bool CloseOverlay()
        {
            if (!showDiagnosis && !showHelp) return false;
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
            if (repairNotice != null) repairNotice.gameObject.SetActive(false);
            if (questPanel != null) questPanel.SetActive(false);
            if (checklist != null) checklist.gameObject.SetActive(false);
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
