using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class BorisMountTests
{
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
