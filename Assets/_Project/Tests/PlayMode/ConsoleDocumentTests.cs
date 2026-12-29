using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class ConsoleDocumentTests
{
    readonly InputTestFixture input = new();
    System.Action restoreHold;
    PlayerController player;
    EquipmentShop shop;
    WorkshopSession session;

    [SetUp]
    public void Setup()
    {
        input.Setup();
        InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        restoreHold = PlayInput.UseHoldMode();
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        yield return SceneManager.LoadSceneAsync("main_menu");
        restoreHold();
        input.TearDown();
    }

    IEnumerator Load(WorkshopProgress initial)
    {
        yield return SceneManager.LoadSceneAsync("main_menu");
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        if (initial != null) Assert.That(store.TryReset(initial, out string reason), Is.True, reason);
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        player = Object.FindAnyObjectByType<PlayerController>();
        shop = Object.FindAnyObjectByType<EquipmentShop>();
        Assert.That(shop.ConsoleRoot, Is.Not.Null);
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = new Vector3(4.26f, .03f, -4.15f);
        body.enabled = true;
        MainMenuFlowTests.LookAt(player, shop.GetComponent<Collider>().bounds.center);
        Physics.SyncTransforms();
        yield return null;
    }


    [UnityTest]
    public IEnumerator OrdinaryCallPlaysOnlyTheGateDuringTravel() =>
        CheckGateAudio(new WorkshopProgress { version = 2, nextOrder = "A-001", hasSolderingStation = true }, false);

    [UnityTest]
    public IEnumerator RepeatCallUsesShortGateCuesAtNormalPitch() =>
        CheckGateAudio(new WorkshopProgress { version = 2, nextOrder = "B-001", hasSolderingStation = true,
            completedOrders = 1, completedOrderIds = new[] { "A-001" }, balance = 100 }, true);

    IEnumerator CheckGateAudio(WorkshopProgress save, bool fast)
    {
        yield return Load(save);
        var window = session.Window;
        var voices = window.GetComponentsInChildren<AudioSource>();
        var drive = window.transform.Find("Service gate drive").GetComponent<AudioSource>();
        var bell = System.Array.Find(voices, a => a.clip && a.clip.name == "Window bell");
        var belt = System.Array.Find(voices, a => a.clip && a.clip.name == "Window motor");
        Assert.That(bell && belt, Is.True);
        Assert.That(window.TrySend(out string reason), Is.True, reason);
        bool opened = false, conveyed = false, closed = false;
        float deadline = Time.realtimeSinceStartup + 15;
        while (window.IsBusy && Time.realtimeSinceStartup < deadline)
        {
            Assert.That(bell.isPlaying, Is.False, "Ordinary arrival rang the special-visit bell");
            if (window.BeltDirection != 0) conveyed |= belt.isPlaying;
            if (window.DoorOpenness > .1f && window.DoorOpenness < .9f)
            {
                Assert.That(belt.isPlaying, Is.False, "Conveyor motor doubled the gate drive");
                var expected = (conveyed ? "ServiceGateClose" : "ServiceGateOpen") + (fast ? "Fast" : "");
                Assert.That(drive.clip.name, Is.EqualTo(expected));
                Assert.That(drive.pitch, Is.EqualTo(1f).Within(.01f));
                Assert.That(drive.clip.length, Is.EqualTo(fast ? .605f : 1.03f).Within(.01f));
                if (conveyed) closed |= drive.isPlaying;
                else opened |= drive.isPlaying;
            }
            yield return null;
        }
        Assert.That(window.IsBusy, Is.False);
        Assert.That(opened && conveyed && closed, Is.True, "Missing gate or conveyor sound");
        yield return new WaitForSeconds(.35f);
        Assert.That(drive.isPlaying || belt.isPlaying, Is.False);
    }

    [UnityTest]
    public IEnumerator ServiceHoodCanBeOpenedReversedAndClosedAboveTheDoors()
    {
        yield return Load(new WorkshopProgress { version = 2, nextOrder = "A-001", hasSolderingStation = true });
        var hood = GameObject.Find("Крышка привода").GetComponent<BoxCollider>();
        var lamps = hood.GetComponentsInChildren<Light>();
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = new Vector3(2.3f,.04f,-4.36f);
        body.enabled = true;
        IEnumerator ClickHood()
        {
            Physics.SyncTransforms();
            MainMenuFlowTests.LookAt(player, hood.bounds.center);
            yield return null;
            yield return PlayInput.Click();
        }
        Assert.AreEqual(2, lamps.Length);
        Assert.IsFalse(lamps[0].enabled);
        yield return ClickHood();
        yield return new WaitForSeconds(.23f);
        Assert.That(Quaternion.Angle(hood.transform.localRotation,Quaternion.identity),Is.InRange(2f,113f));
        yield return ClickHood();
        yield return new WaitForSeconds(.71f);
        Assert.That(Quaternion.Angle(hood.transform.localRotation,Quaternion.identity),Is.LessThan(.1f));
        yield return ClickHood();
        yield return new WaitForSeconds(.71f);
        Assert.That(Quaternion.Angle(hood.transform.localRotation,Quaternion.identity),Is.EqualTo(114f).Within(.1f));
        foreach(var light in lamps) Assert.IsTrue(light.enabled);
        yield return ClickHood();
        yield return new WaitForSeconds(.71f);
        foreach(var light in lamps) Assert.IsFalse(light.enabled);
        Assert.That(session.Window.DoorOpenness,Is.Zero);
        Assert.IsNull(session.ActiveOrder);
    }

    [UnityTest]
    public IEnumerator TwoDeliveryRoutesAndLowArchiveKeepTheEntranceClear()
    {
        yield return Load(new WorkshopProgress { version = 2, nextOrder = "Z-001",
            hasSolderingStation = true, tweezersSupplyVersion = 1, tweezersOrdered = true,
            completedOrderIds = new[] { "A-001", "B-001" }, completedOrders = 2 });
        var gate = session.Transport.Reception;
        Assert.That(gate.position.y, Is.InRange(0f,.03f));
        Assert.That(GameObject.Find("Under belt"), Is.Null);
        var stand = GameObject.Find("Suitcase stand").GetComponent<BoxCollider>();
        float entryX = session.Opening.CorridorStart.position.x;
        Assert.That(stand.transform.position.x + stand.size.x * .5f, Is.LessThan(entryX - .71f));
        var left = GameObject.Find("Левая створка").transform;
        var right = GameObject.Find("Правая створка").transform;
        float until = Time.time + 7;
        while (!session.ParcelAtWindow && Time.time < until)
        {
            Assert.That(session.Window.DoorOpenness,Is.Zero);
            Assert.That(left.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(right.localPosition, Is.EqualTo(Vector3.zero));
            yield return null;
        }
        Assert.That(session.ParcelAtWindow, Is.True,session.Window.ParcelStatus);
        var capsule = GameObject.Find("TweezersParcel").GetComponent<Collider>();
        var archive = GameObject.Find("Картотека Бориса").GetComponent<Collider>();
        var cradle = GameObject.Find("Откидная колыбель").transform;
        var seat = GameObject.Find("Амортизатор приёмника").transform;
        Assert.That(Quaternion.Angle(cradle.localRotation,Quaternion.identity),Is.EqualTo(39f).Within(.2f));
        Assert.That(Vector3.Distance(seat.position, capsule.transform.position),Is.LessThan(.002f));
        Assert.NotNull(GameObject.Find("Лампа Бориса"));
        Assert.IsNull(GameObject.Find("Разделители и бланки"));
        Assert.That(capsule.bounds.center.x, Is.GreaterThan(shop.transform.position.x));
        Assert.That(shop.transform.position.x, Is.GreaterThan(gate.position.x));
        Assert.That(archive.bounds.center.x, Is.LessThan(gate.position.x));
        Assert.That(archive.bounds.min.x, Is.GreaterThan(entryX + .71f));
        Assert.That(archive.bounds.center.y, Is.LessThan(shop.transform.position.y));
        Assert.That(GameObject.Find("Заказ A-001"),Is.Not.Null);
        Assert.That(GameObject.Find("Заказ B-001"),Is.Not.Null);
        Assert.That(session.Window.TryOpenSupplyParcel(capsule,out var reason),Is.True,reason);
        Assert.That(session.TweezersOnBench,Is.True);
        yield return new WaitForSeconds(1f);
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = new Vector3(-1.06f, .04f, -5.02f);
        body.enabled = true;
        MainMenuFlowTests.LookAt(player,archive.bounds.center);
        Physics.SyncTransforms();
        yield return null;
        yield return PlayInput.Click();
        yield return new WaitForSeconds(.32f);
        var first = GameObject.Find("Заказ boris-introduction").transform;
        Assert.That(first.position.y,Is.GreaterThan(archive.transform.position.y+.22f));
        Assert.That(session.ActiveOrder,Is.Null);
        Assert.That(session.CompletedOrders,Is.EqualTo(2));
    }

    [UnityTest]
    public IEnumerator WestWallKeepsTheBareBenchUntilTheFirstCompletedOrder()
    {
        yield return Load(new WorkshopProgress { version = 2, nextOrder = "A-001", hasSolderingStation = true });
        var stock = GameObject.Find("Stock").transform;
        Assert.IsTrue(stock.Find("Stock_oak").GetComponent<MeshRenderer>().enabled);
        Assert.IsFalse(stock.Find("Пополнение склада • C-07").gameObject.activeInHierarchy);
        Assert.IsNotNull(GameObject.Find("Station_oak"));
        Assert.IsNull(GameObject.Find("Плафон 2А"));
        Assert.IsNull(GameObject.Find("Доска • рама на роликах"));
        Assert.IsNull(GameObject.Find("Fitout_glass"));
    }

    [UnityTest]
    public IEnumerator CoastalAisleConnectsIntakeToStockAndPrecisionBench()
    {
        yield return Load(new WorkshopProgress { version = 2, nextOrder = "B-001",
            hasSolderingStation = true, completedOrderIds = new[] { "A-001" }, completedOrders = 1 });
        var bay = session.Window.transform;
        var line = bay.Find("OutsideArrival");
        var gate = session.Transport.Reception;
        Assert.That(bay.position.z, Is.EqualTo(session.Opening.EntryDoor.transform.position.z).Within(.25f));
        Assert.That(line.position.z, Is.LessThan(bay.position.z - 5));
        Assert.That(gate.position.x, Is.EqualTo(line.position.x).Within(.01f));
        Assert.That(gate.position.z, Is.GreaterThan(bay.position.z + 1));
        var stock = GameObject.Find("Stock").transform;
        var motors = GameObject.Find("Motor spares").transform;
        var fine = GameObject.Find("Точная механика • стол 15А").transform;
        Assert.IsTrue(stock.Find("Пополнение склада • C-07").gameObject.activeInHierarchy);
        var lens = GameObject.Find("Fitout_glass").GetComponent<MeshRenderer>();
        Assert.That(lens.enabled && lens.sharedMaterial.shader.isSupported,Is.True);
        Assert.That(lens.bounds.size.x,Is.LessThan(.23f));
        Assert.That(lens.bounds.center.y,Is.InRange(1.1f,1.3f));
        Assert.IsTrue(stock.Find("Stock_oak").GetComponent<MeshRenderer>().enabled);
        foreach (var unit in new[] { stock, motors, fine })
            Assert.That(unit.position.x, Is.LessThan(-4.5f), unit.name);
        Assert.That(stock.position.z, Is.LessThan(motors.position.z));
        Assert.That(motors.position.z, Is.LessThan(fine.position.z));

        var body = player.GetComponent<CharacterController>();
        void Walk(float x, float z)
        {
            var target = new Vector3(x, body.transform.position.y, z);
            body.Move(target - body.transform.position);
            Assert.That(Vector3.Distance(target, body.transform.position), Is.LessThan(.12f), $"Aisle to {target}");
        }
        Walk(-2.72f,-4.15f);
        Walk(-2.72f,.84f);
        Walk(-3.12f,.84f);
        yield return null;
        IEnumerator Use(Collider target)
        {
            MainMenuFlowTests.LookAt(player, target.bounds.center);
            yield return null;
            yield return PlayInput.Click();
        }
        var handle = GameObject.Find("Доска • рама на роликах").GetComponent<Collider>();
        float start = handle.bounds.center.z;
        yield return Use(handle);
        yield return new WaitForSeconds(.8f);
        Assert.That(handle.bounds.center.z, Is.LessThan(start - .36f));
        yield return Use(handle);
        yield return new WaitForSeconds(.8f);
        Assert.That(handle.bounds.center.z, Is.EqualTo(start).Within(.01f));
        var shade = GameObject.Find("Плафон 2А").GetComponent<Collider>();
        var lamp = shade.GetComponentInChildren<Light>();
        Assert.That(lamp.enabled, Is.True);
        yield return Use(shade);
        Assert.That(lamp.enabled, Is.False);
        yield return Use(shade);
        Assert.That(lamp.enabled, Is.True);
    }

    IEnumerator Approach()
    {
        yield return PlayInput.Click();
        yield return new WaitUntil(() => shop.ConsoleFocused, System.TimeSpan.FromSeconds(4),
            () => Assert.Fail("Не удалось подойти к пульту"));
    }

    static IEnumerator Key(ButtonControl key)
    {
        PlayInput.Set(key, true);
        yield return null;
        yield return null;
        PlayInput.Set(key, false);
        yield return null;
        yield return null;
    }

    RectTransform Ticket => (RectTransform)shop.ConsoleRoot.Find("C-07 Ticket");
    Vector2 Centre => player.View.WorldToScreenPoint(Ticket.TransformPoint(Ticket.rect.center));
    Vector2 Stamp(string name) => player.View.WorldToScreenPoint(shop.ConsoleRoot.Find(name).position + Vector3.up * .062f);

    IEnumerator Pull(float fraction)
    {
        var from = Centre;
        yield return PlayInput.Gesture(true, from);
        PlayInput.Move(Mouse.current, from + Vector2.down * (fraction * player.View.pixelHeight));
        yield return null;
        yield return null;
        yield return PlayInput.Gesture(false);
    }

    [UnityTest]
    public IEnumerator SaveRestoresTheDisplayedRecordWithoutExecutingItsCommand()
    {
        yield return Load(new WorkshopProgress { version = 2, nextOrder = "A-001", hasSolderingStation = true });
        yield return Approach();
        yield return Key(Keyboard.current.downArrowKey);
        yield return Key(Keyboard.current.enterKey);
        var saved = shop.CaptureConsole();
        Assert.That(saved.record, Is.EqualTo("B-001"));
        Assert.That(saved.detail, Is.True);
        yield return Key(Keyboard.current.escapeKey);
        Assert.That(session.TrySaveNow(out string reason, true), Is.True, reason);
        yield return Load(null);
        var resumed = shop.CaptureConsole();
        Assert.That(resumed.section, Is.EqualTo(saved.section));
        Assert.That(resumed.record, Is.EqualTo(saved.record));
        Assert.That(resumed.detail, Is.True);
        Assert.That(shop.ConsoleRoot.Find("C-07 CRT/CRT heading").GetComponent<Text>().text, Does.Contain("B-001"));
        Assert.That(shop.IsOpen, Is.False);
        Assert.That(session.Window.CanCallVisitor, Is.True);
        Assert.That(session.ActiveOrder, Is.Null);
        saved.first = int.MaxValue;
        saved.record = "removed-order";
        shop.RestoreConsole(saved);
        Assert.That(shop.CaptureConsole().first, Is.Zero);
        Assert.That(shop.CaptureConsole().detail, Is.False);
        Assert.That(shop.CaptureConsole().record, Is.EqualTo("A-001"));
        Assert.That(session.Balance, Is.Zero);
    }

    [UnityTest]
    public IEnumerator TearSurvivesLeavingAndOnlyFullPressureAcceptsVisitor()
    {
        yield return Load(new WorkshopProgress { version = 2, nextOrder = "A-001",
            visitorCalled = true, hasSolderingStation = true });
        yield return Approach();
        yield return Key(Keyboard.current.digit3Key);
        yield return Key(Keyboard.current.downArrowKey);
        yield return Key(Keyboard.current.enterKey);
        yield return Key(Keyboard.current.backspaceKey);
        Assert.That(shop.ConsoleRoot.Find("C-07 CRT/Row 1").GetComponent<Text>().text, Does.StartWith(">"));
        yield return Key(Keyboard.current.digit1Key);
        yield return Key(Keyboard.current.enterKey);
        yield return Key(Keyboard.current.enterKey);
        yield return new WaitForSeconds(.45f);
        Assert.That(session.Window.HasHeardRequest && session.ActiveOrder == null, Is.True);
        var printed = Ticket;
        var before = printed.localRotation;
        yield return Pull(.045f);
        var partial = printed.localRotation;
        Assert.That(Quaternion.Angle(before, partial), Is.GreaterThan(1));
        yield return Key(Keyboard.current.escapeKey);
        yield return new WaitForSeconds(.55f);
        Assert.That(shop.IsOpen, Is.False);
        Assert.That(Quaternion.Angle(partial, printed.localRotation), Is.LessThan(.1f));
        yield return Approach();
        Assert.That(Ticket, Is.SameAs(printed));
        yield return Pull(.09f);
        yield return new WaitForSeconds(.48f);
        Assert.That(printed.localPosition.x, Is.EqualTo(0).Within(.01f));
        yield return PlayInput.Click(Stamp("StampRed"));
        yield return Pull(.028f);
        Assert.That(session.ActiveOrder, Is.Null);
        Assert.That(Ticket.Find("In repair").GetComponent<Text>().enabled, Is.False);
        yield return Pull(.06f);
        Assert.That(session.ActiveOrder?.OrderId, Is.EqualTo("A-001"));
        Assert.That(Ticket.Find("In repair").GetComponent<Text>().enabled, Is.True);
        Assert.That(session.Balance, Is.Zero);
    }

    IEnumerator DeliverMira()
    {
        yield return Load(new WorkshopProgress
        {
            version = 2, nextOrder = "A-001", activeOrder = "A-001", activeReward = 100,
            activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true,
            customer = new CustomerRepair
            {
                location = CustomerLocation.Return, cleanZones = 15, assembly = new IntroductionRepair { tested = true }
            }
        });
        Assert.That(Ticket.Find("In repair").GetComponent<Text>().enabled, Is.True);
        Assert.That(session.Window.TrySend(out string reason), Is.True, reason);
        yield return new WaitUntil(() => !session.Window.IsBusy, System.TimeSpan.FromSeconds(14),
            () => Assert.Fail(session.SaveStatus));
        Assert.That(session.Balance, Is.EqualTo(100));
    }

    [UnityTest]
    public IEnumerator DeliveryPaysOnceBeforeOptionalSecondSealAndFiling()
    {
        yield return DeliverMira();
        yield return Approach();
        PlayerPrefs.SetInt("BORis.Input.ToggleHold", 1);
        yield return PlayInput.Click(Stamp("StampGreen"));
        yield return PlayInput.Click(Centre);
        Assert.That(Ticket.Find("Delivered").GetComponent<Text>().enabled, Is.True);
        string filed = null;
        shop.TicketFiled += id => filed = id;
        yield return PlayInput.Click(Centre);
        yield return new WaitForSeconds(.5f);
        Assert.That(filed, Is.EqualTo("A-001"));
        Assert.That(Ticket == null, Is.True);
        Assert.That(session.Balance, Is.EqualTo(100));
    }

    [UnityTest]
    public IEnumerator NextVisitorCanPrintWithAnUnfiledReceiptAndAcceptAtTheWindow()
    {
        yield return DeliverMira();
        var receipt = Ticket;
        string filed = "";
        shop.TicketFiled += id => filed += id;
        var next = session.OfferedOrder;
        Assert.That(session.Window.TrySend(out string reason), Is.True, reason);
        yield return new WaitUntil(() => session.Window.CardAvailable, System.TimeSpan.FromSeconds(14),
            () => Assert.Fail("Второй посетитель не прибыл"));
        Assert.That(Ticket, Is.SameAs(receipt));
        yield return Approach();
        yield return Key(Keyboard.current.enterKey);
        yield return Key(Keyboard.current.enterKey);
        yield return new WaitForSeconds(.5f);
        Assert.That(filed, Is.EqualTo("A-001"));
        var printed = Ticket;
        Assert.That(printed.Find("Customer").GetComponent<Text>().text, Does.Contain(next.OrderId));
        Assert.That(printed.Find("In repair").GetComponent<Text>().enabled, Is.False);
        yield return Key(Keyboard.current.escapeKey);
        yield return new WaitForSeconds(.55f);
        Assert.That(session.Window.TryAcceptCard(out reason), Is.True, reason);
        yield return null;
        Assert.That(Ticket, Is.SameAs(printed));
        Assert.That(printed.Find("In repair").GetComponent<Text>().enabled, Is.True);
        Assert.That(session.ActiveOrder, Is.SameAs(next));
        Assert.That(session.Balance, Is.EqualTo(100));
    }
}
