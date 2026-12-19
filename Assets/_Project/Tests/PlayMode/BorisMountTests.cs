using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class BorisMountTests
{
    static readonly int[] TurnRates = { 420, 1200 };

    [UnityTest]
    public IEnumerator DiagonalPickupLeavesRoomToRotateBorisPastTheLampSwitch([ValueSource(nameof(TurnRates))] int rate)
    {
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "boris-introduction", activeOrder = "boris-introduction",
            activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true
        }, out var reason), Is.True, reason);
        Object.FindAnyObjectByType<MainMenu>().ContinueIntroduction();
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "CoastalWorkshop",
            System.TimeSpan.FromSeconds(20), () => Assert.Fail("Workshop did not load"));
        yield return null;
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        var player = Object.FindAnyObjectByType<PlayerController>();
        player.GetComponent<InteractionController>().enabled = false;
        player.GetComponent<CharacterController>().enabled = false;
        var robot = session.ActiveRobot;
        var transport = session.Transport;
        var mat = GameObject.Find("ServiceMat").GetComponent<Collider>();
        var start = session.Window.SendButton.bounds.center + session.Window.transform.forward * 1.6f;
        start.y = 1.65f;
        Vector3 end = mat.bounds.center + new Vector3(0, .6f, -1.45f);
        Collider shell = null;
        foreach (var c in robot.InspectionPivot.GetComponentsInChildren<Collider>())
            if (c.enabled && !c.isTrigger && (!shell || c.bounds.size.sqrMagnitude > shell.bounds.size.sqrMagnitude)) shell = c;
        var heading = shell.bounds.center - start;
        int previous = Time.captureFramerate;
        try
        {
            // At a fine time step the previous path trapped the leading corner
            // against the switch with 37 degrees of rotation still outstanding.
            Time.captureFramerate = rate;
            yield return null;
            Assert.That(transport.TryPickUp(out reason), Is.True, reason);
            for (int i = 0; i < 3 + Mathf.CeilToInt(.15f * rate); i++)
            {
                Vector3 eye = i < 3 ? start : end;
                player.View.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(heading));
                if (i >= 3) transport.PreviewDrop(new Ray(eye, heading), 3);
                transport.Follow(player.View);
                yield return null;
            }
            heading = mat.bounds.center - Vector3.forward * .2f - end;
            player.View.transform.rotation = Quaternion.LookRotation(heading);
            var hover = mat.GetComponentInParent<Workbench>().transform.position + Vector3.up * .085f;
            for (int i = 0; i < 1.2f * rate && Vector3.Distance(robot.transform.position, hover) > .015f; i++)
            {
                transport.PreviewDrop(new Ray(end, heading), 3);
                transport.Follow(player.View);
                yield return null;
            }
            Assert.That(Vector3.Distance(robot.transform.position, hover), Is.LessThan(.02f));
            Assert.That(Quaternion.Angle(robot.transform.rotation, Quaternion.identity), Is.LessThan(1));
        }
        finally
        {
            Time.captureFramerate = previous;
            transport.CancelCarry();
        }
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
    }

    [UnityTest]
    public IEnumerator ContinueShowsOnlyEmptyBearingAndUnfinishedSeam()
    {
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
        var saved = new WorkshopProgress
        {
            version = 2, nextOrder = "boris-introduction", activeOrder = "boris-introduction",
            activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true,
            introductionAtWorkbench = true, introductionCleanZones = 7,
            introductionRepair = new IntroductionRepair
            {
                drive = IntroductionDrive.Replacement, powerObserved = true, soldered = true,
                tested = true, spoken = true, seatedLimbs = 3, weldedLimbs = 1
            }
        };
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(saved, out string reason), Is.True, reason);
        Object.FindAnyObjectByType<MainMenu>().ContinueIntroduction();
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "CoastalWorkshop",
            System.TimeSpan.FromSeconds(20), () => Assert.Fail("Workshop did not load"));
        yield return null;
        var robot = Object.FindAnyObjectByType<WorkshopSession>().ActiveRobot;
        Assert.That(robot.SeatedLimbs, Is.EqualTo(3));
        Assert.That(robot.WeldedLimbs, Is.EqualTo(1));
        var mounts = robot.GetComponentsInChildren<BorisMount>();
        Assert.That(mounts, Has.Length.EqualTo(3));
        foreach (var mount in mounts)
        {
            var seam = mount.Seam;
            Assert.That(seam.GetComponent<Collider>().enabled, Is.EqualTo(!mount.Welded), mount.Label);
            Assert.That(seam.Find("Open bearing").gameObject.activeInHierarchy, Is.EqualTo(!mount.Seated), mount.Label);
            Assert.That(seam.Find("Weld guide").gameObject.activeInHierarchy,
                Is.EqualTo(mount.Seated && !mount.Welded), mount.Label);
            if (mount.Welded) Assert.That(seam.GetComponentsInChildren<Renderer>(), Is.Empty, mount.Label);
        }
        yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/main_menu.unity");
    }
}
