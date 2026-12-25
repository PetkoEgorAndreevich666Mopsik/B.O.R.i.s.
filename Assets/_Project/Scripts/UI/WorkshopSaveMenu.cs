using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BORis
{
    [DefaultExecutionOrder(-500)]
    public sealed class WorkshopSaveMenu : MenuPage
    {
        WorkshopSession session;
        InteractionController interaction;
        SettingsMenu settings;
        RectTransform veil, home, sheet;
        GameObject previousFocus;
        CanvasGroup toast;
        RectTransform receipt;
        Image seal;
        Text savedAt;
        Button resume, save, options, load, controls, exit, quit, returnTo, first;
        Text status, notice, summary, order, stamp, shortcuts, error;
        CursorLockMode previousCursor;
        bool previousVisibility, previousAudioPause, closing, leaving;
        float previousScale, shownAt, dismissAt;
        Action back;

        public bool IsOpen { get; private set; }

        internal void Bind(WorkshopSession owner)
        {
            session = owner;
            interaction = GetComponent<InteractionController>();
            var canvas = new GameObject("SaveCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.GetComponent<Canvas>().sortingOrder = 20000;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            settings = canvas.AddComponent<SettingsMenu>();
            var shade = Box(canvas.transform, "Pause", 0, 0, 0, 0, new Color(.012f, .048f, .048f, .86f));
            shade.raycastTarget = true;
            veil = shade.rectTransform;
            veil.anchorMin = Vector2.zero;
            veil.anchorMax = Vector2.one;
            home = Page("C-07", "Пауза");
            Box(home, "MenuPaper", 77, 222, 525, 510, new Color(.038f, .105f, .105f, .88f));
            resume = Item(home, "ResumeWorkshop", "Продолжить", 248, Resume);
            save = Item(home, "SaveWorkshop", "Сохранить", 311, Save);
            load = Item(home, "LoadWorkshop", "Загрузить игру", 374, Slots);
            options = Item(home, "WorkshopSettings", "Настройки", 437,
                () => settings.OpenFrom(home.gameObject, veil, options.gameObject));
            controls = Item(home, "WorkshopControls", "Управление", 500, Controls);
            exit = Item(home, "SaveAndLeave", "Главное меню", 585, () => Leave(false));
            quit = Item(home, "QuitWorkshop", "Выход из игры", 648, () =>
                Confirm("Выйти из игры?", session.IsProgressReady ? "Перед выходом мастерская будет сохранена."
                    : "Файл мастерской останется без изменений.", "Выйти", quit, () => Leave(true)));
            Box(home, "Rule", 115, 571, 335, 1, Muted);
            Box(home, "Record", 785, 245, 664, 422, new Color(.067f, .152f, .15f, .94f));
            Box(home, "Accent", 785, 245, 664, 4, Gold);
            summary = Field(292, "Shift", "С М Е Н А");
            order = Field(403, "Order", "З А К А З");
            stamp = Field(514, "LastSave", "П О С Л Е Д Н Я Я    З А П И С Ь");
            status = Label(home, "SaveStatus", "", 785, 679, 670, 96, 23, Gold);
            shortcuts = Label(home, "Shortcuts", "", 115, 790, 925, 52, 21, Muted);
            veil.gameObject.SetActive(false);
            BuildReceipt(canvas.transform);
        }

        void BuildReceipt(Transform parent)
        {
            receipt = Frame(parent, "QuickSave", 0, 0, 324, 76);
            receipt.anchorMin = receipt.anchorMax = receipt.pivot = new Vector2(.5f, 1f);
            toast = receipt.gameObject.AddComponent<CanvasGroup>();
            toast.blocksRaycasts = toast.interactable = false;
            Box(receipt, "Shadow", 2, 4, 324, 76, new Color(0, 0, 0, .32f));
            Box(receipt, "Paper", 0, 0, 324, 76, Ink);
            Box(receipt, "Spine", 0, 0, 4, 76, Gold);
            seal = Box(receipt, "Saved", 21, 19, 38, 38, Gold);
            Box(seal.transform, "Check", 7, 21, 12, 4, Ink).transform.localRotation = Quaternion.Euler(0, 0, -45);
            Box(seal.transform, "Tick", 12, 17, 21, 4, Ink).transform.localRotation = Quaternion.Euler(0, 0, 45);
            notice = Label(receipt, "QuickSaveStatus", "", 75, 8, 243, 34, 22, Cream, true);
            savedAt = Label(receipt, "SavedAt", "", 75, 37, 243, 30, 18, Muted);
            receipt.gameObject.SetActive(false);
        }

        void AnimateReceipt()
        {
            float now = Time.unscaledTime;
            if (now >= dismissAt) { receipt.gameObject.SetActive(false); return; }
            float opacity = Mathf.SmoothStep(0, 1, Mathf.Min((now - shownAt) / .18f, (dismissAt - now) / .32f));
            toast.alpha = opacity;
            receipt.anchoredPosition = Vector2.down * (12 + 14 * opacity);
        }

        RectTransform Page(string name, string title)
        {
            var page = Frame(veil, name, 0, 0, 1600, 900);
            Center(page);
            Fit(page);
            Mark(page);
            Label(page, "Heading", title, 110, 114, 1370, 94, 61, Cream, true);
            return page;
        }

        Text Field(int y, string name, string title)
        {
            Label(home, name + "Label", title, 841, y, 510, 30, 17, Gold, true);
            return Label(home, name, "", 840, y + 30, 563, 64, 28, Cream);
        }

        Button Item(Transform root, string name, string title, int y, UnityEngine.Events.UnityAction action, int x = 96)
        {
            var button = Control(root, name, x, y, 450, 54, action);
            Style(button, title, 29);

            return button;
        }

        void Update()
        {
            if (leaving || closing || session.Epilogue != null && session.Epilogue.ShowingCredits) return;
            if (receipt.gameObject.activeSelf) AnimateReceipt();
            var keys = Keyboard.current;
            if (keys == null) return;
            bool escape = keys.escapeKey.wasPressedThisFrame;
            if (!IsOpen)
            {
                if (keys.pKey.wasPressedThisFrame || escape && interaction.CanPauseWithEscape) Open();
                else if (keys.f5Key.wasPressedThisFrame) Save();
                return;
            }
            if (keys.pKey.wasPressedThisFrame) Resume();
            else if (settings.IsOpen) return;
            else if (escape)
            {
                if (sheet != null) back();
                else Resume();
            }
            else if (keys.f5Key.wasPressedThisFrame && sheet == null) Save();
            else if (EventSystem.current?.currentSelectedGameObject == null) Focus(first);
        }

        void Open()
        {
            IsOpen = true;
            interaction.InterruptGesture();
            previousCursor = Cursor.lockState;
            previousVisibility = Cursor.visible;
            previousFocus = EventSystem.current?.currentSelectedGameObject;
            previousScale = Time.timeScale;
            previousAudioPause = AudioListener.pause;
            AudioListener.pause = true;
            Time.timeScale = 0;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            receipt.gameObject.SetActive(false);
            veil.gameObject.SetActive(true);
            bool ready = session.IsProgressReady;
            save.interactable = ready;
            shortcuts.text = ready ? "P  /  Esc     Продолжить             F5     Сохранить" : "P  /  Esc     Продолжить";
            ((Text)exit.targetGraphic).text = ready ? "Главное меню" : "В меню без сохранения";
            status.text = ready ? "При выходе в меню игра сохранится." : "Ошибка загрузки. Файл останется без изменений.";
            var buttons = new List<Button> { resume, save, load, options, controls, exit, quit };
            buttons.RemoveAll(button => !button.interactable);
            for (int i = 0; i < buttons.Count; i++)
                Link(buttons[i], buttons[(i + buttons.Count - 1) % buttons.Count], buttons[(i + 1) % buttons.Count]);
            var weather = FindAnyObjectByType<CoastalWeather>();
            int mins = weather == null ? 0 : (int)(weather.Hour * 60);
            summary.text = ready ? $"День {session.Day}     /     {mins / 60:00}:{mins % 60:00}     /     Выполнено  {session.CompletedOrders}" : "Ошибка загрузки";
            order.text = !ready ? "—" : session.ActiveOrder != null ? session.ActiveOrder.ClientName + "    ·    " + (session.IsIntroductionPending ? "C-07" : session.ActiveOrder.OrderId)
                : session.Ending != ShiftEnding.None ? ShiftEpilogue.Activity(session.Ending)
                : session.IsIntroductionPending ? "Первая смена" : "Приём открыт";
            RefreshStamp();
            returnTo = resume;
            Home();
            WorkshopAudio.Play(WorkshopSound.UiClick, .15f);
        }

        void RefreshStamp() => stamp.text = session.LastSavedUtcTicks > 0
            ? new DateTime(session.LastSavedUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy     /     HH:mm:ss")
            : "Записей пока нет";

        void Home()
        {
            ClearSheet();
            Fit(home);
            home.gameObject.SetActive(true);
            Focus(first = returnTo);
        }

        void ClearSheet()
        {
            if (sheet == null) return;
            sheet.gameObject.SetActive(false);
            Destroy(sheet.gameObject);
            sheet = null;
        }

        void Begin(string title, Button source, Action cancel = null)
        {
            ClearSheet();
            returnTo = source;
            back = cancel ?? Home;
            home.gameObject.SetActive(false);
            sheet = Page("PausePage", title);
            error = Label(sheet, "Problem", "", 112, 525, 1152, 76, 22, Gold);
        }

        void Controls()
        {
            Begin("Управление", controls);
            bool bob = session.BobState != null;
            Section(115, "В МАСТЕРСКОЙ", new[]
            {
                ("W A S D", "Двигаться"), ("Мышь", "Осмотреться"), ("ЛКМ", "Взаимодействовать"),
                ("Tab", "Планшет и журнал"), ("F5", "Сохранить"), ("P", "Пауза в любой момент")
            });
            if (session.ZhuzhaState != null) Section(812, "ЩЁТКИ ЖУЖИ", new[]
            {
                ("ЛКМ", "Взять деталь или прокрутить диск"),
                ("ПКМ  /  R", "Повернуть  /  Выровнять камеру"),
                ("Ручка", "Потянуть вбок, обратно — за колесо"),
                session.TweezersOnBench ? ("1  /  3", "Щётка для чистки  /  Пинцет") : ("1", "Щётка для чистки"),
                ("Пробел", "Кнопка проверки на верстаке"),
                ("Esc", "Прервать действие или выйти")
            });
            else if (bob) Section(812, "ПОДНОС БОБА", new[]
            {
                ("ЛКМ", SettingsMenu.ToggleHoldEnabled ? "Взять и поставить за два нажатия" : "Удерживать для переноса и крепежа"),
                ("ПКМ", "Повернуть, колесо — приблизить"),
                ("Рычаг", "Поднять или опустить опору"),
                ("Пробел", "Проверить поднос или привод"),
                ("E  /  F", "Стенд с приводом  /  Общий вид"),
                ("Esc", "Отменить действие или выйти")
            });
            else Section(812, "ЗА ВЕРСТАКОМ", new[]
            {
                ("ЛКМ", SettingsMenu.ToggleHoldEnabled ? "Взять и отпустить за два нажатия" : "Удерживать для захвата"),
                ("ПКМ", "Повернуть"), ("Колесо", "Приблизить или отдалить"),
                ("1", "Взять или убрать щётку"),
                ("R", "Выровнять"),
                ("Esc", "Отменить действие или выйти")
            });
            Focus(first = Item(sheet, "BackToPause", "Esc     Назад", 790, Home));
        }

        void Section(int x, string heading, (string key, string action)[] lines)
        {
            Box(sheet, "Paper", x - 22, 223, 664, 516, new Color(.038f, .105f, .105f, .9f));
            Label(sheet, "Title", heading, x, 247, 630, 42, 22, Gold, true);
            int y = 309;
            foreach (var (key, action) in lines)
            {
                Box(sheet, "Line", x, y, 620, 1, new Color(1, 1, 1, .26f));
                Label(sheet, "Key", key, x, y, 156, 64, 22, Gold, true);
                Label(sheet, "Action", action, x + 161, y, 456, 64, 23, Cream);
                y += 68;
            }
        }

        void Slots()
        {
            Begin("Загрузить игру", load);
            var cancel = Item(sheet, "BackToPause", "Esc     Назад", 790, Home);
            var choices = new List<Button>();
            for (int i = 1; i <= WorkshopProfiles.Count; i++)
            {
                int slot = i;
                var store = new WorkshopProgressStore(WorkshopProfiles.PathFor(i), 2);
                store.TryLoad(out var data, out var note);
                bool current = session.SavePath == store.FilePath;
                var card = Control(sheet, "Slot" + i, 0, 0, 392, 490, () =>
                {
                    if (data == null) { Slots(); return; }
                    string message = current ? "Изменения после этой записи будут потеряны."
                        : session.IsProgressReady ? "Перед переходом текущая мастерская будет сохранена."
                        : "Недоступная мастерская останется без изменений.";
                    Confirm($"Загрузить мастерскую {slot:00}?", message, "Загрузить", load,
                        () => Load(slot, data), Slots);
                });
                DrawCard(card, slot, data, note.Length > 0, current ? "Заново из записи" : "Загрузить");
                if (data == null && note.Length == 0)
                {
                    ((Text)card.targetGraphic).text = "";
                    card.interactable = false;
                }
                else choices.Add(card);
            }
            for (int i = 0; i < choices.Count; i++)
                Link(choices[i], cancel, cancel, choices[(i+choices.Count-1)%choices.Count], choices[(i+1)%choices.Count]);
            first = choices.Count > 0 ? choices[0] : cancel;
            Link(cancel, first, first);
            Focus(first);
        }

        void Confirm(string title, string message, string verb, Button source, UnityEngine.Events.UnityAction confirm, Action cancel = null)
        {
            Begin(title, source, cancel);
            Box(sheet, "Document", 114, 280, 1152, 225, Ink);
            Label(sheet, "Warning", message, 161, 313, 1040, 148, 30, Cream);
            var no = Item(sheet, "CancelButton", "Отмена", 775, () => back());
            var yes = Item(sheet, "ConfirmButton", verb, 775, confirm, 571);
            Link(no, yes, yes, yes, yes);
            Link(yes, no, no, no, no);
            Focus(first = no);
        }

        void Load(int slot, WorkshopProgress expected)
        {
            if (leaving || closing) return;
            var store = new WorkshopProgressStore(WorkshopProfiles.PathFor(slot), 2);
            if (!Application.CanStreamedLevelBeLoaded("CoastalWorkshop") || !store.TryLoad(out var data, out _)
                || data == null || JsonUtility.ToJson(data) != JsonUtility.ToJson(expected))
            {
                error.text = "Запись изменилась или недоступна. Выберите мастерскую заново.";
                return;
            }
            if (!session.TryLoadSlot(slot, out var reason))
            {
                RefreshStamp();
                error.text = reason;
                return;
            }
            leaving = true;
            SceneManager.LoadSceneAsync("CoastalWorkshop");
        }

        void Leave(bool application)
        {
            if (leaving || closing) return;
            Text feedback = application ? error : status;
            if (!application && !Application.CanStreamedLevelBeLoaded("main_menu"))
            {
                feedback.text = "Главное меню недоступно.";
                return;
            }
            if (session.IsProgressReady && !session.TrySaveNow(out var reason, true))
            {
                feedback.text = reason;
                WorkshopAudio.Play(WorkshopSound.Hint, .19f);
                return;
            }
            leaving = true;
            if (application) MainMenu.Exit();
            else SceneManager.LoadSceneAsync("main_menu");
        }

        void Resume()
        {
            if (leaving) return;
            if (settings.IsOpen) settings.Close();
            ClearSheet();
            closing = true;
        }

        // Keep gameplay suspended through the entire press, including release.
        void LateUpdate()
        {
            if (!closing || Mouse.current?.leftButton.isPressed == true) return;
            closing = false;
            veil.gameObject.SetActive(false);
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

        void Save()
        {
            if (leaving || closing) return;
            bool saved = session.TrySaveNow(out string message);
            if (saved) message = "Мастерская сохранена";
            WorkshopAudio.Play(saved ? WorkshopSound.PaperLift : WorkshopSound.Hint, saved ? .38f : .19f);
            if (IsOpen)
            {
                status.text = saved ? "Сохранено. Можно продолжать работу." : message;
                RefreshStamp();
            }
            else
            {
                seal.gameObject.SetActive(saved);
                savedAt.gameObject.SetActive(saved);
                if (saved)
                {
                    Place(notice, 75, 8, 243, 34);
                    var time = new DateTime(session.LastSavedUtcTicks, DateTimeKind.Utc).ToLocalTime();
                    savedAt.text = $"День {session.Day}    ·    {time:HH:mm:ss}";
                }
                else
                {
                    Place(notice, 16, 3, 296, 70);
                    if (session.IsProgressReady) message = "Не удалось сохранить игру. Повторите попытку.";
                }
                notice.text = message;
                notice.fontSize = saved ? 22 : 18;
                notice.fontStyle = saved ? FontStyle.Bold : FontStyle.Normal;
                notice.color = saved ? Cream : Gold;
                receipt.localScale = Vector3.one * Mathf.Clamp(GameplaySettings.UiScale / 100f, .9f, 1.3f);
                shownAt = Time.unscaledTime - (receipt.gameObject.activeSelf ? .18f : 0);
                dismissAt = Time.unscaledTime + (saved ? 2f : 5f);
                receipt.gameObject.SetActive(true);
                AnimateReceipt();
            }
        }
    }
}
