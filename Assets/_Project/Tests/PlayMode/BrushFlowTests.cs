using System.Collections;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class BrushFlowTests
{
    readonly InputTestFixture fixture = new();
    System.Action restoreMode;
    Keyboard keyboard;
    Mouse mouse;
    PlayerController player;
    InteractionController interaction;
    RobotRepair robot;
    BrushTool brush;
    DirtPatch patch;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        restoreMode = PlayInput.UseHoldMode();
        fixture.Setup();
        keyboard = InputSystem.AddDevice<Keyboard>();
        mouse = InputSystem.AddDevice<Mouse>();
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/RepairPrototype.unity");
        player = Object.FindFirstObjectByType<PlayerController>();
        interaction = player.GetComponent<InteractionController>();
        robot = Object.FindFirstObjectByType<RobotRepair>();
        brush = Object.FindFirstObjectByType<BrushTool>();
        patch = robot.GetComponentsInChildren<DirtPatch>().Single(p => p.name == "OuterDirt");
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = Object.FindAnyObjectByType<Workbench>().transform.TransformPoint(new Vector3(0f, 0f, -2.2f));
        body.enabled = true;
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
        if (key == Key.Escape) yield return new WaitForSeconds(.5f);

    }

    Vector2 ScreenUV(DirtPatch target, Vector2 uv) => player.View.WorldToScreenPoint(
        target.transform.TransformPoint(new Vector3(uv.x - .5f, uv.y - .5f, 0f)));

    string ContactDetails(DirtPatch target, Vector2 pointer)
    {
        Ray ray = player.View.ScreenPointToRay(pointer);
        Physics.Raycast(ray, out var hit, 10f, ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore);
        return $"hit={hit.collider?.name}, matches={target.MatchesSurfaceHit(hit)}, planeHit={target.GetComponent<Collider>().Raycast(ray, out _, 10f)}, active={brush.IsActive}";
    }

    IEnumerator Pointer(Vector2 position, bool down)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState { position = position, buttons = down ? (ushort)1 : (ushort)0 });
        yield return null; yield return null;
    }

    [UnityTest]
    public IEnumerator WorkbenchPointerFollowsMouseUsesHandAndHidesForTools()
    {
        var pointer = player.GetComponentInChildren<WorkbenchPointer>();
        Assert.That(pointer, Is.Not.Null);
        yield return Pointer(new Vector2(24f, 24f), false);
        Assert.That(pointer.Mode, Is.EqualTo(WorkbenchPointerMode.Dot));
        Assert.That(Cursor.visible, Is.False);
        Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.Confined));
        var canvas = pointer.GetComponentInParent<Canvas>().GetComponent<RectTransform>();
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, new Vector2(24f, 24f), null, out var local);
        Assert.That(Vector2.Distance(pointer.rectTransform.anchoredPosition, local), Is.LessThan(.1f));
        var screw = robot.Cover.Screws[0];
        yield return Pointer(player.View.WorldToScreenPoint(screw.transform.position), false);
        Assert.That(pointer.Mode, Is.EqualTo(WorkbenchPointerMode.Hand));
        yield return Pointer(player.View.WorldToScreenPoint(screw.transform.position), true);
        Assert.That(interaction.Screwdriver.IsTurning, Is.True);
        Assert.That(pointer.Mode, Is.EqualTo(WorkbenchPointerMode.Hidden));
        yield return Pointer(player.View.WorldToScreenPoint(screw.transform.position), false);
        yield return Press(Key.Digit1);
        Assert.That(pointer.Mode, Is.EqualTo(WorkbenchPointerMode.Hidden));
        yield return Press(Key.Digit1);
        Assert.That(pointer.Mode, Is.Not.EqualTo(WorkbenchPointerMode.Hidden));
        Assert.That(pointer.raycastTarget, Is.False);
    }

    [UnityTest]
    public IEnumerator JournalSuspendsToolsAndClosesWhenBenchInputIsDisabled()
    {
        var pointer = player.GetComponentInChildren<WorkbenchPointer>();
        var hud = player.GetComponent<RepairHUD>();
        var journal = player.GetComponentInChildren<RepairChecklistView>(true);
        Vector2 point = player.View.WorldToScreenPoint(robot.Cover.Screws[0].transform.position);
        yield return Pointer(point, false);
        Assert.That(pointer.Mode, Is.EqualTo(WorkbenchPointerMode.Hand));
        yield return Pointer(point, true);
        Assert.That(interaction.Screwdriver.IsTurning, Is.True);
        Assert.That(pointer.Mode, Is.EqualTo(WorkbenchPointerMode.Hidden));
        yield return Press(Key.Tab);
        Assert.That(hud.IsJournalOpen, Is.False);
        yield return Pointer(point, false);
        if (interaction.Screwdriver.IsTurning) yield return Press(Key.Escape);
        yield return Press(Key.Digit1);
        Assert.That(pointer.Mode, Is.EqualTo(WorkbenchPointerMode.Hidden));
        yield return Press(Key.Tab);
        Assert.That(journal.IsOpen, Is.True);
        Assert.That(pointer.Mode, Is.EqualTo(WorkbenchPointerMode.Dot));
        yield return Press(Key.Escape);
        Assert.That(interaction.IsAtWorkbench && interaction.BrushSelected, Is.True);
        Assert.That(pointer.Mode, Is.EqualTo(WorkbenchPointerMode.Hidden));
        yield return Press(Key.Tab);
        Assert.That(journal.IsOpen, Is.True);
        interaction.enabled = false;
        Assert.That(journal.IsOpen || hud.IsJournalOpen || interaction.IsAtWorkbench, Is.False);
    }

    [UnityTest]
    public IEnumerator ASettlingViewCannotSweepUnderAStationaryPointer()
    {
        yield return Press(Key.Digit1);
        var pointer = ScreenUV(patch,new Vector2(.4f,.5f));
        brush.Begin(robot,player.View,pointer);
        Assert.That(brush.Target,Is.SameAs(patch));
        var eye = player.View.transform;
        var position = eye.position;
        float before = patch.Cleanliness;
        try
        {
            // The eye can settle by a few millimetres without a mouse event.
            // Keep following the surface and start the next pass right here.
            eye.position += eye.right*.008f;
            brush.Drag(pointer);
            Assert.That(brush.HasContact,Is.True);
            Assert.That(patch.Cleanliness,Is.EqualTo(before),"A shift of the eye counted as a stroke");
            brush.Drag(ScreenUV(patch,new Vector2(.6f,.5f)));
            Assert.That(patch.Cleanliness,Is.GreaterThan(before));
        }
        finally
        {
            eye.position = position;
            brush.End();
        }
    }

    [UnityTest]
    public IEnumerator RealMouseSelectsBrushAndLocallyCleans_StationaryHoldDoesNothing()
    {
        Assert.That(robot.GetComponentsInChildren<DirtPatch>().Length, Is.EqualTo(3));
        yield return Press(Key.Digit1);
        Assert.That(interaction.BrushSelected, Is.True);
        yield return Pointer(ScreenUV(patch, new Vector2(.2f, .5f)), true);
        Assert.That(brush.Target, Is.SameAs(patch));
        float initial = patch.Cleanliness;
        int width = patch.Mask.width;
        int mid = patch.Mask.height / 2;
        var outside = patch.Mask.GetPixel(width / 8, mid / 4);
        var centre = patch.Mask.GetPixels(width / 4, mid, width / 2, 1);
        yield return new WaitForSeconds(.15f);
        Assert.That(patch.Cleanliness, Is.EqualTo(initial));
        for (int i = 1; i <= 12; i++)
            yield return Pointer(ScreenUV(patch, new Vector2(.2f + i * .05f, .5f)), true);
        Assert.That(patch.Cleanliness, Is.GreaterThan(.1f).And.LessThan(.9f));
        // The mask is 256px now. Texel (32, 32) is outside the swipe and
        // may be dirty or clean depending on this robot's random pattern.
        Assert.That(centre.Any(pixel => pixel.a > 0), Is.True);
        Assert.That(patch.Mask.GetPixels(width / 4, mid, width / 2, 1).All(pixel => pixel.a == 0), Is.True);
        Assert.That(patch.Mask.GetPixel(width / 8, mid / 4), Is.EqualTo(outside));
        Assert.That(patch.Mask.GetPixels().Any(color => color.a > 0f), Is.True,
            "Dirt outside the wider brush stroke must remain visible.");
        float cleaned = patch.Cleanliness;
        yield return new WaitForSeconds(.15f);
        Assert.That(patch.Cleanliness, Is.EqualTo(cleaned));
        var scrub = brush.GetComponent<AudioSource>();
        Assert.That(scrub.volume, Is.LessThan(.18f), "The brush should fade out when movement stops.");
        float silenceDeadline = Time.realtimeSinceStartup + .4f;
        while (scrub.isPlaying && Time.realtimeSinceStartup < silenceDeadline) yield return null;
        Assert.That(scrub.isPlaying, Is.False);
        Assert.That(patch.Cleanliness, Is.EqualTo(cleaned));
        yield return Pointer(ScreenUV(patch, new Vector2(.8f, .5f)), false);
        Assert.That(brush.IsActive, Is.False);
    }

    [UnityTest]
    public IEnumerator ToggleHoldKeepsBrushAndScrewActiveUntilAnotherPressOrCancel()
    {
        const string key = "BORis.Input.ToggleHold";
        int original = PlayerPrefs.GetInt(key, -1);
        PlayerPrefs.SetInt(key, 1);
        try
        {
            yield return Press(Key.Digit1);
            Vector2 start = ScreenUV(patch, new Vector2(.3f, .5f));
            yield return Pointer(start, true);
            yield return Pointer(start, false);
            Assert.That(brush.IsActive, Is.True);
            for (int i = 1; i <= 6; i++)
                yield return Pointer(ScreenUV(patch, new Vector2(.3f + i * .05f, .5f)), false);
            Assert.That(patch.Cleanliness, Is.GreaterThan(0f));
            interaction.SendMessage("OnApplicationFocus", false);
            Assert.That(brush.IsActive, Is.False);
            yield return Press(Key.Digit1);

            var screw = robot.Cover.Screws[0];
            Vector2 head = player.View.WorldToScreenPoint(screw.transform.position);
            yield return Pointer(head, true);
            yield return Pointer(head, false);
            Assert.That(interaction.Screwdriver.IsTurning, Is.True);
            // Toggle mode keeps the capture through the empty reach. Only
            // the second click after contact should leave a partial turn.
            yield return PlayInput.WaitForThread(interaction.Screwdriver);
            yield return Pointer(head, true);
            yield return Pointer(head, false);
            Assert.That(interaction.Screwdriver.IsTurning, Is.False);
            Assert.That(screw.Tightness, Is.GreaterThan(0f).And.LessThan(1f));

            head = player.View.WorldToScreenPoint(screw.transform.position);
            yield return Pointer(head, true);
            yield return Pointer(head, false);
            Assert.That(interaction.Screwdriver.IsTurning, Is.True);
            yield return Press(Key.F1);
            yield return Press(Key.Escape);
            Assert.That(interaction.Screwdriver.IsTurning, Is.False);
            Assert.That(interaction.IsAtWorkbench, Is.True);
        }
        finally
        {
            if (original < 0) PlayerPrefs.DeleteKey(key);
            else PlayerPrefs.SetInt(key, original);
        }
    }

    [UnityTest]
    public IEnumerator StrokeStartsOnCleanRobotThenCleansDirtWithoutRestarting()
    {
        var surface = GameObject.CreatePrimitive(PrimitiveType.Cube);
        surface.transform.SetParent(robot.transform, true);
        Vector2 start = ScreenUV(patch, new Vector2(.2f, .5f));
        surface.transform.position = player.View.ScreenPointToRay(start).GetPoint(.4f);
        surface.transform.localScale = Vector3.one * .05f;
        Physics.SyncTransforms();
        yield return Press(Key.Digit1);
        yield return Pointer(start, true);
        Assert.That(brush.IsActive, Is.True);
        Assert.That(brush.HasContact, Is.True);
        Assert.That(brush.Target, Is.Null);
        Assert.That(brush.IsDustEmitting, Is.False);
        yield return Pointer(ScreenUV(patch, new Vector2(.7f, .5f)), true);
        Assert.That(brush.Target, Is.SameAs(patch));
        Assert.That(patch.Cleanliness, Is.Zero);
        yield return Pointer(ScreenUV(patch, new Vector2(.8f, .5f)), true);
        Assert.That(patch.Cleanliness, Is.GreaterThan(0f));
        yield return Pointer(new Vector2(-1000f, -1000f), true);
        Assert.That(brush.IsActive, Is.True);
        Assert.That(brush.HasContact, Is.False);
        Assert.That(brush.Target, Is.Null);
        Assert.That(brush.IsDustEmitting, Is.False);
        yield return Pointer(start, false);
        Assert.That(brush.IsActive, Is.False);
        Object.Destroy(surface);
    }

    [UnityTest]
    public IEnumerator MasksAreIndependentAndStrokeSamplingDoesNotChangeCleanedArea()
    {
        var copy = Object.Instantiate(robot.gameObject);
        var other = copy.GetComponentsInChildren<DirtPatch>().Single(p => p.name == "OuterDirt");
        Assert.That(other.Mask, Is.Not.SameAs(patch.Mask));
        Assert.That(patch.CleanStroke(new Vector2(.2f, .5f), new Vector2(.8f, .5f), .035f), Is.GreaterThan(0));
        float cleaned = patch.Cleanliness;
        Assert.That(other.Cleanliness, Is.Zero);
        for (int i = 0; i < 24; i++)
            other.CleanStroke(new Vector2(.2f + i * .025f, .5f), new Vector2(.2f + (i + 1) * .025f, .5f), .035f);
        Assert.That(other.CleanStroke(new Vector2(.2f, .5f), new Vector2(.8f, .5f), .035f), Is.Zero,
            "Incremental strokes must not leave gaps along the same path, even with a different random dirt mask.");
        Assert.That(patch.CleanStroke(new Vector2(.2f, .5f), new Vector2(.8f, .5f), .035f), Is.Zero);
        Assert.That(patch.CleanStroke(Vector2.one * .5f, Vector2.one * .5f, .1f), Is.Zero);
        Assert.That(patch.CleanStroke(Vector2.zero, new Vector2(float.NaN, .5f), .1f), Is.Zero);
        Object.Destroy(copy);
        yield return null;
    }

    [UnityTest]
    public IEnumerator DustEmitsOnlyWhileStrokeRemovesDirt()
    {
        Transform dustRoot = brush.transform.Find("DustCleaning");
        Assert.That(dustRoot, Is.Not.Null);
        Assert.That(dustRoot.GetComponentInChildren<ParticleSystem>(true), Is.Not.Null);
        Assert.That(brush.IsDustEmitting, Is.False);

        yield return Press(Key.Digit1);
        brush.Begin(robot, player.View, ScreenUV(patch, new Vector2(.2f, .5f)));
        Assert.That(brush.IsDustEmitting, Is.False, "Initial contact does not remove dirt.");

        Vector2 strokeEnd = ScreenUV(patch, new Vector2(.35f, .5f));
        brush.Drag(strokeEnd);
        Assert.That(brush.IsDustEmitting, Is.True);

        brush.Drag(strokeEnd);
        Assert.That(brush.IsDustEmitting, Is.True, "Brief empty samples must not make the VFX flicker.");
        yield return new WaitForSeconds(brush.DustStopDelay + .02f);
        brush.Drag(strokeEnd);
        Assert.That(brush.IsDustEmitting, Is.False, "Emission stops after the configurable grace period.");
        brush.End();
        Assert.That(brush.IsDustEmitting, Is.False);
    }

    [UnityTest]
    public IEnumerator CleanPanelStillSoundsUnderMovingBristlesAndLiftStopsContact()
    {
        for (int y = 0; y < 10; y++)
            patch.CleanStroke(new Vector2(.01f, .025f + y * .1f), new Vector2(.99f, .025f + y * .1f), .035f);
        Assert.That(patch.IsClean, Is.True);
        yield return Press(Key.Digit1);
        var sources = brush.GetComponents<AudioSource>();
        Assert.That(brush.Begin(robot, player.View, ScreenUV(patch, new Vector2(.2f, .5f))), Is.True);
        Assert.That(sources.Any(source => source.isPlaying), Is.False);
        brush.Drag(ScreenUV(patch, new Vector2(.4f, .5f)));
        Assert.That(sources.Any(source => source.isPlaying), Is.True);
        Assert.That(brush.IsDustEmitting, Is.False);
        brush.Drag(new Vector2(-1000f, -1000f));
        Assert.That(brush.HasContact, Is.False);
        Assert.That(sources.Any(source => source.isPlaying), Is.False);
        brush.End();
    }

    [UnityTest]
    public IEnumerator LeavingSurfaceBreaksStrokeAndOccluderPreventsCleaning()
    {
        yield return Press(Key.Digit1);
        yield return Pointer(ScreenUV(patch, new Vector2(.2f, .5f)), true);
        yield return Pointer(new Vector2(-1000f, -1000f), true);
        Assert.That(brush.HasContact, Is.False);
        Vector3 offPanel = brush.transform.position;
        yield return Pointer(new Vector2(-600f, -1000f), true);
        Assert.That(brush.HasContact, Is.False);
        Assert.That(Vector3.Distance(offPanel, brush.transform.position), Is.GreaterThan(.04f),
            "A lifted brush should follow the pointer through the gap to the tray.");
        yield return Pointer(ScreenUV(patch, new Vector2(.8f, .5f)), true);
        Assert.That(brush.HasContact, Is.True);
        Assert.That(patch.Cleanliness, Is.Zero, "No line may be painted across a contact break.");
        yield return Pointer(ScreenUV(patch, new Vector2(.8f, .5f)), false);
        var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.transform.position = Vector3.Lerp(player.View.transform.position, patch.transform.position, .5f);
        obstacle.transform.localScale = Vector3.one * .2f;
        Physics.SyncTransforms();
        yield return Pointer(ScreenUV(patch, new Vector2(.5f, .5f)), true);
        Assert.That(brush.IsActive, Is.False);
        Assert.That(patch.Cleanliness, Is.Zero);
        Object.Destroy(obstacle);
    }

    [UnityTest]
    public IEnumerator ToolChangeFocusLossAndExitStopBrushWithoutResettingMask()
    {
        Vector2 handle = player.View.WorldToScreenPoint(brush.transform.Find("Handle").position);
        yield return Pointer(handle, true);
        Assert.That(interaction.BrushSelected, Is.True, "Brush on the table must be clickable.");
        yield return Pointer(handle, false);
        yield return Pointer(ScreenUV(patch, new Vector2(.3f, .5f)), true);
        yield return Pointer(ScreenUV(patch, new Vector2(.4f, .5f)), true);
        brush.Drag(ScreenUV(patch, new Vector2(.5f, .5f)));
        Assert.That(brush.GetComponent<AudioSource>().isPlaying, Is.True);
        float cleaned = patch.Cleanliness;
        interaction.SendMessage("OnApplicationFocus", false);
        Assert.That(brush.IsActive, Is.False);
        Assert.That(brush.GetComponent<AudioSource>().isPlaying, Is.False);
        Assert.That(patch.Cleanliness, Is.EqualTo(cleaned));
        yield return Pointer(ScreenUV(patch, new Vector2(.4f, .5f)), false);
        yield return Pointer(ScreenUV(patch, new Vector2(.4f, .5f)), true);
        yield return Press(Key.Digit1);
        Assert.That(brush.IsActive, Is.False);
        Assert.That(interaction.BrushSelected, Is.False);
        yield return Press(Key.Escape);
        yield return Pointer(Vector2.zero, false);
        yield return WorkshopTestInput.Interact();
        Assert.That(patch.Cleanliness, Is.EqualTo(cleaned));
    }

    [UnityTest]
    public IEnumerator FrameCanBeCleanedWithCoverInstalled()
    {
        var frame = robot.GetComponentsInChildren<DirtPatch>().Single(p => p.name == "FrameDirt");
        Assert.That(robot.Cover.IsInstalled, Is.True);
        Assert.That(robot.CanClean(frame, out _), Is.True);
        yield return Press(Key.Digit1);
        yield return Pointer(ScreenUV(frame, new Vector2(.5f, .3f)), true);
        Assert.That(brush.Target, Is.SameAs(frame), ContactDetails(frame, ScreenUV(frame, new Vector2(.5f, .3f))));
        yield return Pointer(ScreenUV(frame, new Vector2(.5f, .7f)), true);
        Assert.That(frame.Cleanliness, Is.GreaterThan(0f));
        Assert.That(robot.Cover.IsInstalled, Is.True);
    }

    [UnityTest]
    public IEnumerator RemovedInnerCoverIsCleanableAndClosedRobotBlocksInnerPatches()
    {
        DirtPatch inner = robot.Cover.GetComponentsInChildren<DirtPatch>().Single(p => p.RequiresOpenCover);
        Assert.That(robot.CanClean(inner, out _), Is.False);
        foreach (var screw in robot.Cover.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(robot.Cover, false, out _), Is.True);
        robot.Cover.RecoverToTable();
        yield return new WaitForSeconds(.5f);
        var bench = Object.FindAnyObjectByType<Workbench>();
        bench.Focus(robot.Cover);
        yield return new WaitForSeconds(.5f);
        Vector3 faceNormal = inner.transform.TransformDirection(inner.GetComponent<MeshCollider>().sharedMesh.normals[0]);
        Vector3 towardCamera = (player.View.transform.position - inner.transform.position).normalized;
        robot.Cover.Body.rotation = Quaternion.FromToRotation(faceNormal, towardCamera) * robot.Cover.Body.rotation;
        yield return new WaitForFixedUpdate();
        yield return null;
        Physics.SyncTransforms();
        yield return Press(Key.Digit1);
        yield return Pointer(ScreenUV(inner, new Vector2(.2f, .5f)), true);
        Assert.That(brush.Target, Is.SameAs(inner));
        yield return Pointer(ScreenUV(inner, new Vector2(.8f, .5f)), true);
        Assert.That(inner.Cleanliness, Is.GreaterThan(0f));
        float cleaned = inner.Cleanliness;
        yield return Pointer(ScreenUV(inner, new Vector2(.8f, .5f)), false);
        bench.ReturnToOverview(true);
        yield return Press(Key.Escape);
        Assert.That(brush.IsActive, Is.False);
        yield return Pointer(Vector2.zero, false);
        yield return WorkshopTestInput.Interact();
        Assert.That(inner.Cleanliness, Is.EqualTo(cleaned));
        var frame = robot.GetComponentsInChildren<DirtPatch>().Single(p => p.name == "FrameDirt");
        yield return Press(Key.Digit1);
        yield return Pointer(ScreenUV(frame, new Vector2(.3f, .5f)), true);
        Assert.That(brush.Target, Is.SameAs(frame), ContactDetails(frame, ScreenUV(frame, new Vector2(.3f, .5f))));
        yield return Pointer(ScreenUV(frame, new Vector2(.7f, .5f)), true);
        Assert.That(frame.Cleanliness, Is.GreaterThan(0f));
    }

    [UnityTest]
    public IEnumerator FullSurfaceCanBeCleanedAndOverlayCancelsStroke()
    {
        for (int y = 0; y < 10; y++)
            patch.CleanStroke(new Vector2(.01f, .025f + y * .1f), new Vector2(.99f, .025f + y * .1f), .035f);
        Assert.That(patch.IsClean, Is.True);
        Assert.That(patch.Cleanliness, Is.InRange(.99f, 1f));
        yield return Press(Key.Digit1);
        yield return Pointer(ScreenUV(patch, Vector2.one * .5f), true);
        var canvas = new GameObject("BlockingBrushUI", typeof(Canvas), typeof(UnityEngine.UI.GraphicRaycaster));
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var overlay = new GameObject("Overlay", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        overlay.transform.SetParent(canvas.transform, false);
        var rect = overlay.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        yield return null; yield return null;
        Assert.That(brush.IsActive, Is.False);
        Assert.That(patch.Cleanliness, Is.InRange(.99f, 1f));
        Object.Destroy(canvas);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        restoreMode();
        var scene = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(SceneManager.CreateScene("BrushCleanup"));
        yield return SceneManager.UnloadSceneAsync(scene);
        yield return null;
        fixture.TearDown();
    }
}
