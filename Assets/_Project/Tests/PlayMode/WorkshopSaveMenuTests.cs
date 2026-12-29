using System.Collections;
using System.IO;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class WorkshopSaveMenuTests
{
    readonly InputTestFixture input = new();
    WorkshopSession session;
    WorkshopSaveMenu menu;

    [UnitySetUp]
    public IEnumerator OpenWorkshop()
    {
        Assert.That(System.Environment.GetEnvironmentVariable("BORIS_SAVE_PATH"), Is.Not.Null.And.Not.Empty);
        input.Setup();
        InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        menu = Object.FindAnyObjectByType<WorkshopSaveMenu>();
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.IsProgressReady, Is.True, session.SaveStatus);
        session.Arrival.SkipPrelude();
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator CloseWorkshop()
    {
        if (SceneManager.GetActiveScene().name != "main_menu")
            yield return SceneManager.LoadSceneAsync("main_menu");
        Time.timeScale = 1;
        AudioListener.pause = false;
        input.TearDown();
    }

    IEnumerator Tap(Key key)
    {
        var button = Keyboard.current[key];
        PlayInput.Set(button, true);
        yield return new WaitUntil(() => button.isPressed, System.TimeSpan.FromSeconds(2),
            () => Assert.Fail("Missing press " + key));
        yield return null;
        PlayInput.Set(button, false);
        yield return new WaitUntil(() => !button.isPressed, System.TimeSpan.FromSeconds(2),
            () => Assert.Fail("Missing release " + key));
        yield return null;
    }

    static void Click(string name) => ExecuteEvents.Execute(GameObject.Find(name),
        new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
        ExecuteEvents.pointerClickHandler);

    [UnityTest]
    public IEnumerator QuickSaveAndPauseBlockMovementAndPreserveTheCamera()
    {
        yield return Tap(Key.F5);
        var store = new WorkshopProgressStore(session.SavePath, 2);
        Assert.That(store.TryLoad(out var state, out var reason), Is.True, reason);
        Assert.That(state.savedUtcTicks, Is.EqualTo(session.LastSavedUtcTicks).And.Positive);
        Assert.That(GameObject.Find("QuickSaveStatus").GetComponent<Text>().text, Does.Contain("сохранена"));
        yield return new WaitForSecondsRealtime(.23f);
        var receipt = GameObject.Find("QuickSave").GetComponent<CanvasGroup>();
        Assert.That(receipt.alpha, Is.EqualTo(1));
        Assert.That(receipt.blocksRaycasts, Is.False);
        Assert.That(GameObject.Find("SavedAt").GetComponent<Text>().text, Does.Contain(
            new System.DateTime(state.savedUtcTicks, System.DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss")));
        Capture("saved");
        var cursor = Cursor.lockState;
        yield return Tap(Key.P);
        Assert.That(receipt.gameObject.activeSelf, Is.False);
        Assert.That(menu.IsOpen && AudioListener.pause, Is.True);
        Assert.That(Time.timeScale, Is.Zero);
        Assert.That(Cursor.visible, Is.True);
        var view = Object.FindAnyObjectByType<PlayerController>().View;
        var eye = view.transform.position;
        var rotation = view.transform.rotation;
        double play = session.PlaySeconds;
        yield return Tap(Key.W);
        yield return new WaitForSecondsRealtime(.22f);
        Assert.That(session.PlaySeconds, Is.EqualTo(play));
        Assert.That(view.transform.position, Is.EqualTo(eye));
        Assert.That(view.transform.rotation, Is.EqualTo(rotation));
        Click("SaveWorkshop");
        Assert.That(store.TryLoad(out state, out reason), Is.True, reason);
        Assert.That(state.playSeconds, Is.EqualTo(play).Within(.001));
        MainMenuFlowTests.SaveFrame(view, GameObject.Find("Pause/C-07/SaveStatus")
            .GetComponent<Text>(), "pause", true);
        yield return Tap(Key.Escape);
        Assert.That(menu.IsOpen || AudioListener.pause, Is.False);
        Assert.That(Time.timeScale, Is.EqualTo(1));
        Assert.That(Cursor.lockState, Is.EqualTo(cursor));
        yield return Tap(Key.P);
        Click("ResumeWorkshop");
        yield return null;
        Assert.That(menu.IsOpen, Is.False);
    }

    [UnityTest]
    public IEnumerator FailedQuickSaveKeepsTheOldFileAndRetriesWithoutStacking()
    {
        yield return Tap(Key.F5);
        var file = session.SavePath;
        var saved = File.ReadAllBytes(file);
        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
            yield return Tap(Key.F5);
        Assert.That(File.ReadAllBytes(file), Is.EqualTo(saved));
        var label = GameObject.Find("QuickSaveStatus").GetComponent<Text>();
        Assert.That(label.text, Does.Contain("Не удалось"));
        Assert.That(GameObject.Find("SavedAt"), Is.Null);
        Capture("save-error");
        yield return Tap(Key.F5);
        Assert.That(label.text, Does.Contain("сохранена"));
        Assert.That(GameObject.Find("SavedAt"), Is.Not.Null);
        Assert.That(GameObject.Find("QuickSave").GetComponentsInChildren<Text>().Length, Is.EqualTo(2));
        yield return new WaitForSecondsRealtime(2.15f);
        Assert.That(label.gameObject.activeInHierarchy, Is.False);
    }

    [UnityTest]
    public IEnumerator UnreadableSaveCanReturnToMenuWithoutOverwritingIt()
    {
        string path = session.SavePath;
        yield return SceneManager.LoadSceneAsync("main_menu");
        var store = new WorkshopProgressStore(path, 2);
        Assert.That(store.TryReset("missing-order", out var reason), Is.True, reason);
        var original = File.ReadAllBytes(path);
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        Assert.That(Object.FindAnyObjectByType<WorkshopSession>().IsProgressReady, Is.False);
        yield return Tap(Key.P);
        Assert.That(GameObject.Find("SaveWorkshop").GetComponent<Button>().interactable, Is.False);
        Assert.That(GameObject.Find("SaveAndLeave").GetComponentInChildren<Text>().text, Does.Contain("без сохранения"));
        Click("SaveAndLeave");
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "main_menu",
            System.TimeSpan.FromSeconds(15), () => Assert.Fail("An unloaded workshop could not be closed"));
        Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
    }

    [UnityTest]
    public IEnumerator SaveAndLeaveRequiresSuccessfulWriteAndAllowsRetry()
    {
        yield return Tap(Key.F5);
        yield return Tap(Key.P);
        Assert.That(menu.IsOpen, Is.True, "Open before the file lock");
        var saved = File.ReadAllBytes(session.SavePath);
        using (new FileStream(session.SavePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Click("SaveAndLeave");
        yield return null;
        Assert.That(menu.IsOpen, Is.True);
        Assert.That(GameObject.Find("Pause/C-07/SaveStatus").GetComponent<Text>().text, Does.Contain("Не удалось"));
        Assert.That(File.ReadAllBytes(session.SavePath), Is.EqualTo(saved));
        Click("SaveAndLeave");
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "main_menu",
            System.TimeSpan.FromSeconds(15), () => Assert.Fail("Could not return to the main menu"));
        yield return null;
        Assert.That(AudioListener.pause, Is.False);
        Assert.That(Time.timeScale, Is.EqualTo(1));
        Assert.That(WorkshopProfiles.LastSlot, Is.EqualTo(1));
    }

    void Capture(string name)
    {
        var canvas = GameObject.Find("SaveCanvas").GetComponent<Canvas>();
        Canvas.ForceUpdateCanvases();
        foreach (Text text in canvas.GetComponentsInChildren<Text>())
            if (!string.IsNullOrEmpty(text.text))
                Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 2), text.name + " " + text.text);
        MainMenuFlowTests.SaveFrame(Object.FindAnyObjectByType<PlayerController>().View,
            canvas.GetComponentInChildren<Text>(), name, true);
    }

    [UnityTest]
    public IEnumerator FreeEscapeControlsAndSharedSettingsRememberAppliedValues()
    {
        using var preferences = new SettingsSnapshot();
        yield return Tap(Key.Escape);
        Assert.That(menu.IsOpen, Is.True);
        Click("WorkshopControls");
        yield return null;
        Assert.That(GameObject.Find("ToolIconCredit"), Is.Null);
        Capture("controls");
        yield return Tap(Key.Escape);
        Assert.That(menu.IsOpen, Is.True);
        Click("WorkshopSettings");
        yield return Tap(Key.Tab);
        var master = GameObject.Find("Volume0").GetComponentInChildren<Slider>();
        float before = AudioListener.volume;
        master.value = 23;
        Assert.That(AudioListener.volume, Is.EqualTo(.23f).Within(.001f));
        yield return Tap(Key.Escape);
        Assert.That(menu.IsOpen, Is.True);
        Assert.That(AudioListener.volume, Is.EqualTo(before).Within(.001f));
        Click("WorkshopSettings");
        Click("SoundTab");
        for (int i = 0; i < 5; i++) GameObject.Find("Volume" + i).GetComponentInChildren<Slider>().value = 35 + i;
        Click("GameTab");
        bool toggle = SettingsMenu.ToggleHoldEnabled, captions = GameplaySettings.Subtitles, hints = RepairHUD.ShowControlHints;
        GameObject.Find("Sensitivity").GetComponentInChildren<Slider>().value = 72;
        Click("HoldModeButton");
        Click("Subtitles");
        Click("ControlHints");
        int scale = GameplaySettings.UiScale;
        Click("UiScale");
        yield return null;
        Capture("pause-game");
        Click("ApplyButton");
        Assert.That(Time.timeScale, Is.Zero);
        Assert.That(GameplaySettings.Sensitivity, Is.EqualTo(72));
        Assert.That(GameplaySettings.UiScale, Is.EqualTo(Mathf.Min(150, scale + 5)));
        Assert.That(SettingsMenu.ToggleHoldEnabled, Is.Not.EqualTo(toggle));
        Assert.That(GameplaySettings.Subtitles, Is.Not.EqualTo(captions));
        Assert.That(RepairHUD.ShowControlHints, Is.Not.EqualTo(hints));
        yield return Tap(Key.P);
        Assert.That(menu.IsOpen, Is.False);
        yield return Tap(Key.P);
        Click("WorkshopSettings");
        Click("GameTab");
        Assert.That(GameObject.Find("Sensitivity").GetComponentInChildren<Slider>().value, Is.EqualTo(72));
        yield return Tap(Key.R);
        Click("GameTab");
        Assert.That(GameObject.Find("Sensitivity").GetComponentInChildren<Slider>().value, Is.EqualTo(50));
        yield return Tap(Key.P);
        Assert.That(GameplaySettings.Sensitivity, Is.EqualTo(72));
        Assert.That(menu.IsOpen, Is.False);
        yield return Tap(Key.P);
        Click("SaveAndLeave");
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "main_menu",
            System.TimeSpan.FromSeconds(15), () => Assert.Fail("Returning to the title timed out"));
        yield return null;
        Click("SettingsButton");
        Click("SoundTab");
        for (int i = 0; i < 5; i++)
            Assert.That(GameObject.Find("Volume" + i).GetComponentInChildren<Slider>().value, Is.EqualTo(35 + i));
        Click("BackButton");
    }

    [UnityTest]
    public IEnumerator LoadRequiresConfirmationAndSwitchesOnlyAfterSuccessfulCheckpoint()
    {
        yield return Tap(Key.F5);
        var path = session.SavePath;
        var second = new WorkshopProgressStore(WorkshopProfiles.PathFor(2), 2);
        Assert.That(second.TryReset(new WorkshopProgress { version = 2, day = 6, nextOrder = "A-001", balance = 77 },
            out var reason), Is.True, reason);
        byte[] other = File.ReadAllBytes(second.FilePath);
        Assert.That(WorkshopProfiles.TrySelect(1, out reason), Is.True, reason);
        yield return Tap(Key.P);
        Click("LoadWorkshop");
        yield return null;
        Capture("pause-load");
        Assert.That(GameObject.Find("Slot3").GetComponent<Button>().interactable, Is.False);
        Click("Slot2");
        Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("CancelButton"));
        yield return Tap(Key.Escape);
        Click("Slot2");
        yield return null;
        Capture("pause-confirm");
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            Click("ConfirmButton");
        Assert.That(GameObject.Find("Problem").GetComponent<Text>().text, Does.Contain("Не удалось"));
        Assert.That(WorkshopProfiles.LastSlot, Is.EqualTo(1));
        Assert.That(menu.IsOpen, Is.True);
        Assert.That(File.ReadAllBytes(second.FilePath), Is.EqualTo(other));
        Click("ConfirmButton");
        yield return new WaitUntil(() => session == null, System.TimeSpan.FromSeconds(15),
            () => Assert.Fail("Switch remained blocked after releasing the save"));
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.IsProgressReady && session.Day == 6 && session.Balance == 77, Is.True, session.SaveStatus);
        Assert.That(WorkshopProfiles.LastSlot, Is.EqualTo(2));
        Assert.That(Time.timeScale, Is.EqualTo(1f));
        Assert.That(AudioListener.pause, Is.False);
        var previous = new WorkshopProgressStore(path, 2);
        Assert.That(previous.TryLoad(out var old, out reason) && old.day == 1, Is.True, reason);
    }

    [UnityTest]
    public IEnumerator ReloadDoesNotOverwriteTheSelectedSaveAndQuitCanBeCancelled()
    {
        yield return Tap(Key.F5);
        var path = session.SavePath;
        var original = File.ReadAllBytes(path);
        yield return Tap(Key.P);
        Click("QuitWorkshop");
        yield return null;
        Capture("pause-quit");
        yield return Tap(Key.Escape);
        Click("LoadWorkshop");
        Click("Slot1");
        Click("CancelButton");
        yield return Tap(Key.Escape);
        Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
        Click("LoadWorkshop");
        Click("Slot1");
        Click("ConfirmButton");
        yield return new WaitUntil(() => session == null, System.TimeSpan.FromSeconds(15),
            () => Assert.Fail("Reload timed out"));
        yield return null;
        Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
        Assert.That(Object.FindAnyObjectByType<WorkshopSession>().IsProgressReady, Is.True);
    }

    [UnityTest]
    public IEnumerator PauseDuringScrewTurnBlocksReleaseAndKeepsTheWorkbenchView()
    {
        using var prefs = new SettingsSnapshot();
        PlayerPrefs.SetInt("BORis.Input.ToggleHold", 0);
        var path = session.SavePath;
        yield return SceneManager.LoadSceneAsync("main_menu");
        var store = new WorkshopProgressStore(path, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "boris-introduction", activeOrder = "boris-introduction",
            activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true,
            introductionAtWorkbench = true
        }, out string reason), Is.True, reason);
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        session.Arrival.SkipPrelude();
        var player = Object.FindAnyObjectByType<PlayerController>();
        var interaction = player.GetComponent<InteractionController>();
        menu = player.GetComponent<WorkshopSaveMenu>();
        var mat = GameObject.Find("ServiceMat").GetComponent<Collider>();
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = mat.bounds.center - Vector3.forward * 1.45f - Vector3.up * 1.05f;
        body.enabled = true;
        MainMenuFlowTests.LookAt(player, mat.bounds.center - Vector3.forward * .2f);
        yield return null;
        yield return PlayInput.Click();
        yield return new WaitForSecondsRealtime(1.3f);
        Assert.That(interaction.IsAtWorkbench, Is.True);
        var screw = interaction.Robot.Cover.Screws[0];
        var mouse = Mouse.current;
        Vector2 point = player.View.WorldToScreenPoint(screw.transform.position);
        PlayInput.Move(mouse, point);
        yield return null;
        yield return null;
        Assert.That(interaction.PointedScrew, Is.SameAs(screw));
        PlayInput.Set(mouse.leftButton, true);
        yield return PlayInput.WaitForThread(interaction.Screwdriver);
        yield return new WaitForSecondsRealtime(.14f);
        Assert.That(interaction.Screwdriver.IsTurning && !screw.IsTight, Is.True);
        yield return Tap(Key.P);
        Assert.That(menu.IsOpen && !interaction.Screwdriver.IsTurning, Is.True);
        float held = screw.Tightness;
        var pose = player.View.transform.rotation;
        var position = player.View.transform.position;
        PlayInput.Set(mouse.leftButton, false);
        yield return new WaitForSecondsRealtime(.25f);
        Capture("pause-tool");
        Assert.That(screw.Tightness, Is.EqualTo(held));
        Assert.That(GameObject.Find("Order").GetComponent<Text>().text, Does.Contain("C-07"));
        PlayInput.Set(mouse.leftButton, true);
        yield return null;
        yield return null;
        Click("ResumeWorkshop");
        yield return null;
        Assert.That(menu.IsOpen, Is.True, "Keep the simulation frozen until release");
        PlayInput.Set(mouse.leftButton, false);
        yield return null;
        yield return null;
        Assert.That(menu.IsOpen, Is.False);
        Assert.That(interaction.IsAtWorkbench && !interaction.Screwdriver.IsTurning, Is.True);
        Assert.That(screw.Tightness, Is.EqualTo(held));
        Assert.That(player.View.transform.position, Is.EqualTo(position));
        Assert.That(Quaternion.Angle(player.View.transform.rotation, pose), Is.LessThan(.05f));
        yield return Tap(Key.Escape);
        Assert.That(!interaction.IsAtWorkbench && !menu.IsOpen, Is.True);
    }

    [UnityTest]
    public IEnumerator ImageSettingsApplyAcrossPagesAndRevertPreview()
    {
        using var prefs = new SettingsSnapshot();
        yield return Tap(Key.P);
        Click("WorkshopSettings");
        Click("ResetButton");
        Click("ScreenMode");
        Click("Resolution");
        string size = GameObject.Find("Resolution/Value").GetComponent<Text>().text;
        Click("Quality");
        Click("FrameRate");
        var brightness = GameObject.Find("Brightness").GetComponentInChildren<Slider>();
        brightness.value = 18;
        var exposure = GameObject.Find("DisplayBrightness/Exposure").GetComponent<Image>();
        Assert.That(exposure.enabled && !exposure.raycastTarget && exposure.color.a > .1f);
        Click("ApplyButton");
        yield return null;
        Assert.That(PlayerPrefs.GetInt("BORis.Display.Mode"), Is.EqualTo(1));
        Assert.That(PlayerPrefs.GetInt("BORis.Display.Quality"), Is.Zero);
        Assert.That(Camera.main.allowMSAA, Is.False);
        Assert.That(PlayerPrefs.GetInt("BORis.Display.Brightness"), Is.EqualTo(18));
        Assert.That(QualitySettings.renderPipeline.name, Does.Contain("Clone"));
        Assert.That(QualitySettings.vSyncCount, Is.Zero);
        Assert.That(Application.targetFrameRate, Is.EqualTo(30));
        Click("WorkshopSettings");
        Assert.That(GameObject.Find("Resolution/Value").GetComponent<Text>().text, Is.EqualTo(size));
        Assert.That(GameObject.Find("Brightness").GetComponentInChildren<Slider>().value, Is.EqualTo(18));
        Click("Quality");
        Click("VSync");
        Click("ApplyButton");
        yield return null;
        Assert.That(PlayerPrefs.GetInt("BORis.Display.Quality"), Is.EqualTo(1));
        Assert.That(Camera.main.allowMSAA, Is.True);
        Assert.That(QualitySettings.vSyncCount, Is.EqualTo(1));
        Assert.That(Application.targetFrameRate, Is.EqualTo(-1));
        Click("WorkshopSettings");
        Click("ResetButton");
        Assert.That(exposure.enabled, Is.False);
        Click("BackButton");
        Assert.That(exposure.enabled && exposure.color.a > .1f);
        Click("WorkshopSettings");
        Click("ResetButton");
        Click("ApplyButton");
        yield return null;
        Assert.That(QualitySettings.renderPipeline, Is.Not.Null);
        Assert.That(PlayerPrefs.GetInt("BORis.Display.AA"), Is.EqualTo(2));
        Assert.That(PlayerPrefs.GetInt("BORis.Display.Shadows"), Is.EqualTo(3));
        Assert.That(PlayerPrefs.GetInt("BORis.Display.Post"), Is.EqualTo(1));
        Click("WorkshopSettings");
        Click("Shadows");
        Click("AntiAliasing");
        Click("PostProcessing");
        Click("GameTab");
        Click("EasyLine");
        Assert.That(GameplaySettings.EasyLine, Is.False);
        Click("ApplyButton");
        yield return null;
        Assert.That(GameplaySettings.EasyLine, Is.True);
        Assert.That(PlayerPrefs.GetInt("BORis.Display.Shadows"), Is.Zero);
        Assert.That(Camera.main.allowMSAA, Is.False);
        Assert.That(PlayerPrefs.GetInt("BORis.Display.Post"), Is.Zero);
        Click("WorkshopSettings");
        Assert.That(GameObject.Find("Shadows/Value").GetComponent<Text>().text, Is.EqualTo("Выкл."));
        Click("GameTab");
        Assert.That(GameObject.Find("EasyLine/Value").GetComponent<Text>().text, Is.EqualTo("Вкл."));
        Click("BackButton");
        Assert.That(exposure.enabled, Is.False);
        yield return Tap(Key.Escape);
        Assert.That(menu.IsOpen, Is.False);
    }

    [UnityTest]
    public IEnumerator PauseSitsAboveJournalAndEscapeClosesOneLayerAtATime()
    {
        var path = session.SavePath;
        yield return SceneManager.LoadSceneAsync("main_menu");
        var store = new WorkshopProgressStore(path, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, day = 5, nextOrder = "A-001", hasSolderingStation = true
        }, out string reason), Is.True, reason);
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        menu = Object.FindAnyObjectByType<WorkshopSaveMenu>();
        var hud = Object.FindAnyObjectByType<RepairHUD>();
        yield return Tap(Key.Tab);
        Assert.That(hud.IsJournalOpen && !menu.IsOpen, Is.True);
        yield return Tap(Key.P);
        Assert.That(hud.IsJournalOpen && menu.IsOpen, Is.True);
        Click("WorkshopSettings");
        yield return Tap(Key.Tab);
        Assert.That(GameObject.Find("Volume0"), Is.Not.Null);
        yield return Tap(Key.Escape);
        Assert.That(menu.IsOpen && hud.IsJournalOpen, Is.True);
        yield return Tap(Key.Escape);
        Assert.That(!menu.IsOpen && hud.IsJournalOpen, Is.True);
        yield return Tap(Key.Escape);
        Assert.That(!menu.IsOpen && !hud.IsJournalOpen, Is.True);
        yield return Tap(Key.Escape);
        Assert.That(menu.IsOpen, Is.True);
        yield return PlayInput.Click(RectTransformUtility.WorldToScreenPoint(null, GameObject.Find("ResumeWorkshop").transform.position));
        Assert.That(menu.IsOpen, Is.False);
        Assert.That(hud.IsJournalOpen, Is.False);
    }
}
