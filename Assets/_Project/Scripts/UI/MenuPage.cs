using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BORis
{
    public abstract class MenuPage : MonoBehaviour
    {
        protected static readonly string[] Authors = { "Бакалдин Кирилл", "Мадреимов Алан", "Петько Егор", "Трепов Михаил" };
        Font typeface;
        protected Font face => typeface != null ? typeface : typeface =
            Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Segoe UI", "Arial" }, 32);

        protected static readonly Color Cream = new Color32(249, 239, 214, 255);
        protected static readonly Color Gold = new Color32(255, 188, 82, 255);
        protected static readonly Color Ink = new Color32(21, 45, 46, 255);
        protected static readonly Color Muted = new Color32(185, 203, 197, 255);
        protected virtual void OnDestroy()
        {
            if (typeface != null) Destroy(typeface);
        }

        protected static void Center(RectTransform rt)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one * .5f;
            rt.anchoredPosition = Vector2.zero;
        }

        protected static void Place(Component item, float x, float y, float width, float height)
        {
            var rt = (RectTransform)item.transform;
            rt.anchorMin = rt.anchorMax = Vector2.up;
            rt.pivot = Vector2.one * .5f;
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(x + width * .5f, -y - height * .5f);
        }

        protected static RectTransform Frame(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            Place(rect, x, y, width, height);
            return rect;
        }

        protected static Image Box(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            var image = Frame(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.color = color;
            return image;
        }

        protected Text Label(Transform parent, string name, string value, float x, float y, float width, float height,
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

        protected static void Outline(Transform parent, float x, float y, float w, float h)
        {
            Color line = new(.85f, .88f, .76f, .46f);
            Box(parent, "Edge", x, y, w, 2, line);
            Box(parent, "Edge", x, y + h, w, 2, line);
            Box(parent, "Edge", x, y, 2, h, line);
            Box(parent, "Edge", x + w, y, 2, h, line);
        }

        protected void Mark(Transform parent)
        {
            for (int i = 0; i < 3; i++)
                Box(parent, "Stripe", 118 + 13 * i, 94, 8, 15, Gold).transform.localRotation = Quaternion.Euler(0, 0, -28);
            Label(parent, "Workshop", "М А С Т Е Р С К А Я    C - 0 7", 166, 85, 410, 34, 17, Cream);
        }

        protected void Style(Button button, string title, int size = 30)
        {
            foreach (Transform child in button.transform) child.gameObject.SetActive(false);
            button.interactable = true;
            var label = Label(button.transform, "Caption", title, 19, 0, Mathf.Max(330, ((RectTransform)button.transform).sizeDelta.x - 42), 54, size, Color.white, true);
            button.gameObject.AddComponent<MenuHighlight>().Bind(label.rectTransform, false);
            button.targetGraphic = label;
            button.colors = Palette();
        }

        protected static ColorBlock Palette() => new()
        {
            normalColor = Cream, highlightedColor = Gold, selectedColor = Gold, disabledColor = Muted,
            pressedColor = new Color(1f, .5f, .14f), colorMultiplier = 1, fadeDuration = .09f
        };

        protected static void Focus(Selectable button)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(button.gameObject);
        }

        protected static string Clock(WorkshopProgress data)
        {
            int minutes = (int)((data.coast.started ? data.coast.hour : 18.5f) * 60);
            return $"{minutes / 60:00}:{minutes % 60:00}";
        }

        protected static string Weather(WorkshopProgress data) =>
            data.coast.storm > .4f ? "Дождь" : data.coast.storm > .15f ? "Облачно" : "Ясно";

        protected static string DayAndWeather(WorkshopProgress data) =>
            $"День {Math.Max(1, data.day)}   ·   {Clock(data)}   ·   {Weather(data)}";

        protected static string Duration(WorkshopProgress data)
        {
            int minutes = (int)(data.playSeconds / 60);
            if (minutes == 0) return "менее минуты";
            return minutes < 60 ? $"{minutes} мин" : $"{minutes / 60} ч {minutes % 60:00} мин";
        }

        protected static string Activity(WorkshopProgress data)
        {
            if (data.ending != ShiftEnding.None) return ShiftEpilogue.Activity(data.ending);
            if (data.nextOrder == "boris-introduction")
            {
                if (data.introductionRepair.spoken) return "Борис   ·   Первые шаги";
                if (data.introductionAtWorkbench) return data.introductionCoverParked
                    ? "Борис   ·   Корпус открыт" : "Борис   ·   На верстаке";
                if (data.visitorCalled || !string.IsNullOrEmpty(data.activeOrder)) return "Борис   ·   У окна";
                if (data.arrival.connected) return "Первая смена   ·   Терминал";
                if (data.arrival.unlocked) return "Первая смена   ·   Мастерская";
                return "Первая смена   ·   Прибытие";
            }
            string client = (string.IsNullOrEmpty(data.activeOrder) ? data.QueuedOrder : data.activeOrder) switch
            {
                "A-001" or "C" => "Мира", "B-001" => "Боб", OrderDefinition.ZhuzhaId => "Жужа",
                "D-001" => "Алекс", "E-001" => "Саша", _ => "C-07"
            };
            if (data.parcelAtWindow) return client + "   ·   Посылка у окна";
            if (data.visitorCalled) return client + "   ·   У окна";
            if (string.IsNullOrEmpty(data.activeOrder)) return "Приём открыт   ·   Ждёт " + client;
            if (data.customer.location == CustomerLocation.Return) return client + "   ·   Выдача";
            if (data.customer.location == CustomerLocation.Reception) return client + "   ·   Заказ принят";
            return client + (data.activeOrder == "A-001" ? "   ·   Обслуживание" : "   ·   Ремонт");
        }

        protected static void Fit(Transform panel)
        {
            // Leave the outside gutters available for large type, including at 720p.
            panel.localScale = Vector3.one * Mathf.Clamp(GameplaySettings.UiScale * .01f, .8f, 1.11f);
        }

        protected static void Link(Selectable control, Selectable up, Selectable down,
            Selectable left = null, Selectable right = null)
        {
            control.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down,
                selectOnLeft = left, selectOnRight = right
            };
        }

        protected Button Control(Transform parent, string name, float x, float y, float width, float height,
            UnityEngine.Events.UnityAction action)
        {
            var bg = Box(parent, name, x, y, width, height, Color.white);
            bg.raycastTarget = true;
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.onClick.AddListener(action);
            button.gameObject.AddComponent<UiSoundFeedback>();
            button.gameObject.AddComponent<MenuFocus>();
            return button;
        }

        protected static ColorBlock RowColors() => new()
        {
            normalColor = Color.clear, highlightedColor = new Color(1, .72f, .25f, .045f),
            selectedColor = new Color(1, .72f, .25f, .085f), pressedColor = new Color(1, .72f, .25f, .22f),
            disabledColor = Color.clear, colorMultiplier = 1, fadeDuration = .08f
        };

        protected void DrawCard(Button card, int slot, WorkshopProgress data, bool notice, string action = null)
        {
            bool unavailable = data == null && notice;
            Place(card, 112 + (slot - 1) * 480, 249, 392, 490);
            var root = card.transform;
            RectTransform mount = Frame(root, "PhotoMount", 0, 0, 392, 386);
            card.gameObject.AddComponent<MenuHighlight>().Bind(mount, true);
            if (data == null)
            {
                Box(mount, "Space", 0, 0, 392, 386, new Color(.2f, .27f, .2f, .28f));
                Outline(mount, 0, 0, 392, 386);
                Label(mount, "Symbol", unavailable ? "!" : "+", 0, 84, 392, 120, 96, Cream, false, TextAnchor.MiddleCenter);
                Label(mount, "SpaceLabel", unavailable ? "Запись недоступна" : "Свободное место",
                    0, 206, 392, 60, 24, Cream, true, TextAnchor.MiddleCenter);
            }
            else
            {
                var paper = Box(mount, "Print", 0, 0, 392, 386, Cream).rectTransform;
                var shadow = paper.gameObject.AddComponent<Shadow>();
                shadow.effectDistance = new Vector2(-5, -9);
                shadow.effectColor = new Color(.015f, .01f, 0, .38f);
                paper.localRotation = Quaternion.Euler(0, 0, slot == 2 ? -2 : 1.3f);
                var photo = Frame(paper, "Photo", 14, 14, 364, 230).gameObject.AddComponent<RawImage>();
                photo.raycastTarget = false;
                photo.texture = MenuAtmosphere.SlotPhoto(data);
                float crop = 364f / 230f * photo.texture.height / photo.texture.width;
                // Bring the key into focus for an open repair. Both prints stay on the
                // interior side of the shutters, even beside a post-introduction slot.
                photo.uvRect = data.introductionAtWorkbench
                    ? new Rect(.725f - crop * .29f, .265f, crop * .58f, .58f)
                    : new Rect((1f - crop) * .7f, 0, crop, 1);
                Box(paper, "Tag", 25, 26, 54, 38, Ink);
                Label(paper, "Number", $"{slot:00}", 25, 26, 54, 38, 23, Cream, true, TextAnchor.MiddleCenter);
                Label(paper, "Day", $"День {Math.Max(1, data.day)}", 26, 250, 170, 50, 30, Ink, true);
                Label(paper, "Clock", $"{Clock(data)}  ·  {Weather(data)}", 184, 250, 181, 50, 20, Ink, false, TextAnchor.MiddleRight);
                Label(paper, "Stats", $"Заказов {data.completedOrders}   ·   {Duration(data)}", 26, 302, 346, 32, 20, Ink);
                Label(paper, "Task", notice ? "Резервная копия" : Activity(data),
                    26, 335, 346, 36, 21, Ink, true);
            }
            var verb = unavailable ? "Повторить" : data == null ? "Новая игра" : action ?? "Продолжить";
            card.targetGraphic = Label(root, "Action", verb, 0, 411, 392, 65, 29, Color.white, true, TextAnchor.MiddleCenter);
            card.colors = Palette();
        }
    }
}
