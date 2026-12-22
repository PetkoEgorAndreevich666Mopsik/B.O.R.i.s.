using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace BORis
{
    public sealed partial class EquipmentShop
    {
        // The fixed terminal keeps the cabinet's blue-green display and amber keys.
        static readonly Color Casing = new Color32(13, 37, 44, 255);
        static readonly Color Recess = new Color32(8, 27, 32, 255);
        static readonly Color Key = new Color32(38, 75, 78, 255);
        static readonly Color Ink = new Color32(241, 235, 216, 255);
        static readonly Color Mint = new Color32(129, 230, 207, 255);
        static readonly Color Amber = new Color32(255, 184, 94, 255);
        static readonly Vector2 PanelSize = new(1024, 632);
        int textScale;
        RectTransform frame, screen;
        Button[] tabs, products;
        Button callButton, mailLink, inventoryLink, deferredButton;
        Text heading, category, balance, sideNote, previewHint;
        Text equipmentTabLabel, mailTabLabel, buyLabel;

        void BuildPanel()
        {
            frame = (RectTransform)description.transform.parent;
            screen = (RectTransform)panel.transform;
            frame.sizeDelta = PanelSize;
            frame.GetComponent<Image>().color = Casing;
            screen.GetComponent<Image>().color = new Color(.012f, .035f, .04f, .74f);
            Label("Terminal heading", 40, 18, 580, 36, 21, Mint).text = "<b>C-07</b>    /    ТЕРМИНАЛ МАСТЕРСКОЙ";
            balance = Label("Workshop balance", 628, 18, 356, 36, 22, Amber, TextAnchor.MiddleRight);
            tabs = new[]
            {
                Tab("OrdersTab", "Приёмная", Page.Reception),
                Tab("MailTab", "Почта", Page.Mail),
                Tab("InventoryTab", "Склад", Page.Inventory),
                Tab("EquipmentTab", "Магазин", Page.Shop),
                Tab("AccountsTab", "Финансы", Page.Accounts)
            };
            equipmentTabLabel = tabs[(int)Page.Shop].GetComponentInChildren<Text>(true);
            mailTabLabel = tabs[(int)Page.Mail].GetComponentInChildren<Text>(true);
            products = new[]
            {
                MakeButton("DriveProduct", "Привод ПР-2", 40, 146, 182, 42, Key, () => ChooseProduct(Product.Drive)),
                MakeButton("GearProduct", "Шестерня", 230, 146, 166, 42, Key, () => ChooseProduct(Product.Gear)),
                MakeButton("TweezersProduct", "Пинцет", 230, 146, 166, 42, Key, () => ChooseProduct(Product.Tweezers)),
                MakeButton("StationProduct", "Паяльная станция", 404, 146, 220, 42, Key, () => ChooseProduct(Product.Station))
            };
            category = Label("Terminal category", 40, 146, 600, 42, 20, Mint);
            heading = Label("Terminal title", 40, 198, 584, 48, 32, Ink);
            heading.fontStyle = FontStyle.Bold;
            Position(description.rectTransform, 40, 258, 584, 226);
            Style(description, 21, Ink, TextAnchor.UpperLeft);
            Position(status.rectTransform, 40, 492, 944, 54);
            Style(status, 19, Amber, TextAnchor.MiddleLeft);

            var backing = new GameObject("Projection inset", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            backing.transform.SetParent(frame, false);
            Position(backing.rectTransform, 656, 146, 328, 340);
            backing.color = Recess;
            backing.raycastTarget = false;
            var image = new GameObject("Terminal model projection", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(frame, false);
            Position(image.rectTransform, 668, 146, 304, 304);
            projection = new TerminalProjection(transform, image);
            previewHint = Label("Projection label", 664, 448, 312, 36, 17, Mint, TextAnchor.MiddleCenter);
            sideNote = Label("Account summary", 672, 164, 296, 304, 21, Mint, TextAnchor.MiddleCenter);
            callButton = MakeButton("CallVisitorButton", "Вызвать клиента", 40, 552, 306, 52, Amber, CallVisitor);
            mailLink = MakeButton("OpenRequestButton", "Открыть заявку", 40, 552, 306, 52, Amber, () => OpenPage(Page.Reception));
            inventoryLink = MakeButton("ViewDriveButton", "Посмотреть в магазине", 40, 552, 306, 52, Amber, () => OpenPage(Page.Shop));
            deferredButton = MakeButton("DeferredDriveButton", $"Из оплаты  ·  {WorkshopSession.DeferredDrivePrice} ед.",
                362, 552, 306, 52, Mint, () => Purchase(true));
            buyLabel = ConfigureButton(buyButton, 40, 552, 306, 52, Amber, () => Purchase(false));
            ConfigureButton(closeButton, 742, 552, 242, 52, Key, Close).text = "Закрыть";

            // Pin controls around the description. On wide displays it gains
            // columns, on narrow ones more lines. The projection stays square.
            Pin(balance, 1, 1);
            Pin(closeButton, 1, 1, 0, 0);
            foreach (var action in new[] { callButton, mailLink, inventoryLink, deferredButton, buyButton })
                Pin(action, 0, 0, 0, 0);
            Pin(status, 0, 1, 0, 0);
            Pin(description, 0, 1, 0, 1);
            Pin(heading, 0, 1);
            Pin(category, 0, 1);
            Pin(backing, 1, 1, .5f, .5f);
            Pin(image, 1, 1, .5f, .5f);
            Pin(previewHint, 1, 1, .5f, .5f);
            Pin(sideNote, 1, 1, .5f, .5f);
            for (int i = 0; i < tabs.Length; ++i)
                Pin(tabs[i], (float)i / tabs.Length, (i + 1f) / tabs.Length);
        }

        static void Pin(Component element, float left, float right, float bottom = 1, float top = 1)
        {
            var rect = (RectTransform)element.transform;
            var min = new Vector2(left, bottom);
            var max = new Vector2(right, top);
            var start = rect.offsetMin - Vector2.Scale(PanelSize, min - rect.anchorMin);
            var end = rect.offsetMax - Vector2.Scale(PanelSize, max - rect.anchorMax);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = start;
            rect.offsetMax = end;
        }

        void Preview(Transform model)
        {
            projection.Show(model);
            previewHint.text = model == null ? "" : PreviewHint;
        }

        static string PreviewHint => RepairHUD.ShowControlHints ? "ЛКМ  ·  Вращать модель" : "Объёмная модель";

        void ShowNote(string note)
        {
            projection.Hide();
            previewHint.text = "";
            sideNote.enabled = true;
            sideNote.text = note;
        }

        void Fit()
        {
            if (screen == null || frame == null) return;
            var size = screen.rect.size;
            if (previewHint.text.Length != 0) previewHint.text = PreviewHint;
            GameplaySettings.FitDocumentText(frame, ref textScale);
            float zoom = GameplaySettings.DocumentZoom;
            float margin = Mathf.Lerp(48, 16, zoom) * 100f / GameplaySettings.UiScale;
            var room = size - Vector2.one * margin;
            float fit = Mathf.Min(room.x / PanelSize.x, room.y / PanelSize.y);
            if (fit <= 0f) return;
            var extra = Vector2.Max(Vector2.zero, room / fit - PanelSize);
            var target = PanelSize + Vector2.Min(extra, new Vector2(96, 84) * zoom);
            if (frame.sizeDelta != target) frame.sizeDelta = target;
            float scale = Mathf.Min(1f, GameplaySettings.UiScale * .01f) * fit;
            if (!Mathf.Approximately(frame.localScale.x, scale))
                frame.localScale = Vector3.one * scale;
        }

        Button Tab(string name, string caption, Page target) =>
            MakeButton(name, caption, 40 + 190 * (int)target, 72, 184, 50, Key, () => OpenPage(target));

        void ShowProducts(bool visible, bool shop, bool gear, bool tweezers)
        {
            // A later visit by Bob can put both the gear and the owned tool in the same row.
            int count = 1 + (shop ? 1 : 0) + (gear ? 1 : 0) + (tweezers ? 1 : 0);
            float x = 40;
            void Place(Product key, bool offered, int width)
            {
                var button = products[(int)key];
                button.gameObject.SetActive(visible && offered);
                if (!visible || !offered) return;
                Position((RectTransform)button.transform, x, 146, width, 42);
                x += width + 8;
            }
            Place(Product.Drive, true, count == 4 ? 142 : count == 3 ? 182 : 288);
            Place(Product.Gear, gear, count == 4 ? 120 : count == 3 ? 166 : 288);
            Place(Product.Tweezers, tweezers, count == 4 ? 106 : count == 3 ? (shop ? 166 : 220) : 288);
            Place(Product.Station, shop, count == 4 ? 192 : count == 3 ? 220 : 288);
            if (visible) Highlight(products, (int)product);
        }

        static void Highlight(Button[] buttons, int selection)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].image.color = i == selection ? Mint : Key;
                buttons[i].GetComponentInChildren<Text>(true).color = i == selection ? Recess : Ink;
            }
        }

        Button MakeButton(string name, string caption, float x, float y, float width, float height, Color color, UnityAction click)
        {
            var button = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();
            button.transform.SetParent(frame, false);
            button.targetGraphic = button.GetComponent<Image>();
            var text = new GameObject(name + " label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.transform.SetParent(button.transform, false);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.sizeDelta = Vector2.zero;
            ConfigureButton(button, x, y, width, height, color, click).text = caption;
            return button;
        }

        Text ConfigureButton(Button button, float x, float y, float width, float height, Color color, UnityAction click)
        {
            Position((RectTransform)button.transform, x, y, width, height);
            button.image.color = color;
            var colors = button.colors;
            colors.highlightedColor = colors.selectedColor = Color.white;
            colors.normalColor = new Color(.88f, .91f, .92f);
            colors.pressedColor = new Color(.68f, .72f, .74f);
            colors.disabledColor = new Color(.57f, .62f, .65f, .85f);
            button.colors = colors;
            button.onClick.AddListener(click);
            if (!button.TryGetComponent<UiSoundFeedback>(out _)) button.gameObject.AddComponent<UiSoundFeedback>();
            var text = button.GetComponentInChildren<Text>(true);
            Style(text, 20, color == Key ? Ink : Recess, TextAnchor.MiddleCenter);
            text.fontStyle = FontStyle.Bold;
            return text;
        }

        Text Label(string name, float x, float y, float width, float height, int size, Color color,
            TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(frame, false);
            Position(label.rectTransform, x, y, width, height);
            Style(label, size, color, alignment);
            return label;
        }

        void Style(Text text, int size, Color color, TextAnchor alignment)
        {
            text.font = description.font;
            text.fontSize = text.resizeTextMaxSize = size;
            text.resizeTextMinSize = Mathf.Min(16, size);
            text.resizeTextForBestFit = true;
            text.supportRichText = true;
            text.alignment = alignment;
            text.color = color;
            text.raycastTarget = false;
        }

        static void Position(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(x + width * .5f, -y - height * .5f);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
