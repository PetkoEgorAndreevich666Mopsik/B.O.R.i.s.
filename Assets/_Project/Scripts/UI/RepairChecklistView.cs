using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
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
        static readonly Color Ink = new(.045f, .06f, .045f);
        static readonly Color Muted = new(.12f, .14f, .12f);
        static readonly Color Complete = new(.08f, .18f, .1f);
        RobotRepair robot;
        RepairPart[] parts;
        BorisMount[] mounts;
        float displayedCleaning;
        int row;
        bool markedCurrent;

        public void Present(InteractionController input, Transform target, bool speaking)
        {
            var current = input.Robot;
            gameObject.SetActive(current != null && !speaking);
            if (current == null || speaking) return;
            if (robot != current)
            {
                robot = current;
                parts = robot.GetComponentsInChildren<RepairPart>(true);
                mounts = robot.GetComponentsInChildren<BorisMount>(true);
                displayedCleaning = RepairHUD.CleaningAmount(robot);
            }
            var order = input.ActiveOrder;
            heading.text = robot.IsIntroduction ? "Борис" : order != null ? "Заказ · " + order.ClientName : "Ремонт";
            bool needsCleaning = order == null || order.RequiresCleaning;
            bool clean = robot.CheckCleaning(out _);
            bool showCleaning = needsCleaning && !(robot.IsIntroduction && robot.HasSpoken);
            cleaning.gameObject.SetActive(showCleaning);
            if (showCleaning)
            {
                float amount = RepairHUD.CleaningAmount(robot);
                displayedCleaning = Mathf.MoveTowards(displayedCleaning, amount, Time.unscaledDeltaTime * 1.2f);
                fill.anchorMax = new Vector2(displayedCleaning, 1f);
                percentage.text = Mathf.RoundToInt(amount * 100f) + "%";
                percentage.color = robot.CheckCleaning(out _) ? Complete : Ink;
                DirtPatch remaining = System.Array.Find(robot.DirtPatches, p => p != null && !p.IsClean);
                surface.text = remaining == null ? "Все поверхности чистые"
                    : remaining.RequiresOpenCover && robot.Cover.IsInstalled ? "Под крышкой ещё пыль" : remaining.DisplayName;
            }
            row = 0;
            markedCurrent = showCleaning && !clean;
            float top = showCleaning ? 122f : 54f;
            if (robot.IsIntroduction && robot.HasSpoken)
            {
                foreach (var mount in mounts)
                    Task(mount.Label + (mount.Seated && !mount.Welded ? $" · {Mathf.RoundToInt(mount.Progress * 100f)}%" : ""), mount.Welded, top);
                Task("Проверить ход", robot.Leaving, top);
            }
            else
            {
                bool diagnosis = order != null && order.IndependentDiagnosis;
                if (diagnosis)
                {
                    Task("Найти неисправность", robot.DriveFaultFound || robot.JointFaultFound, top);
                    Task("Устранить неисправность", robot.IsFunctional, top);
                }
                else
                {
                    if (robot.IsIntroduction || System.Array.Exists(parts, p => p.Kind == RepairPartKind.Drive && p.WasInitiallyInstalled && p.Faulty))
                        Task("Заменить привод", robot.InstalledDrive != null && !robot.InstalledDrive.Faulty
                            && RobotRepair.FullyTightened(robot.InstalledDrive), top);
                    if (robot.SolderJoint != null && (robot.IsIntroduction || order != null && order.RequiresSolderingStation || !robot.SolderJoint.IsRepaired))
                        Task("Восстановить контакт", robot.SolderJoint.IsRepaired, top);
                }
                Task("Собрать корпус", robot.IsFunctional && robot.Cover.IsInstalled && RobotRepair.FullyTightened(robot.Cover)
                    && robot.Connector.IsConnected && (!needsCleaning || clean), top);
                Task("Проверить руку", robot.TestResult == RobotTestResult.Passed, top);
            }
            for (int i = row; i < tasks.Length; i++) tasks[i].gameObject.SetActive(false);
            footer.anchoredPosition = new Vector2(16f, -(top + row * 24f + 6f));
            ((RectTransform)transform).sizeDelta = new Vector2(260f, top + row * 24f + 74f);
            nextStep.text = NextStep(input, target);
        }

        void Task(string label, bool done, float top)
        {
            if (row >= tasks.Length) return;
            var text = tasks[row];
            bool active = !done && !markedCurrent;
            text.gameObject.SetActive(true);
            text.rectTransform.anchoredPosition = new Vector2(16f, -(top + row * 24f));
            text.text = (done ? "✓  " : (row + 1) + ".  ") + label;
            text.color = done ? Complete : active ? Ink : Muted;
            text.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
            markedCurrent |= active;
            row++;
        }

        string NextStep(InteractionController input, Transform target)
        {
            if (robot.IsTesting) return "Дождаться результата проверки";
            if (robot.Leaving) return "Освободить проход к стойке";
            if (robot.IsOnDriveStand) return "Проверить привод на стенде";
            if (robot.IsIntroduction && robot.HasSpoken)
            {
                var mount = robot.NextMount;
                return mount == null ? "Нажать треугольник на пульте" : mount.Seated
                    ? "Провести горелкой по шву" : "Установить деталь из лотка слева";
            }
            if (robot.CanTalk) return "Поговорить с Борисом · ЛКМ по голове";
            if (target != null)
            {
                if (target.TryGetComponent<DirtPatch>(out _)) return input.BrushSelected
                    ? SettingsMenu.ToggleHoldEnabled ? "Нажать ЛКМ и вести щёткой по пыли" : "Удерживать ЛКМ и вести щёткой по пыли"
                    : "Взять щётку · клавиша 1";
                if (target.TryGetComponent<ScrewFastener>(out var screw))
                {
                    if (input.BrushSelected) return "Убрать щётку · клавиша 1";
                    bool cover = System.Array.IndexOf(robot.Cover.Screws, screw) >= 0;
                    bool assembling = robot.IsFunctional && robot.Connector.IsConnected
                        && (input.ActiveOrder != null && !input.ActiveOrder.RequiresCleaning || robot.CheckCleaning(out _));
                    string action = cover ? assembling ? "Закрепить крышку" : "Выкрутить винты крышки"
                        : robot.InstalledDrive != null && robot.InstalledDrive.Faulty ? "Выкрутить винты привода" : "Закрепить привод";
                    return action + (SettingsMenu.ToggleHoldEnabled ? "\nНажать ЛКМ на винте" : "\nУдерживать ЛКМ на винте");
                }
                if (target == robot.Cover.transform && robot.Cover.IsInstalled) return "Снять крышку · ЛКМ";
                if (target.TryGetComponent<RepairConnector>(out var connector))
                    return connector.IsConnected ? "Отключить жёлтый разъём · ЛКМ" : "Подключить жёлтый разъём · ЛКМ";
                if (target.TryGetComponent<SolderJoint>(out _)) return "Провести паяльником по разрыву";
                if (target.TryGetComponent<RepairPart>(out var part))
                    return part.IsInstalled ? robot.CanMove(part, out _) ? "Снять старый привод · ЛКМ" : "Осмотреть привод · ЛКМ"
                        : part.Faulty ? "Положить старый привод в лоток" : "Перетащить деталь в гнездо";
            }
            if (input.HeldPart != null) return "Перетащить деталь в отмеченное гнездо";
            if (robot.TestResult == RobotTestResult.Passed) return "Отнести робота к окну выдачи";
            return "Проверить руку · треугольник на пульте";
        }
    }
}
