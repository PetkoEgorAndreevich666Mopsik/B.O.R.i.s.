using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using static CoastalConsoleInput;

internal static class CoastalConsoleInput
{
    public static IEnumerator ApproachConsole(PlayerController player)
    {
        var shop = Object.FindAnyObjectByType<EquipmentShop>();
        Assert.That(shop.ConsoleRoot, Is.Not.Null);
        var controller = player.GetComponent<CharacterController>();
        Vector3 from = shop.ConsoleRoot.TransformPoint(0, 0, -1.55f);
        controller.enabled = false;
        player.transform.position = new Vector3(from.x, .035f, from.z);
        controller.enabled = true;
        Physics.SyncTransforms();
        MainMenuFlowTests.LookAt(player, shop.GetComponent<Collider>().bounds.center);
        yield return null;
        yield return null;
        yield return PlayInput.Click();
        yield return new WaitUntil(() => shop.ConsoleFocused, System.TimeSpan.FromSeconds(3),
            () => Assert.Fail("The terminal never came into focus"));
    }

    public static IEnumerator PressConsole(params string[] keys)
    {
        var controls = Object.FindAnyObjectByType<EquipmentShop>().ConsoleRoot.GetComponentsInChildren<Transform>();
        foreach (var name in keys)
        {
            var control = System.Array.Find(controls, t => t.name == name);
            Assert.That(control, Is.Not.Null, name);
            var point = Camera.main.WorldToScreenPoint(control.position);
            Assert.That(point.z, Is.Positive, name);
            Assert.That(Camera.main.pixelRect.Contains(point), Is.True, name);
            yield return PlayInput.Click(point);
        }
    }

    public static IEnumerator LeaveConsole()
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        PlayInput.Set(Keyboard.current.escapeKey, true);
        yield return null;
        yield return null;
        PlayInput.Set(Keyboard.current.escapeKey, false);
        yield return null;
        yield return new WaitUntil(() => !player.IsReturning, System.TimeSpan.FromSeconds(3),
            () => Assert.Fail("The camera did not leave the terminal"));
        Assert.That(player.GetComponent<InteractionController>().IsAtEquipmentShop, Is.False);
    }

    public static string ReadConsole(string name)
    {
        var label = GameObject.Find(name).GetComponent<Text>();
        Assert.That(label.isActiveAndEnabled, Is.True, name);
        return label.text;
    }
}

public sealed class TerminalWorkflowTests
{
    readonly InputTestFixture input = new();
    WorkshopSession session;
    InteractionController interaction;
    Mouse mouse;

    [SetUp]
    public void SetUp()
    {
        input.Setup();
        mouse = InputSystem.AddDevice<Mouse>();
        InputSystem.AddDevice<Keyboard>();
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        yield return SceneManager.LoadSceneAsync("main_menu");
        input.TearDown();
    }

    IEnumerator OpenTerminal(WorkshopProgress saved = null)
    {
        yield return SceneManager.LoadSceneAsync("main_menu");
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        if (saved != null) Assert.That(store.TryReset(saved, out string reason), Is.True, reason);
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        var player = Object.FindAnyObjectByType<PlayerController>();
        interaction = player.GetComponent<InteractionController>();
        yield return ApproachConsole(player);
        Assert.That(interaction.IsAtEquipmentShop, Is.True);
        if (saved == null) yield return PressConsole("Key0");
        Assert.That(ReadConsole("CRT heading"), Does.Contain("ПРИЁМНАЯ"));
        Assert.That(ReadConsole("Row 0"), Does.Contain(">"));
        yield return PressConsole("Enter");
        Assert.That(GameObject.Find("Terminal model projection").GetComponent<RawImage>().enabled, Is.True);
        Assert.That(GameObject.Find("Projection model").GetComponentsInChildren<MeshFilter>(), Is.Not.Empty);
    }

    static Button ButtonNamed(string name) => GameObject.Find(name).GetComponent<Button>();
    static string Heading => ReadConsole("CRT heading");
    static string Detail => ReadConsole("CRT detail");
    static string Status => ReadConsole("CRT status");
    static string ActionLabel => ReadConsole("CRT action");

    IEnumerator Pointer(Vector2 point, bool held)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState
        {
            position = point, delta = point - mouse.position.ReadValue(), buttons = (ushort)(held ? 1 : 0)
        });
        yield return null;
        yield return null;
    }

    static IEnumerator CheckConsoleFrame(Camera view)
    {
        var screen = GameObject.Find("C-07 CRT").GetComponent<RectTransform>();
        var corners = new Vector3[4];
        var aspect = view.aspect;
        try
        {
            foreach (float ratio in new[] { 4f / 3, 16f / 9, 21f / 9 })
            {
                view.aspect = ratio;
                yield return null;
                yield return null;
                screen.GetWorldCorners(corners);
                foreach (var corner in corners)
                {
                    var point = view.WorldToViewportPoint(corner);
                    Assert.That(point.z, Is.Positive);
                    Assert.That(point.x, Is.InRange(0f, 1f), $"CRT width at {ratio}");
                    Assert.That(point.y, Is.InRange(0f, 1f), $"CRT height at {ratio}");
                }
            }
        }
        finally { view.aspect = aspect; }
    }

    [UnityTest]
    public IEnumerator LargePanelsKeepTheProjectionAndCardActionsOnScreen()
    {
        using var preferences = new SettingsSnapshot();
        GameplaySettings.UiScale = 150;
        yield return OpenTerminal(new WorkshopProgress
            { version = 2, nextOrder = "A-001", visitorCalled = true, hasSolderingStation = true });
        var player = Object.FindAnyObjectByType<PlayerController>();
        yield return CheckConsoleFrame(player.View);
        yield return null;
        var projection = GameObject.Find("Terminal model projection").GetComponent<RawImage>().rectTransform;
        Assert.That(projection.rect.height, Is.EqualTo(projection.rect.width));
        var description = GameObject.Find("CRT detail").GetComponent<Text>();
        Assert.That(description.resizeTextMaxSize, Is.GreaterThan(description.fontSize));
        yield return PressConsole("Key4", "Enter");
        Assert.That(Heading, Does.Contain("Мира"));
        yield return LeaveConsole();

        var window = session.Window;
        var from = window.SendButton.bounds.center + window.transform.forward * 1.65f;
        var controller = player.GetComponent<CharacterController>();
        controller.enabled = false;
        player.transform.position = new Vector3(from.x, .05f, from.z);
        controller.enabled = true;
        MainMenuFlowTests.LookAt(player, window.SendButton.bounds.center);
        yield return null;
        yield return PlayInput.Click();
        yield return new WaitForSeconds(.25f);
        Assert.That(interaction.ReadingCard, Is.True);
        var accept = (RectTransform)ButtonNamed("AcceptOrder").transform;
        yield return WorkshopTabletTests.CheckPanel(player.View, (RectTransform)accept.parent, "card");
        yield return null;
        yield return PlayInput.Click(accept.TransformPoint(accept.rect.center));
        Assert.That(session.ActiveOrder?.OrderId, Is.EqualTo("A-001"));
        var close = (RectTransform)ButtonNamed("CloseCard").transform;
        yield return PlayInput.Click(close.TransformPoint(close.rect.center));
        Assert.That(interaction.ReadingCard, Is.False);
    }

    [UnityTest]
    public IEnumerator LetterOpensSameRequestAndCallingDoesNotAcceptIt()
    {
        yield return OpenTerminal(new WorkshopProgress { version = 2, nextOrder = "A-001", hasSolderingStation = true });
        Assert.That(Heading, Does.Contain("Мира"));
        Assert.That(Status, Does.Contain("100"));
        Assert.That(Detail, Does.Contain("наклейку"));
        var hull = session.OfferedOrder.PrefabFor(true).InspectionPivot.Find("Mira/Hull").GetComponent<MeshFilter>().sharedMesh;
        bool ShowsMira() => System.Array.Exists(GameObject.Find("Projection model").GetComponentsInChildren<MeshFilter>(),
            part => part.sharedMesh == hull);
        Assert.That(ShowsMira(), Is.True);
        MainMenuFlowTests.SaveFrame(Object.FindAnyObjectByType<PlayerController>().View,
            GameObject.Find("CRT heading").GetComponent<Text>(), "reception-mira");
        yield return PressConsole("Key4", "Enter");
        Assert.That(ShowsMira(), Is.True);
        Assert.That(Detail, Does.Contain("Борису привет"));
        Assert.That(session.Arrival.Progress.messageRead, Is.True);
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryLoad(out var progress, out string reason), Is.True, reason);
        Assert.That(progress.arrival.messageRead, Is.True);
        Assert.That(ActionLabel, Does.Contain("К заявке"));
        yield return PressConsole("Enter");
        Assert.That(Heading, Does.Contain("ПРИЁМНАЯ").And.Contain("Мира"));
        Assert.That(session.Window.CanCallVisitor, Is.True);
        Assert.That(session.VisitorRobot, Is.Null);
        Assert.That(ActionLabel, Does.Contain("Вызвать клиента"));
        yield return PressConsole("Enter");
        Assert.That(interaction.IsAtEquipmentShop, Is.False);
        Assert.That(session.ActiveOrder, Is.Null);
        Assert.That(session.Window.CanCallVisitor, Is.False);
        yield return new WaitUntil(() => session.Window.CardAvailable, System.TimeSpan.FromSeconds(12),
            () => Assert.Fail("Client never arrived"));
        Assert.That(session.Window.DisplayedOrder.OrderId, Is.EqualTo("A-001"));
        Assert.That(session.ActiveOrder, Is.Null);
    }

    [UnityTest]
    public IEnumerator StockLinksToDriveAndShowsOneDeductionBeforeDelivery()
    {
        yield return OpenTerminal(new WorkshopProgress
        {
            version = 2, nextOrder = "B-001", activeOrder = "B-001", activeReward = 120,
            activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true
        });
        Assert.That(ActionLabel, Does.Not.Contain("Вызвать клиента"));
        yield return PressConsole("Key2");
        Assert.That(ReadConsole("State 0"), Does.Contain("0 шт."));
        yield return PressConsole("Enter", "Enter");
        Assert.That(Heading, Does.Contain("ПР-2"));
        Assert.That(Heading, Does.Contain("МАГАЗИН"));
        Assert.That(Detail, Does.Contain("75"));
        Assert.That(ActionLabel, Does.Contain("К списку"));
        var turntable = GameObject.Find("Projection turntable").transform;
        var before = turntable.localRotation;
        var preview = GameObject.Find("Terminal model projection");
        Assert.That(GameObject.Find("Projection model").GetComponentsInChildren<MeshFilter>(), Is.Not.Empty);
        Vector2 centre = Camera.main.WorldToScreenPoint(preview.transform.position);
        yield return Pointer(centre, true);
        yield return Pointer(centre + Vector2.right * 35f, true);
        yield return Pointer(centre + Vector2.right * 45f, false);
        Assert.That(Quaternion.Angle(turntable.localRotation, before), Is.GreaterThan(1f));
        yield return PressConsole("Dial");
        Assert.That(ActionLabel, Does.Contain("Из оплаты").And.Contain("45"));
        yield return PressConsole("Enter");
        Assert.That(session.PaymentDue, Is.EqualTo(45));
        Assert.That(session.Balance, Is.Zero);
        Assert.That(ActionLabel, Does.Contain("К списку"));
        Assert.That(Status, Is.EqualTo(session.Window.ParcelStatus));
        yield return PressConsole("Key3", "Dial", "Dial", "Dial", "Enter");
        Assert.That(Heading, Does.Contain("К получению"));
        Assert.That(Detail, Does.Contain("45").And.Contain("75"));
        yield return PressConsole("Key0", "Enter");
        Assert.That(ActionLabel, Does.Not.Contain("Вызвать клиента"));
        yield return LeaveConsole();
        Assert.That(interaction.IsAtEquipmentShop, Is.False);
        Assert.That(session.ActiveOrder.OrderId, Is.EqualTo("B-001"));
    }

    [UnityTest]
    public IEnumerator ZhuzhaLegacyQueueCanPrepayForOnePairOfTweezersFromStock()
    {
        // Before Z-001 existed, this save had Mira's return next in line.
        yield return OpenTerminal(new WorkshopProgress
        {
            version = 2, day = 1, nextOrder = "C", balance = 210, partsCost = 10,
            completedOrders = 2, completedOrderIds = new[] { "A-001", "B-001" }, hasSolderingStation = true
        });
        Assert.That(Heading, Does.Contain("Жужа"));
        Assert.That(Detail, Does.Contain("Пинцет в магазине"));
        yield return PressConsole("Key2");
        Assert.That(ReadConsole("Row 0"), Does.Contain("Пинцет"));
        Assert.That(ReadConsole("State 0"), Does.Contain("0 шт."));
        yield return PressConsole("Enter", "Enter");
        Assert.That(Heading, Does.Contain("МАГАЗИН").And.Contain("Пинцет"));
        yield return PressConsole("Back", "Dial", "Enter");
        Assert.That(Heading, Does.Contain("ПР-2"));
        yield return PressConsole("Back", "Dial", "Dial", "Enter");
        Assert.That(Heading, Does.Contain("МАГАЗИН").And.Contain("Пинцет"));
        Assert.That(Detail, Does.Contain((210 - WorkshopSession.TweezersPrice).ToString()));
        Assert.That(GameObject.Find("Projection model").GetComponentsInChildren<MeshFilter>().Length, Is.GreaterThanOrEqualTo(2));
        MainMenuFlowTests.SaveFrame(Object.FindAnyObjectByType<PlayerController>().View,
            GameObject.Find("CRT heading").GetComponent<Text>(), "zhuzha-tweezers-product");
        yield return null;
        yield return PressConsole("Enter");
        Assert.That(session.TweezersOrdered, Is.True, Status);
        Assert.That(session.TweezersOnBench, Is.False);
        Assert.That(session.Balance, Is.EqualTo(210 - WorkshopSession.TweezersPrice));
        Assert.That(session.EquipmentCost, Is.EqualTo(WorkshopSession.TweezersPrice));
        Assert.That(session.PartsCost, Is.EqualTo(10));
        Assert.That(session.PaymentDue, Is.Zero);
        Assert.That(ActionLabel, Does.Contain("К списку"));
        Assert.That(Status, Is.EqualTo(session.Window.ParcelStatus));
        yield return PressConsole("Key0", "Enter");
        Assert.That(ActionLabel, Does.Not.Contain("Вызвать клиента"));
        Assert.That(Heading, Does.Contain("Жужа"));
        yield return PressConsole("Key1", "Enter");
        Assert.That(ActionLabel, Does.Contain("К списку"));
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryLoad(out var saved, out var reason), Is.True, reason);
        Assert.That(saved.tweezersOrdered && !saved.hasTweezers, Is.True);
        Assert.That(saved.balance, Is.EqualTo(session.Balance));
        yield return LeaveConsole();
        yield return new WaitUntil(() => session.ParcelAtWindow, System.TimeSpan.FromSeconds(12),
            () => Assert.Fail("Нет доставки пинцета"));
        var box = GameObject.Find("TweezersParcel").GetComponent<Collider>();
        var player = Object.FindAnyObjectByType<PlayerController>();
        var controller = player.GetComponent<CharacterController>();
        controller.enabled = false;
        var from = box.bounds.center + session.Window.transform.forward * 1.45f;
        player.transform.position = new Vector3(from.x, .05f, from.z);
        controller.enabled = true;
        MainMenuFlowTests.LookAt(player, box.bounds.center);
        Physics.SyncTransforms();
        yield return new WaitForSeconds(.35f);
        var hint = System.Array.Find(Object.FindObjectsByType<Text>(FindObjectsInactive.Include), t => t.name == "Hint");
        MainMenuFlowTests.SaveFrame(player.View, hint, "zhuzha-parcel", true);
        yield return PlayInput.Click();
        Assert.That(session.TweezersOnBench && !session.ParcelPending, Is.True, interaction.Feedback);
        yield return new WaitForSeconds(.45f);
        MainMenuFlowTests.SaveFrame(player.View, hint, "zhuzha-unpacked", true);
        yield return new WaitForSeconds(.6f);
        Assert.That(session.Window.CanCallVisitor, Is.True);
        Assert.That(session.TryOrderTweezers(out _), Is.False);
        Assert.That(session.Balance, Is.EqualTo(saved.balance));
    }

    [UnityTest]
    public IEnumerator ZhuzhaEmptyBalanceCanDeductTweezersOnlyAfterAcceptingTheOrder()
    {
        var saved = new WorkshopProgress
        {
            version = 2, day = 1, nextOrder = "Z-001", hasSolderingStation = true,
            completedOrders = 2, completedOrderIds = new[] { "A-001", "B-001" }
        };
        yield return OpenTerminal(saved);
        yield return PressConsole("Key1", "Enter");
        Assert.That(Heading, Does.Contain("Пинцет"));
        Assert.That(ActionLabel, Does.Contain("К списку"));
        Assert.That(Status, Does.Contain("Примите заказ"));
        yield return LeaveConsole();

        saved.activeOrder = saved.nextOrder;
        saved.activeInstance = System.Guid.NewGuid().ToString("N");
        saved.activeReward = 140;
        yield return OpenTerminal(saved);
        yield return PressConsole("Key1", "Enter");
        Assert.That(Heading, Does.Contain("Пинцет"));
        Assert.That(ActionLabel, Does.Contain("Из оплаты"));
        Assert.That(Detail, Does.Not.Contain("Из оплаты заказа"));
        yield return PressConsole("Enter");
        Assert.That(session.TweezersOrdered, Is.True, Status);
        Assert.That(session.Balance, Is.Zero);
        Assert.That(session.EquipmentCost, Is.Zero);
        Assert.That(session.TweezersPaymentDue, Is.EqualTo(WorkshopSession.TweezersPrice));
        Assert.That(session.NetReward, Is.EqualTo(140 - WorkshopSession.TweezersPrice));
        yield return PressConsole("Key3", "Dial", "Dial", "Dial", "Enter");
        Assert.That(Heading, Does.Contain("К получению"));
        Assert.That(Detail, Does.Contain(session.NetReward.ToString()));
        yield return PressConsole("Key2");
        Assert.That(ReadConsole("Row 0"), Does.Contain("Пинцет"));
        yield return PressConsole("Enter", "Enter");
        Assert.That(ActionLabel, Does.Contain("К списку"));
        Assert.That(session.PaymentDue, Is.EqualTo(WorkshopSession.TweezersPrice));
    }

    [UnityTest]
    public IEnumerator LegacyCompletionShowsThanksWithoutGuessingStickerCondition()
    {
        yield return OpenTerminal(new WorkshopProgress
        {
            version = 2, nextOrder = "B-001", completedOrders = 1, completedOrderIds = new[] { "A-001" },
            hasSolderingStation = true, balance = 100
        });
        yield return PressConsole("Key4", "Dial", "Enter");
        Assert.That(Detail, Does.Contain("Спасибо").And.Not.Contain("Кораблик"));
        Assert.That(session.MiraServiced, Is.False);
        Assert.That(ActionLabel, Does.Not.Contain("К заявке"));
    }

    [UnityTest]
    public IEnumerator PrepaidParcelWaitsForBobsCardThenForTransferAcrossReload()
    {
        yield return OpenTerminal(new WorkshopProgress
        {
            version = 2, nextOrder = "B-001", visitorCalled = true, completedOrders = 1,
            completedOrderIds = new[] { "A-001" }, hasSolderingStation = true, balance = 100
        });
        Assert.That(session.Window.CardAvailable, Is.True);
        yield return PressConsole("Key1", "Enter");
        yield return PressConsole("Enter");
        Assert.That(session.SpareDriveOrdered, Is.True);
        string instruction = Status;
        Assert.That(instruction, Does.Contain("карточку").And.Contain("в работу").And.Not.Contain("верстак"));

        yield return OpenTerminal();
        Assert.That(Status, Is.EqualTo(instruction));
        Assert.That(session.Window.CardAvailable, Is.True);
        Assert.That(session.Window.HasParcel, Is.False);
        yield return LeaveConsole();
        Assert.That(session.Window.Talk(out string reason), Is.True, reason);
        Assert.That(session.Window.ParcelStatus, Is.EqualTo(instruction));
        Assert.That(session.Transport.TryPickUp(out _), Is.False);
        Assert.That(session.Window.TryAcceptCard(out reason), Is.True, reason);
        Assert.That(session.ActiveOrder.OrderId, Is.EqualTo("B-001"));
        Assert.That(session.Window.ParcelStatus, Does.Contain("верстак"));
        Assert.That(session.Transport.TryPickUp(out reason), Is.True, reason);
        var mat = Object.FindAnyObjectByType<Workbench>().transform.Find("ServiceMat").GetComponent<Collider>().bounds;
        Assert.That(session.Transport.TryDrop(new Ray(mat.center + Vector3.up * .5f, Vector3.down), 1f), Is.True);
        yield return new WaitUntil(() => session.ParcelAtWindow, System.TimeSpan.FromSeconds(12),
            () => Assert.Fail("The prepaid parcel did not arrive after the transfer"));
        var box = GameObject.Find("SpareDriveParcel").GetComponent<Collider>();
        Assert.That(session.Window.TryOpenDriveParcel(box, out reason), Is.True, reason);
        Assert.That(session.SpareDriveDelivered, Is.True);
        Assert.That(session.Balance, Is.EqualTo(65));
        Assert.That(session.PaymentDue, Is.Zero);
        Assert.That(session.NetReward, Is.EqualTo(120));
    }

    [UnityTest]
    public IEnumerator PrepaidStockBeforeCallingBlocksVisitorsUntilOneParcelIsUnpacked()
    {
        yield return OpenTerminal(new WorkshopProgress
        {
            version = 2, nextOrder = "B-001", completedOrders = 1, completedOrderIds = new[] { "A-001" },
            hasSolderingStation = true, balance = 100, miraServiced = true, miraStickerKept = true
        });
        yield return PressConsole("Key4", "Dial", "Enter");
        Assert.That(Detail, Does.Contain("Кораблик"));
        Assert.That(ActionLabel, Does.Not.Contain("К заявке"), "A thank-you must not call the next visitor.");
        yield return PressConsole("Key2");
        yield return PressConsole("Enter", "Enter");
        Assert.That(Detail, Does.Not.Contain("Из оплаты заказа"));
        yield return PressConsole("Enter");
        Assert.That(session.SpareDriveOrdered, Is.True);
        Assert.That(session.Balance, Is.EqualTo(65));
        Assert.That(session.TryPrepareVisitor(out _), Is.False);
        Assert.That(session.Window.TrySend(out _), Is.False);
        yield return LeaveConsole();
        yield return new WaitUntil(() => session.ParcelAtWindow, System.TimeSpan.FromSeconds(12),
            () => Assert.Fail("The prepaid parcel did not arrive"));

        yield return OpenTerminal();
        Assert.That(session.Window.Phase, Is.EqualTo(ServiceWindowPhase.ParcelReady));
        Assert.That(ActionLabel, Does.Not.Contain("Вызвать клиента"));
        Assert.That(session.TryPrepareVisitor(out _), Is.False);
        Assert.That(session.Window.TrySend(out _), Is.False);
        Assert.That(session.VisitorRobot, Is.Null);
        Assert.That(session.Balance, Is.EqualTo(65));
        yield return LeaveConsole();
        var box = GameObject.Find("SpareDriveParcel").GetComponent<Collider>();
        Assert.That(session.Window.TryOpenDriveParcel(box, out string reason), Is.True, reason);
        Assert.That(session.Window.TryOpenDriveParcel(box, out _), Is.False);
        yield return OpenTerminal();
        Assert.That(session.Balance, Is.EqualTo(65));
        Assert.That(session.PartsCost, Is.EqualTo(35));
        Assert.That(session.PaymentDue, Is.Zero);
        Assert.That(session.ParcelPending || session.ParcelAtWindow || session.SpareDriveOnBench, Is.False);
        Assert.That(GameObject.Find("SpareDriveParcel"), Is.Null);
        yield return PressConsole("Key2");
        Assert.That(ReadConsole("Row 0"), Does.Contain("ПР-2"));
        Assert.That(ReadConsole("State 0"), Does.Contain("02").And.Contain("Слева"));
        yield return PressConsole("Enter", "Enter");
        Assert.That(ActionLabel, Does.Contain("К списку"));
        yield return PressConsole("Key0", "Enter");
        Assert.That(ActionLabel, Does.Contain("Вызвать клиента"));
        yield return PressConsole("Enter");
        yield return new WaitUntil(() => session.Window.CardAvailable, System.TimeSpan.FromSeconds(12),
            () => Assert.Fail("Bob never arrived"));
        Assert.That(session.Window.Talk(out reason), Is.True, reason);
        Assert.That(session.Window.TryAcceptCard(out reason), Is.True, reason);
        Assert.That(session.RequiresSpareDrive && session.SpareDriveDelivered, Is.True);
        Assert.That(session.TryOrderSpareDrive(true, out _), Is.False);
        Assert.That(session.NetReward, Is.EqualTo(120));
        Assert.That(session.Balance, Is.EqualTo(65));
    }
}
