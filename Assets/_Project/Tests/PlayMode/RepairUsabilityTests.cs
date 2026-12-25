using System.Collections;
using System.Linq;
using System.Reflection;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class RepairUsabilityTests
{
    readonly InputTestFixture input = new();
    Workbench bench;
    RobotRepair robot;
    PlayerController player;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        input.Setup();
        InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/RepairPrototype.unity");
        player = Object.FindAnyObjectByType<PlayerController>();
        player.GetComponent<InteractionController>().enabled = false;
        bench = Object.FindAnyObjectByType<Workbench>();
        robot = bench.Robot;
        yield return null;
    }

    [UnityTest, Category("RepairUsability")]
    public IEnumerator SwingDoorOpensAwayFromBothSidesAndStillCloses()
    {
        var root = new GameObject("Swing test");
        root.transform.SetPositionAndRotation(Vector3.up * 20f, Quaternion.Euler(0f, 37f, 0f));
        var leaf = new GameObject("Door");
        leaf.SetActive(false);
        leaf.transform.SetParent(root.transform, false);
        var panel = leaf.AddComponent<BoxCollider>();
        panel.center = Vector3.right * .55f;
        panel.size = new Vector3(1.1f, 2f, .1f);
        var door = leaf.AddComponent<WorkshopDoor>();
        typeof(WorkshopDoor).GetField("openAngle", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(door, 90f);
        leaf.SetActive(true);
        var body = player.GetComponent<CharacterController>();
        foreach (float side in new[] { 1f, -1f })
        {
            body.enabled = false;
            body.transform.position = root.transform.TransformPoint(new Vector3(.55f, 0f, side * 1.4f)) - body.center;
            body.enabled = true;
            Physics.SyncTransforms();
            Assert.That(door.TryToggle(body), Is.True);
            yield return new WaitForSeconds(.65f);
            Assert.That(door.OpenFraction, Is.EqualTo(1f));
            Vector3 center = root.transform.InverseTransformPoint(panel.transform.TransformPoint(panel.center));
            Assert.That(center.z * side, Is.LessThan(-.4f));
            body.enabled = false;
            body.transform.position = root.transform.TransformPoint(new Vector3(.45f, 0f, -.45f * side)) - body.center;
            body.enabled = true;
            Physics.SyncTransforms();
            Vector3 standing = body.transform.position;
            Assert.That(door.TryToggle(body), Is.True);
            yield return new WaitForSeconds(.65f);
            Assert.That(door.OpenFraction, Is.GreaterThan(.05f), "The leaf must stop before it hits the player.");
            Assert.That(body.transform.position, Is.EqualTo(standing));
            body.enabled = false;
            body.transform.position = root.transform.TransformPoint(new Vector3(.55f, 0f, side * 1.4f)) - body.center;
            body.enabled = true;
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.65f);
            Assert.That(door.OpenFraction, Is.Zero);
        }
        Object.Destroy(root);
    }

    [UnityTest, Category("RepairUsability")]
    public IEnumerator CleaningThresholdFinishesMaskAndDisplaysOneHundredPercent()
    {
        var patch = robot.DirtPatches.First(p => !p.RequiresOpenCover);
        for (int row = 0; row <= 100 && !patch.IsClean; row++)
            patch.CleanStroke(new Vector2(0f, row / 100f), new Vector2(1f, row / 100f), .015f);
        Assert.That(patch.IsClean, Is.True);
        Assert.That(patch.Cleanliness, Is.EqualTo(1f));
        Assert.That(patch.Mask.GetPixels32().All(pixel => pixel.a == 0), Is.True);
        yield return null;
    }

    [UnityTest, Category("RepairUsability")]
    public IEnumerator ExteriorCleaningLeadsToScrewsThenCoverThenHiddenDirt()
    {
        var order = ScriptableObject.CreateInstance<OrderDefinition>();
        typeof(OrderDefinition).GetField("requiresCleaning", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(order, true);
        foreach (var patch in robot.DirtPatches.Where(p => !p.RequiresOpenCover))
            patch.CleanStroke(Vector2.zero, Vector2.one, 10f);
        Assert.That(RepairHUD.CleaningAmount(robot), Is.EqualTo(2f / 3f).Within(.01f));
        Transform Next() => RepairHintTarget.Resolve(robot, order, null, bench.DriveStand, bench.TestButton.transform);
        Assert.That(Next().GetComponent<ScrewFastener>(), Is.Not.Null);
        Assert.That(RepairHintTarget.Describe(robot, Next(), true), Does.Contain("Убрать щётку"));
        foreach (var screw in robot.Cover.Screws) robot.Turn(screw, -10000f);
        Assert.That(Next(), Is.SameAs(robot.Cover.transform));
        Assert.That(robot.TryPlace(robot.Cover, false, out string reason), Is.True, reason);
        Assert.That(Next().GetComponent<DirtPatch>().RequiresOpenCover, Is.True);
        Object.Destroy(order);
        yield return null;
    }

    [UnityTest, Category("RepairUsability")]
    public IEnumerator FixedInspectionFramesVisualCenterAndDoesNotJumpWhenCoverComesOff()
    {
        var renderers = robot.InspectionPivot.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
        Bounds bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        Assert.That(bench.Enter(player.View), Is.True);
        for (float time = 0f; time < 1.5f; time += Time.unscaledDeltaTime)
        {
            bench.UpdateView(Vector2.zero, 0f);
            yield return null;
        }
        bounds = renderers[0].bounds;
        foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
        var point = player.View.WorldToViewportPoint(bounds.center);
        Assert.That(point.y, Is.EqualTo(.5f).Within(.12f));
        Vector3 position = player.View.transform.position;
        Quaternion rotation = player.View.transform.rotation;
        foreach (var screw in robot.Cover.Screws) robot.Turn(screw, -10000f);
        Assert.That(robot.TryPlace(robot.Cover, false, out _), Is.True);
        bench.Focus(null);
        for (float time = 0f; time < .6f; time += Time.unscaledDeltaTime)
        {
            bench.UpdateView(Vector2.zero, 0f);
            yield return null;
        }
        Assert.That(Vector3.Distance(position, player.View.transform.position), Is.LessThan(.02f));
        Assert.That(Quaternion.Angle(rotation, player.View.transform.rotation), Is.LessThan(.2f));
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        bench.Exit();
        var scene = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(SceneManager.CreateScene("Usability cleanup"));
        yield return SceneManager.UnloadSceneAsync(scene);
        input.TearDown();
    }

    [UnityTest, Category("RepairUsability")]
    public IEnumerator StalledRepairWaitsForExplicitHelp()
    {
        var interaction = player.GetComponent<InteractionController>();
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(InteractionController).GetField("robot", fields).SetValue(interaction, robot);
        typeof(InteractionController).GetField("activeWorkbench", fields).SetValue(interaction, bench);
        var hud = Object.FindAnyObjectByType<RepairHUD>();
        var highlight = (RepairHintView)typeof(RepairHUD).GetField("hintHighlight", fields).GetValue(hud);
        Assert.That(highlight, Is.Not.Null);
        hud.Show(interaction);
        Assert.That(highlight.Target, Is.Null);
        for (float time = 0f; time < 4.3f; time += Time.unscaledDeltaTime)
        {
            hud.Show(interaction);
            yield return null;
        }
        Assert.That(highlight.Target, Is.Null, "Thinking time must never reveal a repair target.");
        Assert.That(hud.IsHelpOpen, Is.False);
        robot.DirtPatches[0].CleanStroke(Vector2.zero, Vector2.one, 10f);
        hud.Show(interaction);
        Assert.That(highlight.Target, Is.Null, "Active progress should dismiss automatic guidance.");
        typeof(RepairHUD).GetField("showHelp", fields).SetValue(hud, true);
        typeof(InteractionController).GetProperty("HeldPart").SetValue(interaction, robot.Cover);
        hud.Show(interaction);
        Assert.That(highlight.Target, Is.Not.Null, "Explicit help must stay available while inspecting a part.");
    }

}
