using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BORis
{
    [DefaultExecutionOrder(-500)]
    public sealed class WorkshopSaveMenu : MonoBehaviour
    {
        static readonly Color Cream = new(.98f, .94f, .84f);
        static readonly Color Amber = new(1f, .74f, .35f);
        static readonly Color Ink = new(.055f, .12f, .12f, .99f);
        WorkshopSession session;
        GameObject panel, toast, previousFocus;
        Button resume, save, exit;
        Text status, notice, summary, shortcuts;
        CursorLockMode previousCursor;
        bool previousVisibility, previousAudioPause, closing, leaving;
        float previousScale, dismissAt;

        public bool IsOpen { get; private set; }

        internal void Bind(WorkshopSession owner)
        {
            session = owner;
            var canvas = new GameObject("SaveCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<Canvas>().sortingOrder = 20000;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var veil = Box(canvas.transform, "Pause", 0, 0, 0, new Color(.01f, .04f, .04f, .69f));
            veil.anchorMin = Vector2.zero;
            veil.anchorMax = Vector2.one;
            panel = veil.gameObject;
            var page = Box(veil, "C-07", 0, 600, 510, Ink);
            Box(page, "Rule", 253, 600, 4, Amber);
            Line(page, "Header", 205, 20, Amber).text = "М А С Т Е Р С К А Я    C-07      /      П А У З А";
            summary = Line(page, "Shift", 146, 30, Cream);
            resume = Action(page, "ResumeWorkshop", 64, "Продолжить", Resume);
            save = Action(page, "SaveWorkshop", -4, "Сохранить", () => Save(false));
            exit = Action(page, "SaveAndLeave", -72, "Сохранить и выйти в меню", () => Save(true));
            Link(save, resume, exit);
            status = Line(page, "SaveStatus", -144, 19, Amber);
            shortcuts = Line(page, "Shortcuts", -210, 17, Cream);
            panel.SetActive(false);

            var banner = Box(canvas.transform, "QuickSave", -65, 604, 76, Ink);
            banner.anchorMin = banner.anchorMax = new Vector2(.5f, 1f);
            banner.GetComponent<Image>().raycastTarget = false;
            toast = banner.gameObject;
            notice = Line(banner, "QuickSaveStatus", 0, 20, Cream);
            toast.SetActive(false);
        }

        void Update()
        {
            if (leaving || closing) return;
            if (toast.activeSelf && Time.unscaledTime >= dismissAt) toast.SetActive(false);
            var keys = Keyboard.current;
            if (keys == null) return;
            if (IsOpen && (keys.escapeKey.wasPressedThisFrame || keys.pKey.wasPressedThisFrame)) Resume();
            else if (!IsOpen && keys.pKey.wasPressedThisFrame) Open();
            else if (keys.f5Key.wasPressedThisFrame) Save(false);
        }

        void Open()
        {
            IsOpen = true;
            GetComponent<InteractionController>().InterruptGesture();
            previousCursor = Cursor.lockState;
            previousVisibility = Cursor.visible;
            previousFocus = EventSystem.current?.currentSelectedGameObject;
            previousScale = Time.timeScale;
            previousAudioPause = AudioListener.pause;
            AudioListener.pause = true;
            Time.timeScale = 0;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            toast.SetActive(false);
            bool ready = session.IsProgressReady;
            save.interactable = ready;
            shortcuts.text = ready ? "P / Esc   Продолжить           F5   Сохранить" : "P / Esc   Продолжить";
            exit.GetComponentInChildren<Text>().text = ready ? "Сохранить и выйти в меню" : "В меню без сохранения";
            Link(resume, exit, ready ? save : exit);
            Link(exit, ready ? save : resume, resume);
            summary.text = ready ? $"День {session.Day}    /    {session.ActiveOrder?.ClientName ?? "Мастерская"}" : "Ошибка загрузки";
            status.text = !ready ? "Мастерская не загружена. При выходе файл останется без изменений."
                : session.LastSavedUtcTicks > 0
                ? $"Последняя запись   {new DateTime(session.LastSavedUtcTicks, DateTimeKind.Utc).ToLocalTime():dd.MM   HH:mm:ss}"
                : "Первая смена";
            panel.SetActive(true);
            resume.Select();
            WorkshopAudio.Play(WorkshopSound.UiClick, .15f);
        }

        void Resume() => closing = !leaving;

        // Keep gameplay and every input reader suspended through the click/key event.
        void LateUpdate()
        {
            if (!closing || Mouse.current?.leftButton.isPressed == true) return;
            closing = false;
            panel.SetActive(false);
            Restore();
            EventSystem.current?.SetSelectedGameObject(previousFocus);
        }

        void Restore()
        {
            IsOpen = false;
            AudioListener.pause = previousAudioPause;
            Time.timeScale = previousScale;
            Cursor.lockState = previousCursor;
            Cursor.visible = previousVisibility;
        }

        void OnDisable()
        {
            if (IsOpen) Restore();
        }

        void Save(bool leave)
        {
            if (leaving || closing) return;
            if (leave && !Application.CanStreamedLevelBeLoaded("main_menu"))
            {
                status.text = "Главное меню недоступно.";
                return;
            }
            string message = session.SaveStatus;
            bool saved = session.IsProgressReady && session.TrySaveNow(out message, leave);
            if (leave && (saved || !session.IsProgressReady))
            {
                leaving = true;
                SceneManager.LoadSceneAsync("main_menu");
                return;
            }
            if (saved) message = "Мастерская сохранена.";
            WorkshopAudio.Play(saved ? WorkshopSound.PaperLift : WorkshopSound.Hint, .19f);
            if (IsOpen) status.text = message;
            else
            {
                notice.text = message;
                notice.color = saved ? Cream : Amber;
                dismissAt = Time.unscaledTime + (saved ? 2f : 5f);
                toast.SetActive(true);
            }
        }

        static RectTransform Box(Transform parent, string name, float y, float width, float height, Color color)
        {
            var box = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            box.transform.SetParent(parent, false);
            box.rectTransform.anchoredPosition = Vector2.up * y;
            box.rectTransform.sizeDelta = new Vector2(width, height);
            box.color = color;
            return box.rectTransform;
        }

        static Text Line(Transform parent, string name, float y, int size, Color color)
        {
            var text = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
            text.transform.SetParent(parent, false);
            text.rectTransform.anchoredPosition = Vector2.up * y;
            text.rectTransform.sizeDelta = new Vector2(530, 66);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        static Button Action(Transform page, string name, float y, string label, UnityEngine.Events.UnityAction action)
        {
            var root = Box(page, name, y, 512, 58, Color.white);
            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = root.GetComponent<Image>();
            var palette = button.colors;
            palette.normalColor = new Color(.1f, .21f, .2f);
            palette.selectedColor = palette.highlightedColor = new Color(.35f, .27f, .15f);
            palette.pressedColor = new Color(.25f, .18f, .1f);
            button.colors = palette;
            button.onClick.AddListener(action);
            root.gameObject.AddComponent<UiSoundFeedback>();
            Line(root, "Caption", 0, 24, Cream).text = label;
            return button;
        }

        static void Link(Button button, Button up, Button down) => button.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down
        };
    }
}
