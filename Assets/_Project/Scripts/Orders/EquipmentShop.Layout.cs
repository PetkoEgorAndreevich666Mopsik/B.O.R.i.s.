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
        RectTransform frame, screen;
        Button[] tabs, products;
        Button callButton, mailLink, inventoryLink, deferredButton;
        Text heading, category, balance, sideNote, previewHint;
        Text equipmentTabLabel, mailTabLabel, buyLabel;

        void BuildPanel()
        {
            frame = (RectTransform)description.transform.parent;
            screen = (RectTransform)panel.transform;
            frame.sizeDelta = new Vector2(1024, 632);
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
                MakeButton("DriveProduct", "Привод ПР-2", 40, 146, 246, 42, Key, () => ChooseProduct(true)),
                MakeButton("StationProduct", "Паяльная станция", 294, 146, 292, 42, Key, () => ChooseProduct(false))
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
            inventoryLink = MakeButton("ViewDriveButton", "Посмотреть в магазине", 40, 552, 306, 52, Amber, () => OpenPage(Page.Shop, true));
            deferredButton = MakeButton("DeferredDriveButton", $"Из оплаты  ·  {WorkshopSession.DeferredDrivePrice} ед.",
                362, 552, 306, 52, Mint, () => Purchase(true));
            buyLabel = ConfigureButton(buyButton, 40, 552, 306, 52, Amber, () => Purchase(false));
            ConfigureButton(closeButton, 742, 552, 242, 52, Key, Close).text = "Закрыть";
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
            float margin = 48f * 100f / GameplaySettings.UiScale;
            float scale = GameplaySettings.DocumentScale *
                Mathf.Min((size.x - margin) / frame.rect.width, (size.y - margin) / frame.rect.height);
            if (scale > 0 && !Mathf.Approximately(frame.localScale.x, scale))
                frame.localScale = Vector3.one * scale;
        }

        Button Tab(string name, string caption, Page target) =>
            MakeButton(name, caption, 40 + 190 * (int)target, 72, 184, 50, Key, () => OpenPage(target));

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
