using System.Collections;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class PhysicalInputTests
{
    const string HoldMode = "BORis.Input.ToggleHold";
    int previousMode;
    readonly InputTestFixture fixture = new();
    Keyboard keyboard;
    Mouse mouse;
    PlayerController player;
    InteractionController interaction;
    Workbench bench;
    RobotRepair robot;
    RepairPart spare;
    GameObject wall;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        previousMode = PlayerPrefs.GetInt(HoldMode, -1);
        PlayerPrefs.SetInt(HoldMode, 0);
        fixture.Setup();
        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/RepairPrototype.unity");
        player = Object.FindAnyObjectByType<PlayerController>();
        interaction = player.GetComponent<InteractionController>();
        bench = Object.FindAnyObjectByType<Workbench>();
        robot = bench.Robot;
        spare = robot.GetComponentsInChildren<RepairPart>().Single(p => p.Kind == RepairPartKind.Drive && !p.IsInstalled);
        var controller = player.GetComponent<CharacterController>();
        controller.enabled = false;
        player.transform.position = bench.transform.TransformPoint(new Vector3(0f, 0f, -2.2f));
        controller.enabled = true;
        yield return null;
        yield return WorkshopTestInput.Interact();
        Assert.That(interaction.IsAtWorkbench, Is.True);
    }

    IEnumerator Press(Key key)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        yield return null; yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null; yield return null;

    }

    Vector2 Screen(Vector3 position) => player.View.WorldToScreenPoint(position);

    IEnumerator Pointer(Vector2 position, ushort buttons, Vector2 delta = default)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState { position = position, buttons = buttons, delta = delta });
        yield return null; yield return null;
    }

    IEnumerator Click(Vector2 position)
    {
        yield return Pointer(position, 0);
        yield return Pointer(position, 1);
        yield return Pointer(position, 0);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator ClickSelectsPartAndReleaseKeepsItForInspection()
    {
        yield return Click(Screen(spare.transform.position));
        Assert.That(interaction.HeldPart, Is.SameAs(spare));
        Assert.That(spare.IsDragging, Is.False);
        Assert.That(spare.Body.isKinematic, Is.True);
        yield return new WaitForSeconds(.7f);
        Vector3 position = spare.transform.position;
        yield return Pointer(Vector2.one * 10f, 0);
        yield return new WaitForSeconds(.2f);
        Assert.That(Vector3.Distance(position, spare.transform.position), Is.LessThan(.02f));
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator TwoClicksCanChooseTheBrushHandleWhileInspectingADrive()
    {
        PlayerPrefs.SetInt(HoldMode, 1);
        var start = spare.transform.position;
        yield return Click(Screen(start));
        yield return new WaitForSeconds(.6f);
        yield return Click(Screen(interaction.Brush.transform.Find("Handle").position));
        Assert.That(interaction.BrushSelected && interaction.IsInspecting, Is.True);
        Assert.That(interaction.HeldPart, Is.SameAs(spare));
        yield return Press(Key.Digit1);
        Assert.That(interaction.IsPlacingPart, Is.False);
        yield return Press(Key.Escape);
        Assert.That(Vector3.Distance(spare.transform.position, start), Is.LessThan(.002f));
        yield return Click(Screen(start));
        Assert.That(interaction.HeldPart, Is.SameAs(spare));
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator ClickRemovesUnlockedCoverAndPutsItOnTray()
    {
        foreach (var screw in robot.Cover.Screws) robot.Turn(screw, -10000f);
        yield return Click(Screen(robot.Cover.transform.position));
        yield return new WaitForSeconds(.6f);
        Assert.That(robot.Cover.IsInstalled, Is.False);
        Assert.That(interaction.HeldPart, Is.Null);
        Assert.That(Vector3.Distance(robot.Cover.transform.position, robot.Cover.TrayAnchor.position), Is.LessThan(.2f));
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator SelectedPartRotatesFullyWithoutMovingCamera()
    {
        yield return Click(Screen(spare.transform.position));
        yield return new WaitForSeconds(.7f);
        Quaternion rotation = spare.transform.rotation;
        Vector3 camera = player.View.transform.position;
        for (int i = 0; i < 20; i++) bench.UpdateView(new Vector2(18f / .35f, 0f), 0f);
        Assert.That(Quaternion.Angle(rotation, spare.transform.rotation), Is.LessThan(.05f));
        Assert.That(Vector3.Distance(camera, player.View.transform.position), Is.LessThan(.001f));
        yield return Press(Key.Escape);
        Assert.That(interaction.HeldPart, Is.Null);
        Assert.That(interaction.IsAtWorkbench, Is.True);
    }

    IEnumerator DragTo(RepairPart part, Vector2 target)
    {
        yield return new WaitForSeconds(.7f);
        Vector2 source = Screen(part.Body.worldCenterOfMass);
        yield return Pointer(source, 0);
        yield return Pointer(source, 1);
        yield return Pointer(source + Vector2.right * 36f, 1);
        yield return Pointer(target, 1);
        Assert.That(interaction.IsPlacingPart, Is.True);
    }

    IEnumerator EmptyDriveSocket()
    {
        foreach (var screw in robot.Cover.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(robot.Cover, false, out _), Is.True);
        robot.Cover.RecoverToTable();
        Assert.That(robot.ToggleConnection(robot.Connector, out _), Is.True);
        RepairPart original = robot.InstalledDrive;
        foreach (var screw in original.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(original, false, out _), Is.True);
        original.RecoverToTable();
        yield return new WaitForSeconds(.5f);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator DragLoadsDriveOnStandAndOnlyReleaseCommitsIt()
    {
        Vector3 position = spare.transform.position;
        yield return Click(Screen(position));
        Vector2 target = Screen(bench.DriveStand.Socket.position);
        yield return DragTo(spare, target);
        Assert.That(interaction.DropAnchor, Is.SameAs(bench.DriveStand.Socket));
        Assert.That(bench.DriveStand.Part, Is.Null);
        Assert.That(spare.IsInstalled, Is.False);
        yield return Pointer(target, 0);
        yield return PlayInput.WaitForPlacement(interaction);
        Assert.That(bench.DriveStand.Part, Is.SameAs(spare), interaction.Feedback);
        Assert.That(interaction.HeldPart, Is.Null);
        bench.DriveStand.Cancel();
        Assert.That(Vector3.Distance(position, spare.transform.position), Is.LessThan(.05f));
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator SelectedDriveCannotBypassBlockedInstallation()
    {
        yield return Click(Screen(spare.transform.position));
        Vector2 target = Screen(spare.InstallationAnchor.position);
        yield return DragTo(spare, target);
        Assert.That(interaction.DropAnchor, Is.Null);
        yield return Pointer(target, 0);
        Assert.That(spare.IsInstalled, Is.False);
        Assert.That(robot.Cover.IsInstalled, Is.True);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator RepairRegressionClickOverSocketOnlyPutsPartDown()
    {
        foreach (var screw in robot.Cover.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(robot.Cover, false, out _), Is.True);
        robot.Cover.RecoverToTable();
        Assert.That(robot.ToggleConnection(robot.Connector, out _), Is.True);
        RepairPart original = robot.InstalledDrive;
        foreach (var screw in original.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(original, false, out _), Is.True);
        original.RecoverToTable();
        yield return new WaitForSeconds(.5f);
        yield return Click(Screen(spare.transform.position));
        Assert.That(interaction.HeldPart, Is.SameAs(spare));
        yield return Click(Screen(spare.InstallationAnchor.position));
        Assert.That(spare.IsInstalled, Is.False, "A click is not an installation gesture, even over a valid socket.");
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator TwoClicksInstallDriveAndCoverWithoutHolding()
    {
        PlayerPrefs.SetInt(HoldMode, 1);
        yield return EmptyDriveSocket();
        IEnumerator Install(RepairPart part)
        {
            yield return PlayInput.Click(Screen(part.transform.position));
            Assert.That(interaction.HeldPart, Is.SameAs(part));
            Assert.That(mouse.leftButton.isPressed, Is.False);
            yield return new WaitForSeconds(.7f);
            var socket = part.InstallationAnchor;
            var target = Screen(socket.position);
            PlayInput.Move(mouse, target);
            yield return null;
            yield return null;
            Assert.That(interaction.DropAnchor, Is.SameAs(socket), interaction.Feedback);
            Assert.That(part.IsInstalled, Is.False);
            var zone = Object.FindObjectsByType<RepairHintView>(FindObjectsSortMode.None)
                .Single(z => z.name == "PlacementZonePreview" && z.Target == socket);
            Assert.That(zone.Tint.g, Is.GreaterThan(zone.Tint.r));
            yield return PlayInput.Click(target);
            yield return PlayInput.WaitForPlacement(interaction);
            Assert.That(interaction.HeldPart, Is.Null);
            Assert.That(interaction.DropAnchor, Is.Null);
            Assert.That(part.IsInstalled, Is.True, interaction.Feedback);
            Assert.That(Quaternion.Angle(part.transform.rotation, socket.rotation), Is.LessThan(.1f));
        }
        yield return Install(spare);
        foreach (var screw in spare.Screws)
        {
            if (screw.IsRemoved) Assert.That(robot.TryInsertScrew(screw, out string reason), Is.True, reason);
            robot.Turn(screw, 10000f);
        }
        Assert.That(robot.ToggleConnection(robot.Connector, out string error), Is.True, error);
        yield return Install(robot.Cover);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator TwoClicksRespectBlockedSocketAndEscapeBeforeOrAfterLoadingStand()
    {
        PlayerPrefs.SetInt(HoldMode, 1);
        var start = spare.transform.position;
        yield return PlayInput.Click(Screen(start));
        yield return new WaitForSeconds(.7f);
        PlayInput.Move(mouse, Screen(spare.InstallationAnchor.position));
        yield return null;
        yield return null;
        Assert.That(interaction.DropAnchor, Is.Null, "The cover still blocks installation.");
        var stand = bench.DriveStand;
        var target = Screen(stand.Socket.position);
        PlayInput.Move(mouse, target);
        yield return null;
        yield return null;
        Assert.That(interaction.DropAnchor, Is.SameAs(stand.Socket));
        Assert.That(stand.Part, Is.Null);
        yield return Press(Key.Escape);
        Assert.That(interaction.HeldPart, Is.Null);
        Assert.That(interaction.DropAnchor, Is.Null);
        Assert.That(Vector3.Distance(start, spare.transform.position), Is.LessThan(.05f));
        yield return PlayInput.Click(Screen(spare.transform.position));
        yield return new WaitForSeconds(.7f);
        yield return PlayInput.Click(target);
        yield return PlayInput.WaitForPlacement(interaction);
        Assert.That(stand.Part, Is.SameAs(spare));
        Assert.That(stand.IsTesting, Is.False, "Placing a drive must not start a test.");
        yield return Press(Key.Escape);
        Assert.That(stand.Part, Is.Null);
        Assert.That(Vector3.Distance(start, spare.transform.position), Is.LessThan(.05f));
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator DragInstallsReplacementOnlyAfterReleaseInsideSocket()
    {
        yield return EmptyDriveSocket();
        yield return Click(Screen(spare.transform.position));
        Vector2 target = Screen(spare.InstallationAnchor.position);
        yield return DragTo(spare, target);
        Assert.That(interaction.DropAnchor, Is.SameAs(spare.InstallationAnchor));
        Assert.That(spare.IsInstalled, Is.False, "Hovering inside the socket is a preview, not installation.");
        var zone = Object.FindObjectsByType<RepairHintView>(FindObjectsSortMode.None)
            .Single(z => z.name == "PlacementZonePreview" && z.Target == spare.InstallationAnchor);
        Assert.That(zone.Tint.g, Is.GreaterThan(zone.Tint.r));
        Assert.That(zone.raycastTarget, Is.False);
        yield return Pointer(target, 0);
        yield return PlayInput.WaitForPlacement(interaction);
        Assert.That(spare.IsInstalled, Is.True, interaction.Feedback);
        Assert.That(interaction.HeldPart, Is.Null);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator DragFromTableIntoZoneDoesNotRequireSeparateSelectionClick()
    {
        yield return EmptyDriveSocket();
        Vector2 source = Screen(spare.transform.position);
        Vector2 target = Screen(spare.InstallationAnchor.position);
        yield return Pointer(source, 0);
        yield return Pointer(source, 1);
        yield return Pointer(source + Vector2.right * 36f, 1);
        yield return Pointer(target, 1);
        Assert.That(interaction.IsPlacingPart, Is.True);
        Assert.That(spare.IsInstalled, Is.False);
        Assert.That(interaction.DropAnchor, Is.SameAs(spare.InstallationAnchor));
        yield return Pointer(target, 0);
        yield return PlayInput.WaitForPlacement(interaction);
        Assert.That(spare.IsInstalled, Is.True);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator LeavingSocketBeforeReleasePutsPartOnTableInsteadOfInstalling()
    {
        yield return DragBackOntoTable(-.23f, false);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator LeavingSocketOverTheEdgeOfTheRemovedCoverReturnsDriveToTray()
    {
        yield return DragBackOntoTable(0f, true);
    }

    IEnumerator DragBackOntoTable(float zOffset, bool overlapsCover)
    {
        yield return EmptyDriveSocket();
        Vector3 start = spare.transform.position;
        yield return Click(Screen(spare.transform.position));
        Vector2 socket = Screen(spare.InstallationAnchor.position);
        yield return DragTo(spare, socket);
        Assert.That(interaction.DropAnchor, Is.SameAs(spare.InstallationAnchor));
        var table = bench.transform.Find("TableTop").GetComponent<Collider>().bounds;
        Vector3 target = new(table.min.x + .35f, table.max.y + .015f, table.center.z + zOffset);
        yield return Pointer(Screen(target), 1);
        Assert.That(interaction.DropAnchor, Is.Null);
        yield return Pointer(Screen(target), 0);
        Assert.That(spare.IsInstalled, Is.False);
        Assert.That(spare.IsSupported, Is.True);
        Assert.That(interaction.HeldPart, Is.Null);
        if (overlapsCover)
        {
            Assert.That(interaction.Feedback, Does.Contain("Освободите место"));
            Assert.That(Vector3.Distance(spare.transform.position, start), Is.LessThan(.06f));
        }
        else
        {
            Assert.That(spare.transform.position.x, Is.EqualTo(target.x).Within(.04f));
            Assert.That(spare.transform.position.z, Is.EqualTo(target.z).Within(.04f));
        }
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator NearSocketOutsideItsActualColliderCannotInstall()
    {
        yield return EmptyDriveSocket();
        yield return Click(Screen(spare.transform.position));
        var box = spare.InstallationAnchor.GetComponent<BoxCollider>();
        Vector3 point = box.transform.TransformPoint(box.center + Vector3.right * (box.size.x * .5f + .06f));
        Vector2 target = Screen(point);
        yield return DragTo(spare, target);
        Assert.That(interaction.DropAnchor, Is.Not.SameAs(spare.InstallationAnchor));
        yield return Pointer(target, 0);
        Assert.That(spare.IsInstalled, Is.False);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator DragAcrossAnObstructedRimKeepsThePickedEdgeFree()
    {
        yield return EmptyDriveSocket();
        var socket = spare.InstallationAnchor;
        wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.SetPositionAndRotation(socket.position + socket.right * .16f + socket.forward * .025f, socket.rotation);
        wall.transform.localScale = Vector3.one * .025f;
        Physics.SyncTransforms();

        var view = player.View;
        Vector2 grab = Screen(spare.transform.position + spare.transform.right * .09f);
        Assert.That(Physics.Raycast(view.ScreenPointToRay(grab), out var hit, 10f,
            ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(hit.collider.GetComponentInParent<RepairPart>(), Is.SameAs(spare));
        var edge = spare.transform.InverseTransformPoint(hit.point);
        yield return PlayInput.Gesture(true, grab);
        foreach (int offset in new[] { -120, 0, 12, 0, -120 })
        {
            var pointer = Screen(socket.position) + Vector2.right * offset;
            PlayInput.Move(mouse, pointer);
            yield return new WaitForSeconds(.55f);
            Assert.That(interaction.HeldPart, Is.SameAs(spare));
            Assert.That(interaction.DropAnchor, Is.Null);
            Assert.That(Vector2.Distance(Screen(spare.transform.TransformPoint(edge)), pointer),
                Is.LessThan(1f), $"Offset {offset} px");
        }
        yield return Press(Key.Escape);
        yield return PlayInput.Gesture(false);
        Assert.That(spare.IsInstalled, Is.False);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator FreeSocketCentreDoesNotLetTheDrivePassThroughItsBlockedRim()
    {
        yield return EmptyDriveSocket();
        Transform socket = spare.InstallationAnchor;
        Vector2 target = Screen(socket.position);
        yield return Click(Screen(spare.transform.position));
        yield return DragTo(spare, target);
        Assert.That(interaction.DropAnchor, Is.SameAs(socket));
        yield return new WaitForSeconds(.7f);
        Vector3 hover = spare.transform.position;
        float gap = Vector3.Dot(hover - socket.position, -socket.forward);
        Assert.That(gap, Is.InRange(.055f, .13f));
        Assert.That(Quaternion.Angle(spare.transform.rotation, socket.rotation), Is.LessThan(.15f));

        wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.SetPositionAndRotation(socket.position + socket.right * .16f + socket.forward * .025f, socket.rotation);
        wall.transform.localScale = Vector3.one * .025f;
        Physics.SyncTransforms();
        Collider block = wall.GetComponent<Collider>();
        Assert.That(block.Raycast(player.View.ScreenPointToRay(target), out _, 10f), Is.False);
        yield return Pointer(target, 1);
        Assert.That(interaction.DropAnchor, Is.Null);
        Assert.That(Vector3.Distance(spare.transform.position, hover), Is.LessThan(.002f));
        yield return Pointer(target, 0);
        Assert.That(spare.IsInstalled, Is.False);
        Assert.That(interaction.HeldPart, Is.Null);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator MovingSupportDoesNotPinAnAlreadyHeldDrive() => MoveAwayFromStand(false);

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator DriveCanLeaveTheStandSidewaysUnderAnOverhang() => MoveAwayFromStand(true);

    // At 100 Hz the tilted edge can graze the underside of the overhang.
    // At 200 Hz the drive can start against both the rim and the cover.
    static readonly int[] ContactRates = { 100, 200 };

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator DriveCanLeaveTheStandAtGrazingAngles([ValueSource(nameof(ContactRates))] int rate)
    {
        int previous = Time.captureFramerate;
        try
        {
            Time.captureFramerate = rate;
            yield return MoveAwayFromStand(true);
        }
        finally
        {
            Time.captureFramerate = previous;
        }
    }

    IEnumerator MoveAwayFromStand(bool overhang)
    {
        yield return Click(Screen(spare.transform.position));
        yield return new WaitForSeconds(.7f);
        var stand = bench.DriveStand;
        yield return DragTo(spare, Screen(stand.Socket.position));
        yield return new WaitForSeconds(.7f);
        Assert.That(interaction.DropAnchor, Is.SameAs(stand.Socket));
        Assert.That(Vector3.Distance(spare.transform.position, stand.Socket.position - stand.Socket.forward * .085f),
            Is.LessThan(.005f), "The drive should have reached the hover pose before inserting the obstacle.");
        var edge = spare.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger
            && c.attachedRigidbody == spare.Body && !c.GetComponentInParent<ScrewFastener>())
            .OrderBy(c => c.bounds.min.x).First().bounds;
        // A neighbour either settles 12 mm into the left edge or leaves
        // enough space to move sideways but not to withdraw vertically.
        wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.localScale = overhang ? new Vector3(.21f, .04f, .35f) : new Vector3(.06f, .08f, .08f);
        wall.transform.position = overhang ? new Vector3(edge.min.x + .06f, edge.max.y + .075f, edge.center.z)
            : new Vector3(edge.min.x - .018f, edge.center.y, edge.center.z);
        Physics.SyncTransforms();
        var position = spare.transform.position;
        yield return Pointer(player.View.ViewportToScreenPoint(new Vector3(.72f, .5f, 0)), 1);
        yield return new WaitForSeconds(.65f);
        Assert.That(interaction.HeldPart, Is.SameAs(spare));
        Assert.That(spare.transform.position.x, Is.GreaterThan(position.x + .3f));
        Object.Destroy(wall);
        yield return null;
        yield return Pointer(Screen(stand.Socket.position), 1);
        yield return Pointer(Screen(stand.Socket.position), 0);
        yield return PlayInput.WaitForPlacement(interaction);
        Assert.That(stand.Part, Is.SameAs(spare), interaction.Feedback);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator FastPointerLiftsDriveOverObstacleBeforeSettlingOnStand()
    {
        yield return Click(Screen(spare.transform.position));
        yield return new WaitForSeconds(.7f);
        var socket = bench.DriveStand.Socket;
        Vector2 target = Screen(socket.position);
        Vector2 start = Screen(spare.Body.worldCenterOfMass);
        yield return Pointer(start, 1);
        var startPose = spare.transform.position;
        wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position = Vector3.Lerp(startPose, socket.position + Vector3.up * .28f, .5f);
        wall.transform.localScale = new Vector3(.06f, .15f, .22f);
        Collider block = wall.GetComponent<Collider>();
        Physics.SyncTransforms();
        var shapes = spare.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger && c.enabled
            && c.attachedRigidbody == spare.Body && !c.GetComponentInParent<ScrewFastener>()).ToArray();
        Assert.That(shapes, Is.Not.Empty);
        bool lifted = false;
        PlayInput.Move(mouse, target);
        float deadline = Time.time + 1f;
        while (Time.time < deadline)
        {
            yield return null;
            foreach (Collider shape in shapes)
                Assert.That(Physics.ComputePenetration(shape, shape.transform.position, shape.transform.rotation,
                    block, block.transform.position, block.transform.rotation, out _, out var depth) && depth > .001f,
                    Is.False, shape.name);
            if (Mathf.Abs(spare.transform.position.x - block.bounds.center.x) < .12f)
                lifted |= spare.transform.position.y > block.bounds.max.y;
        }
        Assert.That(lifted, Is.True);
        Assert.That(interaction.DropAnchor, Is.SameAs(socket));
        Assert.That(bench.DriveStand.Part, Is.Null);
        Assert.That(Vector3.Distance(spare.transform.position, socket.position), Is.InRange(.055f, .13f));
        yield return Pointer(target, 0);
        yield return PlayInput.WaitForPlacement(interaction);
        Assert.That(bench.DriveStand.Part, Is.SameAs(spare), interaction.Feedback);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator EscapeDuringPlacementReturnsPartAndClearsZoneMarkers()
    {
        Vector3 position = spare.transform.position;
        yield return Click(Screen(position));
        yield return DragTo(spare, Screen(bench.DriveStand.Socket.position));
        yield return Press(Key.Escape);
        Assert.That(interaction.IsPlacingPart, Is.False);
        Assert.That(interaction.HeldPart, Is.Null);
        Assert.That(Vector3.Distance(position, spare.transform.position), Is.LessThan(.05f));
        Assert.That(Object.FindObjectsByType<RepairHintView>(FindObjectsSortMode.None).Any(z => z.name == "PlacementZonePreview"), Is.False);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator TableClickPlacesSelectedPartWithoutDroppingOrHoldingMouse()
    {
        yield return Click(Screen(spare.transform.position));
        var table = bench.transform.Find("TableTop").GetComponent<Collider>().bounds;
        Vector3 target = new(table.min.x + .35f, table.max.y + .015f, table.center.z);
        yield return Click(Screen(target));
        Assert.That(interaction.HeldPart, Is.Null);
        Assert.That(spare.IsSupported, Is.True);
        Assert.That(spare.transform.position.x, Is.EqualTo(target.x).Within(.04f));
        Assert.That(spare.transform.position.z, Is.EqualTo(target.z).Within(.04f));
        yield return Press(Key.G);
        yield return new WaitForSeconds(.5f);
        Assert.That(Vector3.Distance(spare.transform.position, spare.TrayAnchor.position), Is.LessThan(.22f));
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator TableClickRejectsAnObstacleUnderTheSideOfTheDrive()
    {
        Vector3 start = spare.transform.position;
        yield return Click(Screen(start));
        var table = bench.transform.Find("TableTop").GetComponent<Collider>().bounds;
        Vector3 target = new(table.min.x + .35f, table.max.y + .015f, table.center.z);
        wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.localScale = new Vector3(.04f, .16f, .04f);
        wall.transform.position = target + Vector3.right * .09f + Vector3.up * .07f;
        Physics.SyncTransforms();
        Assert.That(wall.GetComponent<Collider>().Raycast(player.View.ScreenPointToRay(Screen(target)), out _, 10), Is.False);
        yield return Click(Screen(target));
        Assert.That(interaction.HeldPart, Is.Null);
        Assert.That(interaction.Feedback, Does.Contain("Освободите место"));
        Assert.That(Vector3.Distance(spare.transform.position, start), Is.LessThan(.06f));
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator ActionFeedbackConfirmsWithoutBlockingMouseAndThenDisappears()
    {
        yield return Pointer(new Vector2(8f, 8f), 0);
        float deadline = Time.realtimeSinceStartup + 3f;
        while (interaction.IsViewMoving && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(interaction.IsViewMoving, Is.False);
        var feedback = player.GetComponent<RepairFeedback>();
        Assert.That(feedback, Is.Not.Null);
        var ring = Object.FindAnyObjectByType<InteractionRing>();
        var group = ring.GetComponent<CanvasGroup>();
        deadline = Time.realtimeSinceStartup + 2f;
        while (group.alpha < .9f && Time.realtimeSinceStartup < deadline)
        {
            feedback.Pulse(robot.Cover.transform, true);
            yield return null;
        }
        Assert.That(group.blocksRaycasts || ring.raycastTarget, Is.False);
        Assert.That(group.alpha, Is.GreaterThan(.9f));
        Assert.That(ring.Progress, Is.EqualTo(1f));
        Assert.That(ring.GetComponent<CanvasRenderer>(), Is.Not.Null);
        Assert.That(ring.enabled, Is.False, "Completion uses a check mark without the progress circle.");
        yield return new WaitForSeconds(.7f);
        Assert.That(group.alpha, Is.Zero);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator RecoveryEndsBrushAndRestoresCameraInspection()
    {
        yield return Press(Key.Digit1);
        DirtPatch patch = robot.GetComponentsInChildren<DirtPatch>().Single(p => p.name == "OuterDirt");
        Vector2 point = Screen(patch.transform.TransformPoint(new Vector3(-.3f, 0f, 0f)));
        yield return Pointer(point, 1);
        Assert.That(interaction.Brush.IsActive, Is.True);
        yield return Press(Key.G);
        Assert.That(interaction.Brush.IsActive, Is.False);
        Assert.That(interaction.IsInspecting, Is.True, "Recovering parts must not leave the camera outside inspection mode.");
        Assert.That(bench.IsFocused, Is.True);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator RightMouseStopsBrushStrokeAndRotatesObjectWithoutMovingCamera()
    {
        yield return new WaitForSeconds(.7f);
        yield return Press(Key.Digit1);
        DirtPatch patch = robot.GetComponentsInChildren<DirtPatch>().Single(p => p.name == "OuterDirt");
        Vector2 point = Screen(patch.transform.TransformPoint(new Vector3(-.3f, 0f, 0f)));
        yield return Pointer(point, 1);
        Assert.That(interaction.Brush.IsActive, Is.True);
        Assert.That(interaction.BrushSelected, Is.True);

        Vector3 cameraPosition = player.View.transform.position;
        Quaternion cameraRotation = player.View.transform.rotation;
        Quaternion objectRotation = robot.InspectionPivot.rotation;
        Vector2 delta = new(55f, 22f);
        yield return Pointer(point + delta, 2, delta);
        yield return Pointer(point + delta, 0);

        Assert.That(interaction.Brush.IsActive, Is.False, "RMB must end the current cleaning stroke before rotation.");
        Assert.That(interaction.BrushSelected, Is.True, "The brush remains selected after inspecting another side.");
        Assert.That(Quaternion.Angle(objectRotation, robot.InspectionPivot.rotation), Is.GreaterThan(5f));
        Assert.That(Vector3.Distance(cameraPosition, player.View.transform.position), Is.LessThan(.001f));
        Assert.That(Quaternion.Angle(cameraRotation, player.View.transform.rotation), Is.LessThan(.1f));
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (previousMode == -1) PlayerPrefs.DeleteKey(HoldMode);
        else PlayerPrefs.SetInt(HoldMode, previousMode);
        if (interaction != null) interaction.ExitWorkbench();
        if (wall != null) Object.Destroy(wall);
        yield return null;
        fixture.TearDown();
    }
}
