using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BORis
{
    public sealed partial class EquipmentShop
    {
        enum SheetState { Empty, Feeding, Tear, Dropping, Unmarked, Working, Paid, Complete, Filing }
        public event System.Action<string> TicketFiled;
        SheetState sheet;
        RectTransform ticket;
        OrderDefinition ticketOrder;
        Transform roller, red, green, stamp;
        Vector3 stampRest;
        Text redSeal, greenSeal, amount;
        float motionStarted, torn, pressure, startTorn, tearSide;
        bool tearing, pressing;
        Vector2 paperStart;
        Pose dropStart;
        static readonly Vector3 Mouth = new(.203f, -.224f, -.188f);
        static readonly Vector3 Mat = new(0, -.348f, -.192f);
        static readonly Vector3 Tray = new(-.428f, -.338f, -.197f);
        static readonly Quaternion OnMat = Quaternion.Euler(90, -3, 0);
        bool PaidSheet => sheet is SheetState.Paid or SheetState.Complete or SheetState.Filing;

        string PaperHint => sheet switch
        {
            SheetState.Feeding => "Печать заказа…",
            SheetState.Tear => SettingsMenu.ToggleHoldEnabled ? "Нажмите на лист под принтером"
                : torn > 0 ? "Потяните свободный край, чтобы закончить отрыв"
                : "Потяните за лист вниз и в сторону",
            SheetState.Unmarked or SheetState.Paid when stamp => SettingsMenu.ToggleHoldEnabled
                ? "Нажмите на карточку, чтобы оставить оттиск"
                : "Зажмите лист и ведите вниз до упора. ПКМ — вернуть печать",
            SheetState.Unmarked => "Красная печать   ·   Взять в работу",
            SheetState.Paid => "Оплачено   ·   Зелёная печать или новый заказ",
            SheetState.Complete => "Нажмите на карточку, чтобы передать её в лоток Бориса",
            _ => ""
        };

        void InstallPrinter()
        {
            foreach (var part in ConsoleRoot.GetComponentsInChildren<Transform>())
            {
                if (part.name == "StampRed") red = part;
                if (part.name == "StampGreen") green = part;
                if (part.name == "Roller") roller = part;
            }
            PrintOrder += FeedPaper;
            session.Window.Paid += OrderPaid;
        }

        void BuildTicket(OrderDefinition order)
        {
            ticketOrder = order;
            var canvas = new GameObject("C-07 Ticket", typeof(Canvas)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            ticket = (RectTransform)canvas.transform;
            ticket.SetParent(ConsoleRoot, false);
            ticket.sizeDelta = new Vector2(320, 178);
            ticket.pivot = new Vector2(.5f, 1);
            ticket.localScale = Vector3.one * .00084f;
            var paper = new Color32(239, 218, 176, 255);
            var ink = new Color32(51, 47, 37, 255);
            void Mark(string name, int x, int y, int w, int h, Color color)
            {
                var patch = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                patch.transform.SetParent(ticket, false);
                patch.raycastTarget = false;
                patch.color = color;
                Position(patch.rectTransform, x, y, w, h);
            }
            Text Line(string name, string text, int x, int y, int w, int h, int size, Color color)
            {
                var line = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                line.transform.SetParent(ticket, false);
                Position(line.rectTransform, x, y, w, h);
                Style(line, size, color, TextAnchor.MiddleCenter);
                line.resizeTextMinSize = 10;
                line.fontStyle = FontStyle.Bold;
                line.text = text;
                return line;
            }
            Mark("Stock", 0, 0, 320, 178, paper);
            Mark("Rule", 12, 45, 296, 2, ink);
            for (int i = 0; i < 32; i++) Mark("Perforation", i * 10, -3, 6, 4, paper);
            Line("Customer", $"{order.OrderId}   {order.ClientName.Replace("Робот ", "")}", 8, 7, 210, 34, 25, ink);
            amount = Line("Amount", $"{order.Reward} ед.", 218, 9, 94, 32, 21, ink);
            Line("Request", order.Symptom, 12, 51, 296, 68, 19, ink);
            redSeal = Line("In repair", "В РАБОТЕ", 9, 126, 142, 37, 23, new Color(.63f, .13f, .07f));
            greenSeal = Line("Delivered", "ВЫПОЛНЕНО", 150, 126, 165, 37, 23, new Color(.11f, .33f, .22f));
            redSeal.rectTransform.localRotation = Quaternion.Euler(0, 0, 6);
            greenSeal.rectTransform.localRotation = Quaternion.Euler(0, 0, -4);
            redSeal.enabled = greenSeal.enabled = false;
        }

        void FeedPaper(OrderDefinition order)
        {
            if (ticket && !PaidSheet) { expanded = false; return; }
            if (order != session.OfferedOrder || !session.Window.CardAvailable ||
                !session.Window.Talk(out feedback)) return;
            // The second seal is optional. Keep the old receipt until a new print really starts.
            if (ticket) ClearTicket(true);
            BuildTicket(order);
            sheet = SheetState.Feeding;
            motionStarted = Time.time;
            torn = tearSide = 0;
            PosePaper(0);
            WorkshopAudio.Play(WorkshopSound.PaperLift, .28f, ticket.position);
        }

        void OrderPaid(OrderDefinition order, int reward)
        {
            if (!ticket || ticketOrder != order || sheet != SheetState.Working) return;
            amount.text = $"+{reward} ед.";
            sheet = SheetState.Paid;
            DrawConsole();
        }

        void PosePaper(float feed)
        {
            var tilt = Quaternion.Euler(51 + torn * 6, 0, -tearSide * 9 * torn);
            var position = Mouth + tilt * Vector3.up * ((1 - feed) * .15f);
            // The last intact corner stays at the cutter while the free corner sags.
            position += (tilt * Vector3.right - Vector3.right) * (.134f * tearSide);
            ticket.SetLocalPositionAndRotation(position, tilt);
            if (roller) roller.localRotation = Quaternion.Euler(-174 * feed, 0, 0);
        }

        void UpdatePaper()
        {
            var active = session.ActiveOrder;
            // A job can also start at the visitor's card while a previous receipt is still on the mat.
            if (active && !session.IsIntroductionPending && (sheet != SheetState.Working || ticketOrder != active))
            {
                ReleasePaper();
                if (ticket && (PaidSheet || ticketOrder != active)) ClearTicket(PaidSheet);
                if (!ticket) BuildTicket(active);
                redSeal.enabled = true;
                ticket.SetLocalPositionAndRotation(Mat, OnMat);
                sheet = SheetState.Working;
                feedback = "";
                DrawConsole();
            }
            else if (!active && ticket && !PaidSheet && (sheet == SheetState.Working || ticketOrder != session.OfferedOrder))
            {
                // A progress reload or a direct delivery can bypass the window's Paid event.
                var history = session.CompletedOrderIds;
                bool delivered = sheet == SheetState.Working && history.Length > 0 && history[^1] == ticketOrder.OrderId;
                ClearTicket(delivered);
                DrawConsole();
            }
            float t = Mathf.Clamp01((Time.time - motionStarted) / .39f);
            if (sheet == SheetState.Feeding)
            {
                PosePaper(t);
                if (t >= 1) { sheet = SheetState.Tear; DrawConsole(); }
            }
            else if (sheet == SheetState.Dropping || sheet == SheetState.Filing)
            {
                bool file = sheet == SheetState.Filing;
                float f = Mathf.SmoothStep(0, 1, t);
                var pos = Vector3.Lerp(dropStart.position, file ? Tray : Mat, f);
                pos += Vector3.up * (Mathf.Sin(t * Mathf.PI) * .048f);
                ticket.SetLocalPositionAndRotation(pos, Quaternion.Slerp(dropStart.rotation, file ? Quaternion.Euler(90, 0, 0) : OnMat, f));
                if (t < 1) return;
                if (file) ClearTicket(true);
                else sheet = SheetState.Unmarked;
                DrawConsole();
            }
        }

        void ClearTicket(bool archive)
        {
            ReleasePaper();
            string id = ticketOrder.OrderId;
            ticket.gameObject.SetActive(false);
            ticket.name = "Used ticket";
            Destroy(ticket.gameObject);
            ticket = null;
            ticketOrder = null;
            sheet = SheetState.Empty;
            feedback = "";
            if (archive) TicketFiled?.Invoke(id);
        }

        void MoveSheet(bool file)
        {
            tearing = false;
            dropStart = new Pose(ticket.localPosition, ticket.localRotation);
            motionStarted = Time.time;
            sheet = file ? SheetState.Filing : SheetState.Dropping;
            WorkshopAudio.Play(WorkshopSound.PaperLift, file ? .17f : .32f, ticket.position);
        }

        void ReleasePaper()
        {
            tearing = pressing = false;
            pressure = 0;
            if (stamp) stamp.localPosition = stampRest;
            stamp = null;
        }

        void StampSheet()
        {
            if (sheet == SheetState.Unmarked && stamp == red && ticketOrder == session.OfferedOrder
                && session.Window.CardAvailable && session.Window.TryAcceptCard(out feedback))
            {
                redSeal.enabled = true;
                sheet = SheetState.Working;
                WorkshopAudio.Play(WorkshopSound.OrderAccepted, .27f, ticket.position);
            }
            else if (sheet == SheetState.Paid && stamp == green)
            {
                greenSeal.enabled = true;
                sheet = SheetState.Complete;
                WorkshopAudio.Play(WorkshopSound.StickerPress, .26f, ticket.position);
            }
            ReleasePaper();
            DrawConsole();
        }

        bool HandlePaper()
        {
            var mouse = Mouse.current;
            if (mouse == null || dialing || rotating) return false;
            var pixel = mouse.position.ReadValue();
            var keys = Keyboard.current;
            bool click = mouse.leftButton.wasPressedThisFrame;
            if ((tearing || stamp) && (mouse.rightButton.wasPressedThisFrame ||
                keys?.backspaceKey.wasPressedThisFrame == true || keys?.leftArrowKey.wasPressedThisFrame == true ||
                click && PointedControl(pixel) == BackKey))
            {
                ReleasePaper();
                feedback = "";
                DrawConsole();
                return true;
            }
            if (tearing || pressing)
            {
                if (!mouse.leftButton.isPressed)
                {
                    if (pressing && pressure >= 1) StampSheet();
                    else
                    {
                        tearing = pressing = false;
                        pressure = 0;
                        DrawConsole();
                    }
                    return true;
                }
                Vector2 drag = (pixel - paperStart) / visitor.View.pixelHeight;
                if (tearing)
                {
                    if (tearSide == 0 && Mathf.Abs(drag.x) > .003f) tearSide = Mathf.Sign(drag.x);
                    float amount = Mathf.Max(0, -drag.y) + Mathf.Abs(drag.x) * 1.22f;
                    float next = Mathf.Max(torn, startTorn + Mathf.Clamp01((amount - .008f) / .096f));
                    if ((int)(next * 10) != (int)(torn * 10)) WorkshopAudio.Play(WorkshopSound.StickerLift, .075f, ticket.position);
                    torn = Mathf.Min(next, 1);
                    if (tearSide == 0 && torn > 0) tearSide = 1;
                    PosePaper(1);
                    if (torn >= 1) MoveSheet(false);
                }
                else
                {
                    float next = Mathf.Clamp01(-drag.y / .048f);
                    if (next >= .68f && pressure < .68f) WorkshopAudio.Play(WorkshopSound.StickerPress, .16f, stamp.position);
                    pressure = next;
                    float height = Mathf.Lerp(.068f, .003f, Mathf.Clamp01(pressure / .68f)) - Mathf.Max(0, pressure - .68f) * .009f;
                    stamp.localPosition = SealPoint + Vector3.up * height;
                    summary.text = pressure >= 1 ? "Упор   ·   Отпустите печать"
                        : pressure >= .68f ? "Касание   ·   Надавите ещё немного" : "Ведите вниз   ·   Отпустите раньше для отмены";
                }
                return true;
            }
            bool paper = ticket && RectTransformUtility.RectangleContainsScreenPoint(ticket, pixel, visitor.View);
            if (stamp)
            {
                var ray = visitor.View.ScreenPointToRay(pixel);
                var plane = new Plane(ConsoleRoot.up, ConsoleRoot.TransformPoint(Mat));
                if (plane.Raycast(ray, out float d))
                {
                    var local = ConsoleRoot.InverseTransformPoint(ray.GetPoint(d));
                    var point = paper ? SealPoint : new Vector3(Mathf.Clamp(local.x, -.2f, .53f), Mat.y, Mathf.Clamp(local.z, -.355f, -.20f));
                    stamp.localPosition = Vector3.Lerp(stamp.localPosition, point + Vector3.up * .068f, 1 - Mathf.Exp(-Time.deltaTime * 28));
                }
                if (click && paper)
                {
                    paperStart = pixel;
                    if (SettingsMenu.ToggleHoldEnabled) StampSheet();
                    else pressing = true;
                }
                return true;
            }
            if (!click) return false;
            if (paper)
            {
                if (sheet == SheetState.Tear)
                {
                    if (SettingsMenu.ToggleHoldEnabled) MoveSheet(false);
                    else { startTorn = torn; tearing = true; paperStart = pixel; }
                }
                else if (sheet == SheetState.Complete) MoveSheet(true);
                return true;
            }
            Transform touched = HitsStamp(red, pixel) ? red : HitsStamp(green, pixel) ? green : null;
            if (!touched) return false;
            feedback = "";
            if (touched == red && sheet == SheetState.Unmarked || touched == green && sheet == SheetState.Paid)
            {
                stamp = touched;
                stampRest = stamp.localPosition;
                WorkshopAudio.Play(WorkshopSound.ToolPickUp, .2f, stamp.position);
                page = Page.Reception;
            }
            else feedback = touched == red ? "Красная печать нужна для приёма напечатанного заказа"
                : "Зелёная печать доступна после оплаченной выдачи";
            DrawConsole();
            return true;
        }

        Vector3 SealPoint => new(stamp == red ? -.068f : .06f, -.347f, -.316f);

        bool HitsStamp(Transform handle, Vector2 pixel)
        {
            if (!handle) return false;
            var ray = visitor.View.ScreenPointToRay(pixel);
            var local = new Ray(ConsoleRoot.InverseTransformPoint(ray.origin), ConsoleRoot.InverseTransformDirection(ray.direction));
            return new Bounds(handle.localPosition + Vector3.up * .063f, new Vector3(.133f, .14f, .106f)).IntersectRay(local);
        }
    }
}
