using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BORis
{
    // An isolated comparison rig. Entering and leaving never starts a workshop session.
    public sealed class CleanerBench : MonoBehaviour
    {
        enum Grip { None, Brush, Line, Roller }
        public bool IsOpen => station != null && station.activeSelf;
        public bool Powered { get; private set; }
        public bool Loaded { get; private set; }
        public CleanerDrive Left { get; } = new();
        public CleanerDrive Right { get; } = new();

        GameObject station, menu;
        Button entry;
        Text note;
        CleanerBenchView view;
        bool second;
        Grip grip;
        CleanerDrive held;
        Vector2 last, start;
        float pull;
        float messageUntil;
        string message;

        public void Bind(Button newGame)
        {
            entry = newGame;
            menu = entry.GetComponentInParent<Canvas>().gameObject;
            note = CleanerBenchView.Label(entry.transform.parent, "F9    Стенд уборщика", 17, new Vector2(220, 36));
            note.rectTransform.anchorMin = note.rectTransform.anchorMax = new Vector2(1, 0);
            note.rectTransform.anchoredPosition = new Vector2(106, 16);
        }

        void Open()
        {
            if (station == null)
            {
                station = new GameObject("Cleaner test rig");
                view = station.AddComponent<CleanerBenchView>();
                view.Build(Left);
            }
            GetComponent<MainMenu>().enabled = false;
            menu.SetActive(false);
            station.SetActive(true);
            ResetCase(false);
        }

        void Close()
        {
            Cancel();
            Powered = Loaded = false;
            station.SetActive(false);
            menu.SetActive(true);
            GetComponent<MainMenu>().enabled = true;
            WorkshopAudio.Play(WorkshopSound.UiClick, .14f);
        }

        void ResetCase(bool other)
        {
            Cancel();
            if (other) second = !second;
            Powered = Loaded = false;
            hover = "";
            Left.Reset(second ? CleanerDrive.Fault.Slip : CleanerDrive.Fault.Snag);
            Right.Reset(CleanerDrive.Fault.None);
            messageUntil = 0;
            view.ResetPose(second);
            WorkshopAudio.Play(WorkshopSound.PartInstall, .26f);
        }

        void Cancel()
        {
            held = null;
            grip = Grip.None;
            pull = 0;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) Cancel();
        }

        void Explain(string text)
        {
            message = text;
            messageUntil = Time.unscaledTime + 1.65f;
            WorkshopAudio.Play(WorkshopSound.Hint, .12f);
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (!IsOpen)
            {
                if (note != null) note.enabled = RepairHUD.ShowControlHints;
                if (entry != null && entry.isActiveAndEnabled && entry.IsInteractable() && keys?.f9Key.wasPressedThisFrame == true)
                    Open();
                else return;
            }

            var mouse = Mouse.current;
            float dt = Mathf.Min(.1f, Time.unscaledDeltaTime);
            bool escape = keys?.escapeKey.wasPressedThisFrame == true;
            if (escape && grip == Grip.None) { Close(); return; }
            if (escape || mouse == null || mouse.rightButton.wasPressedThisFrame) Cancel();
            else if (grip != Grip.None) Drag(mouse, dt);
            else if (keys?.tabKey.wasPressedThisFrame == true) ResetCase(true);
            else if (keys?.rKey.wasPressedThisFrame == true) ResetCase(false);
            else if (keys?.spaceKey.wasPressedThisFrame == true)
            {
                if (Left.Parked || Right.Parked || view.Moving) Explain("Установите обе щётки на валы");
                else
                {
                    Powered = !Powered;
                    if (!Powered) Loaded = false;
                    WorkshopAudio.Play(Powered ? WorkshopSound.StandStart : WorkshopSound.ConnectorOff, .21f);
                }
            }
            else if (keys?.nKey.wasPressedThisFrame == true)
            {
                if (!Powered) Explain(RepairHUD.ShowControlHints ? "Для пробы включите привод пробелом" : "Привод отключён");
                else
                {
                    Loaded = !Loaded;
                    WorkshopAudio.Play(Loaded ? WorkshopSound.ConnectorOn : WorkshopSound.ConnectorOff, .23f);
                }
            }
            else if (!view.Moving) Point(mouse);

            Left.Advance(dt, held == Left, Powered, Loaded);
            Right.Advance(dt, held == Right, Powered, Loaded);
            string hint = grip switch
            {
                _ when !RepairHUD.ShowControlHints => Time.unscaledTime < messageUntil ? message : "",
                Grip.Brush => "Прокрутите щётку по кругу",
                Grip.Line => "Тяните за конец от вала",
                Grip.Roller => "Сдвиньте ролик наружу до щелчка",
                _ => Time.unscaledTime < messageUntil ? message : hover
            };
            view.Draw(Left, Right, Powered, Loaded, grip == Grip.Line ? pull : 0, grip == Grip.Line ? last - start : Vector2.zero,
                held, grip == Grip.Roller ? pull : 0, hint, dt);
        }

        string hover = "";

        void Point(Mouse mouse)
        {
            Vector2 pos = mouse.position.ReadValue();
            bool click = mouse.leftButton.wasPressedThisFrame;
            var drive = view.IsLeft(pos) ? Left : Right;
            bool onBrush = view.OnBrush(drive, pos, out bool cap);
            bool onLine = drive.Parked && drive.Condition == CleanerDrive.Fault.Snag && view.OnLine(pos);
            bool roller = view.OnRoller(drive, pos) && !drive.Tensioned;
            if (Powered)
            {
                hover = Loaded ? "Сравните метки на ведущих шкивах и щётках" : "N   Прижмите настил к щёткам";
                if (click && (onBrush || roller)) Explain(RepairHUD.ShowControlHints
                    ? "Сначала отключите привод пробелом" : "Сначала отключите привод");
                return;
            }
            string gesture = SettingsMenu.ToggleHoldEnabled ? "ЛКМ" : "Удерживайте ЛКМ";
            if (onLine) hover = gesture + "    Подцепите и вытяните нить";
            else if (roller) hover = gesture + "    Сдвиньте ролик наружу";
            else if (onBrush && drive.Parked) hover = "ЛКМ    Вернуть щётку на вал";
            else if (onBrush && cap) hover = "ЛКМ    Снять щётку за ступицу";
            else if (onBrush) hover = gesture + "    Ведите по щетине по кругу";
            else hover = "ЛКМ    Ведите по щетине по кругу    ·    Нажмите на ступицу, чтобы снять щётку";
            if (!click) return;
            messageUntil = 0;
            if (onLine) grip = Grip.Line;
            else if (roller) grip = Grip.Roller;
            else if (onBrush && (cap || drive.Parked))
            {
                drive.ToggleBrush();
                WorkshopAudio.Play(drive.Parked ? WorkshopSound.PartPickUp : WorkshopSound.PartInstall, .22f);
                return;
            }
            else if (onBrush) grip = Grip.Brush;
            else return;
            held = drive;
            start = last = pos;
            WorkshopAudio.Play(WorkshopSound.ToolPickUp, .12f);
        }

        void Drag(Mouse mouse, float dt)
        {
            Vector2 pos = mouse.position.ReadValue();
            bool toggle = SettingsMenu.ToggleHoldEnabled;
            bool end = toggle ? mouse.leftButton.wasPressedThisFrame : !mouse.leftButton.isPressed;
            if (grip == Grip.Brush)
            {
                if (!end || pos != last) held.Turn(view.Sweep(held, last, pos), dt);
            }
            else if (grip == Grip.Line)
            {
                pull = view.Unwind(start, pos);
                if (pull >= 1 && (!toggle || end))
                {
                    held.FinishPull();
                    WorkshopAudio.Play(WorkshopSound.CleanComplete, .24f);
                    end = true;
                }
            }
            else
            {
                pull = view.Tension(held, pos.x - start.x);
                if (pull >= 1 && (!toggle || end))
                {
                    held.Tighten();
                    WorkshopAudio.Play(WorkshopSound.ScrewComplete, .27f);
                    end = true;
                }
            }
            last = pos;
            if (end) Cancel();
        }
    }
}
