using System.Collections;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class WorkbenchInspectionTests
{
    readonly InputTestFixture fixture = new();
    System.Action restoreHoldMode;
    Keyboard keyboard;
    Mouse mouse;
    PlayerController player;
    InteractionController interaction;
    Workbench workbench;
    RobotRepair robot;
    Vector3 robotRestPosition;
    Vector2 Center => new(Screen.width * .5f, Screen.height * .5f);

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        restoreHoldMode = PlayInput.UseHoldMode();
        fixture.Setup();
        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/WorkshopPrototype.unity");
        player = Object.FindFirstObjectByType<PlayerController>();
        interaction = player.GetComponent<InteractionController>();
        workbench = Object.FindFirstObjectByType<Workbench>();
        var session = Object.FindFirstObjectByType<WorkshopSession>();
        yield return null;
        Assert.That(session.TryAcceptOrder(out _), Is.True);
        Object.FindFirstObjectByType<Workbench>().PositionRobot(null);
        robot = workbench.Robot;
        robotRestPosition = robot.InspectionPivot.position;
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        Vector3 standing = workbench.transform.TransformPoint(new Vector3(0f, 0f, -2.2f));
        Vector3 target = robot.InspectionPivot.GetComponentInChildren<Collider>().bounds.center;
        Vector3 direction = target - standing;
        direction.y = 0f;
        player.transform.SetPositionAndRotation(standing, Quaternion.LookRotation(direction));
        player.View.transform.rotation = Quaternion.LookRotation(target - player.View.transform.position);
        float pitch = player.View.transform.localEulerAngles.x;
        typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .SetValue(player, pitch > 180f ? pitch - 360f : pitch);
        body.enabled = true;
        Physics.SyncTransforms();
        yield return null;
        yield return PlayInput.Click();
        Assert.That(interaction.IsAtWorkbench, Is.True, $"Ray at {target}. Workbench pointed: {interaction.PointedWorkbench != null}. {interaction.Feedback}");
    }

    IEnumerator Press(Key key)
    {
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
        yield return null; yield return null;
        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        yield return null; yield return null;
        if (key == Key.Escape) yield return new WaitForSeconds(.5f);
    }

    IEnumerator Pointer(Vector2 position, ushort buttons = 0, Vector2 delta = default, float wheel = 0)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState { position = position, buttons = buttons,
            delta = delta, scroll = new Vector2(0, wheel) });
        yield return null; yield return null;
    }

    Vector2 ScreenUV(DirtPatch patch, Vector2 uv) => player.View.WorldToScreenPoint(
        patch.transform.TransformPoint(new Vector3(uv.x - .5f, uv.y - .5f, 0f)));

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator EntryUsesSceneAnchorAndNeverReparentsCamera()
    {
        Assert.That(workbench.IsFocused, Is.True);
        Assert.That(interaction.IsInspecting, Is.True);
        Assert.That(player.View.transform.parent, Is.SameAs(player.transform));
        Vector3 start = player.View.transform.position;
        yield return new WaitForSeconds(1.5f);
        Assert.That(Vector3.Distance(start, player.View.transform.position), Is.GreaterThan(.01f));
        Transform anchor = workbench.transform.Find("CameraAnchor");
        Assert.That(Vector3.Distance(player.View.transform.position, anchor.position), Is.LessThan(.002f));
        Assert.That(Quaternion.Angle(player.View.transform.rotation, anchor.rotation), Is.LessThan(.1f));
        yield return Press(Key.F);
        Assert.That(interaction.IsInspecting, Is.True, "There is no second camera mode.");
        yield return Press(Key.Escape);
        Assert.That(interaction.IsAtWorkbench, Is.False);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator RepairRegressionRobotUsesBodyPivotAndScreenAxes()
    {
        yield return new WaitForSeconds(1.5f);
        Transform body = robot.InspectionPivot;
        Vector3 center = body.position;
        Quaternion rotation = body.rotation;
        workbench.UpdateView(new Vector2(180f, 0f), 0f);
        Vector3 displacement = body.position - center;
        Vector3 up = workbench.transform.up;
        Assert.That(Vector3.ProjectOnPlane(displacement, up).magnitude, Is.LessThan(.001f),
            "Turning the torso must not move its pivot across the mat.");
        Assert.That(Vector3.Dot(displacement, up), Is.GreaterThanOrEqualTo(-.001f));
        if (displacement.magnitude > .001f)
            Assert.That(BodyClearance(), Is.EqualTo(.025f).Within(.001f),
                "Only lift as far as required to clear the mat.");
        Quaternion expected = Quaternion.AngleAxis(-180f * .35f, player.View.transform.up) * rotation;
        Assert.That(Quaternion.Angle(expected, body.rotation), Is.LessThan(.05f), "Horizontal motion follows the screen's up axis.");
        workbench.AlignInspection();
        workbench.UpdateView(Vector2.zero, 0f);
        center = body.position;
        foreach (var screw in robot.Cover.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(robot.Cover, false, out _), Is.True);
        workbench.Focus(null);
        Assert.That(Vector3.Distance(center, body.position), Is.LessThan(.001f), "Removing the cover must not recalculate the pivot.");
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator RobotOrientationSurvivesInspectingAndReturningLoosePart()
    {
        yield return new WaitForSeconds(1.5f);
        workbench.UpdateView(new Vector2(160f, 90f), 0f);
        Quaternion rotation = robot.InspectionPivot.rotation;
        Vector3 position = robot.InspectionPivot.position;
        foreach (var screw in robot.Cover.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(robot.Cover, false, out _), Is.True);
        workbench.Focus(robot.Cover);
        yield return new WaitForSeconds(.5f);
        workbench.Focus(null);
        Assert.That(Quaternion.Angle(rotation, robot.InspectionPivot.rotation), Is.LessThan(.01f));
        Assert.That(Vector3.Distance(position, robot.InspectionPivot.position), Is.LessThan(.001f));
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator OrbitRotatesRobotFullyWhileCameraAndLoosePartsStayFixed()
    {
        yield return new WaitForSeconds(1.5f);
        Transform root = robot.InspectionPivot;
        Quaternion initial = root.rotation;
        Vector3 rootPosition = root.position;
        Vector3 cameraPosition = player.View.transform.position;
        Quaternion cameraRotation = player.View.transform.rotation;
        Vector3 trayPosition = robot.Cover.TrayAnchor.position;
        var spare = robot.GetComponentsInChildren<RepairPart>(true).Single(p => p.Kind == RepairPartKind.Drive && !p.IsInstalled);
        spare.SetSupported(true);
        Vector3 sparePosition = spare.transform.position;
        workbench.UpdateView(new Vector2(200f, 100f), 0f);
        yield return new WaitForSeconds(1f);
        Assert.That(Vector3.Distance(cameraPosition, player.View.transform.position), Is.LessThan(.001f));
        Assert.That(Quaternion.Angle(cameraRotation, player.View.transform.rotation), Is.LessThan(.1f));
        Vector3 positionCorrection = root.position - rootPosition;
        Assert.That(Vector3.Cross(positionCorrection, workbench.transform.up).magnitude, Is.LessThan(.001f),
            "Clearance correction may only lift the robot away from the workbench.");
        Assert.That(Vector3.Dot(positionCorrection, workbench.transform.up), Is.GreaterThanOrEqualTo(0f));
        Assert.That(Quaternion.Angle(initial, root.rotation), Is.GreaterThan(10f));
        Assert.That(Vector3.Distance(trayPosition, robot.Cover.TrayAnchor.position), Is.LessThan(.001f));
        Assert.That(Vector3.Distance(sparePosition, spare.transform.position), Is.LessThan(.001f));
        yield return Press(Key.R);
        yield return new WaitForSeconds(1.5f);
        Assert.That(Vector3.Distance(cameraPosition, player.View.transform.position), Is.LessThan(.01f));
        Assert.That(Quaternion.Angle(cameraRotation, player.View.transform.rotation), Is.LessThan(.1f));
        Assert.That(Quaternion.Angle(initial, root.rotation), Is.LessThan(.01f));
        Quaternion before = root.rotation;
        workbench.UpdateView(new Vector2(150f, 0f), 0f);
        Assert.That(Quaternion.Angle(Quaternion.AngleAxis(-150f * .35f, player.View.transform.up) * before, root.rotation), Is.LessThan(.01f));
        for (int axis = 0; axis < 2; axis++)
        {
            workbench.AlignInspection();
            for (int step = 0; step < 20; step++)
            {
                workbench.UpdateView(axis == 0 ? new Vector2(18f / .35f, 0f) : new Vector2(0f, 18f / .35f), 0f);
                yield return null;
            }
            Assert.That(Quaternion.Angle(initial, root.rotation), Is.LessThan(.05f));
            Assert.That(Vector3.Distance(rootPosition, root.position), Is.LessThan(.001f));
            Assert.That(Vector3.Distance(cameraPosition, player.View.transform.position), Is.LessThan(.001f));
        }
        spare.SetSupported(false);
        interaction.ResetRepair();
        Assert.That(workbench.IsFocused, Is.True);
        Assert.That(workbench.Robot, Is.Not.SameAs(robot));
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator ZoomMovesRobotWhileCameraAndTraysStayFixed()
    {
        yield return new WaitForSeconds(1.5f);
        Vector3 cameraPosition = player.View.transform.position;
        Quaternion cameraRotation = player.View.transform.rotation;
        Vector3 original = robot.InspectionPivot.position;
        Vector3 tray = robot.Cover.TrayAnchor.position;
        yield return Pointer(Center, wheel: 120f);
        yield return Pointer(Center);
        yield return new WaitForSeconds(.5f);
        Assert.That(Vector3.Distance(player.View.transform.position, cameraPosition), Is.LessThan(.001f));
        Assert.That(Vector3.Dot(robot.InspectionPivot.position - original, player.View.transform.forward), Is.LessThan(-.01f));
        Assert.That(Quaternion.Angle(cameraRotation, player.View.transform.rotation), Is.LessThan(.1f));
        Assert.That(Vector3.Distance(tray, robot.Cover.TrayAnchor.position), Is.LessThan(.001f));
        Assert.That(Vector3.Distance(robot.InstalledDrive.transform.position, robot.InstalledDrive.InstallationAnchor.position), Is.LessThan(.001f));
        yield return Press(Key.R);
        yield return new WaitForSeconds(1f);
        Assert.That(Vector3.Distance(original, robot.InspectionPivot.position), Is.LessThan(.001f));
        Assert.That(Vector3.Distance(cameraPosition, player.View.transform.position), Is.LessThan(.01f));
        yield return Pointer(Center, wheel: -120f);
        yield return Pointer(Center);
        yield return new WaitForSeconds(.5f);
        Assert.That(Vector3.Dot(robot.InspectionPivot.position - original, player.View.transform.forward), Is.GreaterThan(.01f));
        for (int step = 0; step < 20; step++) workbench.UpdateView(Vector2.zero, -1f);
        yield return new WaitForSeconds(1f);
        Assert.That(3f + workbench.CameraOffset,
            Is.GreaterThanOrEqualTo(Vector3.Distance(player.View.transform.position, robot.InspectionPivot.position)),
            "Zooming out must not put the robot beyond tool reach.");
        yield return Press(Key.Escape);
        Assert.That(Vector3.Distance(robotRestPosition, robot.InspectionPivot.position), Is.LessThan(.001f));
    }

    float BodyClearance()
    {
        Collider surface = GameObject.Find("ServiceMat").GetComponent<Collider>();
        Vector3 up = workbench.transform.up.normalized;
        float Extent(Bounds b) => Mathf.Abs(up.x) * b.extents.x + Mathf.Abs(up.y) * b.extents.y + Mathf.Abs(up.z) * b.extents.z;
        float top = Vector3.Dot(surface.bounds.center, up) + Extent(surface.bounds);
        // Measure the moving body, independently of the fixed platform and screw tray.
        var moving = robot.InspectionPivot.GetComponentsInChildren<Renderer>()
            .Concat(robot.GetComponentsInChildren<RepairPart>().Where(p => p.IsInstalled)
                .SelectMany(p => p.GetComponentsInChildren<Renderer>()));
        return moving.Where(r => r.enabled && !r.forceRenderingOff)
            .Min(r => Vector3.Dot(r.bounds.center, up) - Extent(r.bounds)) - top;
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator RotationAndZoomNeverPushRobotThroughWorkbench()
    {
        yield return new WaitForSeconds(1.5f);
        Vector2[] turns = { new(0f, 240f), new(240f, 0f), new(170f, -210f), new(-240f, 120f) };
        foreach (Vector2 turn in turns)
        {
            workbench.UpdateView(turn, -1f);
            Physics.SyncTransforms();
            Assert.That(BodyClearance(), Is.GreaterThanOrEqualTo(.024f),
                $"Robot crossed the workbench after rotation {turn}.");
        }
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator LoosePartInspectionCentersPartAndRestoresItsTablePose()
    {
        foreach (ScrewFastener screw in robot.Cover.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(robot.Cover, false, out _), Is.True);
        RepairPart cover = robot.Cover;
        Vector3 position = cover.transform.position;
        Quaternion rotation = cover.transform.rotation;
        workbench.Focus(cover);
        Assert.That(cover.Body.isKinematic, Is.True);
        yield return new WaitForSeconds(1f);
        var bounds = cover.GetComponentInChildren<Renderer>().bounds;
        Vector3 screen = player.View.WorldToViewportPoint(bounds.center);
        Assert.That(screen.x, Is.EqualTo(.5f).Within(.03f));
        Assert.That(screen.y, Is.EqualTo(.5f).Within(.03f));
        workbench.UpdateView(new Vector2(180f, 80f), 0f);
        yield return new WaitForSeconds(.7f);
        Assert.That(Quaternion.Angle(rotation, cover.transform.rotation), Is.GreaterThan(20f));
        workbench.ReturnToOverview(true);
        Assert.That(Vector3.Distance(position, cover.transform.position), Is.LessThan(.001f));
        Assert.That(cover.Body.isKinematic, Is.False);
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator DisablingCameraAnchorDoesNotDisablePlayerOrReparentCamera()
    {
        workbench.transform.Find("CameraAnchor").gameObject.SetActive(false);
        yield return null;
        Assert.That(player.gameObject.activeInHierarchy, Is.True);
        Assert.That(player.View.transform.parent, Is.SameAs(player.transform));
        interaction.ExitWorkbench();
        yield return new WaitForSeconds(.6f);
        Assert.That(player.IsReturning, Is.False);
        LogAssert.NoUnexpectedReceived();
    }

    [UnityTest, Category("WorkbenchRepair")]
    public IEnumerator DisablingPlayerOrTableNeverReparentsCamera()
    {
        Transform camera = player.View.transform;
        workbench.gameObject.SetActive(false);
        yield return null;
        Assert.That(camera.parent, Is.SameAs(player.transform));
        Assert.That(interaction.IsAtWorkbench, Is.False);
        workbench.gameObject.SetActive(true);
        Assert.That(workbench.Enter(player.View), Is.True);
        player.gameObject.SetActive(false);
        var temporaryListener = new GameObject("Test audio listener", typeof(AudioListener));
        yield return null;
        workbench.Exit();
        Assert.That(camera.parent, Is.SameAs(player.transform));
        temporaryListener.SetActive(false);
        Object.Destroy(temporaryListener);
        player.gameObject.SetActive(true);
        LogAssert.NoUnexpectedReceived();
    }
    [UnityTearDown]
    public IEnumerator TearDown()
    {
        restoreHoldMode?.Invoke();
        var scene = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(SceneManager.CreateScene("InspectionCleanup"));
        yield return SceneManager.UnloadSceneAsync(scene);
        yield return null;
        fixture.TearDown();
    }
}
