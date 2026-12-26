using UnityEngine;
using Part = BORis.BobBenchState.Part;
using GearKind = BORis.BobBenchState.GearKind;

namespace BORis
{
    public sealed partial class BobBench
    {
        internal RepairHUD GuideHud;
        bool guiding;
        GUIStyle label;

        static string NameOf(Part part) => part switch
        {
            Part.Vest => "Жилет", Part.Skirt => "Нижняя крышка", Part.Belt => "Ремень",
            Part.Low => "Малый шкив", Part.Tension => "Прижимной ролик", Part.Plug => "Вилка",
            Part.Drive => "Привод ПР-2", Part.DriveLid => "Крышка редуктора", Part.Gear => "Шестерня",
            Part.DriveA or Part.DriveB => "Винт привода",
            Part.StudTop or Part.StudLow => "Пуговица жилета",
            Part.StudR or Part.StudL => "Винт крышки",
            _ => ""
        };

        string Hint(bool keys)
        {
            if (HidePointer) return "";
            if (buyingGear && !Demo && !State.GearUsed)
                return $"Первая установка · −{WorkshopSession.BobGearPrice} из выплаты\nПосле снятия деньги не возвращаются";
            if (!string.IsNullOrEmpty(contextHint)) return contextHint;
            if (hover == Part.None || carry.Active) return "";
            string name = NameOf(hover);
            bool off = State.Off(hover);
            if (rig.Fasteners.ContainsKey(hover))
            {
                if (off) name = hover is Part.StudTop or Part.StudLow ? "Гнездо пуговицы" : "Гнездо винта";
                if (keys && State.Blocked(hover) == null)
                    name += SettingsMenu.ToggleHoldEnabled ? "  ·  ЛКМ" : "  ·  держите ЛКМ";
                return name;
            }
            if (hover == Part.Gear)
                return wheel == State.Installed ? name : wheel == GearKind.New ? "Запасная шестерня" : "Родная шестерня";
            if (hover == Part.Tension) return off ? "Прижать ролик" : "Отвести ролик";
            if (hover == Part.Plug) return off ? "Подключить вилку" : "Отсоединить вилку";
            if (hover == Part.Vest) return CanPoint ? "Взять жилет" : State.Blocked(hover);
            return name;
        }

        // Detailed steps belong to voluntary help. The ordinary checklist only
        // changes with observed symptoms and verified progress.
        string HelpStep()
        {
            if (State.Finished || !service && State.SawFault && !State.Fixed)
            {
                if (Table.cup || Table.meal) return "Верните посуду на полку";
                if (Table.tray) return "Положите поднос в гнездо справа";
                if (!service) return "Опустите опору рычагом";
                return "Отнесите Боба к окну выдачи";
            }
            if (!service)
            {
                if (!Table.tray) return "Перенесите поднос на ладонь Боба";
                return Table.meal ? "Нажмите треугольник на пульте" : "Поставьте обед на поднос";
            }
            if (State.Complete && (State.Fixed || !State.SawFault)) return "Поднимите опору рычагом справа";
            if (stand && State.Fixed && !OpenLid) return "Вернитесь к верстаку и возьмите ПР-2";
            if (OpenLid)
            {
                if (State.Fixed) return "Закройте редуктор";
                if (State.Off(Part.Gear))
                    return StockGearReady ? "Сравните шестерни и поставьте одну на ось" : session.BobSupplyHint;
                return "Поверните передачу рукой. Где она заедает?";
            }
            if (State.Off(Part.Drive) && !State.Fixed)
            {
                if (!OnPad) return "Закрепите привод на стенде слева";
                if (!State.TestedDrive) return "Нажмите треугольник для проверки привода";
                return StockDriveReady ? "Осмотрите редуктор или замените ПР-2" : "Осмотрите редуктор. Запчасти есть в терминале";
            }
            for (Part part = Part.StudTop; part <= Part.Drive; part++)
            {
                bool loose = State.Off(part) || State.Fixed && State.threads[(int)part] != 0;
                if (loose != State.Fixed || State.Blocked(part) != null) continue;
                bool screw = rig.Fasteners.ContainsKey(part);
                string action = State.Fixed ? screw ? "затянуть" : "вернуть" : screw ? "выкрутить" : "снять";
                return NameOf(part) + "  ·  " + action;
            }
            return "";
        }

        string hint;

        void LateUpdate()
        {
            hint = "";
            if (rig == null) return;
            if (journal || Time.timeScale == 0 || GuideHud && GuideHud.IsJournalOpen)
            {
                if (GuideHud) GuideHud.HideBobGuide();
                return;
            }

            bool hints = RepairHUD.ShowControlHints;
            string notice = Time.time < noteUntil && (!carry.Active || note?.StartsWith("«") == true) ? note : "";
            if (session && session.CheckpointWarning.Length > 0) notice = session.CheckpointWarning;
            string task = (guiding || State.Finished) && !Busy ? HelpStep()
                : Table.tray && !Busy && !State.SawFault ? "Проба · треугольник на пульте" : "";
            if (!Demo && !guiding && !Busy && !carry.Active && State.Off(Part.Gear) && !StockGearReady)
                task = session.BobSupplyHint;
            if (GuideHud)
            {
                string keys = hints ? (guiding ? "F1  Скрыть" : "F1  Помощь")
                    + (session && session.TabletConnected ? "    Tab  Журнал" : "") : "";
                bool speech = !string.IsNullOrEmpty(notice) && notice[0] == '«';
                if (!speech && !string.IsNullOrEmpty(notice) && (!guiding || session.CustomerCheckpointPending))
                    task = notice;
                GuideHud.ShowBobGuide(State, task, keys, speech ? notice : "");
            }
            hint = Hint(hints);
            if (!GuideHud && hint.Length == 0) hint = string.IsNullOrEmpty(notice) ? task : notice;
        }

        void OnGUI()
        {
            if (rig == null || Event.current.type != EventType.Repaint || string.IsNullOrEmpty(hint)) return;

            // One read-only label, sized to the text. Do not claim a screen
            // region for input, even when the pointer is over the old controls.
            label ??= new GUIStyle(GUI.skin.label)
            {
                normal = { textColor = Color.white }, padding = new RectOffset(),
                alignment = TextAnchor.MiddleCenter, fontSize = 16, wordWrap = true
            };
            var matrix = GUI.matrix;
            var color = GUI.color;
            float scale = GameplaySettings.BenchScale(1080, 710);
            float w = Screen.width / scale, h = Screen.height / scale;
            var text = new GUIContent(hint);
            float width = Mathf.Min(384, Mathf.Ceil(label.CalcSize(text).x) + 28);
            float height = Mathf.Ceil(label.CalcHeight(text, width - 24)) + 16;
            float x = pointer.x / scale, y = h - pointer.y / scale;
            float edge = GuideHud && y < 300 ? w - 290 : w;
            x += x + 20 + width < edge - 8 ? 20 : -width - 20;
            y += y > height + 24 ? -height - 16 : 22;
            Rect box = new(Mathf.Clamp(x, 8, edge-width-8), Mathf.Clamp(y, 8, h-height-8), width, height);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            GUI.color = new Color(.079f,.138f,.139f,.94f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = buyingGear ? new Color(1,.8f,.46f) : new Color(1,.948f,.812f);
            GUI.Label(new Rect(box.x+12, box.y, width-24, height), text, label);
            GUI.matrix = matrix;
            GUI.color = color;
        }
    }
}
