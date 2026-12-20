using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    // The window owns the offer. Closing this sheet only changes what the player sees.
    internal sealed class IntakeCard
    {
        static readonly Color Paper = new(.97f, .932f, .83f);
        static readonly Color Ink = new(.1f, .203f, .19f);
        static readonly Color Seal = new(.11f, .38f, .30f);
        static readonly Color Muted = new(.30f, .37f, .36f);
        readonly Font font;
        readonly RepairHUD hud;
        readonly RectTransform root, sheet, stamp;
        readonly Text client, kind, role, number, state, request, conditions, remark, error, closeLabel;
        readonly Button accept;
        ServiceWindow window;
        bool left;
        float openedAt, stampedAt;
        int closedFrame = -1;
        int textScale;
        public bool Visible => root != null && root.gameObject.activeSelf;
        public bool BlocksInput => Visible || closedFrame == Time.frameCount;

        internal IntakeCard(Text hint, RepairHUD hud)
        {
            this.hud = hud;
            font = hint.font;
            root = Box(hint.canvas.rootCanvas.transform, "Intake card", 0, 0, 0, 0, new Color(.01f,.065f,.068f,.52f));
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.GetComponent<Image>().raycastTarget = true;
            sheet = Box(root, "Order", 0, 0, 530, 610, Paper);
            sheet.anchorMin = sheet.anchorMax = new Vector2(1,.5f);
            sheet.pivot = new Vector2(1,.5f);
            for (int i = 0; i < 23; i++) Box(sheet, "Feed", 7, 16 + i * 26, 6, 6, Ink);
            for (int i = 0; i < 3; i++)
                Box(sheet, "Mark", 41 + i * 12, 40, 7, 15, Seal).localRotation = Quaternion.Euler(0,0,-24);
            kind = Label(sheet, 88, 32, 255, 30, 15, Seal, true);
            number = Label(sheet, 328, 32, 162, 30, 16, Ink, true, TextAnchor.MiddleRight);
            Box(sheet, "Rule", 40, 75, 450, 1, new Color(.3f,.37f,.36f,.38f));
            client = Label(sheet, 39, 89, 320, 62, 41, Ink, true);
            role = Label(sheet, 41, 150, 445, 29, 19, Muted, true);
            state = Label(sheet, 41, 198, 440, 20, 14, Muted, true);
            request = Label(sheet, 41, 225, 450, 70, 20, Ink, false, TextAnchor.UpperLeft);
            conditions = Label(sheet, 41, 301, 440, 20, 14, Muted, true);
            remark = Label(sheet, 41, 328, 450, 66, 20, Ink, false, TextAnchor.UpperLeft);
            Label(sheet, 41, 400, 440, 20, 14, Muted, true).text = "ЗАДАЧА";
            error = Label(sheet, 41, 426, 450, 80, 20, Ink, false, TextAnchor.UpperLeft);
            Box(sheet, "Rule", 40, 506, 450, 1, Muted);
            accept = Action("AcceptOrder", 40, 234, Ink, Paper, "Взять в работу", Accept);
            closeLabel = Action("CloseCard", 289, 202, Paper, Ink, "Закрыть", Close).GetComponentInChildren<Text>();
            stamp = Box(sheet, "Stamp", 322, 94, 166, 48, Seal);
            stamp.pivot = Vector2.one * .5f;
            stamp.anchoredPosition = new Vector2(405, -118);
            stamp.localRotation = Quaternion.Euler(0,0,7);
            Box(stamp, "Inside", 3, 3, 160, 42, Paper);
            Label(stamp, 0, 0, 166, 48, 23, Seal, true, TextAnchor.MiddleCenter).text = "В РАБОТЕ";
            root.gameObject.SetActive(false);
        }

        public void Open(ServiceWindow service)
        {
            window = service;
            OrderDefinition order = service.DisplayedOrder;
            bool internalOrder = service.Robot.IsIntroduction;
            left = Camera.main.WorldToViewportPoint(service.Robot.InspectionPivot.position).x > .53f;
            sheet.anchorMin = sheet.anchorMax = sheet.pivot = new Vector2(left ? 0 : 1, .5f);
            kind.text = internalOrder ? "ВНУТРЕННИЙ ЗАКАЗ" : "ЗАКАЗ КЛИЕНТА";
            number.text = internalOrder ? "C-07   /   № 001" : order.OrderId;
            client.text = order.ClientName;
            role.text = internalOrder ? "Помощник мастерской" : $"Оплата за работу   ·   {order.Reward} ед.";
            state.text = internalOrder ? "СОСТОЯНИЕ" : "СО СЛОВ КЛИЕНТА";
            request.text = internalOrder ? "На вызовы не отвечает.\nСамостоятельно ходить не может." : order.Symptom;
            conditions.text = internalOrder ? "В КОМПЛЕКТЕ" : "ПРОСЬБА КЛИЕНТА";
            remark.text = internalOrder ? "Вторая рука и обе ноги." : order.PersonalRemark;
            error.text = internalOrder ? "Вернуть Борису связь и ход,\nчтобы вместе открыть приём." : order.RequirementsFor(service.Robot.IsMira);
            error.color = Ink;
            stamp.gameObject.SetActive(false);
            accept.gameObject.SetActive(true);
            openedAt = Time.time;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Canvas.willRenderCanvases += UpdateLayout;
            UpdateLayout();
            WorkshopAudio.Play(WorkshopSound.UiClick, .15f);
        }

        void Accept()
        {
            if (!Visible || stamp.gameObject.activeSelf) return;
            if (!window.TryAcceptCard(out string reason))
            {
                error.text = reason;
                error.color = new Color(.62f,.19f,.07f);
                return;
            }
            stampedAt = Time.time;
            accept.gameObject.SetActive(false);
            stamp.gameObject.SetActive(true);
            error.color = Seal;
            UpdateLayout();
            WorkshopAudio.Play(WorkshopSound.ConnectorOn, .25f);
        }

        public void Close()
        {
            if (!Visible) return;
            closedFrame = Time.frameCount;
            Canvas.willRenderCanvases -= UpdateLayout;
            root.gameObject.SetActive(false);
            if (stamp.gameObject.activeSelf && hud != null) hud.ShowAcceptedOrder(client.text);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            WorkshopAudio.Play(WorkshopSound.UiClick, .1f);
        }

        // Detachable receipt. It never takes focus or blocks the next call.
        internal System.Collections.IEnumerator ShowReceipt(OrderDefinition order, int amount)
        {
            var slip = Box(root.parent, "Paid receipt", 0, 0, 342, 72, Paper);
            // The next objective and its shortcuts return at the top right
            // on the same frame as payment. Leave them visible during the stamp.
            slip.anchoredPosition = new(26, -26);
            float freeWidth = ((RectTransform)root.parent).rect.width * .5f - slip.anchoredPosition.x;
            slip.localScale = Vector3.one * Mathf.Clamp(freeWidth / slip.rect.width, .5f, 1f);
            var group = slip.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            Label(slip, 18, 9, 134, 26, 17, Ink, true).text = order.ClientName;
            Label(slip, 18, 34, 134, 28, 20, Seal, true).text = $"+{amount} ед.";
            var imprint = Object.Instantiate(stamp, slip);
            imprint.anchoredPosition = new(244, -36);
            imprint.GetComponentInChildren<Text>(true).text = "ВЫПОЛНЕНО";
            imprint.gameObject.SetActive(true);
            Object.Destroy(slip.gameObject, 3.5f);
            for (float t = 0; t < 3f && slip != null; t += Time.deltaTime)
            {
                group.alpha = Mathf.Clamp01((3 - t) * 3);
                imprint.localScale = Vector3.one * (1 + .25f * Mathf.Exp(-t * 19) * Mathf.Cos(t * 32));
                yield return null;
            }
            if (slip != null) Object.Destroy(slip.gameObject);
        }

        void UpdateLayout()
        {
            closeLabel.text = RepairHUD.ShowControlHints ? "Esc   Закрыть" : "Закрыть";
            GameplaySettings.FitDocumentText(sheet, ref textScale);
            float zoom = GameplaySettings.DocumentZoom;
            // Leave the opposite half free for the visitor, even at 4:3.
            float inset = Mathf.Lerp(38, 18, zoom);
            float scale = Mathf.Min(1f, GameplaySettings.UiScale * .01f) * Mathf.Min(
                root.rect.width / (2 * (sheet.rect.width + inset + 7)),
                root.rect.height / (sheet.rect.height + Mathf.Lerp(96, 32, zoom)));
            float t = Mathf.SmoothStep(0, 1, (Time.time - openedAt) / .22f);
            sheet.localScale = Vector3.one * scale;
            sheet.anchoredPosition = new Vector2((left ? 1 : -1) * Mathf.Lerp(8, inset, t), -14 * (1 - t)) * scale;
            if (!stamp.gameObject.activeSelf) return;
            error.text = RepairHUD.ShowControlHints
                ? SettingsMenu.ToggleHoldEnabled ? "Нажмите на корпус, затем на опору верстака." : "Удерживайте ЛКМ на корпусе и отпустите над опорой верстака."
                : "Перенесите робота на верстак.";
            float age = Time.time - stampedAt;
            stamp.localScale = Vector3.one * (1 + .25f * Mathf.Exp(-age * 19) * Mathf.Cos(age * 32));
        }

        static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            Layout(image.rectTransform, parent, x, y, w, h);
            return image.rectTransform;
        }

        static void Layout(RectTransform rect, Transform parent, float x, float y, float w, float h)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.sizeDelta = new Vector2(w,h);
            rect.anchoredPosition = new Vector2(x,-y);
        }

        Text Label(Transform parent, float x, float y, float w, float h, int size, Color color, bool bold,
            TextAnchor align = TextAnchor.MiddleLeft)
        {
            var text = new GameObject("Print", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            Layout(text.rectTransform, parent, x, y, w, h);
            text.font = font;
            text.fontSize = text.resizeTextMaxSize = size;
            text.resizeTextMinSize = Mathf.Min(15,size);
            text.resizeTextForBestFit = true;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.color = color;
            text.alignment = align;
            text.raycastTarget = false;
            return text;
        }

        Button Action(string id, float x, float width, Color bg, Color fg, string caption, UnityEngine.Events.UnityAction callback)
        {
            var rect = Box(sheet, id, x, 531, width, 52, bg);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            button.targetGraphic.raycastTarget = true;
            button.onClick.AddListener(callback);
            var colors = button.colors;
            colors.highlightedColor = new Color(1,.87f,.62f);
            button.colors = colors;
            rect.gameObject.AddComponent<UiSoundFeedback>();
            Label(rect, 0, 0, width, 52, 19, fg, true, TextAnchor.MiddleCenter).text = caption;
            return button;
        }
    }
}
