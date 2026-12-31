using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class ShiftEpilogueTests
{
    readonly InputTestFixture input = new();
    WorkshopProgressStore store;
    WorkshopSession session;
    PlayerController player;
    Text hint;
    float speed;

    [SetUp]
    public void SetUp()
    {
        speed = Time.timeScale;
        input.Setup();
        InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        Assert.That(System.Environment.GetEnvironmentVariable("BORIS_SAVE_PATH"), Is.Not.Null.And.Not.Empty);
        Assert.That(WorkshopProgressStore.CoastalPath, Is.EqualTo(WorkshopProfiles.PathFor(1)));
        store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
    }

    [UnityTearDown]
    public IEnumerator Close()
    {
        Time.timeScale = 1;
        if (session) yield return SceneManager.LoadSceneAsync("main_menu");
        input.TearDown();
        Time.timeScale = speed;
    }

    IEnumerator Load()
    {
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.IsProgressReady, Is.True, session.SaveStatus);
        Assert.That(session.OfferedOrder, Is.Null);
        Assert.That(session.Window.CanCallVisitor, Is.False);
        player = Object.FindAnyObjectByType<PlayerController>();
        hint = System.Array.Find(Object.FindObjectsByType<Text>(FindObjectsInactive.Include), t => t.name == "Hint");
        Time.timeScale = 5;
    }

    void Checkpoint(ShiftEnding expected)
    {
        Assert.That(store.TryLoad(out var saved, out string reason), Is.True, reason);
        Assert.That(saved.ending, Is.EqualTo(expected));
        Assert.That(saved.completedOrderIds, Is.EqualTo(new[] { "A-001", "B-001", "Z-001" }));
        Assert.That(saved.balance, Is.EqualTo(350));
        Assert.That(session.ActiveOrder, Is.Null);
        Assert.That(session.Window.CanCallVisitor, Is.False);
    }

    void Aim(Vector3 from, Vector3 at)
    {
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = new Vector3(from.x, .05f, from.z);
        body.enabled = true;
        MainMenuFlowTests.LookAt(player, at);
    }

    WaitUntil WaitFor(System.Func<bool> condition, string step) =>
        new(condition, System.TimeSpan.FromSeconds(24), () => Assert.Fail(step + " / " + session.RoomGoal));

    void Frame(string name, Text label = null) =>
        MainMenuFlowTests.SaveFrame(player.View, label ? label : hint, "ending-" + name, true);

    void ActionHint(string action)
    {
        Canvas.ForceUpdateCanvases();
        Assert.That(hint.text, Does.Contain(action));
        Assert.That(hint.cachedTextGenerator.characterCountVisible, Is.GreaterThan(0), action);
    }

    IEnumerator ReadNote(bool escape, bool first = true)
    {
        var note = GameObject.Find("Записка с причала");
        var mat = GameObject.Find("ServiceMat").GetComponent<Collider>();
        Aim(mat.bounds.center - mat.transform.forward * 1.45f, note.transform.position + Vector3.up * .04f);
        yield return new WaitForSecondsRealtime(.36f);
        if (first && escape) Frame("06-note");
        ActionHint("Взять записку");
        yield return PlayInput.Click();
        yield return new WaitForSeconds(.6f);
        Assert.That(note.activeSelf, Is.False);
        var card = GameObject.Find("SupperNoteCanvas");
        Assert.That(card, Is.Not.Null);
        foreach (var name in new[] { "Мира", "Боб", "Жужа" })
            Assert.That(GameObject.Find(name + " · текст").GetComponent<Text>().text, Does.Contain("Спасибо"));
        if (first)
        {
            Checkpoint(ShiftEnding.Note);
            Assert.That(GameObject.Find("Last ferry"), Is.Null);
            Frame(escape ? "07-letter" : "07b-letter", GameObject.Find("NoteTitle").GetComponent<Text>());
        }
        if (escape)
        {
            PlayInput.Set(Keyboard.current.escapeKey, true);
            yield return null;
            yield return null;
            PlayInput.Set(Keyboard.current.escapeKey, false);
            yield return null;
        }
        else yield return PlayInput.Click();
        Assert.That(card.activeSelf, Is.False);
        Assert.That(Time.timeScale, Is.GreaterThan(0));
        Assert.That(note.activeSelf, Is.True);
    }

    IEnumerator Balcony(bool night)
    {
        var door = GameObject.Find("Sliding balcony door").GetComponent<WorkshopDoor>();
        var panel = door.GetComponent<Collider>();
        yield return WaitFor(() => GameObject.Find("Last ferry"), "Гудок");
        var boat = GameObject.Find("Last ferry").GetComponent<MeshRenderer>();
        Assert.That(boat.enabled, Is.False);
        var from = new Vector3(4.15f, 0, 1.27f);
        Aim(from, session.Companion.TalkAnchor.position);
        yield return new WaitForSeconds(3);
        if (!night) Frame("08-invitation");
        yield return WaitFor(() => session.RoomGoal.Contains("балкон"), "Приглашение");
        yield return new WaitForSeconds(11);
        Assert.That(session.Companion.InspectionPivot.position.z, Is.LessThan(2.8f));
        Assert.That(boat.enabled, Is.False);
        Aim(from, panel.bounds.center);
        yield return null;
        yield return null;
        if (door.OpenFraction == 0)
        {
            ActionHint("Открыть балкон");
            if (!night) Frame("08a-closed");
            yield return PlayInput.Click();
        }
        yield return WaitFor(() => door.OpenFraction >= .999f, "Открытие балкона");
        yield return new WaitForSeconds(1);
        Assert.That(session.Companion.InspectionPivot.position.z, Is.LessThan(2.8f), "Борис поджидает мастера");
        MainMenuFlowTests.LookAt(player, new Vector3(from.x, player.View.transform.position.y, 8));
        if (!night) Frame("08b-open");
        Time.timeScale = 1;
        PlayInput.Set(Keyboard.current.wKey, true);
        yield return new WaitUntil(() => player.transform.position.z > 3.65f, System.TimeSpan.FromSeconds(4),
            () => Assert.Fail("Проход на балкон " + player.transform.position));
        PlayInput.Set(Keyboard.current.wKey, false);
        yield return null;
        yield return null;
        yield return WaitFor(() => session.RoomGoal.Contains("пропустите"), "Занятый проход");
        yield return new WaitForSeconds(.5f);
        Assert.That(session.Companion.InspectionPivot.position.z, Is.LessThan(2));
        var spot = new Vector3(1.16f, 0, 4.3f);
        Aim(spot, new Vector3(from.x, 1, 2.88f));
        yield return CheckPassage(door, panel, night);
        if (!night) Frame("09-step");
        Time.timeScale = 5;
        yield return WaitFor(() => session.RoomGoal.Contains("море"), "Борис у перил");
        Assert.That(boat.enabled, Is.False, "Дождаться взгляда на море");
        Assert.That(session.Companion.InspectionPivot.position.z, Is.GreaterThan(5));
        Aim(spot, new Vector3(-8, -17, 240));
        yield return WaitFor(() => boat.enabled, "Появление слева");
        Assert.That(boat.transform.position.x, Is.LessThan(-210));
        Assert.That(boat.transform.position.z, Is.GreaterThan(230));
        yield return new WaitForSeconds(3);
        if (!night) Frame("10-mist");
        yield return new WaitForSeconds(4);
        if (!night) Frame("11-left");
        yield return new WaitForSeconds(6);
        if (!night) Frame("12-approach");
        yield return WaitFor(() => hint.text.Contains("На паром с Борисом"), "Прощание");
        yield return new WaitForSecondsRealtime(.42f);
        Assert.That(boat.transform.position.x, Is.InRange(-45f, 58f));
        Frame(night ? "17-night" : "13-sea");
        ActionHint("На паром с Борисом");
        if (night)
        {
            yield return new WaitForSeconds(11);
            Assert.That(boat.transform.position.x, Is.GreaterThan(95));
            Frame("18-passing");
            yield return WaitFor(() => !boat.enabled, "Паром ушёл в дымку");
            ActionHint("На паром с Борисом");
        }
        yield return PlayInput.Click();
        yield return new WaitForSeconds(6.7f);
        if (!night) Frame("14-reply");
    }

    IEnumerator CheckPassage(WorkshopDoor door, Collider panel, bool night)
    {
        var pivot = session.Companion.InspectionPivot;
        yield return WaitFor(() => pivot.position.z > 2.15f, "Борис у двери");
        Assert.That(door.TryToggle(player.GetComponent<CharacterController>()), Is.False, "Не закрывать на Борисе");
        Assert.That(Physics.Raycast(new Vector3(4.15f, 1, 3), Vector3.left, out var jamb, 2), Is.True);
        Assert.That(jamb.collider.name, Is.EqualTo("Mullion"));
        float left = jamb.point.x, right = panel.bounds.min.x;
        Assert.That(right - left, Is.GreaterThan(2.1f));
        var pieces = pivot.GetComponentsInChildren<MeshRenderer>();
        float minLeft = float.PositiveInfinity, minRight = float.PositiveInfinity;
        bool crossed = false;
        yield return WaitFor(() =>
        {
            Assert.That(door.OpenFraction, Is.EqualTo(1f));
            Assert.That(-pivot.forward.z, Is.GreaterThan(.94f), "Борис идёт лицом вперёд");
            foreach (var piece in pieces)
            {
                if (!piece.enabled || !piece.gameObject.activeInHierarchy || piece.forceRenderingOff) continue;
                var bounds = piece.bounds;
                if (bounds.max.z < jamb.collider.bounds.min.z || bounds.min.z > panel.bounds.max.z) continue;
                minLeft = Mathf.Min(minLeft, bounds.min.x - left);
                minRight = Mathf.Min(minRight, right - bounds.max.x);
            }
            if (!crossed && pivot.position.z >= jamb.collider.bounds.center.z)
            {
                crossed = true;
                if (!night) Frame("09a-passage");
            }
            return pivot.position.z > 3.67f;
        }, "Борис проходит через дверь");
        Debug.Log($"Balcony width {right-left:F3} m, Boris clearance {minLeft:F3} / {minRight:F3} m");
        Assert.That(minLeft, Is.InRange(.15f, 1f));
        Assert.That(minRight, Is.InRange(.15f, 1f));
    }

    [UnityTest]
    public IEnumerator LetBorisLeadFromInsideAndCloseTheDoorAfterHeClearsIt()
    {
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, day = 1, firstShiftDemo = true, ending = ShiftEnding.Terrace,
            completedOrders = 3, completedOrderIds = new[] { "A-001", "B-001", "Z-001" },
            nextOrder = "D-001", hasSolderingStation = true, balance = 350, partsCost = 10,
            coast = new CoastalWeather.State { started = true, hour = 19 }
        }, out var reason), Is.True, reason);
        yield return Load();
        var door = GameObject.Find("Sliding balcony door").GetComponent<WorkshopDoor>();
        var panel = door.GetComponent<Collider>();
        Aim(new Vector3(4.15f, 0, 1.27f), panel.bounds.center);
        yield return WaitFor(() => session.RoomGoal.Contains("Откройте дверь"), "Приглашение");
        yield return PlayInput.Click();
        yield return WaitFor(() => session.RoomGoal.Contains("пропустите"), "Борис ждёт у открытой двери");
        Time.timeScale = 1;
        MainMenuFlowTests.LookAt(player, new Vector3(4.15f, 1.1f, 3));
        PlayInput.Set(Keyboard.current.sKey, true);
        yield return WaitFor(() => player.transform.position.z < .05f, "Мастер отступает в мастерскую");
        PlayInput.Set(Keyboard.current.sKey, false);
        yield return CheckPassage(door, panel, true);
        Assert.That(player.transform.position.z, Is.LessThan(.1f));
        Frame("09b-boris-leads");
        yield return WaitFor(() => session.Companion.InspectionPivot.position.z > 5, "Борис вышел первым");
        Assert.That(GameObject.Find("Last ferry").GetComponent<MeshRenderer>().enabled, Is.False);
        Aim(new Vector3(4.15f, 0, 1.92f), new Vector3(panel.bounds.center.x,1.42f,panel.bounds.min.z+.4f));
        yield return null;
        yield return null;
        ActionHint("Закрыть балкон");
        yield return PlayInput.Click();
        yield return WaitFor(() => door.OpenFraction == 0, "Закрытие за Борисом");
        Assert.That(session.RoomGoal, Does.Contain("Откройте дверь"));
    }

    [UnityTest]
    public IEnumerator CloseServeSupperWatchFerryAndStayAfterCredits()
    {
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, day = 1, firstShiftDemo = true, ending = ShiftEnding.Close,
            completedOrders = 3, completedOrderIds = new[] { "A-001", "B-001", "Z-001" },
            nextOrder = "D-001", hasSolderingStation = true, balance = 350, partsCost = 10,
            miraServiced = true, miraStickerKept = true,
            coast = new CoastalWeather.State { started = true, hour = 18.5f }
        }, out var reason), Is.True, reason);
        yield return Load();
        var button = session.Window.SendButton.bounds.center;
        var forward = session.Window.transform.forward;
        var belt = session.Transport.Reception.position;
        Aim(belt + forward * 1.85f, session.Companion.TalkAnchor.position);
        yield return new WaitForSeconds(4.5f);
        Frame("01-invitation");
        Aim(button + forward * 1.45f, button);
        yield return WaitFor(() => session.RoomGoal.Contains("Закройте"), "Закрытие приёма");
        yield return new WaitForSecondsRealtime(.42f);
        Frame("02-close");
        ActionHint("Закрыть приём");
        yield return PlayInput.Click();
        Checkpoint(ShiftEnding.Supper);

        var spot = belt + forward * 1.55f;
        Aim(spot, belt + Vector3.up * .84f);
        yield return WaitFor(() => GameObject.Find("Записка с причала"), "Прибытие Боба");
        var tray = GameObject.Find("Записка с причала").transform.parent;
        yield return WaitFor(() => session.Window.DoorOpenness == 0, "Лента");
        float low = tray.position.y;
        Frame("03-bob");
        yield return WaitFor(() => session.RoomGoal.Contains("Возьмите"), "Подача ужина");
        Assert.That(tray.position.y, Is.GreaterThan(low + .17f));
        Aim(spot, tray.position);
        yield return new WaitForSecondsRealtime(.42f);
        Frame("04-tray");
        ActionHint("Взять поднос");
        yield return PlayInput.Click();
        Assert.That(session.RoomGoal, Does.Contain("коврик"));
        yield return new WaitForSeconds(1);
        Frame("05-carry");

        var mat = GameObject.Find("ServiceMat").GetComponent<Collider>();
        Aim(mat.bounds.center - mat.transform.forward * 1.45f, mat.bounds.center - mat.transform.forward * .18f);
        yield return null;
        yield return PlayInput.Click();
        Checkpoint(ShiftEnding.Note);
        yield return new WaitForSeconds(2);
        Assert.That(tray.position.y, Is.EqualTo(mat.bounds.max.y + .046f).Within(.005f));
        yield return new WaitForSeconds(10);
        Assert.That(GameObject.Find("Last ferry"), Is.Null);
        yield return ReadNote(true);
        Checkpoint(ShiftEnding.Terrace);
        yield return Balcony(false);

        yield return WaitFor(() => GameObject.Find("StayInWorkshop")?.GetComponent<Button>()?.IsInteractable() == true,
            "Титры");
        Checkpoint(ShiftEnding.Finished);
        yield return new WaitForSecondsRealtime(.5f);
        Frame("15-credits", GameObject.Find("EndingTitle").GetComponent<Text>());
        var stay = GameObject.Find("StayInWorkshop");
        ExecuteEvents.Execute(stay, new PointerEventData(EventSystem.current)
            { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
        yield return WaitFor(() => !GameObject.Find("StayInWorkshop"), "Остаться в мастерской");
        Assert.That(session.RoomGoal, Is.Empty);
        yield return Load();
        yield return new WaitForSeconds(2);
        Checkpoint(ShiftEnding.Finished);
        Assert.That(GameObject.Find("StayInWorkshop"), Is.Null);
        Assert.That(GameObject.Find("Записка с причала"), Is.Not.Null);
        Assert.That(session.RoomGoal, Is.Empty);
        yield return ReadNote(false, false);
        Checkpoint(ShiftEnding.Finished);
        Assert.That(GameObject.Find("Last ferry"), Is.Null);
    }

    [UnityTest]
    public IEnumerator InterruptedHandoffRestoresSupperAndTheBalconyResumesFromMenu()
    {
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, firstShiftDemo = true, ending = ShiftEnding.Supper,
            completedOrders = 3, completedOrderIds = new[] { "A-001", "B-001", "Z-001" },
            nextOrder = "D-001", hasSolderingStation = true, balance = 350, partsCost = 10,
            coast = new CoastalWeather.State { started = true, hour = 22, storm = .75f, front = 2 }
        }, out var reason), Is.True, reason);
        for (int i = 0; i < 2; ++i)
        {
            yield return Load();
            var tray = GameObject.Find("Записка с причала").transform.parent;
            Aim(session.Transport.Reception.position + session.Window.transform.forward * 1.55f, tray.position);
            yield return null;
            yield return PlayInput.Click();
            Assert.That(session.RoomGoal, Does.Contain("коврик"));
            Assert.That(session.TrySaveNow(out reason), Is.True, reason);
            Checkpoint(ShiftEnding.Supper);
        }
        var mat = GameObject.Find("ServiceMat").GetComponent<Collider>();
        Aim(mat.bounds.center - mat.transform.forward * 1.45f, mat.bounds.center);
        yield return null;
        yield return PlayInput.Click();
        Checkpoint(ShiftEnding.Note);
        yield return Load();
        Checkpoint(ShiftEnding.Note);
        yield return ReadNote(false);
        Checkpoint(ShiftEnding.Terrace);
        Assert.That(session.TrySaveNow(out reason, true), Is.True, reason);
        yield return SceneManager.LoadSceneAsync("main_menu");
        yield return new WaitUntil(() => Object.FindAnyObjectByType<MenuWorkshopView>()?.Ready == true,
            System.TimeSpan.FromSeconds(20), () => Assert.Fail("Menu preview"));
        Assert.That(GameObject.Find("Записка с причала"), Is.Null);
        Object.FindAnyObjectByType<MainMenu>().ContinueIntroduction();
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "CoastalWorkshop"
            && !GameObject.Find("Transition"), System.TimeSpan.FromSeconds(20), () => Assert.Fail("Resume"));
        session = Object.FindAnyObjectByType<WorkshopSession>();
        player = Object.FindAnyObjectByType<PlayerController>();
        hint = System.Array.Find(Object.FindObjectsByType<Text>(FindObjectsInactive.Include), t => t.name == "Hint");
        Checkpoint(ShiftEnding.Terrace);
        Assert.That(GameObject.Find("Записка с причала"), Is.Not.Null);
        Time.timeScale = 5;
        yield return Balcony(true);
        yield return WaitFor(() => GameObject.Find("ReturnToTitle")?.GetComponent<Button>()?.IsInteractable() == true,
            "Титры после загрузки");
        ExecuteEvents.Execute(GameObject.Find("ReturnToTitle"), new PointerEventData(EventSystem.current)
            { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "main_menu", "Главное меню");
        Assert.That(store.TryLoad(out var save, out reason), Is.True, reason);
        Assert.That(save.ending, Is.EqualTo(ShiftEnding.Finished));
    }
}
