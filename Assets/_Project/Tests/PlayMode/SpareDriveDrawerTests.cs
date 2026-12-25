#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using BORis;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class SpareDriveDrawerTests
{
    readonly InputTestFixture input = new();
    float previousTimeScale;
    WorkshopSession session;
    Workbench bench;
    SpareDriveDrawer drawer;
    RobotRepair Bob => session.ActiveRobot;
    RepairPart Spare => Bob.GetComponentsInChildren<RepairPart>(true)
        .Single(p => p.Kind == RepairPartKind.Drive && !p.WasInitiallyInstalled);

    [SetUp]
    public void Prepare()
    {
        previousTimeScale = Time.timeScale;
        Time.timeScale = 1f;
        input.Setup();
        InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
    }

    [UnityTearDown]
    public IEnumerator Cleanup()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/main_menu.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        input.TearDown();
        Time.timeScale = previousTimeScale;
    }

    internal static void SeedBob(SpareDriveLocation location)
    {
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "B-001", activeOrder = "B-001",
            activeInstance = System.Guid.NewGuid().ToString("N"), activeReward = 120,
            spareDrive = location, customer = new CustomerRepair { location = CustomerLocation.Workbench }
        }, out var reason), Is.True, reason);
    }

    IEnumerator Load()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/CoastalWorkshop.unity",
            new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        yield return null;
        session = Object.FindAnyObjectByType<WorkshopSession>();
        bench = Object.FindAnyObjectByType<Workbench>();
        drawer = Object.FindAnyObjectByType<SpareDriveDrawer>();
        Assert.That(session.IsProgressReady && session.RequiresSpareDrive && bench.HasRobot, Is.True, session.SaveStatus);
        Assert.That(drawer, Is.Not.Null);
    }

    internal static IEnumerator AimAt(PlayerController player, Collider target)
    {
        var body = player.GetComponent<CharacterController>();
        body.enabled = false;
        player.transform.position = target.GetComponentInParent<Workbench>().transform.TransformPoint(1.03f, .035f, -2.15f);
        body.enabled = true;
        MainMenuFlowTests.LookAt(player, target.bounds.center);
        yield return null;
        yield return null;
        var eye = player.View.transform;
        Assert.That(Physics.Raycast(eye.position, eye.forward, out var hit, 3f, ~(1 << player.gameObject.layer),
            QueryTriggerInteraction.Ignore), Is.True);
        Assert.That(hit.collider, Is.EqualTo(target), $"Blocked by {hit.collider.name} at {hit.point}");
        Assert.That(player.GetComponent<InteractionController>().CanInteract, Is.True);
    }

    [UnityTest]
    public IEnumerator ClickDrawerTakeReturnAndReloadWithoutDuplicatingDrive()
    {
        SeedBob(SpareDriveLocation.Drawer);
        yield return Load();
        Assert.That(Bob.CanMove(Spare, out _), Is.False);
        var player = Object.FindAnyObjectByType<PlayerController>();
        var pull = drawer.GetComponents<Collider>().Single(c => c.enabled);
        yield return AimAt(player, pull);
        yield return PlayInput.Click();
        yield return new WaitForSeconds(.45f);
        var pocket = drawer.GetComponents<Collider>().Single(c => c.enabled && c != pull);
        yield return AimAt(player, pocket);
        var model = drawer.transform.Find("ПР-2");
        Assert.That(model.GetComponentsInChildren<MeshRenderer>(), Is.Not.Empty);
        Assert.That(model.GetComponentInChildren<RepairPart>(), Is.Null);
        Assert.That(model.Find("DriveLid/Пломба").gameObject.activeInHierarchy, Is.True);
        Assert.That(model.GetComponentInChildren<Collider>(), Is.Null);
        var part = Spare;
        for (int i = 0; i < 3; i++)
        {
            yield return PlayInput.Click();
            yield return new WaitForSeconds(.55f);
            bool taken = i % 2 == 0;
            Assert.That(session.SpareDriveOnBench, Is.EqualTo(taken), session.SaveStatus);
            Assert.That(Bob.CanMove(part, out _), Is.EqualTo(taken));
            Assert.That(model.gameObject.activeSelf, Is.EqualTo(!taken));
            Assert.That(Spare, Is.SameAs(part));
            Assert.That(bench.IsOccupied, Is.False, "A drawer click must not enter the repair camera.");
        }
        yield return Load();
        Assert.That(session.SpareDriveOnBench && Bob.CanMove(Spare, out _), Is.True);
        Assert.That(session.Balance + session.PaymentDue, Is.Zero);
    }

    [UnityTest]
    public IEnumerator FailedMoveLeavesStockInPlaceAndInterruptedRetryResumesOnBench()
    {
        SeedBob(SpareDriveLocation.Drawer);
        yield return Load();
        var pull = drawer.GetComponents<Collider>().Single(c => c.enabled);
        Assert.That(drawer.Interact(pull, out _), Is.True);
        yield return new WaitForSeconds(.45f);
        var well = drawer.GetComponents<Collider>().Single(c => c.enabled && c != pull);
        using (new FileStream(session.SavePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.That(drawer.Interact(well, out string error), Is.False);
            Assert.That(error, Does.Contain("сохранить"));
        }
        Assert.That(Bob.CanMove(Spare, out _) || session.SpareDriveOnBench, Is.False);
        Assert.That(drawer.Interact(well, out string reason), Is.True, reason);
        Assert.That(drawer.Interact(well, out _), Is.False, "Do not start a second transfer during pickup.");
        yield return Load();
        Assert.That(session.SpareDriveOnBench && Bob.CanMove(Spare, out _), Is.True);
        Assert.That(Bob.GetComponentsInChildren<RepairPart>().Count(p => !p.WasInitiallyInstalled), Is.EqualTo(1));
    }

    [UnityTest]
    public IEnumerator EmptyDrawerAndResetCannotGrantAnUnpaidDrive()
    {
        SeedBob(SpareDriveLocation.None);
        yield return Load();
        Assert.That(session.TryMoveSpareDrive(true, out _), Is.False);
        Assert.That(Bob.CanMove(Spare, out _), Is.False);
        Assert.That(bench.ResetRobot(), Is.Not.Null);
        // Let Unity finish removing the old assembly before another transport or scene unload.
        yield return null;
        Assert.That(Bob.CanMove(Spare, out _), Is.False);
        bench.PositionRobot(session.Transport.Reception);
        bench.PositionRobot(null);
        Assert.That(Bob.CanMove(Spare, out _), Is.False);
    }

    [UnityTest]
    public IEnumerator StutteringObservationSurvivesDisassemblyAndNewDrivePassesAfterReload()
    {
        SeedBob(SpareDriveLocation.Bench);
        yield return Load();
        Assert.That(Bob.RunTest(out string reason), Is.True, reason);
        yield return new WaitUntil(() => !Bob.IsTesting, System.TimeSpan.FromSeconds(5),
            () => Assert.Fail("Initial arm test timed out"));
        yield return null;
        yield return Load();
        Assert.That(Bob.TestResult, Is.EqualTo(RobotTestResult.Faulty));
        Remove(Bob.Cover);
        Assert.That(Bob.ToggleConnection(Bob.Connector, out reason), Is.True, reason);
        Remove(Bob.InstalledDrive);
        yield return null;
        yield return Load();
        Assert.That(Bob.LastArmObservation, Is.EqualTo(ArmObservation.Stuttering));
        Assert.That(Bob.TestResult, Is.EqualTo(RobotTestResult.NotTested));
        Assert.That(Bob.ScrewTray.Count, Is.EqualTo(6));
        Install(Spare);
        Assert.That(session.TryMoveSpareDrive(false, out _), Is.False);
        Assert.That(Bob.ToggleConnection(Bob.Connector, out reason), Is.True, reason);
        Install(Bob.Cover);
        Assert.That(Bob.RunTest(out reason), Is.True, reason);
        yield return new WaitUntil(() => !Bob.IsTesting, System.TimeSpan.FromSeconds(5),
            () => Assert.Fail("Arm test with installed spare timed out"));
        yield return null;
        yield return Load();
        Assert.That(Bob.InstalledDrive, Is.SameAs(Spare));
        Assert.That(Bob.TestResult, Is.EqualTo(RobotTestResult.Passed));
        Assert.That(Bob.LastArmObservation, Is.EqualTo(ArmObservation.FullMovement));
        Assert.That(Bob.ScrewTray.Count, Is.Zero);

        void Remove(RepairPart part)
        {
            foreach (var screw in part.Screws) Bob.Turn(screw, -10000f);
            Assert.That(Bob.TryPlace(part, false, out string why), Is.True, why);
        }
        void Install(RepairPart part)
        {
            Assert.That(Bob.TryPlace(part, true, out string why), Is.True, why);
            foreach (var screw in part.Screws)
            {
                Assert.That(Bob.TryInsertScrew(screw, out why), Is.True, why);
                Bob.Turn(screw, 10000f);
            }
        }
    }
}
#endif
