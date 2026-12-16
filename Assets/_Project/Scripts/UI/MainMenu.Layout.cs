using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BORis
{
    public sealed partial class MainMenu
    {
        static readonly Color Cream = new Color32(249, 239, 214, 255);
        static readonly Color Gold = new Color32(255, 188, 82, 255);
        static readonly Color Ink = new Color32(21, 45, 46, 255);
        static readonly Color Muted = new Color32(185, 203, 197, 255);
        Canvas canvas;
        RectTransform home;
        Image divider;
        Font face;

        void Setup()
        {
#if UNITY_EDITOR
            UnityEditor.SessionState.EraseString(WorkshopProgressStore.TrialPathKey);
#endif
            canvas = newGameButton.GetComponentInParent<Canvas>();
            canvas.transform.Find("Background").gameObject.SetActive(false);
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            atmosphere = canvas.gameObject.AddComponent<MenuAtmosphere>();
            atmosphere.Bind(canvas);
            home = (RectTransform)newGameButton.transform.parent;
            home.sizeDelta = new Vector2(1600, 900);
            Center(home);
            home.Find("Title").gameObject.SetActive(false);
            face = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Segoe UI", "Arial" }, 32);
            settings = home.Find("SettingsButton").GetComponent<Button>();
            credits = home.Find("CreditsButton").GetComponent<Button>();
            quit = home.Find("QuitButton").GetComponent<Button>();
            Style(continueButton, "Продолжить");
            Style(newGameButton, "Новая игра");
            load = ActionButton(home, "LoadButton", "Загрузить игру", () => Cards(false));
            Style(settings, "Настройки");
            Style(credits, "Авторы");
            credits.onClick.AddListener(Credits);
            Style(quit, "Выход");
            Style(legacyButton, "Открыть прежний заказ", 24);
            legacyButton.transform.SetParent(canvas.transform, false);
            status.transform.SetParent(canvas.transform, false);
            status.font = face;
            status.fontSize = 22;
            status.alignment = TextAnchor.MiddleCenter;
            status.color = Gold;
            status.rectTransform.anchorMin = status.rectTransform.anchorMax = new Vector2(.5f, 0);
            status.rectTransform.sizeDelta = new Vector2(1020, 66);
            status.rectTransform.anchoredPosition = new Vector2(170, 64);
            Mark(home);
            Label(home, "Title", "B<color=#ffbc52>.</color>O<color=#ffbc52>.</color>R<color=#ffbc52>.</color>i<color=#ffbc52>.</color>S<color=#ffbc52>.</color>", 108, 106, 580, 148, 105, Cream, true);
            divider = Box(home, "Rule", 114, 654, 336, 1, new Color(1, .87f, .57f, .38f));
            summary = Label(home, "Day", "", 114, 661, 510, 38, 22, Gold, true);
            activity = Label(home, "Task", "", 114, 697, 540, 36, 22, Cream);
            history = Label(home, "LastSession", "", 114, 730, 550, 34, 20, Muted);
            KeyHints(home, false);
        }

        void OnDestroy()
        {
            if (face != null) Destroy(face);
        }

        static void Center(RectTransform rt)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one * .5f;
            rt.anchoredPosition = Vector2.zero;
        }

        static void Place(Component item, float x, float y, float width, float height)
        {
            var rt = (RectTransform)item.transform;
            rt.anchorMin = rt.anchorMax = Vector2.up;
            rt.pivot = Vector2.one * .5f;
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(x + width * .5f, -y - height * .5f);
        }

        static RectTransform Frame(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Place(rect, x, y, width, height);
            return rect;
        }

        static Image Box(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            var image = Frame(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            return image;
        }

        Text Label(Transform parent, string name, string value, float x, float y, float width, float height,
            int size, Color color, bool bold = false, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var text = Frame(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
            text.raycastTarget = false;
            text.font = face;
            text.fontSize = size;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.alignment = alignment;
            text.color = color;
            text.text = value;
            return text;
        }

        void KeyHints(Transform parent, bool horizontal)
        {
            int left = horizontal ? 305 : 114;
            Label(parent, "Keys", horizontal ? "←  →" : "↑  ↓", left, 809, 58, 36, 20, Cream, true, TextAnchor.MiddleCenter);
            Label(parent, "Select", "Выбор", left + 72, 809, 110, 36, 19, Muted);
            Label(parent, "Enter", "Enter", left + 162, 809, 68, 36, 18, Cream, true, TextAnchor.MiddleCenter);
            Label(parent, "Submit", "Подтвердить", left + 244, 809, 180, 36, 19, Muted);
            Outline(parent, left, 809, 58, 36);
            Outline(parent, left + 162, 809, 68, 36);
        }

        static void Outline(Transform parent, float x, float y, float w, float h)
        {
            Color line = new(.85f, .88f, .76f, .46f);
            Box(parent, "Edge", x, y, w, 2, line);
            Box(parent, "Edge", x, y + h, w, 2, line);
            Box(parent, "Edge", x, y, 2, h, line);
            Box(parent, "Edge", x + w, y, 2, h, line);
        }

        void Mark(Transform parent)
        {
            for (int i = 0; i < 3; i++)
                Box(parent, "Stripe", 118 + 13 * i, 94, 8, 15, Gold).transform.localRotation = Quaternion.Euler(0, 0, -28);
            Label(parent, "Workshop", "М А С Т Е Р С К А Я    C - 0 7", 166, 85, 410, 34, 17, Cream);
        }

        void Heading(string text)
        {
            Mark(sheet);
            Label(sheet, "Heading", text, 110, 119, 1370, 94, 62, Cream, true);
        }

        void Style(Button button, string title, int size = 30)
        {
            foreach (Transform child in button.transform) child.gameObject.SetActive(false);
            button.interactable = true;
            var label = Label(button.transform, "Caption", title, 19, 0, 330, 54, size, Color.white, true);
            button.gameObject.AddComponent<MenuHighlight>().Bind(label.rectTransform, false);
            button.targetGraphic = label;
            button.colors = Palette();
        }

        static ColorBlock Palette() => new()
        {
            normalColor = Cream, highlightedColor = Gold, selectedColor = Gold, disabledColor = Muted,
            pressedColor = new Color(1f, .5f, .14f), colorMultiplier = 1, fadeDuration = .09f
        };

        Button ActionButton(Transform parent, string name, string title, UnityEngine.Events.UnityAction action, int size = 30)
        {
            var bg = Box(parent, name, 0, 0, 354, 54, Color.clear);
            bg.raycastTarget = true;
            var button = bg.gameObject.AddComponent<Button>();
            if (title != null) Style(button, title, size);
            button.onClick.AddListener(() => { atmosphere.Click(title == null); action(); });
            return button;
        }

        Button BackButton()
        {
            var back = ActionButton(sheet, "ReturnButton", "Esc     Назад", Home, 21);
            Place(back, 96, 800, 184, 54);
            return back;
        }

        static void Focus(Button button)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(button.gameObject);
        }

        void Navigate(Button selected, bool cards = false)
        {
            for (int i = 0; i < actions.Count; i++)
            {
                var prev = actions[(i + actions.Count - 1) % actions.Count];
                var next = actions[(i + 1) % actions.Count];
                bool card = cards && i < WorkshopProfiles.Count;
                actions[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = card ? actions[^1] : prev, selectOnDown = card ? actions[^1] : next,
                    selectOnLeft = card ? actions[(i + 2) % 3] : prev, selectOnRight = card ? actions[(i + 1) % 3] : next
                };
            }
            Focus(selected);
        }

        void Dialog(string title, string context, string details, string verb, UnityEngine.Events.UnityAction confirm)
        {
            Heading(title);
            Box(sheet, "Document", 112, 268, 1080, 268, Ink);
            Label(sheet, "Context", context, 163, 307, 976, 74, 31, Gold, true);
            Label(sheet, "Warning", details, 163, 380, 970, 93, 27, Cream);
            var cancel = ActionButton(sheet, "CancelButton", "Отмена", ReturnToPrevious);
            var yes = ActionButton(sheet, "ConfirmButton", verb, confirm);
            // A second click at the card or menu position must never confirm a destructive action.
            Place(cancel, 98, 763, 242, 54);
            Place(yes, 401, 763, 260, 54);
            actions.Add(cancel);
            actions.Add(yes);
            Navigate(cancel);
        }

        void Credits()
        {
            Begin(Page.Credits);
            Heading("Авторы и лицензии");
            Box(sheet, "Document", 114, 250, 1300, 431, Ink);
            Label(sheet, "Index", "C-07      /      ПАСПОРТ МАСТЕРСКОЙ", 165, 280, 980, 43, 21, Gold, true);
            Label(sheet, "Studio", "B.O.R.i.S.     /     THE BOIZ", 165, 335, 980, 76, 44, Cream, true);
            Label(sheet, "Licenses", "Звук     Kenney, xUMR, Vrymaa, SignatureSoundsOrg    ·    CC0 1.0\n\n" +
                "Значки инструментов     Icons8    ·    iOS Filled    ·    icons8.com/license\n\n" +
                "Сигнальные полосы     inky2010    ·    CC0 1.0\n\nИллюстрации меню     OpenAI Image Generation",
                165, 423, 1170, 232, 24, Cream);
            actions.Add(BackButton());
            if (hasLegacy)
            {
                legacyButton.gameObject.SetActive(true);
                legacyButton.transform.SetAsLastSibling();
                Place(legacyButton, 993, 715, 410, 54);
                actions.Add(legacyButton);
            }
            Navigate(actions[0]);
        }
    }
}
