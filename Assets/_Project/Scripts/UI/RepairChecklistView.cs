using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    // The small goal and the open journal report the same step. Never ask the
    // hint target resolver for a diagnosis: it also knows the hidden fault.
    public sealed class RepairChecklistView : MonoBehaviour
    {
        [SerializeField] Text heading;
        [SerializeField] RectTransform cleaning;
        [SerializeField] Text percentage;
        [SerializeField] Text surface;
        [SerializeField] RectTransform fill;
        [SerializeField] Text[] tasks;
        [SerializeField] RectTransform footer;
        [SerializeField] Text nextStep;

        static readonly Color Ink = new(.07f, .16f, .16f);
        static readonly Color Green = new(.06f, .31f, .24f);
        const float PaperWidth = 410, Margin = 20, Width = PaperWidth - 2 * Margin;
        RectTransform paper, canvas;
        CanvasGroup strip;
        Text goal, shortcut, request, observations, factsHeading;
        RobotRepair robot;
        BorisMount[] mounts;
        int row, displayedPercent = -2;
        Vector2 journalViewport;
        float top, changedAt;

        public bool IsOpen => gameObject.activeSelf;

        public static string GoalFor(RobotRepair unit, OrderDefinition order, bool clean, bool recentResult)
        {
            if (unit.IsTesting) return "Идёт проверка руки…";
            if (unit.IsOnDriveStand) return "Проверьте снятый привод на стенде";
            if (unit.HasSpoken)
            {
                var mount = unit.NextMount;
                if (mount == null) return "Проверьте ход Бориса";
                return mount.Seated ? "Завершите шов · " + mount.Label : "Установите деталь · " + mount.Label;
            }
            if (unit.CanTalk) return "Поговорите с Борисом";
            if (recentResult && unit.IsIntroduction && unit.LastProbe != ArmProbe.None)
                return "Проба · " + unit.ProbeReading;
            if (recentResult && unit.TestResult == RobotTestResult.Faulty) return "Рука не прошла проверку";
            if (!clean)
            {
                bool outside = System.Array.Exists(unit.DirtPatches, p => !p.RequiresOpenCover && !p.IsClean);
                return outside ? "Очистите корпус" : "Очистите поверхность под крышкой";
            }
            if (unit.TestResult == RobotTestResult.Passed) return "Верните робота к окну выдачи";
            var drive = unit.InstalledDrive;
            if (drive == null) return "Установите привод в гнездо";
            if (!RobotRepair.FullyTightened(drive))
                return drive.WasInitiallyInstalled && !unit.Connector.IsConnected
                    ? "Осмотрите привод и его крепления" : "Закрепите привод";
            if (!unit.IsIntroduction)
            {
                bool brokenContact = unit.JointFaultFound && unit.SolderJoint != null && !unit.SolderJoint.IsRepaired;
                bool failedDrive = unit.DriveFaultFound && drive.WasInitiallyInstalled;
                bool serviced = order != null && order.RequiresCleaning || !drive.WasInitiallyInstalled
                    || unit.JointFaultFound && !brokenContact;
                if (unit.Cover.IsInstalled)
                {
                    if (brokenContact || failedDrive || !serviced && unit.TestResult == RobotTestResult.Faulty)
                        return "Осмотрите узел под крышкой";
                    return RobotRepair.FullyTightened(unit.Cover) ? "Проверьте движение руки" : "Закрепите крышку";
                }
                if (brokenContact) return "Восстановите найденный контакт";
                if (failedDrive) return "Замените проверенный привод";
                if (!serviced) return "Установите причину сбоя";
                return unit.Connector.IsConnected ? "Соберите корпус" : "Подключите питание";
            }
            if (unit.Cover.IsInstalled)
            {
                if (unit.NeedsOpenInspection) return "Осмотрите узел под крышкой";
                return RobotRepair.FullyTightened(unit.Cover) ? "Проверьте собранную руку" : "Закрепите крышку";
            }
            if (drive.WasInitiallyInstalled)
            {
                if (unit.DriveFaultFound) return "Замените проверенный привод";
                if (unit.LastProbe == ArmProbe.NoPower || !unit.Connector.IsConnected) return "Сравните приводы на стенде";
                return "Проверьте, поступает ли питание";
            }
            if (unit.JointFaultFound && !unit.SolderJoint.IsRepaired) return "Восстановите найденный контакт";
            if (unit.LastProbe == ArmProbe.Silent && !unit.SolderJoint.IsRepaired)
                return "Выясните, почему рука не отвечает";
            if (!unit.Connector.IsConnected) return "Подключите питание";
            if (unit.LastProbe == ArmProbe.Response) return "Рука отвечает · установите крышку";
            return unit.SolderJoint.IsRepaired ? "Повторите пробу руки" : "Питание есть · проверьте руку";
        }

        public void Configure()
        {
            paper = (RectTransform)transform;
            canvas = (RectTransform)paper.parent;
            paper.anchorMin = paper.anchorMax = paper.pivot = new Vector2(0, 1);
            paper.anchoredPosition = new Vector2(20, -20);
            Place(heading.rectTransform, Margin, 15, 235, 28);
            heading.color = Ink;
            Place((RectTransform)transform.Find("HeaderRule"), Margin, 50, Width, 1);
            Place((RectTransform)cleaning.Find("Track"), 0, 26, Width, 5);
            Place(percentage.rectTransform, Width - 60, 0, 60, 24);
            Place(surface.rectTransform, 0, 35, Width, 24);
            surface.fontSize = 15;
            surface.color = Ink;
            Place((RectTransform)footer.Find("Rule"), 0, 0, Width, 1);
            var label = footer.Find("Label").GetComponent<Text>();
            label.text = "ТЕКУЩАЯ ЦЕЛЬ";
            label.color = Green;
            nextStep.fontSize = 17;
            nextStep.color = Ink;
            nextStep.fontStyle = FontStyle.Bold;
            var key = Label(paper, "JournalKey", 13, Green);
            Place(key.rectTransform, 244, 21, 146, 21);
            key.alignment = TextAnchor.UpperRight;
            key.fontStyle = FontStyle.Bold;
            key.text = "TAB    Закрыть";
            request = Label(paper, "JournalRequest", 16, Ink);
            observations = Label(paper, "JournalObservations", 16, Ink);
            factsHeading = Label(paper, "JournalFactsHeading", 13, Green);
            factsHeading.text = "НАБЛЮДЕНИЯ";
            factsHeading.fontStyle = FontStyle.Bold;

            var root = new GameObject("CurrentGoal", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            root.transform.SetParent(canvas, false);
            strip = root.GetComponent<CanvasGroup>();
            strip.blocksRaycasts = strip.interactable = false;
            var background = root.GetComponent<Image>();
            background.raycastTarget = false;
            background.color = new Color(.035f, .09f, .105f, .93f);
            shortcut = Label(background.rectTransform, "JournalShortcut", 13, new Color(.57f, .88f, .8f));
            shortcut.fontStyle = FontStyle.Bold;
            goal = Label(background.rectTransform, "CurrentGoalText", 17, new Color(1f, .96f, .84f));
            goal.fontStyle = FontStyle.Bold;
            Hide();
        }

        static void Place(RectTransform rect, float left, float down, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(left, -down);
            rect.sizeDelta = new Vector2(width, height);
        }

        Text Label(RectTransform parent, string name, int size, Color color)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(parent, false);
            text.font = heading.font;
            text.fontSize = size;
            text.color = color;
            text.raycastTarget = false;
            text.supportRichText = false;
            return text;
        }

        public void Hide()
        {
            gameObject.SetActive(false);
            if (strip != null) strip.gameObject.SetActive(false);
        }

        public void Present(RobotRepair current, OrderDefinition order, string step, bool open, bool clean, float cleanliness)
        {
            // Reading blocks bench gestures. The stand can still finish a measurement.
            if (open && IsOpen && current == robot && !current.IsOnDriveStand
                && nextStep.text == step && journalViewport == canvas.rect.size) return;
            if (robot != current)
            {
                robot = current;
                mounts = robot.GetComponentsInChildren<BorisMount>(true);
                changedAt = Time.unscaledTime;
            }
            gameObject.SetActive(open);
            strip.gameObject.SetActive(!open);
            if (open)
            {
                journalViewport = canvas.rect.size;
                ShowJournal(order, step, cleanliness);
                return;
            }

            float width = Mathf.Min(338, canvas.rect.width * .44f);
            if (goal.text != step || !Mathf.Approximately(goal.rectTransform.rect.width, width - 28))
            {
                goal.text = step;
                Place(shortcut.rectTransform, 14, 9, width - 28, 19);
                Place(goal.rectTransform, 14, 29, width - 28, 80);
                float height = Mathf.Ceil(goal.preferredHeight) + 3;
                goal.rectTransform.sizeDelta = new Vector2(width - 28, height);
                Place((RectTransform)strip.transform, 20, 20, width, 40 + height);
                changedAt = Time.unscaledTime;
            }
            int percent = clean ? -1 : Mathf.RoundToInt(cleanliness * 100);
            if (percent != displayedPercent)
            {
                displayedPercent = percent;
                shortcut.text = clean ? "TAB    Журнал" : $"TAB    Журнал      /      Очистка   {percent}%";
            }
            strip.alpha = Mathf.Lerp(1f, .76f, Mathf.SmoothStep(0, 1, Time.unscaledTime - changedAt - 4f));
        }

        void Paragraph(Text text, string value)
        {
            text.text = value;
            // Leave a small margin for font rounding when the canvas scale changes.
            Place(text.rectTransform, Margin, top, Width - 20, 400);
            float height = Mathf.Ceil(text.preferredHeight) + 3;
            text.rectTransform.sizeDelta = new Vector2(Width, height);
            top += height + 12;
        }

        void ShowJournal(OrderDefinition order, string step, float amount)
        {
            heading.text = robot.IsIntroduction ? "Борис" : order != null ? "Заказ · " + order.ClientName : "Ремонт";
            top = 64;
            string complaint = order != null ? order.Symptom : "";
            if (robot.IsIntroduction)
            {
                int header = complaint.IndexOf("\n\n", System.StringComparison.Ordinal);
                if (header >= 0) complaint = complaint.Substring(header + 2).Replace("\n\n", " ");
            }
            else if (order != null && !string.IsNullOrEmpty(order.PersonalRemark))
                complaint += "\n" + order.PersonalRemark;
            Paragraph(request, complaint);
            Place(factsHeading.rectTransform, Margin, top, Width, 19);
            top += 21;
            Paragraph(observations, robot.Findings);

            bool showCleaning = order != null && order.RequiresCleaning && !robot.HasSpoken;
            cleaning.gameObject.SetActive(showCleaning);
            if (showCleaning)
            {
                Place(cleaning, Margin, top, Width, 58);
                fill.anchorMax = new Vector2(amount, 1f);
                percentage.text = Mathf.RoundToInt(amount * 100f) + "%";
                var remaining = System.Array.Find(robot.DirtPatches, p => p != null && !p.IsClean);
                percentage.color = remaining == null ? Green : Ink;
                surface.text = remaining == null ? "Все поверхности чистые"
                    : remaining.RequiresOpenCover && robot.Cover.IsInstalled ? "Под крышкой ещё пыль" : remaining.DisplayName;
                top += 66;
            }

            row = 0;
            if (robot.IsIntroduction && robot.HasSpoken)
            {
                foreach (var m in mounts)
                    Task(m.Label + (m.Seated && !m.Welded ? $" · {Mathf.RoundToInt(m.Progress * 100f)}%" : ""), m.Welded);
                Task("Проверить ход", robot.Leaving);
            }
            else
            {
                bool passed = robot.TestResult == RobotTestResult.Passed;
                if (order != null && order.IndependentDiagnosis)
                    Task("Найти неисправность", passed || robot.DriveFaultFound || robot.JointFaultFound);
                var drive = robot.InstalledDrive;
                if (drive != null && !drive.WasInitiallyInstalled)
                    Task("Заменить привод", RobotRepair.FullyTightened(drive));
                if (robot.JointFaultFound && robot.SolderJoint != null)
                    Task("Восстановить контакт", robot.SolderJoint.IsRepaired);
                bool reassembled = passed || robot.JointFaultFound || drive != null && !drive.WasInitiallyInstalled;
                if (row < tasks.Length - 1 && (reassembled || !robot.Cover.IsInstalled))
                    Task("Собрать корпус", robot.Cover.IsInstalled && RobotRepair.FullyTightened(robot.Cover)
                        && drive != null && RobotRepair.FullyTightened(drive) && robot.Connector.IsConnected);
                Task("Итоговая проверка руки", passed);
            }
            for (int i = row; i < tasks.Length; i++) tasks[i].gameObject.SetActive(false);
            top += 8;
            nextStep.text = step;
            Place(nextStep.rectTransform, 0, 26, Width, 80);
            float goalHeight = Mathf.Ceil(nextStep.preferredHeight) + 4;
            nextStep.rectTransform.sizeDelta = new Vector2(Width, goalHeight);
            Place(footer, Margin, top, Width, goalHeight + 26);
            paper.sizeDelta = new Vector2(PaperWidth, top + goalHeight + 44);
            paper.localScale = Vector3.one * Mathf.Min(1f, (canvas.rect.height - 40) / paper.sizeDelta.y,
                (canvas.rect.width - 40) / PaperWidth);
        }

        void Task(string label, bool done)
        {
            if (row >= tasks.Length) return;
            var text = tasks[row++];
            text.gameObject.SetActive(true);
            Place(text.rectTransform, Margin, top, Width, 23);
            text.text = (done ? "✓  " : "–  ") + label;
            text.color = done ? Green : Ink;
            text.fontSize = 16;
            text.fontStyle = done ? FontStyle.Normal : FontStyle.Bold;
            top += 25;
        }
    }
}
