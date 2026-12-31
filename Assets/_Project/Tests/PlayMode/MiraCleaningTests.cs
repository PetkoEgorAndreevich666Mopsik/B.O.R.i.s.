using System.Collections;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed partial class MiraServiceTests
{
    [UnityTest]
    public IEnumerator CleanMiraWithBrushFromWorkbenchHolding() => CleanMiraWithBrush(false);

    [UnityTest]
    public IEnumerator CleanMiraWithBrushFromWorkbenchTwoClicks() => CleanMiraWithBrush(true);

    [UnityTest]
    public IEnumerator SweepCollectsGrainsAndLeavesThemOnTheBenchAfterLifting()
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        yield return EnterBenchWithClick(player);
        PlayerPrefs.SetInt(HoldModeKey, 0);
        var interaction = player.GetComponent<InteractionController>();
        var panel = mira.DirtPatches[0].transform;
        var view = player.View;
        var hint = Object.FindObjectsByType<Text>(FindObjectsInactive.Include).Single(t => t.name == "Hint");
        Vector2 At(float x) => view.WorldToScreenPoint(panel.position + panel.right * x - panel.up * .067f);
        for (int i = 0; i < 3; i++) bench.UpdateView(Vector2.zero, 1);
        yield return new WaitForSeconds(.6f);
        interaction.ToggleBrush();
        yield return PlayInput.Gesture(true, At(-.185f));
        var grains = bench.transform.Find("Swept grains").GetComponent<ParticleSystem>();
        Assert.That(grains.particleCount, Is.Zero);
        for (int step = 1; step <= 61; step++)
        {
            PlayInput.Move(Mouse.current, At(-.185f + step * .006f));
            yield return null;
            if (step == 48) MainMenuFlowTests.SaveFrame(view, hint, "sweep-contact");
        }
        Assert.That(grains.particleCount, Is.Positive);
        var edge = interaction.Brush.transform.right;
        for (int step = 1; step <= 12; step++)
        {
            PlayInput.Move(Mouse.current, At(.181f - step * .006f));
            yield return null;
            Assert.That(Vector3.Angle(edge, interaction.Brush.transform.right), Is.LessThan(16));
        }
        MainMenuFlowTests.SaveFrame(view, hint, "sweep-return");
        yield return PlayInput.Gesture(false);
        PlayInput.Move(Mouse.current, At(-.17f));
        yield return new WaitForSeconds(.9f);
        Assert.That(interaction.Brush.IsActive, Is.False);
        Assert.That(grains.particleCount, Is.Positive, "The heavier grains outlast the airborne cloud.");
        var particles = new ParticleSystem.Particle[grains.main.maxParticles];
        int count = grains.GetParticles(particles);
        Assert.That(particles.Take(count).Any(p => mira.DirtPatches[0].ContainsSurfacePoint(p.position)),
            Is.True, "Lifting mid-panel must not drop the whole pile through the cover.");
        MainMenuFlowTests.SaveFrame(view, hint, "sweep-lift");

        // A second pass takes the pile over the edge and down to the mat.
        yield return PlayInput.Gesture(true, At(.04f));
        for (int step = 1; step <= 46; step++)
        {
            PlayInput.Move(Mouse.current, At(.04f + step * .005f));
            yield return null;
        }
        yield return PlayInput.Gesture(false);
        yield return new WaitForSeconds(.9f);
        count = grains.GetParticles(particles);
        float top = bench.transform.Find("ServiceMat").GetComponent<Collider>().bounds.max.y;
        Assert.That(particles.Take(count).Any(p => Mathf.Abs(p.position.y - top) < .03f), Is.True);
        MainMenuFlowTests.SaveFrame(view, hint, "sweep-settled");
    }

    [UnityTest]
    public IEnumerator BrushTuftsRideScrewAndPanelTogetherThenRecover()
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        yield return EnterBenchWithClick(player);
        PlayerPrefs.SetInt(HoldModeKey, 0);
        var view = player.View;
        var interaction = player.GetComponent<InteractionController>();
        var brush = interaction.Brush;
        var panel = mira.DirtPatches[0];
        var screw = mira.Cover.Screws.OrderBy(s => panel.transform.InverseTransformPoint(s.transform.position).y).First();
        var head = screw.transform.Find("ScrewHead");
        var cap = head.TransformPoint(Vector3.up * head.GetComponent<MeshFilter>().sharedMesh.bounds.max.y);
        var normal = head.up;
        Assert.True(panel.GetComponent<Collider>().Raycast(new Ray(cap + normal * .1f, -normal), out var face, .2f));
        Assert.Greater(Vector3.Dot(cap - face.point, normal), .008f, "Need a raised head for this pass");

        // One end of the working edge rests on the head. The handle and
        // the opposite half stay over flat enamel, outside the picking sphere.
        var across = Vector3.Cross(view.transform.right, normal).normalized;
        if (Vector3.Dot(across, panel.transform.position - cap) < 0) across = -across;
        var aim = view.WorldToScreenPoint(face.point + across * .041f);
        var tufts = brush.GetComponentsInChildren<MeshFilter>(true)
            .Single(f => f.sharedMesh && f.sharedMesh.name == "Brush tufts");
        // Each bundle ends in the sixth hexagonal ring. Compare the actual
        // ring centres in world metres, independent of the imported FBX scale.
        Vector3[] Tips()
        {
            var vertices = tufts.sharedMesh.vertices;
            var tips = new Vector3[36];
            Assert.AreEqual(tips.Length * 36, vertices.Length);
            for (int i = 0; i < tips.Length; i++)
            {
                Vector3 centre = default;
                for (int k = 30; k < 36; k++) centre += vertices[i * 36 + k];
                tips[i] = tufts.transform.TransformPoint(centre / 6);
            }
            return tips;
        }
        var rest = Tips().Select(brush.transform.InverseTransformPoint).ToArray();
        interaction.ToggleBrush();
        PlayInput.Move(Mouse.current, aim);
        yield return new WaitForSeconds(.8f);
        yield return PlayInput.Gesture(true, aim);
        yield return new WaitForSeconds(.25f);
        Assert.AreSame(panel, brush.Target);
        int onCap = 0, onPanel = 0;
        foreach (var tip in Tips())
        {
            float radius = Vector3.ProjectOnPlane(tip - cap, normal).magnitude;
            if (radius < .017f)
            {
                Assert.Less(Mathf.Abs(Vector3.Dot(tip - cap, normal)), .0015f, "Tuft missed the metal cap");
                onCap++;
            }
            if (radius > .045f && radius < .075f)
            {
                Assert.Less(Mathf.Abs(Vector3.Dot(tip - face.point, normal)), .0015f, "Whole brush lifted");
                onPanel++;
            }
        }
        Assert.GreaterOrEqual(onCap, 3);
        Assert.GreaterOrEqual(onPanel, 6);

        // Reverse beside the rim. At the end of this pass the tips are on
        // enamel while the middle of an inclined bundle still spans the cap.
        float step = Time.captureDeltaTime;
        try
        {
            Time.captureDeltaTime = 1f / 30;
            var tangent = Vector3.ProjectOnPlane(view.transform.right, normal).normalized;
            float radius = head.TransformVector(Vector3.right * .5f).magnitude;
            float deepest = 0;
            var points = new System.Collections.Generic.List<Vector3>(tufts.sharedMesh.vertexCount);
            for (int frame = 0; frame <= 62; frame++)
            {
                var offset = tangent * (.046f * Mathf.Sin(Mathf.PI * frame / 31));
                PlayInput.Move(Mouse.current, view.WorldToScreenPoint(face.point + across * .041f + offset));
                yield return null;
                Assert.AreSame(panel, brush.Target, $"Lost contact at {frame}");
                tufts.sharedMesh.GetVertices(points);
                var toWorld = tufts.transform.localToWorldMatrix;
                foreach (var point in points)
                {
                    var delta = toWorld.MultiplyPoint3x4(point) - cap;
                    float radial = Vector3.ProjectOnPlane(delta, normal).magnitude;
                    deepest = Mathf.Max(deepest, Mathf.Min(-Vector3.Dot(delta, normal), radius - radial));
                }
            }
            Assert.Less(deepest, .0015f, "The inclined bundles passed through the screw on reversal");
        }
        finally { Time.captureDeltaTime = step; }

        yield return PlayInput.Gesture(false);
        yield return new WaitForSeconds(.4f);
        yield return null; // Include the final LateUpdate of the release spring.
        Assert.False(brush.HasContact);
        var relaxed = Tips();
        for (int i = 0; i < relaxed.Length; i++)
            Assert.Less(Vector3.Distance(relaxed[i], brush.transform.TransformPoint(rest[i])), .0002f,
                $"Tuft {i} retained its load");
    }

    [UnityTest]
    public IEnumerator CoverScrewsShareDustAndBrushGlidesOverTheDriverHitAreas()
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        yield return EnterBenchWithClick(player);
        PlayerPrefs.SetInt(HoldModeKey, 0);
        var view = player.View;
        var interaction = player.GetComponent<InteractionController>();
        var brush = interaction.Brush;
        var panel = mira.DirtPatches[0];
        var grains = brush.GetComponentInChildren<ParticleSystem>(true);
        interaction.ToggleBrush();
        int peak = 0;
        foreach (var screw in mira.Cover.Screws)
        {
            var head = screw.transform.Find("ScrewHead");
            var overlay = head.GetComponentsInChildren<MeshRenderer>()
                .Single(r => r.sharedMaterial.HasProperty("_DirtMask"));
            Assert.That(overlay.sharedMaterial.GetTexture("_DirtMask"), Is.SameAs(panel.Mask));
            Vector3 center = panel.transform.InverseTransformPoint(head.position);
            float Alpha() => panel.Mask.GetPixelBilinear(.5f + center.x, .5f + center.y).a;
            Assert.That(Alpha(), Is.GreaterThan(.05f), screw.name);

            // Cross the enlarged picking sphere slowly, including its steep rim.
            var towardEdge = Mathf.Sign(center.x) * panel.transform.right;
            Vector2 Screen(int step) => view.WorldToScreenPoint(head.position + towardEdge * (.005f * step));
            yield return PlayInput.Gesture(true, Screen(-14));
            var last = brush.transform.position;
            for (int step = -13; step <= 9; step++)
            {
                PlayInput.Move(Mouse.current, Screen(step));
                yield return null;
                Assert.That(brush.Target, Is.SameAs(panel), $"{screw.name}, step {step}");
                Assert.That(Vector3.Distance(brush.transform.position, last), Is.LessThan(.012f), screw.name);
                last = brush.transform.position;
                peak = Mathf.Max(peak, grains.particleCount);
            }
            yield return PlayInput.Gesture(false);
            Assert.That(Alpha(), Is.Zero, screw.name);
            Assert.That(screw.IsTight, Is.True);
            mira.Turn(screw, -10000);
            Assert.That(overlay.enabled, Is.False, "Loose screw left a dusty ghost");
            Assert.That(mira.TryInsertScrew(screw, out string reason), Is.True, reason);
            mira.Turn(screw, 10000);
            Assert.That(overlay.enabled && screw.IsTight, Is.True);
            Assert.That(Alpha(), Is.Zero, "Reinserting a screw restored dirt");
        }
        Assert.That(peak, Is.GreaterThan(0));
        Assert.That(grains.colorOverLifetime.enabled, Is.True);
        Assert.That(grains.GetComponent<ParticleSystemRenderer>().sharedMaterial.name, Is.EqualTo("MiraSweep"));
        yield return new WaitForSeconds(.75f);
        Assert.That(grains.particleCount, Is.Zero, "The cloud should dissipate after release");
        Assert.That(panel.IsClean, Is.False, "A screw pass should not remove distant deposits");
    }

    IEnumerator CleanMiraWithBrush(bool toggle)
    {
        var player = Object.FindAnyObjectByType<PlayerController>();
        yield return EnterBenchWithClick(player);
        PlayerPrefs.SetInt(HoldModeKey, toggle ? 1 : 0);
        var view = player.View;
        var interaction = player.GetComponent<InteractionController>();
        Assert.That(Object.FindObjectsByType<AudioListener>().Count(l => l.isActiveAndEnabled), Is.EqualTo(1));
        var hint = Object.FindObjectsByType<Text>(FindObjectsInactive.Include).Single(t => t.name == "Hint");
        void Capture(string step) => MainMenuFlowTests.SaveFrame(view, hint,
            (toggle ? "click-" : "hold-") + step, true);
        Vector2 Screen(Vector3 world)
        {
            Vector3 point = view.WorldToScreenPoint(world);
            Assert.That(point.z > 0 && view.pixelRect.Contains(point), Is.True, $"Off screen: {world} -> {point}");
            return point;
        }

        IEnumerator Sweep(DirtPatch patch)
        {
            var surface = patch.transform;
            yield return PlayInput.Gesture(true, Screen(surface.position));
            Assert.That(interaction.Brush.Target, Is.SameAs(patch),
                $"{patch.name} blocked by {interaction.PointedObject}: {interaction.Feedback}");
            // End the final pass at the free corner. Moving back across it would lift the paper.
            bool sticker = patch == mira.ShoulderDirt;
            var sound = interaction.Brush.GetComponent<AudioSource>();
            var grains = interaction.Brush.GetComponentInChildren<ParticleSystem>(true);
            bool emitted = false;
            float extent = sticker ? .048f : .42f;
            int steps = sticker ? 2 : 6;
            for (int row = 0; row <= steps && !patch.IsClean; row++)
            for (int col = 0; col <= steps; col++)
            {
                float x = Mathf.Lerp(-extent, extent, (float)col / steps);
                float y = Mathf.Lerp(-extent, extent, (float)row / steps);
                if (row % 2 != 0) x = -x;
                var point = patch == mira.FilterDirt ? surface.TransformPoint(y, x, 0) : surface.TransformPoint(x, y, 0);
                PlayInput.Move(Mouse.current, Screen(point));
                yield return null;
                emitted |= grains.particleCount > 0;
                if (row == 0 && col == steps / 2) Capture(patch.name);
            }
            yield return PlayInput.Gesture(false);
            Assert.That(patch.IsClean, Is.True, $"{patch.name}: {patch.Cleanliness:P0}");
            Assert.That(sound.clip.name, Is.EqualTo(patch == mira.FilterDirt ? "BrushFolds"
                : patch == mira.ShelfDirt ? "BrushSand" : "BrushScrub"));
            Assert.That(sound.isPlaying, Is.False);
            Assert.That(emitted, Is.True, patch.name);
            Assert.That(interaction.Brush.IsActive, Is.False);
        }

        var cover = mira.Cover;
        var zones = mira.DirtPatches;
        // Preserve the four original bits before appending new surfaces.
        Assert.That(zones.Select(p => p.name), Is.EqualTo(new[] {
            "OuterDirt", "InnerDirt", "FrameDirt", "ShoulderSticker", "ShelfDirt", "PlinthDirt" }));
        Assert.That(mira.CanClean(zones[1], out _), Is.False);
        Assert.That(mira.CanClean(mira.ShelfDirt, out _), Is.False);
        // Voices persist across scenes, so only count contacts from this run.
        Object.Destroy(GameObject.Find("Workshop audio/ScrewInTray"));
        Object.Destroy(GameObject.Find("Workshop audio/LidInTray"));
        Capture("01-arrival");
        var card = hint.canvas.rootCanvas.transform.Find("RepairGuide");
        string Field(string id) => card.Find(id).GetComponent<Text>().text;
        input.Press(Keyboard.current.f1Key);
        yield return null;
        input.Release(Keyboard.current.f1Key);
        yield return null;
        Capture("01-help");
        interaction.ToggleBrush();
        yield return Sweep(zones[0]);
        yield return Sweep(zones[2]);
        yield return null;
        Assert.That(Field("Item0"),Does.Contain("2/3"));
        Capture("plinth");
        yield return Sweep(mira.PlinthDirt);
        yield return Sweep(zones[3]);
        yield return new WaitForSeconds(.4f);
        Assert.That(Field("Keys"),Does.Contain("Убрать щётку"));
        Assert.That(Field("Count"),Is.EqualTo("2/7"));
        Capture("screws");
        interaction.ToggleBrush();
        Assert.That(mira.StickerKept, Is.True);
        Assert.That(zones[1].Cleanliness, Is.Zero);
        Assert.That(mira.ShelfDirt.Cleanliness, Is.Zero);
        Assert.That(cover.Screws, Has.Length.EqualTo(4));
        foreach (var screw in cover.Screws)
        {
            yield return PlayInput.Gesture(true, Screen(screw.transform.position));
            Assert.That(interaction.Screwdriver.Target, Is.SameAs(screw),
                $"{screw.name} hit {interaction.PointedObject} instead. {interaction.Feedback}");
            // The first press can arrive while the same hand is still
            // parking the brush. Time the turn from engagement of the blade.
            yield return PlayInput.WaitForThread(interaction.Screwdriver);
            yield return new WaitForSeconds(.7f);
            if (!toggle) yield return PlayInput.Gesture(false);
            Assert.That(screw.IsRemoved, Is.True, $"{screw.name}: {interaction.Feedback}");
        }
        Assert.That(mira.ScrewTray.Count, Is.EqualTo(4));
        Capture("lid");
        yield return PlayInput.Click(Screen(zones[0].transform.position));
        yield return new WaitForSeconds(.8f);
        Assert.That(cover.IsInstalled, Is.False, interaction.Feedback);
        Transform Hint() => RepairHintTarget.Resolve(mira, session.ActiveOrder, null, null, null);
        Assert.That(Hint(), Is.EqualTo(mira.ShelfDirt.transform));
        Assert.That(RepairChecklistView.GoalFor(mira, session.ActiveOrder, false), Does.Contain("полке"));
        Capture("02-filter");
        interaction.ToggleBrush();
        yield return Sweep(mira.ShelfDirt);
        Capture("folds");
        Assert.That(Hint(), Is.EqualTo(mira.FilterDirt.transform));
        Assert.That(RepairChecklistView.GoalFor(mira, session.ActiveOrder, false), Does.Contain("фильтре"));
        yield return Sweep(zones[1]);
        interaction.ToggleBrush();
        Assert.That(mira.CheckCleaning(out string reason), Is.True, reason);
        Assert.That(mira.Connector.IsConnected && mira.InstalledDrive != null, Is.True);
        yield return new WaitForSeconds(.45f);
        Assert.That(Field("Count"),Is.EqualTo("5/7"));
        Capture("03-clean");
        Assert.That(GameObject.Find("Workshop audio/ScrewInTray"), Is.Not.Null);
        Assert.That(GameObject.Find("Workshop audio/LidInTray"), Is.Not.Null);
        yield return RefitAndInspect(mira, view);
        Assert.That(mira.ScrewTray.Count, Is.Zero);
        Assert.That(session.IsRepairComplete, Is.True);
        yield return new WaitForSeconds(.55f);
        Assert.That(Field("Count"),Is.EqualTo("7/7"));
        Capture("05-ready");
        interaction.ExitWorkbench();
        yield return new WaitForSeconds(.8f);
        RobotTransportTestFlow.Deliver(session);
        Assert.That(session.Window.TrySend(out var sendError), Is.True, sendError);
        yield return new WaitUntil(() => !session.Window.IsBusy, System.TimeSpan.FromSeconds(12), () => Assert.Fail("Conveyor stalled"));
        Assert.That(session.Balance, Is.EqualTo(100));
    }

    [UnityTest]
    public IEnumerator MiraReturnsToWindowWithHerOwnArmAndOneBoat()
    {
        CleanOpenMira(mira);
        ReassembleMira();
        Assert.That(mira.RunTest(out var reason), Is.True, reason);
        yield return new WaitUntil(() => !mira.IsTesting, System.TimeSpan.FromSeconds(5), () => Assert.Fail("Inspection stalled"));
        RobotTransportTestFlow.Deliver(session);
        var player = Object.FindAnyObjectByType<PlayerController>();
        var body = player.GetComponent<CharacterController>();
        var window = session.Window;
        var from = window.SendButton.bounds.center + window.transform.forward * 1.65f;
        body.enabled = false;
        player.transform.position = new Vector3(from.x, .05f, from.z);
        body.enabled = true;
        MainMenuFlowTests.LookAt(player, mira.InspectionPivot.position);
        var hint = Object.FindObjectsByType<Text>(FindObjectsInactive.Include).Single(t => t.name == "Hint");
        yield return null;
        Assert.That(mira.GetComponentsInChildren<MiraSticker>(), Has.Length.EqualTo(1));
        var arm = mira.InspectionPivot.Find("Mira/ShoulderL");
        var rest = arm.localRotation;
        MainMenuFlowTests.SaveFrame(player.View, hint, "window", true);
        Assert.That(window.TrySend(out reason), Is.True, reason);
        yield return new WaitForSeconds(.68f);
        Assert.That(Quaternion.Angle(arm.localRotation, rest), Is.InRange(20f, 33f));
        MainMenuFlowTests.SaveFrame(player.View, hint, "farewell", true);
        yield return new WaitUntil(() => !window.IsBusy, System.TimeSpan.FromSeconds(12), () => Assert.Fail("Conveyor stalled"));
        Assert.That(session.Balance, Is.EqualTo(100));
    }

    [UnityTest]
    public IEnumerator ShelfAndPlinthKeepSeparateProgressAcrossReload()
    {
        foreach (var screw in mira.Cover.Screws) mira.Turn(screw, -10000f);
        Assert.That(mira.TryPlace(mira.Cover, false, out var reason), Is.True, reason);
        mira.ShelfDirt.CleanStroke(Vector2.zero, Vector2.one, 2);
        Assert.That(session.TrySaveNow(out reason, leaving: true), Is.True, reason);
        Assert.That(store.TryLoad(out var first, out reason), Is.True, reason);
        Assert.That(first.customer.warehouseDust && first.customer.cleanZones == 16, Is.True);
        yield return Load();
        Assert.That(mira.ShelfDirt.IsClean && !mira.PlinthDirt.IsClean && !mira.FilterDirt.IsClean, Is.True);
        mira.PlinthDirt.CleanStroke(Vector2.zero, Vector2.one, 2);
        Assert.That(session.TrySaveNow(out reason, leaving: true), Is.True, reason);
        yield return Load();
        Assert.That(mira.DirtPatches.Select(p => p.IsClean), Is.EqualTo(new[] { false, false, false, false, true, true }));
        Assert.That(mira.ScrewTray.Count, Is.EqualTo(4));
        Assert.That(mira.CheckCleaning(out _), Is.False);
    }

    [UnityTest]
    public IEnumerator LegacyMiraAtWindowIsReadyWithoutRepeatingWork()
    {
        var id = session.ActiveOrderId;
        Assert.That(session.TrySaveNow(out var reason, leaving: true), Is.True, reason);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "A-001", activeOrder = "A-001", activeReward = 100, activeInstance = id,
            customer = new CustomerRepair
            {
                location = CustomerLocation.Return, cleanZones = 15, assembly = new IntroductionRepair { tested = true }
            }
        }, out reason), Is.True, reason);
        yield return Load();
        Assert.That(session.Transport.IsAtDelivery && session.IsRepairComplete && mira.CheckCleaning(out _), Is.True);
        Assert.That(session.Window.TrySend(out reason), Is.True, reason);
        yield return new WaitUntil(() => !session.Window.IsBusy, System.TimeSpan.FromSeconds(12), () => Assert.Fail("Conveyor stalled"));
        Assert.That(session.Balance, Is.EqualTo(100));
        yield return Load();
        Assert.That(session.TryDeliverOrder(id, out _), Is.False);
        Assert.That(session.Balance, Is.EqualTo(100));
    }

    [UnityTest]
    public IEnumerator PreviousVisitKeepsFilterProgressAndParkedCable()
    {
        // v2 from the original maintenance body. Only the inside and shoulder were clean.
        string id = session.ActiveOrderId;
        // Shut down this session's autosaves before staging a file from another run.
        Assert.That(session.TrySaveNow(out var closing, leaving: true), Is.True, closing);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "A-001", activeOrder = "A-001", activeReward = 100, activeInstance = id,
            customer = new CustomerRepair
            {
                location = CustomerLocation.Workbench, cleanZones = 10, coverParked = true,
                stickerLifted = true, assembly = new IntroductionRepair { disconnected = true }
            }
        }, out var reason), Is.True, reason);
        yield return Load();
        Assert.That(session.ActiveOrderId, Is.EqualTo(id));
        Assert.That(store.TryLoad(out var actual, out reason), Is.True, reason);
        Assert.That(actual.customer.cleanZones & 15, Is.EqualTo(10), "Loaded the wrong checkpoint");
        Assert.That(mira.DirtPatches.Select(p => p.IsClean), Is.EqualTo(new[] { false, true, false, true, true, true }));
        Assert.That(mira.StickerLifted && !mira.Connector.IsConnected && !mira.Cover.IsInstalled, Is.True);
        Assert.That(mira.ScrewTray.Count, Is.EqualTo(4));
        var player = Object.FindAnyObjectByType<PlayerController>();
        yield return EnterBenchWithClick(player);
        var view = player.View;
        var lead = mira.InspectionPivot.Find("Mira/LeadL").GetComponent<MeshFilter>();
        Assert.That(lead.sharedMesh.name, Is.EqualTo("MiraParkedLead"));
        var hint = Object.FindObjectsByType<Text>(FindObjectsInactive.Include).Single(t => t.name == "Hint");
        MainMenuFlowTests.SaveFrame(view, hint, "v2-parked", true);
        yield return PlayInput.Click(view.WorldToScreenPoint(mira.Connector.transform.Find("PlugL").position));
        Assert.That(mira.Connector.IsConnected, Is.True);
        Assert.That(lead.sharedMesh.name, Is.Not.EqualTo("MiraParkedLead"));
        Assert.That(mira.CanPlace(mira.Cover, true, out reason), Is.True, reason);
    }
}
