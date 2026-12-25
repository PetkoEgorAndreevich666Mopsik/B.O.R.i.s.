using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BORis
{
    public sealed partial class MainMenu : MenuPage
    {
        [SerializeField] string workshopScene = "CoastalWorkshop";
        [SerializeField] OrderDefinition firstOrder;
        [SerializeField] Button newGameButton, continueButton, legacyButton;
        [SerializeField] Text status;

        enum Page { Home, Load, Replace, Confirm, Credits, Quit }
        Page page;
        bool starting;
        int last, chosen;
        readonly WorkshopProgress[] saves = new WorkshopProgress[WorkshopProfiles.Count + 1];
        readonly string[] notices = new string[WorkshopProfiles.Count + 1];
        readonly List<Button> actions = new();
        Vector2 lastPointer;
        MenuAtmosphere atmosphere;
        RectTransform sheet;
        Button load, credits, settings, quit;
        Text summary, activity, history;
        bool hasLegacy;

        void Awake()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            lastPointer = Mouse.current?.position.ReadValue() ?? Vector2.zero;
            var legacy = new WorkshopProgressStore(WorkshopProgressStore.DefaultPath);
            hasLegacy = legacy.TryLoad(out var old, out _) && !string.IsNullOrEmpty(old?.activeOrder);
            Setup();
            Home();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            gameObject.AddComponent<CleanerBench>().Bind(newGameButton);
#endif
        }

        void Start() => Focus(actions[0]);

        void ReadSlots()
        {
            bool migrated = WorkshopProfiles.TryMigrate(out string message);
            last = WorkshopProfiles.LastSlot;
            for (int i = 1; i <= WorkshopProfiles.Count; i++)
            {
                var store = new WorkshopProgressStore(WorkshopProfiles.PathFor(i), 2);
                store.TryLoad(out saves[i], out notices[i]);
            }
            if (!migrated && saves[1] == null) notices[1] = message;
            status.text = message.Length > 0 ? message : notices[last];
        }

        void Home()
        {
            ReadSlots();
            Begin(Page.Home);
            Fit(home);
            bool available = saves[last] != null;
            bool any = false;
            for (int i = 1; i <= WorkshopProfiles.Count; i++)
                any |= saves[i] != null || notices[i].Length > 0;
            continueButton.gameObject.SetActive(available);
            load.gameObject.SetActive(any || hasLegacy);
            int top = available ? 282 : 318;
            foreach (Button button in new[] { continueButton, newGameButton, load, settings, credits, quit })
            {
                if (!button.gameObject.activeSelf) continue;
                Place(button, 96, top, 354, 54);
                actions.Add(button);
                top += available ? 58 : 63;
            }
            Summary(saves[last]);
            atmosphere.Show(saves[last]);
            Navigate(actions[0]);
        }

        void Begin(Page next)
        {
            page = next;
            actions.Clear();
            legacyButton.gameObject.SetActive(false);
            legacyButton.transform.SetParent(canvas.transform, false);
            if (sheet != null)
            {
                sheet.gameObject.SetActive(false);
                Destroy(sheet.gameObject);
            }
            home.gameObject.SetActive(next == Page.Home);
            if (next == Page.Home)
            {
                status.transform.SetAsLastSibling();
                status.rectTransform.anchoredPosition = new Vector2(218, 57);
                return;
            }
            status.text = "";
            sheet = Frame(canvas.transform, next.ToString(), 0, 0, 1600, 900);
            Center(sheet);
            Fit(sheet);
            status.rectTransform.anchoredPosition = new Vector2(0, next is Page.Load or Page.Replace ? 136 : 285);
            atmosphere.Show(saves[last], true);
            status.transform.SetAsLastSibling();
        }

        void Update()
        {
            if (starting) return;
            if (page == Page.Home)
            {
                status.gameObject.SetActive(home.gameObject.activeSelf);
                if (!home.gameObject.activeSelf) return;
            }
            var keys = Keyboard.current;
            if (keys?.escapeKey.wasPressedThisFrame == true && page != Page.Home)
            {
                Back();
                return;
            }
            var events = EventSystem.current;
            if (events == null) return;
            Vector2 pointer = Mouse.current?.position.ReadValue() ?? lastPointer;
            if (pointer != lastPointer)
            {
                lastPointer = pointer;
                var underMouse = actions.Find(b => RectTransformUtility.RectangleContainsScreenPoint(
                    (RectTransform)b.transform, pointer));
                events.SetSelectedGameObject(underMouse != null ? underMouse.gameObject : null);
            }
            if (events.currentSelectedGameObject == null && keys != null &&
                (keys.upArrowKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame ||
                 keys.rightArrowKey.wasPressedThisFrame || keys.leftArrowKey.wasPressedThisFrame ||
                 keys.enterKey.wasPressedThisFrame))
                Focus(actions[0]);
        }

        void Back()
        {
            atmosphere.Click();
            ReturnToPrevious();
        }

        void ReturnToPrevious()
        {
            if (page == Page.Confirm) Cards(true);
            else Home();
        }

        public void StartNewGame()
        {
            if (!CanEnter()) return;
            if (firstOrder == null || !firstOrder.IsValid)
            {
                status.text = "Новая игра недоступна. Проверьте первый заказ.";
                return;
            }
            if (workshopScene != "CoastalWorkshop")
            {
                Create(0);
                return;
            }
            ReadSlots();
            for (int i = 1; i <= WorkshopProfiles.Count; i++)
                if (saves[i] == null && notices[i].Length == 0) { Choose(i, false); return; }
            Cards(true);
        }

        void Cards(bool replace)
        {
            ReadSlots();
            Begin(replace ? Page.Replace : Page.Load);
            Heading(replace ? "Какую мастерскую заменить?" : "Выбор прохождения");
            for (int i = 1; i <= WorkshopProfiles.Count; i++)
            {
                int slot = i;
                actions.Add(Card(i, replace, () => Choose(slot, replace)));
            }
            if (!replace && hasLegacy)
            {
                legacyButton.transform.SetParent(sheet, false);
                Place(legacyButton, 1094, 800, 380, 54);
                legacyButton.gameObject.SetActive(true);
                actions.Add(legacyButton);
            }
            actions.Add(BackButton());
            KeyHints(sheet, true);
            Navigate(actions[(replace ? Math.Max(1, chosen) : last) - 1], true);
        }

        void Choose(int slot, bool replace)
        {
            if (!CanEnter()) return;
            string path = WorkshopProfiles.PathFor(slot);
            if (saves[slot] == null)
            {
                if (WorkshopProfiles.Occupied(path) || notices[slot].Length != 0)
                {
                    Cards(replace);
                    if (notices[slot].Length != 0) status.text = notices[slot];
                    return;
                }
                Create(slot);
                return;
            }
            if (!replace) { ContinueSlot(slot); return; }
            chosen = slot;
            Begin(Page.Confirm);
            Dialog($"Заменить мастерскую {slot:00}?", $"{DayAndWeather(saves[slot])}     /     {Activity(saves[slot])}",
                "Прогресс и резервные копии этой мастерской будут утрачены.", "Заменить", () =>
                {
                    var store = new WorkshopProgressStore(path, 2);
                    if (!store.TryLoad(out var current, out var reason) || current == null ||
                        JsonUtility.ToJson(current) != JsonUtility.ToJson(saves[slot]))
                    {
                        status.text = reason.Length > 0 ? "Запись недоступна. Проверьте доступ и повторите замену."
                            : "Запись изменилась. Выберите мастерскую заново.";
                        return;
                    }
                    Create(slot);
                });
        }

        void Create(int slot)
        {
            if (!CanEnter()) return;
            var fresh = new WorkshopProgress { version = 2, day = 1, nextOrder = firstOrder.OrderId, hasSolderingStation = true };
            string reason;
            bool saved = slot == 0
                ? new WorkshopProgressStore(WorkshopProgressStore.IntroductionPath, 2).TryReset(fresh, out reason)
                : WorkshopProfiles.TryEnter(slot, fresh, out reason);
            if (saved) EnterWorkshop(true, slot);
            else
            {
                if (slot != 0 && fresh.savedUtcTicks != 0 && new WorkshopProgressStore(WorkshopProfiles.PathFor(slot), 2)
                    .TryLoad(out var stored, out _) && stored?.savedUtcTicks == fresh.savedUtcTicks)
                {
                    Home();
                    reason = $"Мастерская {slot:00} создана. Откройте её через «Загрузить игру».";
                }
                status.text = reason;
            }
        }

        public void ContinueIntroduction() => ContinueSlot(last);

        void ContinueSlot(int slot)
        {
            if (!CanEnter()) return;
            if (!WorkshopProfiles.TrySelect(slot, out var reason)) { status.text = reason; return; }
            EnterWorkshop(true, slot, page == Page.Home && slot == last);
        }

        public void ContinueLegacyOrder()
        {
            if (!CanEnter(false)) return;
            var store = new WorkshopProgressStore(WorkshopProgressStore.DefaultPath);
            if (store.TryLoad(out var progress, out var reason) && !string.IsNullOrEmpty(progress?.activeOrder))
                EnterWorkshop(false);
            else status.text = reason.Length > 0 ? reason : "Прежний заказ недоступен.";
        }

        bool CanEnter(bool introduction = true)
        {
            if (starting) return false;
            if (Application.CanStreamedLevelBeLoaded(introduction ? workshopScene : "WorkshopPrototype")) return true;
            status.text = "Сцена мастерской недоступна.";
            return false;
        }

        void EnterWorkshop(bool introduction, int slot = 0, bool resume = false)
        {
            starting = true;
            canvas.GetComponent<GraphicRaycaster>().enabled = false;
            if (resume && workshopScene == "CoastalWorkshop")
            {
                WorkshopTransition.Begin(atmosphere, WorkshopProfiles.PathFor(slot), () =>
                {
                    starting = false;
                    canvas.GetComponent<GraphicRaycaster>().enabled = true;
                    status.text = "Запись недоступна. Выберите мастерскую заново.";
                    Focus(continueButton);
                });
                return;
            }
            StartCoroutine(LoadWorkshop(introduction, slot > 0 ? WorkshopProfiles.PathFor(slot) : null));
        }

        System.Collections.IEnumerator LoadWorkshop(bool introduction, string path)
        {
            if (!canvas.TryGetComponent<CanvasGroup>(out var group))
                group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            for (float t = 0; t < 1; t += Mathf.Min(.05f, Time.unscaledDeltaTime) / .24f)
            {
                atmosphere.FadeOut(Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            atmosphere.FadeOut(1);
            WorkshopSession.SelectMenuProfile(introduction, path);
            SceneManager.LoadSceneAsync(introduction ? workshopScene : "WorkshopPrototype");
        }

        public void Quit()
        {
            if (starting) return;
            Begin(Page.Quit);
            Dialog("Выйти из игры?", "Завершение сеанса", "Все сохранённые мастерские останутся доступны.", "Выйти", Exit);
        }

        internal static void Exit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
