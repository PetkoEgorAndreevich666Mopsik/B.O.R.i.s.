using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BORis
{
    public sealed class SettingsMenu : MenuPage
    {
        [SerializeField] GameObject panel, menu;
        static readonly string[] Modes = { "Без рамки", "Полноэкранный", "Оконный" };
        static readonly string[] Quality = { "Низкое", "Среднее", "Высокое" };
        static readonly string[] Shadows = { "Выкл.", "Низкие", "Средние", "Высокие" };
        static readonly string[] Smoothing = { "Выкл.", "MSAA 2×", "MSAA 4×" };
        static readonly string[] Caps = { "30", "60", "120", "Без ограничения" };
        static readonly string[] Channels = { "Общая громкость", "Музыка", "Звуковые эффекты", "Окружение", "Голоса" };
        readonly List<Selectable> rows = new();
        readonly Button[] tabs = new Button[3];
        Button back, reset, apply;
        RectTransform page;
        Transform root;
        GameObject returnTo;
        WorkshopSettings draft;
        int tab;
        Text help;
        readonly List<Action> graphicsLabels = new();

        public static bool ToggleHoldEnabled => PlayerPrefs.GetInt(WorkshopSettings.Hold) == 1;
        internal bool IsOpen => page != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void RestorePreferences() => WorkshopSettings.Read().Apply();

        void Awake()
        {
            // The original scene still supplies the main menu's Open button.
            if (panel != null) panel.SetActive(false);
        }

        public void Open() => OpenFrom(menu, menu.transform.parent,
            Keyboard.current?.enterKey.wasPressedThisFrame == true ? menu.transform.Find("SettingsButton").gameObject : null);

        internal void OpenFrom(GameObject previous, Transform canvas, GameObject focus)
        {
            if (IsOpen) return;
            menu = previous;
            root = canvas;
            returnTo = focus;
            menu.SetActive(false);
            draft = WorkshopSettings.Read();
            Build(0);
        }

        void Clear()
        {
            WorkshopMix.StopPreview();
            if (!IsOpen) return;
            page.parent.gameObject.SetActive(false);
            Destroy(page.parent.gameObject);
            page = null;
            rows.Clear();
            graphicsLabels.Clear();
        }

        void Build(int index)
        {
            Clear();
            tab = index;
            var shade = Box(root, "SettingsOverlay", 0, 0, 0, 0, new Color(.025f, .07f, .07f, .46f));
            shade.raycastTarget = true;
            var rect = shade.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            page = Frame(rect, "Settings", 0, 0, 1600, 900);
            page.gameObject.SetActive(false);
            Center(page);
            Fit(page);
            Box(page, "Paper", 78, 63, 875, 777, new Color(.036f, .09f, .09f, .84f));
            Mark(page);
            Label(page, "Heading", "Настройки", 111, 111, 720, 85, 61, Cream, true);
            Tab(0, "DisplayTab", "Изображение", 115, 218);
            Tab(1, "SoundTab", "Звук", 363, 113);
            Tab(2, "GameTab", "Игровой процесс", 506, 263);
            Box(page, "Line", 115, 272, 792, 2, new Color(1, 1, 1, .22f));
            help = Label(page, "Explanation", "", 115, 691, 790, 58, 19, Muted);
            if (tab == 0) Display();
            else if (tab == 1) Sound();
            else Gameplay();

            back = Footer("BackButton", "Esc    Назад", 108, 142, Close);
            reset = Footer("ResetButton", "R    По умолчанию", 274, 220, ResetDraft);
            apply = Footer("ApplyButton", "Применить", 713, 193, Apply);
            apply.colors = new ColorBlock { normalColor = Gold, selectedColor = Cream, highlightedColor = Cream,
                pressedColor = Gold * .8f, colorMultiplier = 1, fadeDuration = .08f };
            for (int i = 0; i < 3; i++)
                Link(tabs[i], apply, rows[0], tabs[(i + 2) % 3], tabs[(i + 1) % 3]);
            for (int i = 0; i < rows.Count; i++)
                Link(rows[i], i > 0 ? rows[i-1] : tabs[tab], i < rows.Count-1 ? rows[i+1] : apply);
            Link(back, rows[^1], tabs[tab], apply, reset);
            Link(reset, rows[^1], tabs[tab], back, apply);
            Link(apply, rows[^1], tabs[tab], reset, back);
            page.gameObject.SetActive(true);
            Focus(rows[0]);
        }

        void Tab(int index, string name, string label, int x, int width)
        {
            var button = Control(page, name, x, 216, width, 55, () => Build(index));
            button.colors = RowColors();
            tabs[index] = button;
            var icon = Frame(button.transform, "Symbol", 3, 14, 27, 27).gameObject.AddComponent<SettingsIcon>();
            icon.raycastTarget = false;
            icon.tab = index;
            icon.color = tab == index ? Gold : Muted;
            Label(button.transform, "Caption", label, 40, 0, width - 40, 55, 24, icon.color, true);
            if (tab == index) Box(page, "ActiveTab", x, 270, width, 3, Gold);
        }

        Button Footer(string name, string text, int x, int width, UnityEngine.Events.UnityAction action)
        {
            var button = Control(page, name, x, 766, width, 55, action);
            button.colors = RowColors();
            bool primary = name == "ApplyButton";
            Label(button.transform, "Caption", text, 0, 0, width, 55, primary ? 25 : 20, primary ? Ink : Cream,
                primary, TextAnchor.MiddleCenter);
            return button;
        }

        void Display()
        {
            var sizes = WorkshopSettings.Sizes();
            if (!sizes.Contains(draft.size)) sizes.Add(draft.size);
            Choice("ScreenMode", "Режим экрана", () => Modes[draft.mode], n => draft.mode = Cycle(draft.mode, n, 3));
            Choice("Resolution", "Разрешение", () => $"{draft.size.x} × {draft.size.y}",
                n => draft.size = sizes[Cycle(sizes.IndexOf(draft.size), n, sizes.Count)]);
            Choice("Quality", "Качество графики", () => Quality[draft.quality], n =>
            {
                draft.SelectPreset(Cycle(draft.quality,n,3));
                foreach (var refresh in graphicsLabels) refresh();
                Info();
            });
            Box(page, "GraphicsPaper", 977, 273, 537, 307, new Color(.036f,.09f,.09f,.92f));
            Label(page,"GraphicsHeading","Детализация",1000,286,485,53,28,Cream,true);
            Choice("Shadows", "Тени", () => Shadows[draft.shadows], n => draft.shadows = Cycle(draft.shadows,n,4));
            Choice("AntiAliasing", "Сглаживание", () => Smoothing[draft.antiAliasing],
                n => draft.antiAliasing = Cycle(draft.antiAliasing,n,3));
            Switch("PostProcessing", "Постобработка", () => draft.postProcessing, value => draft.postProcessing = value);
            Choice("FrameRate", "Ограничение FPS", () => Caps[draft.fps], n => draft.fps = Cycle(draft.fps, n, 4));
            Switch("VSync", "Вертикальная синхронизация", () => draft.sync, value => { draft.sync = value; Info(); });
            Bar("Brightness", "Яркость", draft.brightness, n => { draft.brightness = n; draft.Preview(); });
            Info();
        }

        void Info() => help.text = draft.sync ? "Синхронизация с монитором имеет приоритет над пределом FPS."
            : Application.isEditor ? "В редакторе режим экрана и разрешение только сохраняются." : "";

        void Sound()
        {
            for (int i = 0; i < Channels.Length; i++)
            {
                int channel = i;
                Bar($"Volume{i}", Channels[i], Mathf.RoundToInt(100 * draft.volume[i]), n =>
                {
                    if (WorkshopMix.UsesBackground(channel)) WorkshopMix.StopPreview();
                    draft.volume[channel] = n * .01f;
                    draft.Preview();
                }, i);
            }
            help.text = WorkshopMix.MenuMusic
                ? "Общую громкость и музыку можно настроить по мелодии меню."
                : "У всех каналов, кроме общей громкости, есть звуковой пример.";
        }

        void Gameplay()
        {
            Bar("Sensitivity", "Чувствительность мыши", draft.sensitivity, n => draft.sensitivity = n);
            Bar("BenchMotion", "Движение камеры у верстака", draft.benchMotion, n => draft.benchMotion = n);
            Choice("HoldModeButton", "Взаимодействие", () => draft.toggle ? "Два нажатия" : "Удержание", _ => draft.toggle = !draft.toggle);
            Switch("Subtitles", "Субтитры", () => draft.subtitles, value => draft.subtitles = value);
            Choice("UiScale", "Масштаб интерфейса", () => $"{draft.scale}%", n =>
                draft.scale = Mathf.Clamp(draft.scale + 5 * n, 80, 150));
            Switch("ControlHints", "Подсказки управления", () => draft.hints, value => draft.hints = value);
            Switch("EasyLine", "Леска по одному витку", () => draft.easyLine, value => draft.easyLine = value);
            help.text = "При 0% камера не следует за движениями мастера.\n" +
                "Реплики без озвучки видны всегда. Советы по ремонту доступны по запросу.";
        }

        static int Cycle(int value, int step, int count) => (value + step + count) % count;

        Image Row(string name, string title)
        {
            bool detail = name is "Shadows" or "AntiAliasing" or "PostProcessing";
            // Seven gameplay rows share the same space above the footer.
            float height = tab == 2 ? 55 : 64;
            float y = detail ? 347 + 65 * (rows.Count - 3) : 294 + (height + 1) * (rows.Count - graphicsLabels.Count);
            if (detail)
            {
                var option = Box(page,name,996,y,499,64,Color.white);
                option.raycastTarget = true;
                Box(option.transform,"Line",5,62,489,2,new Color(.68f,.78f,.72f,.14f));
                Label(option.transform,"Title",title,9,0,211,64,22,Cream);
                return option;
            }
            var row = Box(page, name, 96, y, 812, height, Color.white);
            row.raycastTarget = true;
            Box(row.transform, "Line", 19, height-2, 792, 2, new Color(.68f, .78f, .72f, .14f));
            Label(row.transform, "Title", title, 19, 0, 435, height, 23, Cream);
            return row;
        }

        void Switch(string name, string label, Func<bool> read, Action<bool> write)
            => Choice(name, label, () => read() ? "Вкл." : "Выкл.", _ => write(!read()), read);

        void Choice(string name, string title, Func<string> read, Action<int> change, Func<bool> state = null)
        {
            var image = Row(name, title);
            var root = image.transform;
            float height = image.rectTransform.rect.height;
            bool detail = image.rectTransform.rect.width < 600;
            int offset = detail ? 313 : 0;
            var button = image.gameObject.AddComponent<SettingsChoice>();
            button.targetGraphic = image;
            button.colors = RowColors();
            button.gameObject.AddComponent<MenuFocus>();
            rows.Add(button);
            var value = Label(root, "Value", "", state == null ? 520-offset : 650-offset, 0, state == null ? 228 : 72,
                height, 22, Cream, true, TextAnchor.MiddleCenter);
            Image track = null, knob = null;
            if (state == null)
            {
                Label(root, "Previous", "‹", detail ? 209 : 470, -3, 40, height, 38, Muted);
                Label(root, "Next", "›", 779-offset, -3, 32, height, 38, Muted);
            }
            else
            {
                track = Box(root, "Track", 740-offset, height*.5f-13, 56, 26, Gold);
                knob = Box(root, "Knob", 743, height*.5f-10, 22, 20, Ink);
            }
            void Show()
            {
                value.text = read();
                if (state == null) return;
                track.color = state() ? Gold : Muted;
                Place(knob, (state() ? 771 : 743)-offset, height*.5f-10, 22, 20);
            }
            button.Step = n => { change(n); Show(); WorkshopAudio.Play(WorkshopSound.UiClick, .16f); };
            button.onClick.AddListener(() => button.Step(1));
            if (detail) graphicsLabels.Add(Show);
            Show();
        }

        void Bar(string name, string title, int value, Action<int> change, int channel = -1)
        {
            var row = Row(name, title);
            float height = row.rectTransform.rect.height;
            row.raycastTarget = false;
            var hit = Box(row.transform, "Bar", 458, 3, 270, height-6, Color.clear);
            hit.raycastTarget = true;
            var slider = hit.gameObject.AddComponent<Slider>();
            slider.targetGraphic = row;
            slider.colors = RowColors();
            slider.gameObject.AddComponent<MenuFocus>().channel = channel;
            rows.Add(slider);
            var track = Box(hit.transform, "Track", 12, height*.5f-6, 246, 5, new Color(.43f, .55f, .52f));
            var fill = Box(track.transform, "Fill", 0, 0, 0, 0, Gold);
            var knob = Box(track.transform, "Knob", 0, 0, 11, 18, Cream);
            fill.rectTransform.anchoredPosition = knob.rectTransform.anchoredPosition = Vector2.zero;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = knob.rectTransform;
            fill.rectTransform.sizeDelta = Vector2.zero;
            knob.rectTransform.sizeDelta = new Vector2(11,13);
            slider.maxValue = 100;
            slider.wholeNumbers = true;
            slider.value = value;
            string Format(int v) => name == "Sensitivity" ? v.ToString() : v + "%";
            var number = Label(row.transform, "Value", Format(value), 730, 0, 72, height, 22, Cream, true, TextAnchor.MiddleRight);
            slider.onValueChanged.AddListener(n => { change((int)n); number.text = Format((int)n); });
        }

        void ResetDraft()
        {
            draft = WorkshopSettings.Defaults();
            draft.Preview();
            Build(tab);
        }

        public void Apply()
        {
            if (!IsOpen) return;
            draft.Commit();
            Return();
        }

        public void Close()
        {
            if (!IsOpen) return;
            WorkshopSettings.Read().Preview();
            Return();
        }

        void Return()
        {
            Clear();
            menu.SetActive(true);
            Fit(menu.transform);
            EventSystem.current?.SetSelectedGameObject(returnTo);
        }

        void Update()
        {
            if (!IsOpen || Keyboard.current == null) return;
            var keys = Keyboard.current;
            if (keys.escapeKey.wasPressedThisFrame) Close();
            else if (keys.rKey.wasPressedThisFrame) ResetDraft();
            else if (keys.tabKey.wasPressedThisFrame) Build((tab + (keys.shiftKey.isPressed ? 2 : 1)) % 3);
            else if (EventSystem.current?.currentSelectedGameObject == null) Focus(rows[0]);
        }

        void OnDisable()
        {
            if (IsOpen) { WorkshopMix.StopPreview(); WorkshopSettings.Read().Preview(); }
        }
    }
}
