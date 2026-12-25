using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class TerminalSupplyTests
{
    const string Menu = "Assets/_Project/Scenes/main_menu.unity";

    static IEnumerator Restore(string nextOrder)
    {
        yield return SceneManager.LoadSceneAsync(Menu);
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        var saved = new WorkshopProgress
        {
            version = 2, nextOrder = nextOrder, hasSolderingStation = true,
            coast = new CoastalWeather.State { started = true, hour = 10 },
            arrival = new FirstArrival.State { visited = true, caseOpen = true, tabletTaken = true, connected = true }
        };
        Assert.That(store.TryReset(saved, out var reason), Is.True, reason);
        Object.FindAnyObjectByType<MainMenu>().ContinueIntroduction();
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "CoastalWorkshop",
            System.TimeSpan.FromSeconds(20), () => Assert.Fail("Workshop did not load"));
        yield return null;
    }

    [UnityTest]
    public IEnumerator DispatchUsesIndependentPowerAndQueueRestoresShop()
    {
        yield return Restore("boris-introduction");
        var window = Object.FindAnyObjectByType<ServiceWindow>();
        var shop = window.GetComponentInChildren<EquipmentShop>();
        var notice = window.transform.Find("WindowDisplay/Terminal fault").GetComponent<Text>();
        Assert.That(notice.enabled && notice.text.Contains("НЕИСПРАВЕН"), Is.True);
        Assert.That(window.TerminalReady, Is.False);
        Assert.That(shop.Open(Object.FindAnyObjectByType<InteractionController>()), Is.False);
        Assert.That(shop.IsOpen, Is.False);
        var view = Object.FindAnyObjectByType<PlayerController>().View;
        view.transform.position = window.transform.TransformPoint(1.01f, 1.63f, 2.13f);
        view.transform.LookAt(window.transform.TransformPoint(1.38f, 1.54f, .37f));
        MainMenuFlowTests.SaveFrame(view, notice, "terminal-fault");
        float before = window.transform.Find("Terminal supply/Supply plug").localPosition.z;
        Assert.That(window.TrySend(out var reason), Is.True, reason);
        Assert.That(window.Phase, Is.EqualTo(ServiceWindowPhase.Arriving));
        Assert.That(window.TerminalReady, Is.False);

        yield return Restore("A-001");
        window = Object.FindAnyObjectByType<ServiceWindow>();
        Assert.That(window.TerminalReady, Is.True);
        Assert.That(window.transform.Find("WindowDisplay/Terminal fault").GetComponent<Text>().enabled, Is.False);
        Assert.That(window.transform.Find("Terminal supply/Supply plug").localPosition.z, Is.LessThan(before - .04f));
        shop = window.GetComponentInChildren<EquipmentShop>();
        Assert.That(shop.Open(Object.FindAnyObjectByType<InteractionController>()), Is.True);
        shop.Hide();
        yield return SceneManager.LoadSceneAsync(Menu);
    }
}
