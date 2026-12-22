using System.Collections;
using System.Reflection;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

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
        var controller = player.GetComponent<CharacterController>();
        controller.enabled = false;
        player.transform.position = new Vector3(-2.85f, .03f, -3.51f);
        controller.enabled = true;
        var terminal = GameObject.Find("TerminalHousing").GetComponent<Collider>();
        Vector3 look = terminal.bounds.center - player.View.transform.position;
        player.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(look, Vector3.up));
        typeof(PlayerController).GetField("pitch", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(player, -Mathf.Asin(look.normalized.y) * Mathf.Rad2Deg);
        Physics.SyncTransforms();
        yield return null;
        yield return null;
        yield return PlayInput.Click();
        yield return new WaitForSeconds(.1f);
        Assert.That(interaction.IsAtEquipmentShop, Is.True);
        Assert.That(GameObject.Find("Terminal model projection").GetComponent<RawImage>().enabled, Is.True);
        Assert.That(GameObject.Find("Projection model").GetComponentsInChildren<MeshFilter>(), Is.Not.Empty);
    }

    static Button ButtonNamed(string name) => GameObject.Find(name).GetComponent<Button>();
    static string Read(string name) => GameObject.Find(name).GetComponent<Text>().text;

    IEnumerator Pointer(Vector2 point, bool held)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState
        {
            position = point, delta = point - mouse.position.ReadValue(), buttons = (ushort)(held ? 1 : 0)
        });
        yield return null;
        yield return null;
    }

    IEnumerator Click(string name)
    {
        var button = ButtonNamed(name);
        Assert.That(button.interactable, Is.True, name);
        var point = RectTransformUtility.WorldToScreenPoint(null, button.transform.position);
        yield return PlayInput.Click(point);
    }

    [UnityTest]
    public IEnumerator LargePanelsKeepTheProjectionAndCardActionsOnScreen()
    {
        using var preferences = new SettingsSnapshot();
        GameplaySettings.UiScale = 150;
        yield return OpenTerminal(new WorkshopProgress
            { version = 2, nextOrder = "A-001", visitorCalled = true, hasSolderingStation = true });
        var player = Object.FindAnyObjectByType<PlayerController>();
        var description = GameObject.Find("EquipmentDescription").GetComponent<Text>();
        yield return WorkshopTabletTests.CheckPanel(player.View, (RectTransform)description.transform.parent, "terminal");
        yield return null;
        var projection = GameObject.Find("Terminal model projection").GetComponent<RawImage>().rectTransform;
        Assert.That(projection.rect.height, Is.EqualTo(projection.rect.width));
        Assert.That(description.resizeTextMaxSize, Is.GreaterThan(description.fontSize));
        yield return Click("MailTab");
        Assert.That(Read("Terminal title"), Is.EqualTo("Мира"));
        yield return Click("CloseEquipmentButton");
        Assert.That(interaction.IsAtEquipmentShop, Is.False);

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
        Assert.That(Read("Terminal title"), Does.Contain("Мира").And.Contain("100"));
        Assert.That(Read("EquipmentDescription"), Does.Contain("наклейку"));
        var hull = session.OfferedOrder.PrefabFor(true).InspectionPivot.Find("Mira/Hull").GetComponent<MeshFilter>().sharedMesh;
        bool ShowsMira() => System.Array.Exists(GameObject.Find("Projection model").GetComponentsInChildren<MeshFilter>(),
            part => part.sharedMesh == hull);
        Assert.That(ShowsMira(), Is.True);
        MainMenuFlowTests.SaveFrame(Object.FindAnyObjectByType<PlayerController>().View,
            GameObject.Find("Terminal title").GetComponent<Text>(), "reception-mira", true);
        yield return Click("MailTab");
        Assert.That(ShowsMira(), Is.True);
        Assert.That(Read("EquipmentDescription"), Does.Contain("Борису привет"));
        Assert.That(session.Arrival.Progress.messageRead, Is.True);
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryLoad(out var progress, out string reason), Is.True, reason);
        Assert.That(progress.arrival.messageRead, Is.True);
        yield return Click("OpenRequestButton");
        Assert.That(session.Window.CanCallVisitor, Is.True);
        Assert.That(session.VisitorRobot, Is.Null);
        yield return Click("CallVisitorButton");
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
        Assert.That(ButtonNamed("CallVisitorButton").interactable, Is.False);
        yield return Click("InventoryTab");
        Assert.That(Read("EquipmentDescription"), Does.Contain("0 шт."));
        yield return Click("ViewDriveButton");
        Assert.That(Read("Terminal title"), Does.Contain("ПР-2"));
        Assert.That(ButtonNamed("DriveProduct").image.color, Is.EqualTo(ButtonNamed("EquipmentTab").image.color));
        Assert.That(Read("EquipmentDescription"), Does.Contain("75"));
        Assert.That(ButtonNamed("BuyStationButton").interactable, Is.False);
        var turntable = GameObject.Find("Projection turntable").transform;
        var before = turntable.localRotation;
        var preview = GameObject.Find("Terminal model projection");
        Assert.That(GameObject.Find("Projection model").GetComponentsInChildren<MeshFilter>(), Is.Not.Empty);
        Vector2 centre = RectTransformUtility.WorldToScreenPoint(null, preview.transform.position);
        yield return Pointer(centre, true);
        yield return Pointer(centre + Vector2.right * 35f, true);
        yield return Pointer(centre + Vector2.right * 45f, false);
        Assert.That(Quaternion.Angle(turntable.localRotation, before), Is.GreaterThan(1f));
        yield return Click("DeferredDriveButton");
        Assert.That(session.PaymentDue, Is.EqualTo(45));
        Assert.That(session.Balance, Is.Zero);
        Assert.That(ButtonNamed("DeferredDriveButton").interactable, Is.False);
        Assert.That(Read("EquipmentStatus"), Is.EqualTo(session.Window.ParcelStatus));
        yield return Click("AccountsTab");
        Assert.That(Read("EquipmentDescription"), Does.Contain("45").And.Contain("75"));
        yield return Click("OrdersTab");
        Assert.That(ButtonNamed("CallVisitorButton").interactable, Is.False);
        yield return Click("CloseEquipmentButton");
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
        Assert.That(Read("Terminal title"), Does.Contain("Жужа"));
        Assert.That(Read("EquipmentDescription"), Does.Contain("Пинцет в магазине"));
        yield return Click("InventoryTab");
        Assert.That(Read("Terminal title"), Is.EqualTo("Пинцет"));
        Assert.That(Read("EquipmentDescription"), Does.Contain("0 шт."));
        yield return Click("ViewDriveButton");
        Assert.That(Read("Terminal title"), Is.EqualTo("Пинцет"));
        yield return Click("DriveProduct");
        Assert.That(Read("Terminal title"), Does.Contain("ПР-2"));
        yield return Click("TweezersProduct");
        Assert.That(ButtonNamed("TweezersProduct").image.color, Is.EqualTo(ButtonNamed("EquipmentTab").image.color));
        Assert.That(Read("EquipmentDescription"), Does.Contain((210 - WorkshopSession.TweezersPrice).ToString()));
        Assert.That(GameObject.Find("Projection model").GetComponentsInChildren<MeshFilter>().Length, Is.GreaterThanOrEqualTo(2));
        MainMenuFlowTests.SaveFrame(Object.FindAnyObjectByType<PlayerController>().View,
            GameObject.Find("Terminal title").GetComponent<Text>(), "zhuzha-tweezers-product", true);
        yield return null;
        yield return Click("BuyStationButton");
        Assert.That(session.TweezersOrdered, Is.True, Read("EquipmentStatus"));
        Assert.That(session.TweezersOnBench, Is.False);
        Assert.That(session.Balance, Is.EqualTo(210 - WorkshopSession.TweezersPrice));
        Assert.That(session.EquipmentCost, Is.EqualTo(WorkshopSession.TweezersPrice));
        Assert.That(session.PartsCost, Is.EqualTo(10));
        Assert.That(session.PaymentDue, Is.Zero);
        Assert.That(ButtonNamed("BuyStationButton").interactable, Is.False);
        Assert.That(Read("EquipmentStatus"), Is.EqualTo(session.Window.ParcelStatus));
        yield return Click("OrdersTab");
        Assert.That(ButtonNamed("CallVisitorButton").interactable, Is.False);
        Assert.That(Read("Terminal title"), Does.Contain("Жужа"));
        yield return Click("EquipmentTab");
        Assert.That(ButtonNamed("BuyStationButton").interactable, Is.False);
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryLoad(out var saved, out var reason), Is.True, reason);
        Assert.That(saved.tweezersOrdered && !saved.hasTweezers, Is.True);
        Assert.That(saved.balance, Is.EqualTo(session.Balance));
        yield return Click("CloseEquipmentButton");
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
        yield return Click("EquipmentTab");
        Assert.That(Read("Terminal title"), Is.EqualTo("Пинцет"));
        Assert.That(ButtonNamed("BuyStationButton").interactable, Is.False);
        Assert.That(Read("EquipmentStatus"), Does.Contain("Примите заказ"));
        yield return Click("CloseEquipmentButton");

        saved.activeOrder = saved.nextOrder;
        saved.activeInstance = System.Guid.NewGuid().ToString("N");
        saved.activeReward = 140;
        yield return OpenTerminal(saved);
        yield return Click("EquipmentTab");
        Assert.That(Read("Terminal title"), Is.EqualTo("Пинцет"));
        Assert.That(ButtonNamed("BuyStationButton").GetComponentInChildren<Text>().text, Does.Contain("Из оплаты"));
        Assert.That(GameObject.Find("DeferredDriveButton"), Is.Null);
        yield return Click("BuyStationButton");
        Assert.That(session.TweezersOrdered, Is.True, Read("EquipmentStatus"));
        Assert.That(session.Balance, Is.Zero);
        Assert.That(session.EquipmentCost, Is.Zero);
        Assert.That(session.TweezersPaymentDue, Is.EqualTo(WorkshopSession.TweezersPrice));
        Assert.That(session.NetReward, Is.EqualTo(140 - WorkshopSession.TweezersPrice));
        yield return Click("AccountsTab");
        Assert.That(Read("EquipmentDescription"), Does.Contain(session.NetReward.ToString()));
        yield return Click("InventoryTab");
        Assert.That(Read("Terminal title"), Is.EqualTo("Пинцет"));
        yield return Click("ViewDriveButton");
        Assert.That(ButtonNamed("BuyStationButton").interactable, Is.False);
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
        yield return Click("MailTab");
        Assert.That(Read("Account summary"), Does.Contain("Спасибо").And.Not.Contain("Кораблик"));
        Assert.That(session.MiraServiced, Is.False);
        Assert.That(GameObject.Find("OpenRequestButton"), Is.Null);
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
        yield return Click("EquipmentTab");
        yield return Click("BuyStationButton");
        Assert.That(session.SpareDriveOrdered, Is.True);
        string instruction = Read("EquipmentStatus");
        Assert.That(instruction, Does.Contain("карточку").And.Contain("в работу").And.Not.Contain("верстак"));

        yield return OpenTerminal();
        Assert.That(Read("EquipmentStatus"), Is.EqualTo(instruction));
        Assert.That(session.Window.CardAvailable, Is.True);
        Assert.That(session.Window.HasParcel, Is.False);
        yield return Click("CloseEquipmentButton");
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
        yield return Click("MailTab");
        Assert.That(Read("Account summary"), Does.Contain("Кораблик"));
        Assert.That(GameObject.Find("OpenRequestButton"), Is.Null, "A thank-you must not call the next visitor.");
        yield return Click("InventoryTab");
        yield return Click("ViewDriveButton");
        Assert.That(GameObject.Find("DeferredDriveButton"), Is.Null);
        yield return Click("BuyStationButton");
        Assert.That(session.SpareDriveOrdered, Is.True);
        Assert.That(session.Balance, Is.EqualTo(65));
        Assert.That(session.TryPrepareVisitor(out _), Is.False);
        Assert.That(session.Window.TrySend(out _), Is.False);
        yield return Click("CloseEquipmentButton");
        yield return new WaitUntil(() => session.ParcelAtWindow, System.TimeSpan.FromSeconds(12),
            () => Assert.Fail("The prepaid parcel did not arrive"));

        yield return OpenTerminal();
        Assert.That(session.Window.Phase, Is.EqualTo(ServiceWindowPhase.ParcelReady));
        Assert.That(ButtonNamed("CallVisitorButton").interactable, Is.False);
        Assert.That(session.TryPrepareVisitor(out _), Is.False);
        Assert.That(session.Window.TrySend(out _), Is.False);
        Assert.That(session.VisitorRobot, Is.Null);
        Assert.That(session.Balance, Is.EqualTo(65));
        yield return Click("CloseEquipmentButton");
        var box = GameObject.Find("SpareDriveParcel").GetComponent<Collider>();
        Assert.That(session.Window.TryOpenDriveParcel(box, out string reason), Is.True, reason);
        Assert.That(session.Window.TryOpenDriveParcel(box, out _), Is.False);
        yield return OpenTerminal();
        Assert.That(session.Balance, Is.EqualTo(65));
        Assert.That(session.PartsCost, Is.EqualTo(35));
        Assert.That(session.PaymentDue, Is.Zero);
        Assert.That(session.ParcelPending || session.ParcelAtWindow || session.SpareDriveOnBench, Is.False);
        Assert.That(GameObject.Find("SpareDriveParcel"), Is.Null);
        yield return Click("InventoryTab");
        Assert.That(Read("EquipmentDescription"), Does.Contain("1 шт.").And.Contain("02"));
        yield return Click("ViewDriveButton");
        Assert.That(ButtonNamed("BuyStationButton").interactable, Is.False);
        yield return Click("OrdersTab");
        yield return Click("CallVisitorButton");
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
