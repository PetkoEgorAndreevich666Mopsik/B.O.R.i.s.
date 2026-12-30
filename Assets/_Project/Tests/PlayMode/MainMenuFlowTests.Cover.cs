using System;
using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public sealed partial class MainMenuFlowTests
{
    PlayerController coverPlayer;
    InteractionController coverInput;
    RobotRepair boris;
    RepairPart lid;
    Camera eye => coverPlayer.View;
    Vector2 ScreenAt(Vector3 point) => eye.WorldToScreenPoint(point);

    static Vector3 SurfaceGrip(Camera camera, RepairPart part)
    {
        Ray ray = camera.ScreenPointToRay(camera.WorldToScreenPoint(part.transform.position));
        Assert.True(Physics.Raycast(ray, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore));
        Assert.AreSame(part, hit.collider.GetComponentInParent<RepairPart>());
        return part.transform.InverseTransformPoint(hit.point);
    }

    IEnumerator OpenCoverTrial(int removed = 7)
    {
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "boris-introduction", activeOrder = "boris-introduction",
            activeInstance = Guid.NewGuid().ToString("N"), hasSolderingStation = true,
            introductionAtWorkbench = true, introductionCleanZones = 7,
            introductionRepair = new IntroductionRepair { removed = removed }
        }, out var reason), Is.True, reason);
        yield return ResumeRepair(false);
        yield return ApproachCover();
    }

    IEnumerator ApproachCover()
    {
        coverPlayer = Object.FindAnyObjectByType<PlayerController>();
        coverInput = coverPlayer.GetComponent<InteractionController>();
        boris = Object.FindAnyObjectByType<WorkshopSession>().ActiveRobot;
        lid = boris.Cover;
        yield return ReturnToBench();
        Assert.That(coverInput.IsAtWorkbench && boris.IsIntroduction, Is.True);
    }

    IEnumerator DragTo(Vector2 point, int frames = 2)
    {
        Vector2 from = mouse.position.ReadValue();
        for (int i = 1; i <= frames; i++)
        {
            PlayInput.Move(mouse, Vector2.Lerp(from, point, i / (float)frames));
            yield return null;
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator CoverReturnsToRepairedDriveFromTrayWithoutSideTrip()
    {
        yield return OpenCoverTrial(15);
        Assert.True(boris.TryPlace(lid, false, out var reason), reason);
        Assert.True(lid.StowOnTray(true));
        yield return new WaitForSeconds(.4f);
        Assert.True(boris.ToggleConnection(boris.Connector, out reason), reason);
        var original = boris.InstalledDrive;
        foreach (var screw in original.Screws) boris.Turn(screw, -10000);
        Assert.True(boris.TryPlace(original, false, out reason), reason);
        original.StowOnTray(true);
        var replacement = Array.Find(boris.GetComponentsInChildren<RepairPart>(), p => p.Kind == RepairPartKind.Drive && !p.Faulty);
        Assert.True(boris.TryPlace(replacement, true, out reason), reason);
        foreach (var screw in replacement.Screws)
        {
            if (screw.IsRemoved) Assert.True(boris.TryInsertScrew(screw, out reason), reason);
            boris.Turn(screw, 10000);
        }
        Assert.True(boris.ToggleConnection(boris.Connector, out reason), reason);
        yield return new WaitForSeconds(.4f);
        var a = lid.InstallationAnchor;
        Vector3 grip = SurfaceGrip(eye, lid);
        yield return PlayInput.Gesture(true, ScreenAt(lid.transform.position));
        yield return DragTo(ScreenAt(a.TransformPoint(grip + new Vector3(0, -.14f, -.082f))), 12);
        yield return new WaitForSeconds(1f);
        Assert.Less(Vector3.Distance(lid.transform.position, a.TransformPoint(0, -.14f, -.082f)), .002f,
            $"Position {a.InverseTransformPoint(lid.transform.position)}, angle {Quaternion.Angle(lid.transform.rotation, a.rotation)}");
        yield return DragTo(ScreenAt(a.TransformPoint(grip + new Vector3(0, .01f, -.082f))), 10);
        yield return new WaitForSeconds(.25f);
        Assert.AreSame(a, coverInput.DropAnchor);
        yield return PlayInput.Gesture(false);
        Assert.True(lid.IsInstalled && !lid.IsReleased);
    }

    [UnityTest]
    public IEnumerator CoverRailStopsRegripsAndReloadsBeforeOpening()
    {
        yield return OpenCoverTrial(15);
        var a = lid.InstallationAnchor;
        Vector2 Point(float y) => ScreenAt(a.TransformPoint(0, y, -.08f));
        Vector2 start = ScreenAt(lid.transform.position);
        yield return PlayInput.Gesture(true, start);
        yield return DragTo(start + Vector2.right * 65f);
        Assert.True(lid.IsInstalled);
        Assert.Less(Mathf.Abs(a.InverseTransformPoint(lid.transform.position).x), .002f);
        yield return DragTo(Point(-.072f));
        yield return PlayInput.Gesture(false);
        var half = a.InverseTransformPoint(lid.transform.position);
        Assert.That(-half.y, Is.InRange(.045f, .10f));
        Assert.False(boris.CanInsertScrew(lid.Screws[0], out _));
        Assert.False(boris.CanRunTest(out _));
        yield return PlayInput.Gesture(true, ScreenAt(lid.transform.TransformPoint(.16f, 0, -.04f)));
        yield return DragTo(mouse.position.ReadValue() + Vector2.up * 10f);
        Assert.Greater(a.InverseTransformPoint(lid.transform.position).y, half.y);
        yield return KeyStroke(Key.Escape);
        yield return PlayInput.Gesture(false);
        Assert.IsNull(coverInput.HeldPart);
        Assert.Less(Vector3.Distance(half, a.InverseTransformPoint(lid.transform.position)), .001f);
        yield return KeyStroke(Key.F5);
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        var identity = session.ActiveOrderId;
        yield return KeyStroke(Key.P);
        Click(ButtonNamed("LoadWorkshop"));
        Click(ButtonNamed("Slot1"));
        Click(ButtonNamed("ConfirmButton"));
        yield return new WaitUntil(() => !session, TimeSpan.FromSeconds(15), () => Assert.Fail("reload"));
        yield return new WaitForSecondsRealtime(.35f);
        yield return ApproachCover();
        Assert.AreEqual(identity, Object.FindAnyObjectByType<WorkshopSession>().ActiveOrderId);
        Assert.IsNull(coverInput.HeldPart);
        a = lid.InstallationAnchor;
        Assert.Less(Vector3.Distance(half, a.InverseTransformPoint(lid.transform.position)), .001f);
        yield return PlayInput.Gesture(true, ScreenAt(lid.transform.position));
        yield return DragTo(Point(-.28f), 6);
        Assert.False(lid.IsInstalled);
        Assert.AreSame(lid, coverInput.HeldPart);
        yield return KeyStroke(Key.Escape);
        yield return PlayInput.Gesture(false);
        Assert.IsNull(coverInput.HeldPart);
        Assert.True(lid.IsSupported);
        Assert.Less(Vector3.Distance(lid.transform.position, lid.TrayAnchor.position), .15f);
    }

    [UnityTest]
    public IEnumerator ShortCoverExitCanReverseStraightBackWithoutReleasing()
    {
        yield return OpenCoverTrial(15);
        var a = lid.InstallationAnchor;
        for (int mode = 0; mode <= 1; mode++)
        {
            PlayerPrefs.SetInt(HoldModeKey, mode);
            var grip = SurfaceGrip(eye, lid);
            Vector2 At(float y) => ScreenAt(a.TransformPoint(grip + new Vector3(0, y, -.082f)));
            yield return PlayInput.Gesture(true, ScreenAt(lid.transform.position));
            yield return DragTo(At(-.150f), 30);
            Assert.False(lid.IsInstalled);
            Assert.AreSame(lid, coverInput.HeldPart);
            var stop = lid.transform.position;
            yield return new WaitForSeconds(.18f);
            Assert.Less(Vector3.Distance(stop, lid.transform.position), .001f);
            Assert.That(-a.InverseTransformPoint(stop).y, Is.InRange(.145f, .155f));
            Assert.IsNull(coverInput.DropAnchor);
            yield return DragTo(At(.004f), 30);
            // The final ramp includes 35 mm of normal travel. On a fast
            // runner the last two pointer samples can be only 2 ms apart.
            yield return new WaitUntil(() => coverInput.DropAnchor == a, TimeSpan.FromSeconds(.25),
                () => Assert.Fail($"Cover stopped at {a.InverseTransformPoint(lid.transform.position):F4}"));
            Assert.AreSame(lid, coverInput.HeldPart);
            Assert.AreSame(a, coverInput.DropAnchor, "Reverse on the same axis, without a detour");
            yield return PlayInput.Gesture(false);
            Assert.True(lid.IsInstalled && !lid.IsReleased);
        }
    }

    [UnityTest]
    public IEnumerator CoverRejectsSkewAndReturnsByHandInBothModes()
    {
        yield return OpenCoverTrial(15);
        var a = lid.InstallationAnchor;
        for (int mode = 0; mode <= 1; mode++)
        {
            PlayerPrefs.SetInt(HoldModeKey, mode);
            yield return PlayInput.Gesture(true, ScreenAt(lid.transform.position));
            yield return DragTo(ScreenAt(a.TransformPoint(0, -.28f, -.10f)), 8);
            Assert.False(lid.IsInstalled);
            Assert.AreSame(lid, coverInput.HeldPart);
            yield return PlayInput.Gesture(false);
            yield return new WaitForSeconds(.45f);
            Assert.True(lid.IsSupported && !lid.IsStowing, $"Tray must accept a regrip in mode {mode}");
            var parked = lid.transform.position;
            var grip = SurfaceGrip(eye, lid);
            Vector2 At(float x, float y) => ScreenAt(a.TransformPoint(grip + new Vector3(x, y, -.082f)));
            yield return PlayInput.Gesture(true, ScreenAt(lid.transform.position));
            Assert.AreSame(lid, coverInput.HeldPart, $"Lost tray regrip in mode {mode}: {coverInput.Feedback}");
            Assert.Less(Vector3.Distance(lid.transform.position, parked), .001f, "No jump on tray regrip");
            yield return DragTo(At(-.12f, -.085f), 12);
            yield return new WaitForSeconds(.42f);
            Assert.IsNull(coverInput.DropAnchor);
            Assert.Greater(Quaternion.Angle(lid.transform.rotation, a.rotation), 3f);
            Assert.False(lid.IsInstalled);
            yield return DragTo(At(0f, -.14f), 8);
            yield return new WaitForSeconds(.25f);
            yield return DragTo(At(0f, -.03f), 8);
            Assert.IsNull(coverInput.DropAnchor, "No automatic seat 30 mm short");
            yield return DragTo(At(0f, -.012f), 8);
            yield return new WaitForSeconds(.12f);
            Vector3 partial = lid.transform.position;
            Assert.IsNull(coverInput.DropAnchor, "No automatic seat 12 mm short");
            Assert.That(-a.InverseTransformPoint(partial).y, Is.InRange(.010f, .014f));
            yield return PlayInput.Gesture(false);
            Assert.True(lid.IsInstalled && lid.IsReleased);
            Assert.Less(Vector3.Distance(lid.transform.position, partial), .001f, "No XYZ jump on release");
            Assert.False(boris.CanInsertScrew(lid.Screws[0], out _));
            var start = ScreenAt(lid.transform.position);
            yield return PlayInput.Gesture(true, start);
            Assert.Less(Vector3.Distance(lid.transform.position, partial), .001f, "No XYZ jump on regrip");
            yield return DragTo(start + Vector2.up * 10f, 12);
            Assert.AreSame(a, coverInput.DropAnchor);
            Vector3 ready = lid.transform.position;
            Assert.LessOrEqual(Vector3.Distance(ready, a.position), .006f);
            yield return PlayInput.Gesture(false);
            Assert.LessOrEqual(Vector3.Distance(lid.transform.position, ready), .006f);
            Assert.True(lid.IsInstalled && !lid.IsReleased, coverInput.Feedback);
            Assert.False(boris.CanRunTest(out _));
            Assert.True(boris.CanInsertScrew(lid.Screws[0], out var reason), reason);
        }
    }

    [UnityTest]
    public IEnumerator TrayRegripStillAllowsInspectionAndCancellation()
    {
        yield return OpenCoverTrial(15);
        PlayerPrefs.SetInt(HoldModeKey, 1);
        Assert.True(boris.TryPlace(lid, false, out var reason), reason);
        Assert.True(lid.StowOnTray(true));
        yield return new WaitForSeconds(.45f);
        var parked = new Pose(lid.transform.position, lid.transform.rotation);
        yield return PlayInput.Gesture(true, ScreenAt(parked.position));
        Assert.AreSame(lid, coverInput.HeldPart);
        Assert.Less(Vector3.Distance(lid.transform.position, parked.position), .001f);

        // Leave the pointer still. Inspection should take over after the grip.
        yield return new WaitForSeconds(.9f);
        var centre = eye.WorldToViewportPoint(lid.transform.position);
        Assert.That(centre.x, Is.EqualTo(.5f).Within(.05f));
        Assert.That(centre.y, Is.EqualTo(.5f).Within(.05f));
        yield return KeyStroke(Key.Escape);
        Assert.IsNull(coverInput.HeldPart);
        Assert.True(lid.IsSupported && !lid.IsInstalled);
        Assert.Less(Vector3.Distance(lid.transform.position, parked.position), .001f);
        Assert.Less(Quaternion.Angle(lid.transform.rotation, parked.rotation), .1f);
    }

    [UnityTest]
    public IEnumerator EveryLastScrewHoldsItsOwnCorner()
    {
        yield return OpenCoverTrial(15);
        for (int i = 0; i < 4; i++)
        {
            PlayerPrefs.SetInt(HoldModeKey, i % 2);
            var screw = lid.Screws[i];
            Assert.True(boris.TryInsertScrew(screw, out var reason), reason);
            boris.Turn(screw, 10000);
            yield return null;
            Vector3 pin = screw.transform.position;
            var opposite = lid.Screws[3 - i].transform;
            Vector3 rest = opposite.position;
            Vector2 start = ScreenAt(Vector3.Lerp(lid.transform.position, rest, .64f));
            yield return PlayInput.Gesture(true, start);
            Assert.AreSame(lid, coverInput.HeldPart, coverInput.Feedback);
            yield return DragTo(start + Vector2.up * 50);
            Assert.Less(Vector3.Distance(screw.transform.position, pin), .001f, screw.name);
            Assert.Greater(Vector3.Dot(rest - opposite.position, lid.InstallationAnchor.forward), .04f);
            Assert.False(boris.CanMove(lid, out _));
            yield return DragTo(start);
            Assert.Less(Vector3.Distance(opposite.position, rest), .002f);
            yield return PlayInput.Gesture(false);
            Assert.IsNull(coverInput.HeldPart);
            boris.Turn(screw, -10000);
            Assert.True(screw.IsRemoved);
            yield return new WaitForSeconds(.35f);
        }
    }
}
