using System;
using System.Collections;
using System.IO;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class NewGameProgressTests
{
    public static WorkshopProgress OldProgress() => new WorkshopProgress
    {
        version = 1, balance = 999, completedOrders = 7, hasSolderingStation = true,
        nextOrder = "D-001", activeOrder = "C", activeInstance = Guid.NewGuid().ToString("N"), activeReward = 180
    };

    [Test]
    public void ResetClearsProgressAndBackupSoRecoveryCannotRestoreOldGame()
    {
        var store = new WorkshopProgressStore(WorkshopProgressStore.DefaultPath);
        Assert.That(store.TrySave(OldProgress(), out _), Is.True);
        Assert.That(store.TryReset("A-001", out string reason), Is.True, reason);
        Assert.That(store.TryLoad(out var fresh, out reason), Is.True, reason);
        AssertFresh(fresh);
        File.WriteAllText(store.FilePath, "broken");
        Assert.That(store.TryLoad(out fresh, out reason), Is.True, reason);
        AssertFresh(fresh);
        Assert.That(reason, Does.Contain("резервная копия"));
    }

    [Test]
    public void LockedSavePreventsResetWithoutOverwritingExistingProgress()
    {
        var store = new WorkshopProgressStore(WorkshopProgressStore.DefaultPath);
        Assert.That(store.TrySave(OldProgress(), out _), Is.True);
        string original = File.ReadAllText(store.FilePath);
        using (new FileStream(store.FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.That(store.TryReset("A-001", out _), Is.False);
        Assert.That(File.ReadAllText(store.FilePath), Is.EqualTo(original));
    }

    static void AssertFresh(WorkshopProgress progress)
    {
        Assert.That(progress.IsValid, Is.True);
        Assert.That(progress.balance, Is.Zero);
        Assert.That(progress.completedOrders, Is.Zero);
        Assert.That(progress.hasSolderingStation, Is.False);
        Assert.That(progress.nextOrder, Is.EqualTo("A-001"));
        Assert.That(progress.activeOrder, Is.Null.Or.Empty);
        Assert.That(progress.activeInstance, Is.Null.Or.Empty);
        Assert.That(progress.activeReward, Is.Zero);
        Assert.That(progress.lastDeliveredInstance, Is.Null.Or.Empty);
    }
}

public sealed partial class MainMenuFlowTests
{
    readonly InputTestFixture fixture = new();
    Mouse mouse;
    const string HoldModeKey = "BORis.Input.ToggleHold";
    int previousHoldMode;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        fixture.Setup();
        previousHoldMode = PlayerPrefs.GetInt(HoldModeKey, -1);
        PlayerPrefs.SetInt(HoldModeKey, 0);
        InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
        yield return null;
        yield return null;
    }

    static Button ButtonNamed(string name) => Object.FindObjectsByType<Button>().Single(b => b.name == name);
    static byte[] SeedLegacyOrder()
    {
        var store = new WorkshopProgressStore(WorkshopProgressStore.DefaultPath);
        Assert.That(store.TrySave(NewGameProgressTests.OldProgress(), out var reason), Is.True, reason);
        return File.ReadAllBytes(store.FilePath);
    }

    static void Click(Button button) => ExecuteEvents.Execute(button.gameObject,
        new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);

    [UnityTest]
    public IEnumerator FirstVisitHasFourActionsCreditsAndCancellableExit()
    {
        CollectionAssert.AreEquivalent(new[] { "NewGameButton", "SettingsButton", "CreditsButton", "QuitButton" },
            Object.FindObjectsByType<Button>().Select(b => b.name));
        Assert.That(Cursor.visible && Cursor.lockState == CursorLockMode.None, Is.True);
        yield return MenuCapture("01-first");
        Click(ButtonNamed("CreditsButton"));
        yield return MenuCapture("02-credits");
        CollectionAssert.AreEqual(new[]
        {
            "Авторы", "Бакалдин Кирилл\nМадреимов Алан\nПетько Егор\nТрепов Михаил",
            "Esc     Назад"
        }, GameObject.Find("Credits").GetComponentsInChildren<Text>().Select(t => t.text));
        Click(ButtonNamed("ReturnButton"));
        Click(ButtonNamed("QuitButton"));
        Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("CancelButton"));
        yield return MenuCapture("03-quit");
        Click(ButtonNamed("CancelButton"));
        yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("main_menu"));
        Assert.That(File.Exists(WorkshopProfiles.PathFor(1)), Is.False);
        Assert.That(File.Exists(WorkshopProgressStore.DefaultPath), Is.False);
    }

    [UnityTest]
    public IEnumerator MenuHoverFollowsMouseWithoutLeavingPreviousButtonHighlighted()
    {
        var start = ButtonNamed("NewGameButton");
        var settings = ButtonNamed("SettingsButton");
        var quit = ButtonNamed("QuitButton");
        EventSystem.current.SetSelectedGameObject(start.gameObject);
        yield return Hover(settings);
        Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(settings.gameObject));
        Assert.That(start.targetGraphic.canvasRenderer.GetColor(), Is.EqualTo(start.colors.normalColor));
        Assert.That(settings.targetGraphic.canvasRenderer.GetColor(), Is.EqualTo(settings.colors.highlightedColor));
        EventSystem.current.SetSelectedGameObject(start.gameObject);
        ExecuteEvents.Execute(start.gameObject,
            new AxisEventData(EventSystem.current) { moveDir = MoveDirection.Down, moveVector = Vector2.down }, ExecuteEvents.moveHandler);
        Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(settings.gameObject));
        yield return Hover(quit);
        Assert.That(quit.targetGraphic.canvasRenderer.GetColor(), Is.EqualTo(quit.colors.highlightedColor));
        Click(settings);
        yield return null;
        Click(ButtonNamed("BackButton"));
        yield return new WaitForSecondsRealtime(.2f);
        Assert.That(EventSystem.current.currentSelectedGameObject, Is.Null);
        Assert.That(start.targetGraphic.canvasRenderer.GetColor(), Is.EqualTo(start.colors.normalColor));
    }

    IEnumerator MenuCapture(string name)
    {
        yield return new WaitForSecondsRealtime(.52f);
        var canvas = GameObject.Find("MenuCanvas").GetComponent<Canvas>();
        var backdrop = GameObject.Find("Illustration").GetComponent<RawImage>();
        if (backdrop.texture.name is "room" or "morning")
            yield return new WaitUntil(() => backdrop.color.a == 0,
                TimeSpan.FromSeconds(2), () => Assert.Fail("The workshop backdrop did not fade in"));
        Canvas.ForceUpdateCanvases();
        foreach (var text in canvas.GetComponentsInChildren<Text>())
        {
            if (text.text.Length == 0 || !text.font || text.resizeTextForBestFit) continue;
            Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(text.rectTransform.rect.height + 2), text.name + " " + text.text);
        }
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BORIS_EVIDENCE"))) yield break;
        var camera = Camera.main;
        int mask = camera.cullingMask;
        try
        {
            // This camera normally shows only a clear colour behind the overlay.
            camera.cullingMask = ~0;
            SaveFrame(camera, canvas.GetComponentInChildren<Text>(), name, true);
        }
        finally { camera.cullingMask = mask; }
    }

    static void SeedSlot(int slot, string order, int day)
    {
        bool active = day > 1;
        var state = new WorkshopProgress
        {
            version = 2, day = day, playSeconds = day * 962, nextOrder = order,
            hasSolderingStation = true, activeOrder = active ? order : null,
            activeInstance = active ? Guid.NewGuid().ToString("N") : null,
            coast = new CoastalWeather.State { started = active, hour = 18.7f, storm = active ? .75f : 0 },
            introductionAtWorkbench = active && order == "boris-introduction",
            introductionCoverParked = active && order == "boris-introduction",
            customer = new CustomerRepair { location = order == "A-001" ? CustomerLocation.Workbench : CustomerLocation.Reception }
        };
        Assert.That(new WorkshopProgressStore(WorkshopProfiles.PathFor(slot), 2).TryReset(state, out var error), Is.True, error);
    }

    [UnityTest]
    public IEnumerator PhotosGuardTheFirstRevealAndContinueUsesLastPlayedSlot()
    {
        SeedSlot(1, "boris-introduction", 2);
        SeedSlot(2, "A-001", 3);
        Assert.That(WorkshopProfiles.TrySelect(2, out _), Is.True);
        yield return SceneManager.LoadSceneAsync("main_menu");
        yield return MenuCapture("04-return");
        Assert.That(GameObject.Find("Illustration").GetComponent<RawImage>().texture.name, Is.EqualTo("room"));
        Click(ButtonNamed("LoadButton"));
        yield return MenuCapture("05-photos");
        Assert.That(ButtonNamed("Slot1").GetComponentInChildren<RawImage>().texture.name, Is.EqualTo("case"));
        Assert.That(ButtonNamed("Slot2").GetComponentInChildren<RawImage>().texture.name, Is.EqualTo("room"));
        Assert.That(ButtonNamed("Slot3").GetComponentInChildren<RawImage>(), Is.Null);
        Click(ButtonNamed("Slot1"));
        yield return WaitForWorkshop();
        Assert.That(Object.FindAnyObjectByType<WorkshopSession>().ActiveRobot.Cover.IsInstalled, Is.False);
        yield return SceneManager.LoadSceneAsync("main_menu");
        yield return MenuCapture("06-boris");
        Assert.That(GameObject.Find("Illustration").GetComponent<RawImage>().texture.name, Is.EqualTo("case"));
        Click(ButtonNamed("ContinueButton"));
        yield return WaitForWorkshop();
        Assert.That(Object.FindAnyObjectByType<WorkshopSession>().SavePath, Is.EqualTo(WorkshopProfiles.PathFor(1)));
    }

    [UnityTest]
    public IEnumerator LoadingCardKeepsItsSlotDuringMusicFade()
    {
        SeedSlot(1, "boris-introduction", 1);
        SeedSlot(2, "boris-introduction", 2);
        yield return SceneManager.LoadSceneAsync("main_menu");
        Click(ButtonNamed("LoadButton"));
        Click(ButtonNamed("Slot2"));
        Assert.That(WorkshopProfiles.TrySelect(1, out _), Is.True);
        yield return WaitForWorkshop();
        Assert.That(Object.FindAnyObjectByType<WorkshopSession>().SavePath, Is.EqualTo(WorkshopProfiles.PathFor(2)));
    }

    [UnityTest]
    public IEnumerator KeyboardOpensCardsAndEscKeepsSelectionAndProgress()
    {
        SeedSlot(1, "boris-introduction", 1);
        SeedSlot(2, "A-001", 3);
        var store = new WorkshopProgressStore(WorkshopProfiles.PathFor(2), 2);
        Assert.That(store.TryLoad(out var mira, out _), Is.True);
        mira.coast.hour = 9.25f;
        mira.coast.storm = 0;
        Assert.That(store.TrySave(mira, out _), Is.True);
        Assert.That(WorkshopProfiles.TrySelect(2, out _), Is.True);
        yield return SceneManager.LoadSceneAsync("main_menu");
        yield return MenuCapture("10-morning");
        Assert.That(GameObject.Find("Illustration").GetComponent<RawImage>().texture.name, Is.EqualTo("morning"));
        // The Editor may move the pointer off the menu when its Game view gains focus.
        // Start the keyboard sequence on Continue, just as a player hovering it would.
        yield return Hover(ButtonNamed("ContinueButton"));
        Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(ButtonNamed("ContinueButton").gameObject));
        yield return KeyStroke(Key.DownArrow);
        Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("NewGameButton"));
        yield return KeyStroke(Key.DownArrow);
        yield return KeyStroke(Key.Enter);
        Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("Slot2"));
        yield return KeyStroke(Key.LeftArrow);
        Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("Slot1"));
        yield return KeyStroke(Key.Escape);
        Assert.That(WorkshopProfiles.LastSlot, Is.EqualTo(2));
        Assert.That(ButtonNamed("ContinueButton").isActiveAndEnabled, Is.True);
        Click(ButtonNamed("QuitButton"));
        yield return KeyStroke(Key.Escape);
        Assert.That(ButtonNamed("ContinueButton").isActiveAndEnabled, Is.True);
        Click(ButtonNamed("LoadButton"));
        Click(ButtonNamed("Slot3"));
        yield return WaitForWorkshop();
        Assert.That(WorkshopProfiles.LastSlot, Is.EqualTo(3));
        Assert.That(Object.FindAnyObjectByType<WorkshopSession>().Arrival.InPrelude, Is.True);
    }

    IEnumerator KeyStroke(Key key)
    {
        var button = Keyboard.current[key];
        PlayInput.Set(button, true);
        yield return null;
        yield return null;
        PlayInput.Set(button, false);
        yield return null;
        yield return null;
    }

    [UnityTest]
    public IEnumerator ReplacementRequiresChoiceAndConfirmation()
    {
        SeedSlot(1, "boris-introduction", 1);
        SeedSlot(2, "boris-introduction", 2);
        SeedSlot(3, "A-001", 3);
        var images = Enumerable.Range(1, 3).Select(i => File.ReadAllBytes(WorkshopProfiles.PathFor(i))).ToArray();
        yield return SceneManager.LoadSceneAsync("main_menu");
        Click(ButtonNamed("NewGameButton"));
        yield return MenuCapture("07-replace");
        var bounds = ((RectTransform)ButtonNamed("Slot2").transform).anchoredPosition.y - 245;
        Click(ButtonNamed("Slot2"));
        yield return MenuCapture("08-confirm");
        var confirm = ((RectTransform)ButtonNamed("ConfirmButton").transform);
        Assert.That(confirm.anchoredPosition.y + confirm.rect.height / 2, Is.LessThan(bounds),
            "A double-click on the photo must not confirm replacement.");
        Click(ButtonNamed("CancelButton"));
        for (int i = 1; i <= 3; i++)
            CollectionAssert.AreEqual(images[i - 1], File.ReadAllBytes(WorkshopProfiles.PathFor(i)));
        Click(ButtonNamed("Slot2"));
        using (new FileStream(WorkshopProfiles.PathFor(2), FileMode.Open, FileAccess.Read, FileShare.None))
            Click(ButtonNamed("ConfirmButton"));
        yield return MenuCapture("09-locked");
        Assert.That(GameObject.Find("Status").GetComponent<Text>().text, Is.Not.Empty);
        CollectionAssert.AreEqual(images[1], File.ReadAllBytes(WorkshopProfiles.PathFor(2)));
        string selection = Path.ChangeExtension(WorkshopProfiles.LegacyPath, "selected");
        using (new FileStream(selection + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
            Click(ButtonNamed("ConfirmButton"));
        CollectionAssert.AreEqual(images[1], File.ReadAllBytes(WorkshopProfiles.PathFor(2)));
        Click(ButtonNamed("ConfirmButton"));
        yield return WaitForWorkshop();
        Assert.That(Object.FindAnyObjectByType<WorkshopSession>().Day, Is.EqualTo(1));
        Assert.That(WorkshopProfiles.LastSlot, Is.EqualTo(2));
        foreach (int i in new[] { 1, 3 })
            CollectionAssert.AreEqual(images[i - 1], File.ReadAllBytes(WorkshopProfiles.PathFor(i)));
    }

    IEnumerator Hover(Button button)
    {
        Vector2 position = RectTransformUtility.WorldToScreenPoint(null, button.transform.position);
        PlayInput.Move(mouse, position);
        yield return new WaitUntil(() => (mouse.position.ReadValue() - position).sqrMagnitude < 1,
            TimeSpan.FromSeconds(2), () => Assert.Fail("Pointer did not reach " + button.name));
        yield return null;
        yield return new WaitForSecondsRealtime(.2f);
    }

    [UnityTest]
    public IEnumerator SettingsRowsAreReadableAndSelectAnOption()
    {
        using var preferences = new SettingsSnapshot();
        Click(ButtonNamed("SettingsButton"));
        yield return MenuCapture("11-display");
        foreach (string name in new[] { "ScreenMode", "Resolution", "Quality", "FrameRate", "VSync" })
        {
            var row = ButtonNamed(name);
            var value = row.transform.Find("Value").GetComponent<Text>();
            string previous = value.text;
            Click(row);
            Assert.That(value.text, Is.Not.Empty);
            if (name != "Resolution" || Screen.resolutions.Any(r => r.width != Screen.width || r.height != Screen.height))
                Assert.That(value.text, Is.Not.EqualTo(previous), name);
            ExecuteEvents.Execute(row.gameObject, new AxisEventData(EventSystem.current) { moveDir = MoveDirection.Left },
                ExecuteEvents.moveHandler);
            Assert.That(value.text, Is.EqualTo(previous), name);
        }
        Click(ButtonNamed("SoundTab"));
        yield return MenuCapture("12-audio");
        Assert.That(Object.FindObjectsByType<Slider>().Length, Is.EqualTo(5));
        Click(ButtonNamed("GameTab"));
        yield return MenuCapture("13-game");
        Click(ButtonNamed("BackButton"));
    }

    [UnityTest]
    public IEnumerator SettingsPreviewCancelAndApplyRememberVolume()
    {
        using var preferences = new SettingsSnapshot();
        const string key = "BORis.Audio.Volume";
        float originalVolume = PlayerPrefs.GetFloat(key, 1f);
        void OpenSound()
        {
            Click(ButtonNamed("SettingsButton"));
            Click(ButtonNamed("SoundTab"));
        }
        OpenSound();
        yield return null;
        var music = GameObject.Find("MenuBackdrop").GetComponent<AudioSource>();
        var volume = GameObject.Find("Volume1").GetComponentInChildren<Slider>();
        volume.value = 42;
        ExecuteEvents.Execute(volume.gameObject, new AxisEventData(EventSystem.current)
            { moveDir = MoveDirection.Right }, ExecuteEvents.moveHandler);
        Assert.That(music.isPlaying, Is.True);
        Assert.That(WorkshopMix.Current.music, Is.EqualTo(.43f).Within(.001f));
        Assert.That(GameObject.Find("Sound preview"), Is.Null);
        var master = GameObject.Find("Volume0").GetComponentInChildren<Slider>();
        master.value = 35;
        ExecuteEvents.Execute(master.gameObject, new PointerEventData(EventSystem.current)
            { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerUpHandler);
        Assert.That(GameObject.Find("Sound preview"), Is.Null);
        Assert.That(AudioListener.volume, Is.EqualTo(.35f).Within(.001f));
        Click(ButtonNamed("BackButton"));
        Assert.That(AudioListener.volume, Is.EqualTo(originalVolume).Within(.001f));
        OpenSound();
        GameObject.Find("Volume0").GetComponentInChildren<Slider>().value = 60;
        Click(ButtonNamed("ApplyButton"));
        Assert.That(PlayerPrefs.GetFloat(key), Is.EqualTo(.6f).Within(.001f));
        OpenSound();
        Assert.That(GameObject.Find("Volume0").GetComponentInChildren<Slider>().value, Is.EqualTo(60));
        Click(ButtonNamed("BackButton"));
    }

    [UnityTest]
    public IEnumerator SettingsHoldModeChangesOnlyAfterApply()
    {
        using var preferences = new SettingsSnapshot();
        Click(ButtonNamed("SettingsButton"));
        Click(ButtonNamed("GameTab"));
        Click(ButtonNamed("HoldModeButton"));
        Assert.That(SettingsMenu.ToggleHoldEnabled, Is.False);
        Click(ButtonNamed("BackButton"));
        Click(ButtonNamed("SettingsButton"));
        Click(ButtonNamed("GameTab"));
        Click(ButtonNamed("HoldModeButton"));
        Click(ButtonNamed("ApplyButton"));
        Assert.That(SettingsMenu.ToggleHoldEnabled, Is.True);
        yield return null;
    }

    [UnityTest]
    public IEnumerator ToggleCarryAcceptsTableAndContinueRestoresCleaningAndParkedCover()
    {
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        var instance = Guid.NewGuid().ToString("N");
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "boris-introduction", activeOrder = "boris-introduction",
            activeInstance = instance, hasSolderingStation = true
        }, out _), Is.True);
        yield return CarryAndCleanBoris(store, instance);
    }

    IEnumerator ResumeRepair(bool coastal)
    {
#if UNITY_EDITOR
        if (coastal)
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/_Project/Scenes/CoastalWorkshop.unity",new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield break;
        }
#endif
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
        yield return null;
        Click(ButtonNamed("ContinueButton"));
        yield return WaitForWorkshop();
    }

    IEnumerator CarryAndCleanBoris(WorkshopProgressStore store, string instance, bool coastal = false, bool twoClicks = true)
    {
        PlayerPrefs.SetInt(HoldModeKey, twoClicks ? 1 : 0);
        IEnumerator PickUp()
        {
            yield return PlayInput.Gesture(true);
            if (!twoClicks) yield return new WaitForSeconds(.4f);
        }
        yield return ResumeRepair(coastal);
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        var player = Object.FindAnyObjectByType<PlayerController>();
        var robot = session.ActiveRobot;
        var mat = GameObject.Find("ServiceMat").GetComponent<Collider>();
        var body = robot.InspectionPivot.GetComponentsInChildren<Collider>()
            .Where(c => c.enabled && !c.isTrigger).OrderByDescending(c => c.bounds.size.sqrMagnitude).First();
        Vector3 belt = robot.transform.position;
        var controller = player.GetComponent<CharacterController>();
        controller.enabled = false;
        Vector3 approach = session.Window.SendButton.bounds.center + session.Window.transform.forward * 1.6f;
        player.transform.position = new Vector3(approach.x, .05f, approach.z);
        controller.enabled = true;
        LookAt(player, body.bounds.center);
        yield return null;
        var pickupRay = new Ray(player.View.transform.position, player.View.transform.forward);
        Assert.That(Physics.Raycast(pickupRay, out var pickupHit, 3f, ~(1 << player.gameObject.layer)), Is.True);
        Assert.That(pickupHit.collider.GetComponentInParent<RobotRepair>(), Is.SameAs(robot), pickupHit.collider.name);
        var interaction = player.GetComponent<InteractionController>();
        Assert.That(interaction.CanInteract, Is.True, $"UI under crosshair: {interaction.IsPointerOverUI}, cursor: {Cursor.lockState}");
        yield return PickUp();
        Assert.That(session.Transport.IsCarrying, Is.True, $"{interaction.Feedback}, focus: {Application.isFocused}");
        Assert.That(GameObject.Find("RobotPlacementHint"), Is.Not.Null);
        LookAt(player, player.View.transform.position + player.transform.forward + Vector3.up);
        yield return PlayInput.Gesture(false);
        Assert.That(session.Transport.IsCarrying, Is.False);
        Assert.That(robot.transform.position, Is.EqualTo(belt));

        LookAt(player, body.bounds.center);
        yield return PickUp();
        Assert.That(session.Transport.IsCarrying, Is.True);
        player.GetComponent<InteractionController>().SendMessage("OnApplicationFocus", false);
        if (!twoClicks) yield return PlayInput.Gesture(false);
        Assert.That(session.Transport.IsCarrying, Is.False);
        Assert.That(robot.transform.position, Is.EqualTo(belt));

        LookAt(player, body.bounds.center);
        yield return PickUp();
        Assert.That(session.Transport.IsCarrying, Is.True);
        controller.enabled = false;
        player.transform.position = mat.bounds.center - Vector3.forward * 1.45f - Vector3.up * 1.05f;
        controller.enabled = true;
        yield return new WaitForSecondsRealtime(.15f);
        var top = mat.GetComponentInParent<Workbench>().transform.Find("TableTop").GetComponent<Collider>();
        Vector3 outsideMat = new(top.bounds.min.x + .12f, top.bounds.max.y, top.bounds.center.z);
        var tableRay = new Ray(outsideMat + Vector3.up * 2f, Vector3.down);
        Assert.That(session.Transport.PreviewDrop(tableRay, 3f), Is.SameAs(top.GetComponentInParent<Workbench>().transform),
            "The tabletop must accept the robot outside the small service mat.");
        LookAt(player, mat.bounds.center - Vector3.forward * .2f);
        yield return null;
        Assert.That(session.Transport.IsAimingAtSupport, Is.True);
        yield return PlayInput.Gesture(false);
        yield return new WaitUntil(() => !session.Transport.IsCarrying,
            TimeSpan.FromSeconds(2), () => Assert.Fail("Robot never landed"));
        var bench = mat.GetComponentInParent<Workbench>();
        Assert.That(bench.RobotOnTable, Is.True,
            $"Carrying: {session.Transport.IsCarrying}. {player.GetComponent<InteractionController>().Feedback}");
        Assert.That(interaction.IsAtWorkbench, Is.True, "Placing Boris starts the workbench camera.");
        yield return new WaitForSecondsRealtime(1.5f);
        Assert.That(bench.IsOccupied, Is.True);
        Pose initial = new(player.View.transform.position, player.View.transform.rotation);
        Pose supported = new(robot.InspectionPivot.position, robot.InspectionPivot.rotation);
        bench.UpdateView(new Vector2(160f, -12f), 1f);
        yield return new WaitForSecondsRealtime(1.3f);
        Assert.That(Vector3.Distance(player.View.transform.position, initial.position), Is.LessThan(.002f));
        Assert.That(Quaternion.Angle(player.View.transform.rotation, initial.rotation), Is.LessThan(.1f));
        Assert.That(Quaternion.Angle(robot.InspectionPivot.rotation, supported.rotation), Is.GreaterThan(10f));
        yield return KeyStroke(Key.R);
        yield return new WaitForSecondsRealtime(1.3f);
        Assert.That(Vector3.Distance(player.View.transform.position, initial.position), Is.LessThan(.02f));
        Assert.That(Quaternion.Angle(robot.InspectionPivot.rotation, supported.rotation), Is.LessThan(.1f));

        var inner = robot.DirtPatches.Single(p => p.RequiresOpenCover);
        Assert.That(robot.CanClean(inner, out _), Is.False);
        var outer = robot.DirtPatches.Single(p => p.name == "OuterDirt");
        var frame = robot.DirtPatches.Single(p => p.name == "FrameDirt");
        IEnumerator ToggleBrush() => KeyStroke(Key.Digit1);
        IEnumerator Sweep(DirtPatch patch)
        {
            Vector2 Point(float x, float y) => player.View.WorldToScreenPoint(
                patch.transform.TransformPoint(new Vector3(x, y, 0f)));
            Vector2 center = Point(0f, 0f);
            yield return PlayInput.Gesture(true, center);
            Assert.That(interaction.Brush.Target, Is.SameAs(patch), patch.name);
            // Set the grip along the rows. A diagonal approach to the first corner
            // turns the following passes into tip strokes on the tall frame.
            PlayInput.Move(mouse, Point(-.12f, 0f));
            yield return null;
            for (int row = 0; row <= 8 && !patch.IsClean; row++)
            for (int column = 0; column <= 8; column++)
            {
                float x = (column - 4) * .12f * (row % 2 == 0 ? 1f : -1f);
                PlayInput.Move(mouse, Point(x, (row - 4) * .11f));
                yield return null;
            }
            Assert.That(patch.IsClean, Is.True, $"{patch.name} cleanliness {patch.Cleanliness}");
            yield return PlayInput.Gesture(false, center);
            Assert.That(interaction.Brush.IsActive, Is.False);
        }
        yield return ToggleBrush();
        yield return Sweep(outer);
        bench.UpdateView(new Vector2(160f, 35f), 0f);
        yield return new WaitForSecondsRealtime(1.3f);
        yield return Sweep(frame);
        Assert.That(robot.CheckCleaning(out _), Is.False);
        yield return ToggleBrush();
        bench.AlignInspection();
        yield return new WaitForSecondsRealtime(1.3f);
        var farScrew = robot.Cover.Screws.OrderByDescending(s =>
            (s.transform.position - player.View.transform.position).sqrMagnitude).First();
        Vector2 screwScreen = player.View.WorldToScreenPoint(farScrew.transform.position);
        yield return PlayInput.Gesture(true, screwScreen);
        yield return new WaitForSecondsRealtime(1.2f);
        if (!twoClicks) yield return PlayInput.Gesture(false);
        Assert.That(farScrew.IsRemoved, Is.True, "The far screw must be reachable from the starting view.");
        foreach (var screw in robot.Cover.Screws.Where(s => !s.IsRemoved))
        {
            Vector2 point = player.View.WorldToScreenPoint(screw.transform.position);
            yield return PlayInput.Gesture(true, point);
            yield return new WaitForSecondsRealtime(1.2f);
            if (!twoClicks) yield return PlayInput.Gesture(false);
            Assert.That(screw.IsRemoved, Is.True, screw.name);
        }
        Vector2 coverScreen = player.View.WorldToScreenPoint(outer.transform.position);
        yield return PlayInput.Gesture(true, coverScreen);
        yield return DragTo(player.View.WorldToScreenPoint(outer.transform.position - robot.Cover.transform.up * .24f));
        Assert.That(interaction.HeldPart, Is.SameAs(robot.Cover));
        Assert.That(robot.Cover.IsInstalled, Is.False);
        yield return PlayInput.Gesture(false);
        yield return new WaitForSecondsRealtime(.4f);
        Assert.That(robot.Cover.IsSupported, Is.True);
        Assert.That(robot.CanClean(inner, out _), Is.True);

        yield return ToggleBrush();
        Assert.That(interaction.BrushSelected, Is.True);
        yield return Sweep(inner);
        Assert.That(robot.CheckCleaning(out _), Is.True);
        yield return null;
        Assert.That(store.TryLoad(out var snapshot, out string reason), Is.True, reason);
        Assert.That(snapshot.introductionAtWorkbench && snapshot.introductionCoverParked, Is.True);

        yield return ResumeRepair(coastal);
        session = Object.FindAnyObjectByType<WorkshopSession>();
        robot = session.ActiveRobot;
        Assert.That(session.ActiveOrderId, Is.EqualTo(instance));
        Assert.That(robot.GetComponentInParent<Workbench>().RobotOnTable, Is.True);
        Assert.That(robot.Cover.IsInstalled, Is.False);
        Assert.That(robot.Cover.IsSupported, Is.True);
        Assert.That(robot.ScrewTray.Count, Is.EqualTo(robot.Cover.Screws.Length));
        Assert.That(robot.CheckCleaning(out reason), Is.True, reason);
    }

    [UnityTest]
    public IEnumerator NewGameAcceptsSilentBorisAndContinueRestoresTheSameOrder() => AcceptAndContinueBoris();

    IEnumerator AcceptAndContinueBoris(bool readMail = false)
    {
        byte[] legacy = SeedLegacyOrder();
        Button start = ButtonNamed("NewGameButton");
        yield return Hover(start);
        yield return PressMouse();
        yield return WaitForWorkshop();
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.IsProgressReady, Is.True);
        Assert.That(session.IsIntroductionPending, Is.True);
        Assert.That(session.SavePath, Is.EqualTo(WorkshopProgressStore.CoastalPath));
        Assert.That(session.Balance, Is.Zero);
        Assert.That(session.HasSolderingStation, Is.True);
        Assert.That(GameObject.Find("Introduction kit and descent"), Is.Not.Null);
        Assert.That(GameObject.Find("SolderingStationInstalled"), Is.Not.Null);
        var player = Object.FindAnyObjectByType<PlayerController>();
        var opening = session.Opening;
        Assert.That(opening, Is.Not.Null);
        var threshold = opening.CorridorStart;
        session.Arrival.SkipPrelude();
        yield return null;
        Assert.That(Vector2.Distance(new Vector2(player.transform.position.x, player.transform.position.z),
            new Vector2(threshold.position.x, threshold.position.z)), Is.LessThan(.1f));
        Assert.That(session.Window.StatusText, Is.EqualTo("ПРИЁМ ЗАКРЫТ"));
        Assert.That(opening.HasStartedShift, Is.False);
        Assert.That(session.Window.TrySend(out string reason), Is.False);
        Assert.That(reason, Does.Contain("основной свет"));
        Assert.That(session.OfferedOrder.OrderId, Is.EqualTo("boris-introduction"));
        Assert.That(session.ActiveOrder, Is.Null);
        Assert.That(session.VisitorRobot, Is.Null);

        yield return PackAndRide(player);
        Vector3 doorway = opening.EntryDoor.GetComponent<BoxCollider>().bounds.center;
        Vector3 approach = doorway;
        approach.y = threshold.position.y;
        yield return WalkTo(player, approach - threshold.forward * .9f);
        LookAt(player, doorway);
        yield return PressMouse();
        yield return new WaitForSecondsRealtime(1.85f);
        Assert.That(session.Arrival.Progress.unlocked, Is.True);
        Assert.That(opening.EntryDoor.OpenFraction, Is.GreaterThan(.95f));
        doorway.y = threshold.position.y;
        yield return WalkTo(player, doorway + threshold.forward * 1.15f);
        var lightSwitch = GameObject.Find("Main light switch").GetComponent<Collider>();
        LookAt(player, lightSwitch.bounds.center);
        yield return PressMouse();
        Assert.That(opening.HasStartedShift, Is.True);
        Assert.That(GameObject.Find("Main ceiling light").GetComponent<Light>().enabled, Is.True);
        Assert.That(GameObject.Find("TaskLight").GetComponent<Light>().enabled, Is.False);
        yield return PressMouse();
        Assert.That(opening.HasStartedShift, Is.True);
        Assert.That(GameObject.Find("Main ceiling light").GetComponent<Light>().enabled, Is.False);
        yield return PressMouse();

        Vector3 windowApproach = session.Window.SendButton.bounds.center + session.Window.transform.forward * 1.6f;
        var stand = GameObject.Find("Suitcase stand").GetComponent<Collider>();
        yield return WalkTo(player, stand.transform.TransformPoint(-.34f, 0, -1.24f));
        LookAt(player, stand.bounds.center);
        yield return PressMouse();
        yield return new WaitForSeconds(.66f);
        Assert.That(session.Arrival.Progress.casePlaced, Is.True);
        if (readMail)
        {
            var bag = GameObject.Find("Master's case").GetComponent<Collider>();
            session.Arrival.Interact(bag);
            yield return new WaitForSeconds(.75f);
            session.Arrival.Interact(bag);
            Assert.That(session.Arrival.Progress.tabletTaken, Is.True);
            for (int i = 0; i < 3; ++i)
            {
                yield return null;
                var confirm = session.Arrival.GetComponentsInChildren<Button>().Single(b => b.name == "Confirm");
                if (i == 2) SaveFrame(player.View, confirm.GetComponentInChildren<Text>(), "00-letter", true);
                Click(confirm);
            }
            yield return null;
            Assert.That(session.TabletConnected && session.Arrival.Progress.messageRead, Is.True);
        }
        yield return WalkTo(player, windowApproach);
        LookAt(player, session.Window.SendButton.bounds.center);
        yield return PressMouse();
        Assert.That(session.Window.Phase, Is.EqualTo(ServiceWindowPhase.Arriving));
        float deadline = Time.realtimeSinceStartup + 12f;
        while (session.Window.IsBusy && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(session.Window.Phase, Is.EqualTo(ServiceWindowPhase.AwaitingConversation));
        Assert.That(session.Window.StatusText, Is.EqualTo("ДОСТАВКА"));
        Assert.That(session.Window.TryAcceptCard(out _), Is.False);
        Vector3 onBelt = session.VisitorRobot.transform.position;
        yield return PressMouse();
        Assert.That(session.Window.Phase, Is.EqualTo(ServiceWindowPhase.AwaitingPickup));
        var interaction = player.GetComponent<InteractionController>();
        Assert.That(interaction.ReadingCard, Is.True);
        yield return new WaitForSecondsRealtime(.25f);
        SaveFrame(player.View, ButtonNamed("AcceptOrder").GetComponentInChildren<Text>(), "card", true);
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.Escape));
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        Assert.That(interaction.ReadingCard, Is.False);
        var accepted = Object.FindObjectsByType<Text>(FindObjectsInactive.Include)
            .Single(t => t.name == "OrderName" && t.transform.parent.name == "AcceptedOrder");
        Assert.That(accepted.gameObject.activeInHierarchy, Is.False);
        Assert.That(session.Transport.TryPickUp(out _), Is.False);
        yield return PressMouse();
        Assert.That(session.Window.SpeechText, Is.Empty);
        Assert.That(session.ActiveOrder, Is.Null);
        var robotBody = session.VisitorRobot.InspectionPivot.GetComponentsInChildren<Collider>()
            .Where(c => c.enabled && !c.isTrigger).OrderByDescending(c => c.bounds.size.sqrMagnitude).First();
        yield return new WaitForSecondsRealtime(.28f);
        yield return Hover(ButtonNamed("AcceptOrder"));
        yield return PressMouse();
        Assert.That(session.ActiveOrder, Is.Not.Null);
        Assert.That(session.Transport.IsCarrying, Is.False);
        Assert.That(session.Window.TryAcceptCard(out _), Is.False);
        yield return new WaitForSecondsRealtime(.26f);
        SaveFrame(player.View, ButtonNamed("CloseCard").GetComponentInChildren<Text>(), "stamped", true);
        Click(ButtonNamed("CloseCard"));
        yield return null;
        Assert.That(accepted.gameObject.activeInHierarchy, Is.True);
        Assert.That(accepted.text, Is.EqualTo(session.ActiveOrder.ClientName));
        SaveFrame(player.View, accepted, "accepted-order-name", true);
        yield return new WaitForSecondsRealtime(2.1f);
        Assert.That(accepted.gameObject.activeInHierarchy, Is.False);
        LookAt(player, robotBody.bounds.center);
        InputSystem.QueueStateEvent(mouse, new MouseState { buttons = 1 });
        yield return new WaitForSecondsRealtime(.45f);
        Assert.That(session.Transport.IsCarrying, Is.True);
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.Escape));
        yield return null;
        yield return null;
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        InputSystem.QueueStateEvent(mouse, new MouseState());
        yield return null;
        Assert.That(session.Transport.IsCarrying, Is.False);
        Assert.That(Vector3.Distance(session.ActiveRobot.transform.position, onBelt), Is.LessThan(.01f));
        string instance = session.ActiveOrderId;
        Assert.That(session.Window.TrySend(out reason), Is.False);
        Assert.That(reason, Does.Contain("связь и ход"));
        Assert.That(session.TryDeliverOrder(instance, out _), Is.False);
        Assert.That(session.ActiveOrderReward, Is.Zero);

        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
        yield return null;
        Assert.That(ButtonNamed("ContinueButton").interactable, Is.True);
        Click(ButtonNamed("ContinueButton"));
        yield return WaitForWorkshop();
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.ActiveOrderId, Is.EqualTo(instance));
        Assert.That(session.ActiveOrder.OrderId, Is.EqualTo("boris-introduction"));
        Assert.That(session.Transport.IsCarrying, Is.False);
        Assert.That(Vector3.Distance(session.ActiveRobot.transform.position, onBelt), Is.LessThan(.01f));
        Assert.That(GameObject.Find("SolderingStationInstalled"), Is.Not.Null);
        Assert.That(GameObject.Find("Introduction kit and descent"), Is.Not.Null);
        Assert.That(File.ReadAllBytes(WorkshopProgressStore.DefaultPath), Is.EqualTo(legacy));
        Assert.That(session.Opening.HasStartedShift, Is.True);
        Assert.That(session.Opening.CurtainProgress, Is.Zero);
    }

    [UnityTest]
    public IEnumerator PrototypeLocalLightsAndCurtainsWorkIndependently()
    {
        typeof(MainMenu).GetField("workshopScene", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(Object.FindAnyObjectByType<MainMenu>(), "WorkshopPrototype");
        Click(ButtonNamed("NewGameButton"));
        yield return WaitForWorkshop("WorkshopPrototype");
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        var player = Object.FindAnyObjectByType<PlayerController>();
        var task = GameObject.Find("TaskLight").GetComponent<Light>();
        var window = GameObject.Find("Service counter lamp").GetComponent<Light>();
        var day = GameObject.Find("Diffuse daylight from glazing").GetComponent<Light>();
        Assert.That(task.enabled || window.enabled || day.enabled, Is.False);
        yield return ToggleAt(player, "Workbench lamp switch", new Vector3(.52f, .05f, 2.68f));
        Assert.That(task.enabled, Is.True);
        Assert.That(window.enabled || day.enabled, Is.False);
        yield return ToggleAt(player, "Service window lamp switch", new Vector3(-2.45f, .05f, .65f));
        Assert.That(window.enabled, Is.True);
        Assert.That(day.enabled, Is.False);
        var curtain = GameObject.Find("North pleated curtain").transform;
        yield return ToggleAt(player, "Curtain pull", new Vector3(3.32f, .05f, -3.53f));
        yield return new WaitForSecondsRealtime(.95f);
        Assert.That(curtain.localScale.z, Is.LessThan(.3f));
        Assert.That(day.intensity, Is.GreaterThan(1f));
        Assert.That(session.Opening.HasStartedShift, Is.False);
        Assert.That(session.Window.CanCallVisitor, Is.False);
        yield return PressMouse();
        yield return new WaitForSecondsRealtime(.95f);
        Assert.That(curtain.localScale.z, Is.EqualTo(1f).Within(.01f));
        Assert.That(day.enabled, Is.False);
    }

    IEnumerator ToggleAt(PlayerController player, string name, Vector3 position)
    {
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = position;
        body.enabled = true;
        LookAt(player, GameObject.Find(name).GetComponent<Collider>().bounds.center);
        yield return PressMouse();
    }

    IEnumerator PressMouse()
    {
        PlayInput.Set(mouse.leftButton, true);
        yield return new WaitUntil(() => mouse.leftButton.isPressed, TimeSpan.FromSeconds(2),
            () => Assert.Fail("The test mouse did not process the press."));
        yield return null;
        PlayInput.Set(mouse.leftButton, false);
        yield return new WaitUntil(() => !mouse.leftButton.isPressed, TimeSpan.FromSeconds(2),
            () => Assert.Fail("The test mouse did not process the release."));
        yield return null;
    }

    internal static IEnumerator PackAndRide(PlayerController player)
    {
        var arrival = player.GetComponent<InteractionController>().Session.Arrival;
        arrival.SkipPrelude();
        yield return null;
        foreach (string name in new[] { "C-07 key", "Harbour print", "Lease", "Master's case" })
        {
            Physics.SyncTransforms();
            LookAt(player, GameObject.Find(name).GetComponent<Collider>().bounds.center);
            yield return null;
            yield return ClickItem();
            yield return new WaitForSeconds(.72f);
            if (arrival.Progress.caseCarried) break;
            Assert.That(arrival.IsPresenting, Is.True, name);
            yield return ClickItem();
            yield return new WaitForSeconds(.4f);
        }
        Assert.That(arrival.Progress.caseCarried, Is.True);
        yield return new WaitForSeconds(2.45f);
        LookAt(player, player.View.transform.position + Vector3.forward);
        IEnumerator ClickItem()
        {
            PlayInput.Set(Mouse.current.leftButton, true);
            yield return new WaitUntil(() => Mouse.current.leftButton.isPressed,
                TimeSpan.FromSeconds(2), () => Assert.Fail("No press in lift"));
            yield return null;
            PlayInput.Set(Mouse.current.leftButton, false);
            yield return new WaitUntil(() => !Mouse.current.leftButton.isPressed,
                TimeSpan.FromSeconds(2), () => Assert.Fail("No release in lift"));
            yield return null;
        }
    }

    static IEnumerator WalkTo(PlayerController player, Vector3 target)
    {
        target.y = player.transform.position.y;
        LookAt(player, new Vector3(target.x, player.View.transform.position.y, target.z));
        float deadline = Time.realtimeSinceStartup + 4f;
        // Approach the door squarely even with uneven batch-mode frame times.
        while (Vector3.Distance(player.transform.position, target) > .10f && Time.realtimeSinceStartup < deadline)
        {
            LookAt(player, new Vector3(target.x, player.View.transform.position.y, target.z));
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.W));
            yield return null;
        }
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        yield return null;
        Assert.That(Vector3.Distance(player.transform.position, target), Is.LessThan(.3f), $"Walk to {target} stopped at {player.transform.position}");
    }

    internal static void LookAt(PlayerController player, Vector3 target)
    {
        var direction = target - player.transform.position;
        direction.y = 0f;
        player.transform.rotation = Quaternion.LookRotation(direction);
        player.View.transform.rotation = Quaternion.LookRotation(target - player.View.transform.position);
        float pitch = player.View.transform.localEulerAngles.x;
        typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .SetValue(player, pitch > 180 ? pitch - 360 : pitch);
        Physics.SyncTransforms();
    }

    [UnityTest]
    public IEnumerator LegacyButtonContinuesOnlyTheExistingOrder()
    {
        byte[] legacy = SeedLegacyOrder();
        yield return SceneManager.LoadSceneAsync("main_menu");
        yield return null;
        Click(ButtonNamed("CreditsButton"));
        Assert.That(GameObject.Find("LegacyOrderButton"), Is.Null);
        Click(ButtonNamed("ReturnButton"));
        Click(ButtonNamed("LoadButton"));
        yield return MenuCapture("legacy-order");
        yield return KeyStroke(Key.Escape);
        Click(ButtonNamed("LoadButton"));
        Click(ButtonNamed("LegacyOrderButton"));
        yield return WaitForWorkshop("WorkshopPrototype");
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.UsesIntroductionProfile, Is.False);
        Assert.That(session.IsProgressReady, Is.True, session.SaveStatus);
        Assert.That(session.ActiveOrder.OrderId, Is.EqualTo("C"));
        Assert.That(session.Balance, Is.EqualTo(999));
        Assert.That(File.Exists(WorkshopProgressStore.CoastalPath), Is.False);
        Assert.That(File.ReadAllBytes(WorkshopProgressStore.DefaultPath), Is.EqualTo(legacy));
    }

    [UnityTest]
    public IEnumerator IntroductionProfileWithAnOpenServiceWindowOffersOnlyRegularOrders()
    {
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "A-001", hasSolderingStation = true
        }, out _), Is.True);
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
        yield return null;
        Click(ButtonNamed("ContinueButton"));
        yield return WaitForWorkshop();
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.UsesIntroductionProfile, Is.True);
        Assert.That(session.IsIntroductionPending, Is.False);
        Assert.That(session.Window.StatusText, Is.EqualTo("ПРИЁМ ОТКРЫТ"));
        Assert.That(session.OfferedOrder.OrderId, Is.EqualTo("A-001"));
        Assert.That(session.Orders.All(order => order.OrderId != "boris-introduction"), Is.True);
        Assert.That(GameObject.Find("Introduction kit and descent"), Is.Null);
    }

    [UnityTest]
    public IEnumerator BorisMouseRepairFromNewGameToOpenReception()
    {
        using var settings = new SettingsSnapshot();
        GameplaySettings.Subtitles = true;
        yield return AcceptAndContinueBoris();
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        yield return RepairThroughSpeech(store, false);
        Assert.That(SettingsMenu.ToggleHoldEnabled, Is.False);
        yield return ServeMira();
    }

    [UnityTest]
    public IEnumerator SilentFirstShiftWithTwoClicksThroughMirasPayment()
    {
        using var settings = new SettingsSnapshot();
        PlayerPrefs.SetInt(HoldModeKey, 1);
        GameplaySettings.Subtitles = true;
        GameplaySettings.UiScale = 100;
        PlayerPrefs.SetFloat("BORis.Audio.Volume", 0);
        SettingsMenu.RestorePreferences();
        yield return AcceptAndContinueBoris(readMail: true);
        Assert.That(AudioListener.volume, Is.Zero);
        yield return RepairThroughSpeech(new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2), false, true);
        Assert.That(AudioListener.volume, Is.Zero);
        Assert.That(SettingsMenu.ToggleHoldEnabled, Is.True);
        yield return ServeMira();
    }

    IEnumerator ServeMira()
    {
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.VisitorRobot.IsMira, Is.True);
        Assert.That(session.ActiveOrder, Is.Null);
        Assert.That(session.Window.Talk(out string reason), Is.True, reason);
        Assert.That(session.Window.TryAcceptCard(out reason), Is.True, reason);
        var id = session.ActiveOrderId;
        Assert.That(session.Transport.TryPickUp(out reason), Is.True, reason);
        var mat = GameObject.Find("ServiceMat").GetComponent<Collider>().bounds;
        Assert.That(session.Transport.TryDrop(new Ray(mat.center + Vector3.up * .5f, Vector3.down), 1), Is.True);
        var mira = session.ActiveRobot;
        yield return ReturnToBench();
        var view = Object.FindAnyObjectByType<PlayerController>().View;
        var label = Object.FindObjectsByType<Text>(FindObjectsInactive.Include).Single(t => t.name == "Hint");
        SaveFrame(view, label, "14-mira", true);
        yield return MiraServiceTests.FinishAtBench(mira, view);
        Assert.That(session.IsRepairComplete, Is.True);
        SaveFrame(view, label, "15-shoulder", true);
        Object.FindAnyObjectByType<InteractionController>().ExitWorkbench();
        yield return new WaitForSeconds(.75f);
        RobotTransportTestFlow.Deliver(session);
        Assert.That(session.Window.TrySend(out reason), Is.True, reason);
        Assert.That(session.Window.SpeechText, Does.Contain("кораблик"));
        yield return new WaitUntil(() => !session.Window.IsBusy, TimeSpan.FromSeconds(12), () => Assert.Fail("Mira stuck"));
        Assert.That(session.Balance, Is.EqualTo(100));
        yield return null;
        SaveFrame(view, label, "16-paid", true);
        var canvas = label.canvas.rootCanvas.transform;
        var receipt = RectTransformUtility.CalculateRelativeRectTransformBounds(canvas, canvas.Find("Paid receipt"));
        var guide = RectTransformUtility.CalculateRelativeRectTransformBounds(canvas, canvas.Find("RepairGuide"));
        Assert.That(receipt.max.x, Is.LessThan(guide.min.x), "The payment stamp covers the next objective.");
        yield return ResumeRepair(false);
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.TryDeliverOrder(id, out _), Is.False);
        Assert.That(session.Balance, Is.EqualTo(100));
        Assert.That(session.MiraServiced && session.MiraStickerKept, Is.True);
        Assert.That(session.CompletedOrders, Is.EqualTo(1));
        Assert.That(session.OfferedOrder.OrderId, Is.EqualTo("B-001"));
        Assert.That(Object.FindObjectsByType<RobotRepair>(), Has.Length.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator TwoClickMiraCoverAndShoulderFromAResumedOrder()
    {
        PlayerPrefs.SetInt(HoldModeKey, 1);
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "A-001", activeOrder = "A-001", hasSolderingStation = true,
            activeInstance = Guid.NewGuid().ToString("N"), activeReward = 100,
            customer = new CustomerRepair { location = CustomerLocation.Workbench }
        }, out var reason), Is.True, reason);
        yield return ResumeRepair(false);
        yield return ReturnToBench();
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        yield return MiraServiceTests.FinishAtBench(session.ActiveRobot, Object.FindAnyObjectByType<PlayerController>().View);
        Assert.That(session.IsRepairComplete, Is.True);
    }

#if UNITY_EDITOR
    [UnityTest]
    public IEnumerator CoastalRepairThroughFirstSteps()
    {
        yield return ResumeRepair(true);
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        session.Opening.Interact(GameObject.Find("Main light switch").GetComponent<Collider>());
        Assert.That(session.Window.TrySend(out string reason), Is.True, reason);
        yield return new WaitUntil(()=>!session.Window.IsBusy, TimeSpan.FromSeconds(15), ()=>Assert.Fail("Delivery failed"));
        Assert.That(session.Window.Talk(out reason), Is.True, reason);
        Assert.That(session.Window.TryAcceptCard(out reason), Is.True, reason);
        Assert.That(session.Transport.TryPickUp(out reason), Is.True, reason);
        session.Transport.CancelCarry();
        yield return RepairThroughSpeech(new WorkshopProgressStore(session.SavePath, 2), true);
    }
#endif

    internal static void AssertDialogue(Text hint, string spoken)
    {
        var caption = hint.canvas.rootCanvas.transform.Find("Dialogue");
        Assert.That(caption != null && caption.gameObject.activeInHierarchy, Is.True, spoken);
        var words = caption.GetComponentsInChildren<Text>();
        var parts = spoken.Split(new[] { " · " }, 2, StringSplitOptions.None);
        Assert.That(words[0].text.Replace(" ", ""), Is.EqualTo(parts[0].ToUpperInvariant().Replace(" ", "")));
        Assert.That(string.Join(" ", words.Skip(1).Select(word => word.text)).Trim(), Is.EqualTo(parts[1]));
        Assert.That(hint.GetComponentInParent<CanvasGroup>().alpha, Is.Zero, "Old hint panel under the dialogue");
    }

    IEnumerator ReturnToBench()
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        var mat = GameObject.Find("ServiceMat").GetComponent<Collider>();
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = mat.bounds.center - Vector3.forward * 1.45f - Vector3.up * 1.05f;
        body.enabled = true;
        LookAt(player, mat.bounds.center - Vector3.forward * .2f);
        yield return null;
        yield return PressMouse();
        yield return new WaitForSecondsRealtime(1.5f);
        Assert.That(player.GetComponent<InteractionController>().IsAtWorkbench, Is.True);
    }

    IEnumerator RepairThroughSpeech(WorkshopProgressStore store, bool coastal, bool twoClicks = false)
    {
        string instance = Object.FindAnyObjectByType<WorkshopSession>().ActiveOrderId;
        yield return CarryAndCleanBoris(store, instance, coastal, twoClicks || coastal);
        if (coastal) PlayerPrefs.SetInt(HoldModeKey, 0);
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.ActiveOrderId, Is.EqualTo(instance));
        var robot = session.ActiveRobot;
        var bench = robot.GetComponentInParent<Workbench>();
        var player = Object.FindAnyObjectByType<PlayerController>();
        var input = player.GetComponent<InteractionController>();
        var view = player.View;
        yield return ReturnToBench();
        Assert.That(bench.IsOccupied, Is.True);
        Vector3 start = view.transform.position;
        Vector3 objectStart = robot.InspectionPivot.position;
        bench.UpdateView(Vector2.zero, 1f);
        yield return new WaitForSecondsRealtime(1.3f);
        Assert.That(Vector3.Distance(start, view.transform.position), Is.LessThan(.002f));
        Assert.That(Vector3.Dot(robot.InspectionPivot.position - objectStart, view.transform.forward), Is.LessThan(-.01f));
        bench.AlignInspection();
        yield return new WaitForSecondsRealtime(1.3f);
        Assert.That(Vector3.Distance(start, view.transform.position), Is.LessThan(.02f));
        Assert.That(Vector3.Distance(objectStart, robot.InspectionPivot.position), Is.LessThan(.02f));

        var label = Object.FindObjectsByType<Text>(FindObjectsInactive.Include).Single(t => t.name == "Hint");
        void Capture(string name, bool includeHud = false) => SaveFrame(view, label, name, includeHud);
        Capture("01-open");
        IEnumerator Move(Vector3 world, bool down = false)
        {
            Vector3 screen = view.WorldToScreenPoint(world);
            Assert.That(view.pixelRect.Contains(screen), Is.True, $"Off screen {world} -> {screen}, {view.pixelRect}");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = screen, buttons = (ushort)(down ? 1 : 0) });
            yield return null;
            yield return null;
        }
        IEnumerator ClickAt(Vector3 world)
        {
            yield return Move(world);
            yield return Move(world, true);
            yield return Move(world);
        }
        IEnumerator Fasten(RepairPart part, bool tightening)
        {
            foreach (var screw in part.Screws)
            {
                var point = screw.transform.position;
                yield return Move(point);
                Assert.That(input.PointedScrew, Is.SameAs(screw), $"Blocked by {input.PointedObject}");
                yield return Move(point, true);
                if (twoClicks) yield return Move(point);
                yield return new WaitForSecondsRealtime(1.2f);
                yield return Move(point);
                Assert.That(tightening ? screw.IsTight : screw.IsRemoved, Is.True, input.Feedback);
            }
        }
        IEnumerator Install(RepairPart part, bool miss = false)
        {
            Vector3 from = part.transform.position;
            Vector3 to = miss ? robot.TalkAnchor.position : part.InstallationAnchor.position;
            yield return Move(from);
            Assert.That(input.PointedPart, Is.SameAs(part), $"Blocked by {input.PointedObject}");
            Vector3 grip = part == robot.Cover ? SurfaceGrip(view, part) : default;
            yield return Move(from, true);
            if (twoClicks) yield return Move(from);
            if (part == robot.Cover)
            {
                var a = part.InstallationAnchor;
                yield return DragTo(view.WorldToScreenPoint(a.TransformPoint(grip + new Vector3(0, -.14f, -.082f))), 12);
                yield return new WaitUntil(() => Vector3.Distance(part.transform.position, a.TransformPoint(0, -.14f, -.082f)) < .002f
                    && Quaternion.Angle(part.transform.rotation, a.rotation) < .1f,
                    TimeSpan.FromSeconds(2), () => Assert.Fail($"Cover at {a.InverseTransformPoint(part.transform.position)} " +
                        $"angle {Quaternion.Angle(part.transform.rotation, a.rotation)} grip {grip} held {input.HeldPart}"));
                yield return null;
                to = a.TransformPoint(grip + new Vector3(0, .01f, -.082f));
                yield return DragTo(view.WorldToScreenPoint(to), 10);
                yield return new WaitUntil(() => input.DropAnchor == a, TimeSpan.FromSeconds(1),
                    () => Assert.Fail($"Slide ended at {a.InverseTransformPoint(part.transform.position)}"));
            }
            yield return Move(to, !twoClicks);
            Assert.That(input.DropAnchor, Is.EqualTo(miss ? null : part.InstallationAnchor), part.name);
            if (twoClicks)
            {
                if (!miss && part.Kind == RepairPartKind.Drive)
                {
                    yield return new WaitForSecondsRealtime(.4f);
                    Capture("01b-socket", true);
                }
                yield return Move(to, true);
            }
            yield return Move(to);
            yield return PlayInput.WaitForPlacement(input);
            Assert.That(part.IsInstalled, Is.EqualTo(!miss), input.Feedback);
            yield return new WaitForSecondsRealtime(.35f);
        }
        Vector3 Plug() => robot.Connector.transform.Find("Plug").position;
        var old = robot.InstalledDrive;
        var spare = robot.GetComponentsInChildren<RepairPart>().Single(p => p.Kind == RepairPartKind.Drive && !p.Faulty);
        var seam = robot.SolderJoint;
        Assert.That(robot.CanTurn(old.Screws[0], out _), Is.False);
        yield return ClickAt(Plug());
        Assert.That(robot.Connector.IsConnected, Is.False, $"Blocked by {input.PointedObject}");
        Assert.That(robot.CanPlace(spare, true, out string reason), Is.False);
        Assert.That(reason, Does.Contain("занято"));
        yield return Fasten(old, false);
        yield return ClickAt(old.transform.position);
        yield return new WaitForSecondsRealtime(.4f);
        Assert.That(old.IsSupported && !old.IsInstalled, Is.True, input.Feedback);
        yield return Install(spare, true);
        Assert.That(spare.IsSupported, Is.True);
        yield return Install(spare);
        Assert.That(robot.CanToggleConnection(robot.Connector, out _), Is.False);
        yield return Fasten(spare, true);
        Capture("02-drive");
        yield return ClickAt(Plug());
        Assert.That(robot.PowerStatus, Is.EqualTo("Питание есть"));
        Assert.That(player.GetComponentsInChildren<Text>().Any(t => t.text.Contains(robot.PowerStatus)), Is.False);
        Capture("02a-connection", true);
        Assert.That(robot.CanSolder(seam, session, out _), Is.False);
        IEnumerator Probe(ArmProbe expected, string frame)
        {
            yield return ClickAt(bench.TestButton.bounds.center);
            Assert.That(robot.IsProbing, Is.True, $"Blocked by {input.PointedObject}");
            yield return new WaitForSecondsRealtime(expected == ArmProbe.Response ? .78f : .42f);
            Capture(frame, true);
            if (expected == ArmProbe.Response)
            {
                yield return new WaitForSecondsRealtime(.31f);
                Capture("03c-wrist", true);
            }
            yield return new WaitUntil(() => !robot.IsTesting, TimeSpan.FromSeconds(5), () => Assert.Fail("Probe timed out"));
            Assert.That(robot.LastProbe, Is.EqualTo(expected));
            Assert.That(robot.CanTalk, Is.False);
        }
        yield return Probe(ArmProbe.Silent, "02b-silent");
        if (twoClicks)
        {
            yield return null;
            yield return ResumeRepair(false);
            yield return ReturnToBench();
            session = Object.FindAnyObjectByType<WorkshopSession>();
            Assert.That(session.ActiveOrderId, Is.EqualTo(instance));
            robot = session.ActiveRobot;
            Assert.That(robot.LastProbe, Is.EqualTo(ArmProbe.Silent));
            Assert.That(robot.JointFaultFound, Is.False);
            Assert.That(robot.Findings, Does.Not.Contain("разрыв"));
            Assert.That(session.Opening.CurtainProgress, Is.Zero);
            bench = robot.GetComponentInParent<Workbench>();
            player = Object.FindAnyObjectByType<PlayerController>();
            input = player.GetComponent<InteractionController>();
            view = player.View;
            label = Object.FindObjectsByType<Text>(FindObjectsInactive.Include).Single(t => t.name == "Hint");
            seam = robot.SolderJoint;
            yield return KeyStroke(Key.Tab);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(player.GetComponent<RepairHUD>().IsJournalOpen, Is.True);
            Capture("02c-restored", true);
            yield return KeyStroke(Key.Tab);
        }
        yield return ClickAt(Plug());
        Assert.That(robot.HasDrivePower, Is.False);
        bench.UpdateView(new Vector2(30f, 24f), 1f);
        bench.UpdateView(Vector2.zero, 1f);
        yield return new WaitForSecondsRealtime(1.4f);
        if (twoClicks)
        {
            yield return ClickAt(seam.PointOnSeam(.01f));
            Assert.That(robot.JointFaultFound && !input.Soldering.IsActive, Is.True);
        }
        for (int i = 0; i <= 20; i++)
        {
            yield return Move(seam.PointOnSeam(.01f + .98f * i / 20f), !twoClicks || i == 0);
            if (i == 0) yield return WaitForIron(input.Soldering);
            if (i == 9) Capture("03-solder");
            if (!seam.IsRepaired) Assert.That(input.Soldering.HasContact, Is.True, $"Lost seam at {i}/20, {input.PointedObject}");
        }
        yield return Move(seam.PointOnSeam(.99f));
        Assert.That(seam.IsRepaired, Is.True, $"Progress {seam.Progress}");
        bench.AlignInspection();
        yield return new WaitForSecondsRealtime(1.4f);
        yield return ClickAt(Plug());
        Assert.That(robot.HasDrivePower && robot.IsFunctional, Is.True);
        yield return Probe(ArmProbe.Response, "03b-response");
        yield return Install(robot.Cover);
        yield return Fasten(robot.Cover, true);
        Capture("04-closed");
        yield return ClickAt(bench.TestButton.bounds.center);
        Assert.That(robot.IsTesting, Is.True, $"Test button blocked by {input.PointedObject}");
        yield return new WaitUntil(() => !robot.IsTesting, TimeSpan.FromSeconds(8), () => Assert.Fail("Test timed out"));
        Assert.That(robot.CanTalk, Is.True);
        Capture("05-awake");
        yield return ClickAt(robot.TalkAnchor.position);
        yield return new WaitForSecondsRealtime(.4f);
        Assert.That(robot.BorisSubtitle, Does.Contain("Связь восстановлена."), $"Head blocked by {input.PointedObject}");
        AssertDialogue(label, robot.BorisSubtitle);
        yield return new WaitForSecondsRealtime(.53f);
        Capture("06-talk", true);
        var speech = robot.TalkAnchor.GetComponent<AudioSource>();
        Assert.That(speech.isPlaying, Is.True);
        Assert.That(speech.clip.name, Is.EqualTo("BorisFirstLine"));
        Assert.That(robot.TryTalk(), Is.False);
        // The greeting must not lock the tray, even if a leg is picked before the arm.
        var leg = robot.GetComponentsInChildren<BorisMount>().First(m => m.Label == "Левая нога");
        var slot = leg.Handle;
        yield return Move(slot);
        yield return Move(slot, true);
        Assert.That(input.HeldLimb, Is.SameAs(leg), input.LimbFeedback);
        yield return Move(slot);
        if (twoClicks) yield return ClickAt(slot);
        Assert.That(input.HeldLimb, Is.Null);
        Assert.That(leg.Handle, Is.EqualTo(slot));
        yield return new WaitUntil(() => robot.BorisSubtitle.Contains("Мастер?.. Это вы?"),
            TimeSpan.FromSeconds(4), () => Assert.Fail("Boris did not recognise the player"));
        yield return null;
        AssertDialogue(label, robot.BorisSubtitle);
        yield return new WaitForSecondsRealtime(1.1f);
        Assert.That(speech.clip.name, Is.EqualTo("BorisRecognition"));
        Assert.That(speech.isPlaying, Is.True);
        Capture("06b-recognition", true);
        yield return new WaitUntil(() => robot.BorisSubtitle.Contains("Приделайте мне ноги, пожалуйста."),
            TimeSpan.FromSeconds(4), () => Assert.Fail("Missing request for legs"));
        yield return null;
        AssertDialogue(label, robot.BorisSubtitle);
        yield return new WaitForSecondsRealtime(1.1f);
        Assert.That(speech.clip.name, Is.EqualTo("BorisLegs"));
        Assert.That(speech.isPlaying, Is.True);
        Capture("06c-legs", true);
        yield return new WaitUntil(() => robot.CanTalk, TimeSpan.FromSeconds(5), () => Assert.Fail("Speech never ended"));
        Assert.That(speech.isPlaying, Is.False);
        Assert.That(robot.BorisSubtitle, Is.Empty);
        Assert.That(session.IsRepairComplete, Is.False);
        yield return FinishBoris(coastal, resumeBetweenWelds: twoClicks);
    }

    [UnityTest]
    public IEnumerator BorisPowerSilenceAndThreeSeparateRequests()
    {
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "boris-introduction", activeOrder = "boris-introduction",
            activeInstance = Guid.NewGuid().ToString("N"), hasSolderingStation = true,
            introductionAtWorkbench = true, introductionCoverParked = true, introductionCleanZones = 7,
            introductionRepair = new IntroductionRepair { drive = IntroductionDrive.Replacement }
        }, out string reason), Is.True, reason);
        yield return ResumeRepair(false);
        var player = Object.FindAnyObjectByType<PlayerController>();
        var input = player.GetComponent<InteractionController>();
        var mat = GameObject.Find("ServiceMat").GetComponent<Collider>();
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = mat.bounds.center - Vector3.forward * 1.45f - Vector3.up * 1.05f;
        body.enabled = true;
        LookAt(player, mat.bounds.center - Vector3.forward * .2f);
        yield return null;
        yield return PressMouse();
        yield return new WaitForSecondsRealtime(1.3f);
        Assert.That(input.IsAtWorkbench, Is.True);
        var robot = input.Robot;
        var bench = robot.GetComponentInParent<Workbench>();
        Text Label(string name) => Object.FindObjectsByType<Text>(FindObjectsInactive.Include).Single(t => t.name == name);
        var hint = Label("Hint");
        var facts = Label("DiagnosisText");
        IEnumerator KeyPress(Key key)
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return null;
            yield return null;
        }
        IEnumerator Point(Vector3 world)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = player.View.WorldToScreenPoint(world) });
            yield return null;
            yield return null;
        }
        var lamp = GameObject.Find("Workbench lamp switch").GetComponent<Collider>();
        var taskLight = GameObject.Find("TaskLight").GetComponent<Light>();
        Assert.That(taskLight.enabled, Is.True);
        var viewport = player.View.WorldToViewportPoint(lamp.bounds.center);
        Assert.That(viewport.x, Is.InRange(.05f, .35f), viewport.ToString());
        Assert.That(viewport.y, Is.InRange(.12f, .92f), viewport.ToString());
        yield return Point(lamp.bounds.center);
        Assert.That(input.PointedLamp, Is.SameAs(lamp), $"Lamp hidden behind {input.PointedObject}");
        Assert.That(lamp.transform.position.y, Is.GreaterThan(1.5f));
        yield return LampGesture.Pull(player.View.WorldToScreenPoint(lamp.bounds.center));
        Assert.That(taskLight.enabled, Is.False);
        yield return new WaitForSecondsRealtime(.3f);
        SaveFrame(player.View, hint, "bench-dark", true);
        yield return LampGesture.Pull(player.View.WorldToScreenPoint(lamp.bounds.center));
        Assert.That(taskLight.enabled && input.IsAtWorkbench, Is.True);
        yield return new WaitForSecondsRealtime(.3f);
        SaveFrame(player.View, hint, "bench-lit", true);
        yield return Point(robot.SolderJoint.PointOnSeam(.5f));
        yield return KeyPress(Key.Digit1);
        Assert.That(input.BrushSelected, Is.True);
        yield return Point(robot.InstalledDrive.transform.position);
        Assert.That(input.PointedPart, Is.SameAs(robot.InstalledDrive));
        yield return new WaitForSecondsRealtime(.65f);
        Assert.That(robot.InspectedDrive, Is.Null, "Passing a brush over the motor is not a visual inspection.");
        yield return Point(robot.SolderJoint.PointOnSeam(.5f));
        yield return KeyPress(Key.Digit1);
        yield return new WaitForSecondsRealtime(4.3f);
        Assert.That(robot.JointFaultFound, Is.False);
        Assert.That(robot.SolderJoint.Progress, Is.Zero);
        Assert.That(robot.Findings, Is.EqualTo("Питание есть"));
        Assert.That(hint.text, Does.Not.Contain("пайк").And.Not.Contain("разрыв"));
        Assert.That(player.GetComponentInChildren<RepairHintView>().Target, Is.Null);
        yield return Point(bench.TestButton.bounds.center);
        yield return PressMouse();
        Assert.That(robot.IsProbing, Is.True);
        yield return KeyPress(Key.Escape);
        Assert.That(input.IsAtWorkbench && !robot.IsTesting, Is.True);
        Assert.That(robot.LastProbe, Is.EqualTo(ArmProbe.None));
        yield return PressMouse();
        yield return new WaitForSecondsRealtime(1.6f);
        Assert.That(robot.LastProbe, Is.EqualTo(ArmProbe.Silent));
        SaveFrame(player.View, hint, "reading", true);
        var hud = player.GetComponent<RepairHUD>();
        Assert.That(player.GetComponentsInChildren<Text>().Any(t => t.text.Contains("рука не отвечает")), Is.False);
        yield return KeyPress(Key.Tab);
        Assert.That(hud.IsJournalOpen, Is.True);
        Assert.That(hud.CurrentGoal, Is.EqualTo("Рука не отвечает"));
        Assert.That(Label("JournalObservations").text, Does.Contain("рука не отвечает").And.Not.Contain("разрыв"));
        SaveFrame(player.View, hint, "journal", true);
        yield return Point(robot.Connector.transform.Find("Plug").position);
        yield return PressMouse();
        Assert.That(robot.Connector.IsConnected, Is.True, "A click through the journal must not unplug the drive");
        yield return KeyPress(Key.Escape);
        Assert.That(input.IsAtWorkbench && !hud.IsJournalOpen, Is.True);
        yield return KeyPress(Key.Tab);
        yield return KeyPress(Key.F1);
        Assert.That(hud.IsJournalOpen, Is.False);
        Assert.That(player.GetComponentInChildren<RepairHintView>().Target, Is.SameAs(robot.Connector.transform),
            "After a silent probe F1 should point at the connected supply before inspecting the joint.");
        Assert.That(robot.JointFaultFound, Is.False);
        yield return KeyPress(Key.Tab);
        yield return KeyPress(Key.H);
        Assert.That(hud.IsJournalOpen, Is.False);
        Assert.That(facts.gameObject.activeInHierarchy, Is.True);
        Assert.That(facts.text, Does.Contain("рука не отвечает").And.Not.Contain("разрыв"));
        string[] prompts = { "Куда смотреть?", "Как проверить?", "Что сделать?" };
        for (int i = 1; i <= 3; i++)
        {
            var button = ButtonNamed("DiagnosisHelpButton");
            Assert.That(button.GetComponentInChildren<Text>().text, Is.EqualTo(prompts[i - 1]));
            Click(button);
            yield return null;
            yield return null;
            if (i < 3) Assert.That(facts.text, Does.Not.Contain("под приводом").IgnoreCase.And.Not.Contain("паяльник"));
            else Assert.That(facts.text, Does.Contain("паяльник"));
            Canvas.ForceUpdateCanvases();
            var layout = facts.GetGenerationSettings(facts.GetPixelAdjustedRect().size);
            layout.verticalOverflow = VerticalWrapMode.Overflow;
            using (var full = new TextGenerator())
            {
                full.Populate(facts.text, layout);
                Assert.That(facts.cachedTextGenerator.characterCountVisible, Is.EqualTo(full.characterCountVisible),
                    $"Advice {i} must leave its last line above the help button.");
            }
            var highlight = player.GetComponentInChildren<RepairHintView>();
            Assert.That(highlight.Target, Is.EqualTo(i == 3 ? robot.SolderJoint.transform : null));
            if (i == 3)
                Assert.That(RectTransformUtility.RectangleContainsScreenPoint(highlight.rectTransform,
                    player.View.WorldToScreenPoint(robot.SolderJoint.PointOnSeam(.5f))), Is.True,
                    "The overlay must frame the actual break at the Game view resolution.");
            SaveFrame(player.View, hint, "advice-" + i, true, i == 3 ? highlight : null);
        }
        Assert.That(robot.JointFaultFound, Is.False);
        Assert.That(robot.SolderJoint.Progress, Is.Zero);
        yield return KeyPress(Key.Escape);
        Assert.That(input.IsAtWorkbench && !facts.gameObject.activeInHierarchy, Is.True);
        PlayerPrefs.SetInt(HoldModeKey, 1);
        yield return Point(robot.Connector.transform.Find("Plug").position);
        yield return PressMouse();
        Assert.That(robot.Connector.IsConnected, Is.False);
        yield return Point(robot.SolderJoint.PointOnSeam(.5f));
        yield return PressMouse();
        Assert.That(robot.JointFaultFound, Is.True);
        Assert.That(input.Soldering.IsActive, Is.False);
        yield return Point(robot.SolderJoint.PointOnSeam(.02f));
        Assert.That(robot.SolderJoint.Progress, Is.Zero);
        yield return PressMouse();
        Assert.That(input.Soldering.IsActive, Is.True);
        yield return WaitForIron(input.Soldering);
        yield return Point(robot.SolderJoint.PointOnSeam(.48f));
        yield return KeyPress(Key.Escape);
        Assert.That(input.Soldering.IsActive, Is.False);
        Assert.That(robot.SolderJoint.Progress, Is.InRange(.3f, .65f));
        yield return Point(robot.SolderJoint.PointOnSeam(.99f));
        yield return PressMouse();
        yield return WaitForIron(input.Soldering);
        yield return Point(robot.SolderJoint.PointOnSeam(.41f));
        Assert.That(robot.SolderJoint.IsRepaired, Is.True);
        Assert.That(player.GetComponentsInChildren<Text>().Any(t => t.text.Contains("Контакт восстановлен")), Is.False);
        SaveFrame(player.View, hint, "repaired-before-h", true);
        yield return KeyPress(Key.H);
        Assert.That(facts.text, Does.Contain("Контакт восстановлен").And.Not.Contain("паяльник"));
        SaveFrame(player.View, hint, "repaired", true);
    }

    static WaitUntil WaitForIron(SolderingTool iron) =>
        new WaitUntil(() => iron.IsActive && iron.HasContact, TimeSpan.FromSeconds(3),
            () => Assert.Fail("The iron did not reach the broken trace."));

    [UnityTest]
    public IEnumerator ThreeWeldsWithToggleAndBlockedDescent()
    {
        using var preferences = new SettingsSnapshot();
        GameplaySettings.BenchMotion = 65;
        var saved = new WorkshopProgress
        {
            version = 2, nextOrder = "boris-introduction", activeOrder = "boris-introduction",
            activeInstance = Guid.NewGuid().ToString("N"), hasSolderingStation = true,
            introductionAtWorkbench = true, introductionCleanZones = 7,
            introductionRepair = new IntroductionRepair
            {
                drive = IntroductionDrive.Replacement, powerObserved = true, soldered = true, tested = true, spoken = true
            }
        };
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(saved, out _), Is.True);
        yield return ResumeRepair(false);
        var player = Object.FindAnyObjectByType<PlayerController>();
        var mat = GameObject.Find("ServiceMat").GetComponent<Collider>();
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = mat.bounds.center - Vector3.forward * 1.45f - Vector3.up * 1.05f;
        body.enabled = true;
        LookAt(player, mat.bounds.center - Vector3.forward * .2f);
        yield return null;
        yield return PressMouse();
        yield return new WaitForSecondsRealtime(1.3f);
        yield return FinishBoris(true, true);
    }

    static void AssertShoulderSupport(Workbench bench, Camera view, Transform left, Transform right)
    {
        // Measure the posed leather, not the pivot of the glove. At least
        // the heel and the fingertips must touch the same work surface.
        var surface = bench.transform.Find("ServiceMat").TransformPoint(0,.5f,0);
        var mesh = new Mesh();
        try
        {
            left.GetComponent<SkinnedMeshRenderer>().BakeMesh(mesh);
            float heel = float.PositiveInfinity, pads = float.PositiveInfinity;
            foreach (var vertex in mesh.vertices)
            {
                var p = left.TransformPoint(vertex);
                float gap = Vector3.Dot(p-surface,bench.transform.up);
                if (vertex.z < .09f) heel = Mathf.Min(heel,gap);
                else pads = Mathf.Min(pads,gap);
            }
            Assert.That(heel, Is.InRange(-.001f,.0015f), "Heel of supporting palm above or inside the bench.");
            Assert.That(pads, Is.InRange(-.001f,.0015f), "Supporting fingertips above or inside the bench.");
            var cuff = left.Find("Rolled sleeve");
            cuff.GetComponent<SkinnedMeshRenderer>().BakeMesh(mesh);
            float clearance = mesh.vertices.Min(v => Vector3.Dot(cuff.TransformPoint(v)-surface,bench.transform.up));
            Assert.That(clearance, Is.GreaterThan(0), "Left sleeve passed through the bench.");
        }
        finally { Object.Destroy(mesh); }
        var chest = left.parent.Find("Workbench · chest");
        Assert.That(view.transform.InverseTransformPoint(chest.position).x, Is.LessThan(-.24f));
        var sleeve = right.Find("Rolled sleeve");
        var elbow = sleeve.Find("Elbow");
        var hinge = elbow.TransformPoint(0,0,-.285f);
        var shoulder = elbow.TransformPoint(0,0,-.630f);
        Assert.That(Vector3.Distance(sleeve.position,hinge),
            Is.EqualTo(.285f).Within(.001f), "Reaching must not stretch the forearm.");
        Assert.That(Vector3.Distance(hinge,shoulder),Is.EqualTo(.345f).Within(.001f),
            "Reaching must not stretch the upper arm.");
        if (GameplaySettings.BenchMotion >= 65 && view.aspect >= 4f/3f)
        {
            var lower = view.WorldToViewportPoint(shoulder);
            var upper = view.WorldToViewportPoint(hinge);
            Assert.That(lower.y, Is.LessThan(0f),"Cloth beyond the shoulder should stay below the frame.");
            if (upper.y < 0)
            {
                lower = upper;
                upper = view.WorldToViewportPoint(sleeve.position);
            }
            float entry = Mathf.Lerp(lower.x,upper.x,Mathf.InverseLerp(lower.y,upper.y,0));
            Assert.That(entry,Is.GreaterThan(.54f),"Right sleeve entered from the sternum.");
        }
        Assert.That(Vector3.Angle(right.forward,sleeve.forward), Is.LessThan(24f),
            "The wrist should not be at the limit of its bend on the far seam.");
        Assert.That(Vector3.Angle(sleeve.forward,elbow.forward), Is.InRange(18f,32f),
            "The torch elbow should extend without locking.");
    }

    static void AssertTorchInFrame(Camera view, SkinnedMeshRenderer glove)
    {
        // Include fingertips, cuff and the render-only parallax. The wrist
        // pivot alone was still visible when half the glove was cut off.
        var presence = glove.GetComponentInParent<MasterPresence>();
        var mesh = new Mesh();
        try
        {
            glove.BakeMesh(mesh);
            float margin = 1;
            foreach (var vertex in mesh.vertices)
            {
                var world = glove.transform.TransformPoint(vertex);
                float depth = Vector3.Dot(world-view.transform.position,view.transform.forward);
                var uv = view.WorldToViewportPoint(world-presence.BenchViewOffset(depth));
                margin = Mathf.Min(margin,Mathf.Min(Mathf.Min(uv.x,1-uv.x),Mathf.Min(uv.y,1-uv.y)));
            }
            Assert.That(margin,Is.GreaterThan(.015f),"Glove clipped on the fast move to Boris's head.");
        }
        finally { Object.Destroy(mesh); }
    }

    static void AssertTorchClear(SkinnedMeshRenderer hand, Transform cover)
    {
        var mesh = new Mesh();
        try
        {
            hand.BakeMesh(mesh);
            var local = cover.worldToLocalMatrix * hand.localToWorldMatrix;
            float gap = 1;
            foreach (var v in mesh.vertices)
            {
                var p = local.MultiplyPoint3x4(v);
                float edge = Mathf.Max(Mathf.Abs(p.x)-.4f,Mathf.Abs(p.y)-.31f);
                float screw = ((Vector2)p-new Vector2(-.275f,.23f)).magnitude-.0394f;
                gap = Mathf.Min(gap,Mathf.Max(edge,-.0433f-p.z));
                gap = Mathf.Min(gap,Mathf.Max(screw,-.0715f-p.z));
            }
            Assert.Greater(gap,.002f,"Glove fouled the cover or upper screw at the shoulder weld");
        }
        finally { Object.Destroy(mesh); }
    }

    IEnumerator ObstructColdTorch(Camera view, WeldingTool welder, Vector3 hover, Vector3 seam, Action assertCold)
    {
        // At rest over the face, obstruct the 69 mm brass collar only. A
        // nozzle raycast alone must miss this obstacle. No renderer is needed.
        PlayInput.Move(mouse,view.WorldToScreenPoint(hover));
        yield return new WaitForSeconds(.6f);
        assertCold();
        var torch = welder.transform;
        Vector3 Collar() => torch.TransformPoint(0,.145f,0);
        var free = torch.position;
        Vector2 pixel = view.WorldToScreenPoint(free);
        var ray = view.ScreenPointToRay(pixel);
        var stop = new GameObject("Barrel clearance probe").AddComponent<BoxCollider>();
        try
        {
            stop.transform.SetPositionAndRotation(Collar(),Quaternion.LookRotation(ray.direction));
            stop.size = new Vector3(.06f,.06f,.03f);
            Physics.SyncTransforms();
            Assert.False(stop.Raycast(ray,out _,3f),"Obstacle must leave the nozzle ray open");
            for (int frame=0; frame<4; frame++)
            {
                yield return null;
                assertCold();
                var collar = Collar();
                Assert.Greater(Vector3.Dot(free-torch.position,ray.direction),.03f,"Barrel failed to lift");
                Assert.Greater(Vector3.Distance(collar,stop.ClosestPoint(collar)),.035f,"Collar inside obstacle");
                Assert.Less(Vector2.Distance(pixel,view.WorldToScreenPoint(torch.position)),.5f,"Aim shifted at contact");
            }
        }
        finally
        {
            stop.enabled = false;
            Object.Destroy(stop.gameObject);
        }
        PlayInput.Move(mouse,view.WorldToScreenPoint(seam));
        for (int frame=0; frame<3; frame++) yield return null;
        Assert.True(welder.Contact,"Clearing the obstacle delayed re-engagement");
    }

    IEnumerator FinishBoris(bool coastal, bool block = false, bool resumeBetweenWelds = false)
    {
        bool toggle = coastal || block || resumeBetweenWelds;
        PlayerPrefs.SetInt(HoldModeKey, toggle ? 1 : 0);
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        var robot = session.ActiveRobot;
        var bench = robot.GetComponentInParent<Workbench>();
        var player = Object.FindAnyObjectByType<PlayerController>();
        var input = player.GetComponent<InteractionController>();
        var view = player.View;
        var label = Object.FindObjectsByType<Text>(FindObjectsInactive.Include).Single(t => t.name == "Hint");
        void Capture(string name) => SaveFrame(view, label, (coastal ? "sea-" : "shop-") + name, true);
        IEnumerator Move(Vector3 world, bool down = false)
        {
            Vector3 screen = view.WorldToScreenPoint(world);
            Assert.That(view.pixelRect.Contains(screen), Is.True, $"Off screen {world} -> {screen}, {view.pixelRect}");
            PlayInput.Move(mouse, screen);
            PlayInput.Set(mouse.leftButton, down);
            yield return null;
            yield return null;
        }
        Assert.That(bench.IsOccupied, Is.True);
        Assert.That(robot.CanWalk(out _), Is.False);
        yield return new WaitUntil(() => bench.IsFocused && !input.IsViewMoving, TimeSpan.FromSeconds(3),
            () => Assert.Fail("Bench camera still moving before the first limb pickup"));
        Capture("07-kit");
        for (int i = 0; i < 3; i++)
        {
            var mount = robot.NextMount;
            Vector3 from = mount.Handle;
            IEnumerator Pick()
            {
                yield return Move(from);
                Assert.That(input.PointedMount, Is.SameAs(mount), $"Picking {mount.Label} blocked by {input.PointedObject}");
                yield return Move(from, true);
                Assert.That(input.HeldLimb, Is.SameAs(mount), input.LimbFeedback);
                if (toggle) yield return Move(from);
            }
            if (i == 0)
            {
                yield return Pick();
                var wrong = robot.GetComponentsInChildren<BorisMount>().First(m => m != mount);
                yield return Move(wrong.Seam.position, !toggle);
                Assert.That(input.HeldLimb, Is.SameAs(mount),
                    $"Drop before confirmation. Toggle {SettingsMenu.ToggleHoldEnabled}, UI {input.IsPointerOverUI}, {input.LimbFeedback}");
                Assert.That(input.PointedMount, Is.SameAs(wrong), "Wrong socket must be under the pointer before drop");
                yield return Move(wrong.Seam.position, toggle);
                yield return Move(from);
                Assert.That(input.LimbFeedback, Does.Contain("Другая опора"));
                Assert.That(mount.Handle, Is.EqualTo(from));
                yield return Pick();
                input.SendMessage("OnApplicationFocus", false);
                yield return Move(from);
                Assert.That(mount.Handle, Is.EqualTo(from));
                yield return Pick();
                InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.Escape));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
                yield return Move(from);
                Assert.That(input.IsAtWorkbench && input.HeldLimb == null, Is.True);
                Assert.That(mount.Handle, Is.EqualTo(from));
                // Leave the bearing visible but obstruct the palm at the far end.
                var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                obstacle.transform.position = mount.transform.TransformPoint(Quaternion.Euler(0, 0, -74) * (Vector3.down * .42f));
                obstacle.transform.localScale = Vector3.one * .055f;
                Physics.SyncTransforms();
                yield return Pick();
                yield return Move(mount.Seam.position, !toggle);
                Assert.That(input.PointedMount, Is.SameAs(mount));
                Assert.That(input.LimbFits, Is.False);
                yield return Move(mount.Seam.position, toggle);
                yield return Move(from);
                Assert.That(mount.Seated, Is.False);
                Assert.That(mount.Handle, Is.EqualTo(from));
                obstacle.SetActive(false);
                Object.Destroy(obstacle);
            }
            yield return Pick();
            yield return Move(mount.Seam.position, !toggle);
            if (!input.LimbFits)
            {
                var pointer = mouse.position.ReadValue();
                var ray = view.ScreenPointToRay(pointer);
                Physics.Raycast(ray, out var hit, 10, ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore);
                Assert.Fail($"{mount.Label} hit={hit.collider}, held={input.HeldLimb}, ui={input.IsPointerOverUI}, " +
                    $"pointer={pointer}, socket={view.WorldToScreenPoint(mount.Seam.position)}, {input.LimbFeedback}");
            }
            Assert.That(Vector3.Distance(mount.Part.position, mount.transform.position), Is.GreaterThan(.025f));
            yield return Move(mount.Seam.position, toggle);
            yield return new WaitUntil(() => input.HeldLimb == null,
                TimeSpan.FromSeconds(2), () => Assert.Fail("Limb never landed"));
            Assert.That(mount.Seated, Is.True, input.LimbFeedback);
            yield return Move(mount.Point(.01f));
            if (i == 0)
            {
                Assert.That(input.LimbFeedback, Does.StartWith("Борис · "));
                yield return new WaitForSecondsRealtime(1.05f);
                AssertDialogue(label, input.LimbFeedback);
                Capture("07b-limb");
            }
            Assert.That(robot.RunTest(out string reason), Is.False);
            Assert.That(reason, Does.Contain(mount.Label));
            Assert.That(robot.CanTurn(robot.Cover.Screws[0], out _), Is.False);
            var welder = input.Welder;
            Assert.That(welder && welder.isActiveAndEnabled, Is.True, "The torch should already be on the rack.");
            var hands = player.transform.Find("Master · workbench");
            var right = hands.Find("Glove.R").GetComponent<SkinnedMeshRenderer>();
            var left = hands.Find("Glove.L");
            Vector3 Handle() => welder.transform.TransformPoint(0,.220f,0);
            // Pressure moves the glove's grip centre by less than a millimetre.
            float Gap(Transform glove, Vector3 handle) =>
                Vector3.Distance(glove.TransformPoint(0,-.034f,.086f),handle);
            var rackGrip = Handle();
            float pickupGap = float.PositiveInfinity;
            var hiss = welder.GetComponent<AudioSource>();
            var sparks = welder.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Spatter").ToArray();
            Assert.That(sparks, Is.Not.Empty);
            Assert.That(hiss.clip.name, Is.EqualTo("WeldLoop"));
            void AssertCold(float progress)
            {
                Assert.That(welder.Contact, Is.False, mount.Label);
                Assert.That(hiss.isPlaying, Is.False, "The torch must be silent in flight.");
                Assert.That(sparks.Any(s => s.gameObject.activeInHierarchy), Is.False, "Sparks before contact.");
                Assert.That(mount.Progress, Is.EqualTo(progress), "Aiming in flight must not weld the seam.");
            }

            IEnumerator Approach(float press, float aim, bool cancel = false)
            {
                float previous = mount.Progress;
                PlayInput.Move(mouse, view.WorldToScreenPoint(mount.Point(press)));
                PlayInput.Set(mouse.leftButton, true);
                yield return new WaitUntil(() => mouse.leftButton.isPressed, TimeSpan.FromSeconds(2),
                    () => Assert.Fail("Torch press did not reach the game."));
                Assert.That(welder.IsActive, Is.True,
                    $"{mount.Label} blocked by {input.PointedObject}, pointer {mouse.position.ReadValue()}, " +
                    $"start {view.WorldToScreenPoint(mount.Point(press))}, socket {mount.Seam.GetComponent<Collider>().bounds}");
                Assert.That(welder.Target, Is.SameAs(mount));
                AssertCold(previous);

                // Move across the groove during pickup. The first hot sample
                // must start here, without bridging back to the press point.
                PlayInput.Move(mouse, view.WorldToScreenPoint(mount.Point(aim)));
                PlayInput.Set(mouse.leftButton, !toggle);
                if (cancel)
                {
                    yield return null;
                    Assert.That(welder.IsActive, Is.True);
                    AssertCold(previous);
                    PlayInput.Set(mouse.leftButton, toggle);
                    yield return new WaitUntil(() => !welder.IsActive, TimeSpan.FromSeconds(2),
                        () => Assert.Fail("Could not cancel the approaching torch."));
                    AssertCold(previous);
                    yield return Move(mount.Point(.01f));
                    Assert.That(welder.IsActive, Is.False);
                    AssertCold(previous);
                    yield break;
                }

                yield return new WaitUntil(() =>
                {
                    Assert.That(welder.IsActive, Is.True, $"Dropped the torch over {mount.Label}.");
                    pickupGap = Mathf.Min(pickupGap, Gap(right.transform,rackGrip));
                    if (!welder.Contact) AssertCold(previous);
                    return welder.Contact;
                }, TimeSpan.FromSeconds(3), () => Assert.Fail($"No contact at {mount.Label} {aim:F2}."));
                Assert.That(hiss.loop && hiss.isPlaying, Is.True);
                Assert.That(sparks.Any(s => s.gameObject.activeInHierarchy), Is.True);
                Assert.That(mount.Progress, Is.EqualTo(previous), "First contact cannot complete a stroke.");

                // Update positions the tool. Let LateUpdate fit the gloves
                // before checking that same handle position on either seam.
                var contactGrip = Handle();
                yield return null;
                Assert.That(right.enabled && right.gameObject.activeInHierarchy, Is.True);
                Assert.That(right.GetBlendShapeWeight(right.sharedMesh.GetBlendShapeIndex("Guide")),
                    Is.GreaterThan(50f), "The fingers must stay closed around the torch.");
                Assert.That(Vector3.Angle(right.transform.forward,welder.transform.up),Is.InRange(112f,118f),
                    "The torch should lie diagonally across the palm with the index at the front.");
                Assert.That(Gap(right.transform,contactGrip), Is.LessThan(.005f), $"Lost right grip at {mount.Label}.");
                Assert.That(Gap(left,contactGrip), Is.GreaterThan(.045f), $"Both hands gripping {mount.Label}.");
            }

            bool checkReach = block && i == 0;
            var overview = new Pose(view.transform.position,view.transform.rotation);
            Vector2 Tip() => view.WorldToViewportPoint(mount.Point(.01f));
            float Width() => Vector2.Distance(Tip(),view.WorldToViewportPoint(mount.Point(.99f)));
            var start = Tip();
            float width = Width();
            if (i == 0) yield return Approach(.01f, .83f, cancel: true);
            if (checkReach) Assert.That(Vector3.Distance(overview.position,view.transform.position),
                Is.LessThan(.001f),"A cancelled pickup must not move the eye.");
            yield return Approach(.83f, .01f);
            var workingEye = view.transform.position;
            var workingRotation = view.transform.rotation;
            if (checkReach)
            {
                Assert.That(Width()/width, Is.InRange(1.55f,1.83f),"Far mount should fill more of the frame.");
                Assert.That(Vector2.Scale(Tip()-start,new Vector2(1920,1080)).magnitude,
                    Is.LessThan(.5f),"Approach displaced the point under the cursor.");
                var turn = (Quaternion.Inverse(overview.rotation)*workingRotation).eulerAngles;
                Assert.That(Mathf.DeltaAngle(0,turn.y),Is.InRange(-5f,-1.5f),"Turn towards the left socket.");
                Assert.That(Mathf.DeltaAngle(0,turn.x),Is.InRange(-2f,0f));
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(0,turn.z)),Is.LessThan(.05f),"No roll.");
                Assert.That(bench.CameraOffset,Is.LessThan(.002f),"Leaning increased tool reach.");
            }
            var planted = left.position;
            var leather = left.GetComponent<SkinnedMeshRenderer>();
            Assert.That(leather.GetBlendShapeWeight(leather.sharedMesh.GetBlendShapeIndex("Brace")),
                Is.EqualTo(i == 0 ? 100f : 0f).Within(.01f), mount.Label);
            if (i == 0) Assert.That(pickupGap, Is.LessThan(.005f), "The right hand must take the parked torch.");
            yield return Move(mount.Point(.18f), !toggle);
            Assert.That(mount.Progress, Is.InRange(.1f, .3f), "Only the short stroke after contact should count.");
            yield return Move(mount.Point(.43f), !toggle);
            Assert.That(mount.Progress, Is.InRange(.3f, .6f), $"{mount.Label}, contact {input.Welder.Contact}, pointer {mouse.position.ReadValue()}");
            if (i == 0)
            {
                yield return new WaitForSecondsRealtime(.18f);
                AssertShoulderSupport(bench,view,left,right.transform);
                AssertTorchClear(right,robot.Cover.transform);
                if (block) AssertBenchCamera(view,-1,mount.Point(.01f),mount.Point(.99f));
                Capture("08-welding");
            }
            float partial = mount.Progress;
            if (checkReach)
            {
                // Hold the lifted nozzle at the far eye long enough for
                // the arm to settle, then reverse in a single mouse sample.
                var sleeve = right.transform.Find("Rolled sleeve");
                var previousAxis = sleeve.forward;
                float step = Time.captureDeltaTime;
                try
                {
                    Time.captureDeltaTime = 1f/30;
                    for (int frame=0;frame<39;frame++)
                    {
                        if (frame == 0) PlayInput.Move(mouse,view.WorldToScreenPoint(robot.TalkAnchor.position));
                        if (frame == 12) PlayInput.Move(mouse,view.WorldToScreenPoint(view.transform.TransformPoint(.48f,.5f,1)));
                        if (frame == 24) PlayInput.Move(mouse,view.WorldToScreenPoint(mount.Point(.43f)));
                        yield return null;
                        float turn = Vector3.Angle(previousAxis,sleeve.forward);
                        Assert.That(turn,Is.LessThan(18f),$"Forearm snapped on frame {frame}");
                        previousAxis = sleeve.forward;
                        if (frame is 11 or 23) AssertTorchInFrame(view,right);
                        if (frame < 25) AssertCold(partial);
                        // The pointer returns on frame 24. Allow the tip to
                        // cross the gap, but seat it within three 30 Hz steps.
                        if (frame == 26) Assert.That(welder.Contact && hiss.isPlaying,Is.True,
                            "The torch lagged behind the pointer on return to the seam.");
                    }
                    Assert.That(welder.Contact,Is.True);
                    Assert.That(mount.Progress,Is.EqualTo(partial));
                    yield return ObstructColdTorch(view,welder,robot.TalkAnchor.position,mount.Point(.43f),
                        () => AssertCold(partial));
                    Assert.That(mount.Progress,Is.EqualTo(partial),"The cold lift cannot bridge part of the weld");
                }
                finally { Time.captureDeltaTime = step; }
            }
            yield return Move(robot.TalkAnchor.position, !toggle);
            if (checkReach)
            {
                AssertTorchInFrame(view,right);
                AssertCold(partial);
                // The far edge of the face, above and beyond the right eye.
                yield return Move(view.transform.TransformPoint(.48f,.5f,1), !toggle);
                AssertTorchInFrame(view,right);
                AssertCold(partial);
            }
            if (checkReach) Assert.That(Vector3.Distance(workingEye,view.transform.position),
                Is.LessThan(.001f),"The camera followed a stray motion off the seam.");
            if (checkReach) Assert.That(Quaternion.Angle(workingRotation,view.transform.rotation),
                Is.LessThan(.05f),"Lifting the torch must not turn the head.");
            Assert.That(input.Welder.Contact, Is.False);
            Assert.That(hiss.isPlaying, Is.False, "Breaking contact must silence the torch");
            Assert.That(sparks.Any(s => s.gameObject.activeInHierarchy), Is.False);
            yield return Move(mount.Point(.99f), !toggle);
            Assert.That(welder.Contact, Is.True, "The tip should re-engage at the far end.");
            if (checkReach) AssertTorchClear(right,robot.Cover.transform);
            if (i == 0) Assert.That(Vector3.Distance(planted,left.position), Is.LessThan(.001f),
                "The supporting hand slid as the torch crossed the gap.");
            Assert.That(mount.Progress, Is.EqualTo(partial));
            yield return Move(mount.Point(.99f), toggle);
            Assert.That(input.Welder.IsActive, Is.False);
            yield return Move(mount.Point(.99f));
            Assert.That(input.PointedMount, Is.SameAs(mount), $"Restarting {mount.Label} blocked by {input.PointedObject}");
            yield return Approach(.99f, .99f);
            if (checkReach) Assert.That(Vector3.Dot(view.transform.position-workingEye,view.transform.forward),
                Is.LessThan(.001f),"Restarting a stroke stacked another zoom.");
            Assert.That(input.Welder.IsActive && input.Welder.Contact, Is.True, $"No contact at {mount.Label} end");
            yield return Move(mount.Point(.02f), !toggle);
            yield return Move(mount.Point(.02f));
            Assert.That(mount.Welded, Is.True, $"{mount.Label} {mount.Progress}");
            Assert.That(hiss.isPlaying || input.Welder.IsActive, Is.False);
            AssertCold(1f);
            if (checkReach)
            {
                float step = Time.captureDeltaTime;
                try
                {
                    Time.captureDeltaTime = 1f/30;
                    var torchReturn = new ArmReturnProbe(view,right.transform);
                    for (int n=0; n<24; ++n)
                    {
                        yield return null;
                        torchReturn.Sample(15f);
                    }
                    Assert.That(torchReturn.DeepestBend,Is.GreaterThan(60f),"Elbow stayed locked on return");
                }
                finally { Time.captureDeltaTime = step; }
                Assert.That(Vector3.Distance(overview.position,view.transform.position),Is.LessThan(.001f));
                Assert.That(Quaternion.Angle(overview.rotation,view.transform.rotation),Is.LessThan(.05f));
                Assert.That(Width()/width,Is.EqualTo(1f).Within(.002f));
            }
            Assert.That(robot.WeldedLimbs, Is.EqualTo((1 << (i + 1)) - 1));
            var store = new WorkshopProgressStore(session.SavePath, 2);
            Assert.That(store.TryLoad(out var checkpoint, out string error), Is.True, error);
            Assert.That(checkpoint.introductionRepair.seatedLimbs, Is.EqualTo(robot.SeatedLimbs));
            Assert.That(checkpoint.introductionRepair.weldedLimbs, Is.EqualTo(robot.WeldedLimbs));
            Assert.That(checkpoint.activeInstance, Is.EqualTo(session.ActiveOrderId));
            if (i == 0 && resumeBetweenWelds)
            {
                yield return ResumeRepair(false);
                yield return ReturnToBench();
                session = Object.FindAnyObjectByType<WorkshopSession>();
                Assert.That(session.ActiveOrderId, Is.EqualTo(checkpoint.activeInstance));
                robot = session.ActiveRobot;
                Assert.That(robot.WeldedLimbs, Is.EqualTo(1));
                Assert.That(robot.SeatedLimbs, Is.EqualTo(1));
                Assert.That(robot.CanWalk(out _), Is.False);
                bench = robot.GetComponentInParent<Workbench>();
                player = Object.FindAnyObjectByType<PlayerController>();
                input = player.GetComponent<InteractionController>();
                view = player.View;
                label = Object.FindObjectsByType<Text>(FindObjectsInactive.Include).Single(t => t.name == "Hint");
                Capture("08b-restored");
            }
        }
        Assert.That(robot.CanWalk(out string ready), Is.True, ready);
        yield return new WaitForSecondsRealtime(.62f);
        foreach (var socket in robot.InspectionPivot.GetComponentsInChildren<BorisMount>())
            Assert.That(socket.Seam.GetComponentsInChildren<Renderer>(), Is.Empty);
        Capture("09-ready");
        var test = bench.TestButton.bounds.center;
        yield return Move(test);
        yield return Move(test, true);
        yield return Move(test);
        Assert.That(session.IsBorisWalking, Is.True, $"{input.Feedback} {input.PointedObject}");
        Assert.That(robot.RunTest(out _), Is.False);
        Assert.That(session.Window.TrySend(out _), Is.False);
        var ramp = Object.FindAnyObjectByType<BorisRamp>();
        if (block)
        {
            var body = player.GetComponent<CharacterController>();
            Vector3 old = player.transform.position;
            body.enabled = false;
            player.transform.position = ramp.Landing;
            yield return new WaitUntil(() => robot.Walk.WaitingForPlayer, TimeSpan.FromSeconds(7), () => Assert.Fail("Did not wait"));
            Vector3 at = robot.InspectionPivot.position;
            yield return new WaitForSecondsRealtime(.45f);
            Assert.That(robot.InspectionPivot.position, Is.EqualTo(at));
            Assert.That(session.IsIntroductionPending, Is.True);
            player.transform.position = old;
            body.enabled = true;
        }
        else
        {
            yield return new WaitForSecondsRealtime(2.6f);
            Capture("10-lift");
        }
        yield return new WaitUntil(() => robot.InspectionPivot.position.x > ramp.Upper.x + .55f,
            TimeSpan.FromSeconds(10), () => Assert.Fail($"No descent at {robot.InspectionPivot.position}"));
        Capture("11-descent");
        if (coastal)
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.Escape));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
            yield return new WaitForSecondsRealtime(.55f);
            Assert.That(input.IsAtWorkbench, Is.False);
            var body = player.GetComponent<CharacterController>();
            body.enabled = false;
            player.transform.position = ramp.Landing + new Vector3(.9f, .05f, -2.35f);
            body.enabled = true;
            LookAt(player, robot.InspectionPivot.position);
            yield return null;
            Capture("12-room");
        }
        else
        {
            // The path now includes the curtain approach, the switch and the title before crossing the mat.
            yield return new WaitUntil(() => session.Opening.CurtainProgress > .95f,
                TimeSpan.FromSeconds(20), () => Assert.Fail("No curtain movement"));
            Assert.That(session.Window.CanCallVisitor, Is.False);
            yield return new WaitForSeconds(3f);
            Capture("11b-coast");
            yield return new WaitUntil(() => robot.InspectionPivot.position.x < ramp.Upper.x - .3f,
                TimeSpan.FromSeconds(20), () => Assert.Fail("No floor movement after revealing the coast"));
            Capture("12-floor");
        }
        yield return new WaitUntil(() => !session.IsBorisWalking, TimeSpan.FromSeconds(55),
            () => Assert.Fail($"Stuck at {robot.InspectionPivot.position}, waiting={robot.Walk.WaitingForPlayer}, player={player.transform.position}"));
        Assert.That(session.Companion, Is.SameAs(robot), session.SaveStatus);
        Assert.That(bench.HasRobot || bench.IsOccupied, Is.False);
        Assert.That(session.OfferedOrder.OrderId, Is.EqualTo("A-001"));
        Assert.That(session.Balance + session.CompletedOrders, Is.Zero);
        Assert.That(session.Window.CanCallVisitor, Is.True);
        Assert.That(session.Window.StatusText, Is.EqualTo("ПРИЁМ ОТКРЫТ"));
        Assert.That(session.TryOpenReception(robot, out _), Is.False);
        yield return new WaitForSecondsRealtime(.65f);
        if (coastal) LookAt(player, robot.InspectionPivot.position);
        else Assert.That(Vector3.Angle(view.transform.forward, robot.InspectionPivot.position - view.transform.position), Is.LessThan(3f));
        Assert.That(Vector3.Dot(-robot.InspectionPivot.forward, (player.transform.position - robot.InspectionPivot.position).normalized),
            Is.GreaterThan(.7f), "Boris must turn away from the belt to face the workshop");
        yield return null;
        Capture("13-counter");
        yield return ResumeRepair(coastal);
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.Companion.Walk.AtCounter, Is.True);
        Assert.That(Object.FindObjectsByType<RobotRepair>().Length, Is.EqualTo(1));
        Assert.That(session.Window.TrySend(out string delivery), Is.True, delivery);
        yield return new WaitUntil(() => !session.Window.IsBusy, TimeSpan.FromSeconds(12), () => Assert.Fail("Mira did not arrive"));
        Assert.That(session.VisitorRobot, Is.Not.Null);
        Assert.That(session.VisitorRobot.IsIntroduction, Is.False);
    }

    // Observe the render itself. Looking at the transform in Update would
    // miss both a missing lean and a wrongly compensated screen position.
    internal static void AssertBenchCamera(Camera view, int direction, params Vector3[] points)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
        var target = view.targetTexture;
        var previous = RenderTexture.active;
        var buffer = RenderTexture.GetTemporary(480,270,24);
        var baseEye = new Pose(view.transform.position,view.transform.rotation);
        var offset = Vector3.zero;
        float drift = 0;
        bool rendered = false;
        try
        {
            view.targetTexture = buffer;
            var projection = view.projectionMatrix;
            var pointer = Mouse.current.position.ReadValue();
            var ray = view.ScreenPointToRay(pointer);
            var before = points.Select(p => view.WorldToViewportPoint(p)).ToArray();
            void Sample(ScriptableRenderContext context, Camera camera)
            {
                if (camera != view) return;
                rendered = true;
                offset = Quaternion.Inverse(baseEye.rotation)*(view.transform.position-baseEye.position);
                for (int i=0; i<points.Length; ++i)
                {
                    Vector2 delta = view.WorldToViewportPoint(points[i])-before[i];
                    drift = Mathf.Max(drift,Vector2.Scale(delta,new Vector2(1920,1080)).magnitude);
                }
            }
            RenderPipelineManager.beginCameraRendering += Sample;
            try { view.Render(); }
            finally { RenderPipelineManager.beginCameraRendering -= Sample; }
            Assert.That(rendered, Is.True);
            if (direction == 0) Assert.That(offset, Is.EqualTo(Vector3.zero));
            else Assert.That(direction*offset.x, Is.GreaterThan(.003f));
            Assert.That(offset.magnitude, Is.LessThan(.065f));
            Assert.That(drift, Is.LessThan(.5f), "Working point drift at 1080p");
            Assert.That(view.transform.position, Is.EqualTo(baseEye.position));
            Assert.That(view.projectionMatrix, Is.EqualTo(projection));
            Assert.That(view.ScreenPointToRay(pointer).GetPoint(2), Is.EqualTo(ray.GetPoint(2)));
        }
        finally
        {
            view.targetTexture = target;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(buffer);
        }
    }

    internal static void SaveFrame(Camera view, Text label, string name, bool includeHud = false,
                                   RepairHintView marker = null, string directory = null)
    {
        directory ??= Environment.GetEnvironmentVariable("BORIS_EVIDENCE");
        if (string.IsNullOrEmpty(directory)) return;
        var texture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        var buffer = RenderTexture.GetTemporary(1280, 720, 24);
        var previous = RenderTexture.active;
        var target = view.targetTexture;
        var canvas = label.canvas.rootCanvas;
        var mode = canvas.renderMode;
        var previousCamera = canvas.worldCamera;
        var distance = canvas.planeDistance;
        var sort = canvas.sortingOrder;
        var scaler = canvas.GetComponent<CanvasScaler>();
        bool rescale = scaler != null && scaler.enabled;
        var scale = canvas.scaleFactor;
        // This temporary camera-space canvas would otherwise pick up bloom and
        // be occluded by labels normally behind the screen-space overlay.
        var cameraData = view.GetComponent("UniversalAdditionalCameraData");
        var effects = cameraData?.GetType().GetProperty("renderPostProcessing");
        var originalEffects = effects?.GetValue(cameraData);
        (Transform root, Vector3 position)[] hudPositions = null;
        try
        {
            view.targetTexture = buffer;
            if (includeHud)
            {
                if (rescale) scaler.enabled = false;
                canvas.scaleFactor = canvas.name is "MenuCanvas" or "SaveCanvas" ? .8f : 1f;
                canvas.sortingOrder = 500;
                effects?.SetValue(cameraData, false);
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = view;
                canvas.planeDistance = view.nearClipPlane + .05f;
                foreach (var text in canvas.GetComponentsInChildren<Text>()) text.SetVerticesDirty();
                Canvas.ForceUpdateCanvases();
                // Unity lays out this temporary canvas before camera callbacks.
                // Match the centre of the rendered frustum, as in the live overlay.
                var hands = view.GetComponentInParent<MasterPresence>();
                var offset = hands ? hands.BenchViewOffset(canvas.planeDistance) : Vector3.zero;
                if (offset != Vector3.zero)
                {
                    var t = view.transform;
                    var centre = t.position + t.forward*canvas.planeDistance;
                    Vector2 pixels = view.WorldToScreenPoint(centre+offset)-view.WorldToScreenPoint(centre);
                    hudPositions = canvas.transform.Cast<Transform>().Select(root => (root,root.localPosition)).ToArray();
                    foreach (var item in hudPositions)
                        item.root.localPosition += (Vector3)(pixels/canvas.scaleFactor);
                }
            }
            try { view.Render(); }
            finally
            {
                if (hudPositions != null)
                    foreach (var item in hudPositions) item.root.localPosition = item.position;
            }
            if (marker != null)
                Assert.That(RectTransformUtility.RectangleContainsScreenPoint(marker.rectTransform,
                    view.WorldToScreenPoint(marker.Target.position), view), Is.True,
                    "The marker must also frame the contact at 1280×720.");
            RenderTexture.active = buffer;
            texture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), texture.EncodeToPNG());
        }
        finally
        {
            view.targetTexture = target;
            if (includeHud)
            {
                effects?.SetValue(cameraData, originalEffects);
                canvas.sortingOrder = sort;
                canvas.scaleFactor = scale;
                if (rescale) scaler.enabled = true;
                canvas.planeDistance = distance;
                canvas.worldCamera = previousCamera;
                canvas.renderMode = mode;
                Canvas.ForceUpdateCanvases();
            }
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(buffer);
            Object.Destroy(texture);
        }
    }

    IEnumerator WaitForWorkshop(string scene = "CoastalWorkshop")
    {
        float deadline = Time.realtimeSinceStartup + 20f;
        while (SceneManager.GetActiveScene().name != scene && Time.realtimeSinceStartup < deadline) yield return null;
        yield return null;
        yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(scene));
    }

    [UnityTest]
    public IEnumerator CounterConversationAndMidDeliveryReloadKeepOnlyOneMira()
    {
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "A-001", hasSolderingStation = true,
            lastDeliveredInstance = Guid.NewGuid().ToString("N")
        }, out string reason), Is.True, reason);
        yield return ResumeRepair(false);
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        var player = Object.FindAnyObjectByType<PlayerController>();
        var boris = session.Companion;
        Assert.That(boris, Is.Not.Null);
        Vector3 from = boris.InspectionPivot.position - boris.InspectionPivot.forward * 1.6f;
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = new Vector3(from.x, .05f, from.z);
        body.enabled = true;
        LookAt(player, boris.TalkAnchor.position);
        yield return PressMouse();
        Assert.That(boris.BorisSubtitle, Does.Contain("Борис"));
        var hint = Object.FindObjectsByType<Text>(FindObjectsInactive.Include).Single(t => t.name == "Hint");
        yield return new WaitForSecondsRealtime(.24f);
        AssertDialogue(hint, boris.BorisSubtitle);
        yield return new WaitForSecondsRealtime(.84f);
        SaveFrame(player.View, hint, "counter-talk", true);
        Assert.That(session.ActiveOrder, Is.Null);
        Assert.That(session.Window.CanCallVisitor, Is.True);
        using (new FileStream(session.SavePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.That(session.Window.TrySend(out reason), Is.False);
            Assert.That(reason, Does.Contain("сохранить"));
            Assert.That(session.Window.IsBusy, Is.False);
        }
        Assert.That(session.Window.TrySend(out reason), Is.True, reason);
        Assert.That(session.Window.TrySend(out _), Is.False);
        yield return new WaitUntil(() => session.Window.BeltDirection > 0, TimeSpan.FromSeconds(8),
            () => Assert.Fail("Mira never started moving"));
        Assert.That(session.Window.CardAvailable, Is.False);
        yield return ResumeRepair(false);
        session = Object.FindAnyObjectByType<WorkshopSession>();
        var window = session.Window;
        Assert.That(session.Companion.Walk.AtCounter && window.CardAvailable, Is.True);
        Assert.That(session.Opening.CurtainProgress, Is.EqualTo(1));
        Assert.That(window.IsBusy || window.CanCallVisitor, Is.False);
        Assert.That(window.DisplayedOrder.OrderId, Is.EqualTo("A-001"));
        Assert.That(Object.FindObjectsByType<RobotRepair>().Length, Is.EqualTo(2));
        Assert.That(session.ActiveOrder, Is.Null);
        player = Object.FindAnyObjectByType<PlayerController>();
        from = window.SendButton.bounds.center + window.transform.forward * 1.65f;
        body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = new Vector3(from.x, .05f, from.z);
        body.enabled = true;
        LookAt(player, window.SendButton.bounds.center);
        yield return PressMouse();
        var accept = ButtonNamed("AcceptOrder");
        var sheet = accept.transform.parent.GetComponentsInChildren<Text>();
        Assert.That(sheet.Any(t => t.text.Contains("наклейку")), Is.True);
        Assert.That(sheet.Any(t => t.text.Contains("100 ед.")), Is.True);
        yield return new WaitForSecondsRealtime(.3f);
        SaveFrame(player.View, sheet[0], "mira-card", true);
        using (new FileStream(session.SavePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Click(accept);
            Assert.That(session.ActiveOrder, Is.Null);
            Assert.That(accept.isActiveAndEnabled, Is.True);
            Assert.That(sheet.Any(t => t.text.Contains("сохранить")), Is.True);
        }
        Click(accept);
        Assert.That(session.ActiveOrder.OrderId, Is.EqualTo("A-001"));
        Assert.That(session.Transport.IsCarrying, Is.False);
        Assert.That(session.Balance + session.CompletedOrders, Is.Zero);
        Assert.That(store.TryLoad(out var saved, out reason), Is.True, reason);
        Assert.That(saved.visitorCalled, Is.False);
        Assert.That(saved.activeInstance, Is.EqualTo(session.ActiveOrderId));
        Click(ButtonNamed("CloseCard"));
    }

    [UnityTest]
    public IEnumerator TabletConnectsDuringRepairWithoutChangingTheLastProbe()
    {
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        var instance = Guid.NewGuid().ToString("N");
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "boris-introduction", activeOrder = "boris-introduction",
            activeInstance = instance, hasSolderingStation = true,
            introductionAtWorkbench = true, introductionCoverParked = true, introductionCleanZones = 7,
            arrival = new FirstArrival.State { visited = true, caseOpen = true, tabletTaken = true },
            introductionRepair = new IntroductionRepair { drive = IntroductionDrive.Replacement,
                powerObserved = true, probe = ArmProbe.Silent }
        }, out string reason), Is.True, reason);
        yield return ResumeRepair(false);
        var player = Object.FindAnyObjectByType<PlayerController>();
        var input = player.GetComponent<InteractionController>();
        var mat = GameObject.Find("ServiceMat").GetComponent<Collider>();
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = mat.bounds.center - Vector3.forward * 1.45f - Vector3.up * 1.05f;
        body.enabled = true;
        LookAt(player, mat.bounds.center - Vector3.forward * .2f);
        yield return null;
        yield return PressMouse();
        yield return new WaitForSecondsRealtime(1.4f);
        Assert.That(input.IsAtWorkbench, Is.True);
        Assert.That(input.Session.TabletConnected, Is.False);
        yield return TapTab();
        Assert.That(input.Session.Arrival.IsPresenting, Is.True);
        Assert.That(Cursor.visible, Is.True);
        Assert.That(player.GetComponentInChildren<WorkbenchPointer>().Mode, Is.EqualTo(WorkbenchPointerMode.Hidden));
        var connect = input.Session.Arrival.GetComponentsInChildren<Button>().Single(b => b.name == "Confirm");
        yield return Hover(connect);
        yield return PressMouse();
        Assert.That(input.Session.TabletConnected, Is.True);
        Assert.That(input.IsAtWorkbench, Is.True);
        yield return TapTab();
        Assert.That(player.GetComponent<RepairHUD>().IsJournalOpen, Is.True);
        Assert.That(input.Session.ActiveOrderId, Is.EqualTo(instance));
        Assert.That(input.Robot.LastProbe, Is.EqualTo(ArmProbe.Silent));
        Assert.That(input.Robot.JointFaultFound, Is.False);
        Assert.That(input.Robot.Connector.IsConnected, Is.True);
        Assert.That(store.TryLoad(out var saved, out reason), Is.True, reason);
        Assert.That(saved.arrival.connected, Is.True);
        Assert.That(saved.introductionRepair.probe, Is.EqualTo(ArmProbe.Silent));

        IEnumerator TapTab()
        {
            fixture.Press(Keyboard.current.tabKey, queueEventOnly: true);
            yield return null; yield return null;
            fixture.Release(Keyboard.current.tabKey, queueEventOnly: true);
            yield return null; yield return null;
        }
    }

    [UnityTest]
    public IEnumerator SaveFailureKeepsMenuOpenAndAllowsRetry()
    {
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset("boris-introduction", out _), Is.True);
        byte[] original = File.ReadAllBytes(store.FilePath);
        string temp = WorkshopProfiles.PathFor(2) + ".tmp";
        using (new FileStream(temp, FileMode.Create, FileAccess.ReadWrite, FileShare.None)) Click(ButtonNamed("NewGameButton"));
        yield return null;
        Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("main_menu"));
        Assert.That(ButtonNamed("NewGameButton").interactable, Is.True);
        Assert.That(Object.FindObjectsByType<Text>().Single(t => t.name == "Status").text, Is.Not.Empty);
        Assert.That(File.ReadAllBytes(store.FilePath), Is.EqualTo(original));
        Click(ButtonNamed("NewGameButton"));
        yield return WaitForWorkshop();
        Assert.That(WorkshopProfiles.LastSlot, Is.EqualTo(2));
    }

    [TearDown]
    public void TearDown()
    {
        if (previousHoldMode < 0) PlayerPrefs.DeleteKey(HoldModeKey);
        else PlayerPrefs.SetInt(HoldModeKey, previousHoldMode);
        PlayerPrefs.Save();
        fixture.TearDown();
    }
}
