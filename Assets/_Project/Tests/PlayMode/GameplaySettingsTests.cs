using System.Collections;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class GameplaySettingsTests
{
    readonly InputTestFixture input = new();
    SettingsSnapshot previous;

    [SetUp]
    public void RememberSettings()
    {
        Assert.That(System.Environment.GetEnvironmentVariable("BORIS_SAVE_PATH"), Is.Not.Null.And.Not.Empty);
        input.Setup();
        InputSystem.AddDevice<Mouse>();
        InputSystem.AddDevice<Keyboard>();
        previous = new SettingsSnapshot();
    }

    [UnityTearDown]
    public IEnumerator RestoreSettings()
    {
        previous?.Dispose();
        yield return SceneManager.LoadSceneAsync("main_menu");
        input.TearDown();
    }

    [UnityTest]
    public IEnumerator SensitivityChangesYawAndTextOnlyRepliesFitAtMaximumHudScale()
    {
        GameplaySettings.UiScale = 80;
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        session.Arrival.SkipPrelude();
        yield return null;
        var player = Object.FindAnyObjectByType<PlayerController>();
        var context = player.GetComponentInChildren<ContextHintView>(true);
        var canvas = context.GetComponentInParent<Canvas>();
        var arrival = session.Arrival.transform.Find("Arrival").GetComponent<Canvas>();
        float small = canvas.scaleFactor;
        Assert.That(arrival.scaleFactor, Is.EqualTo(small).Within(.001f));
        GameplaySettings.UiScale = 150;
        yield return null;
        Canvas.ForceUpdateCanvases();
        Assert.That(canvas.scaleFactor / small, Is.EqualTo(150f / 80).Within(.001f));
        Assert.That(arrival.scaleFactor, Is.EqualTo(canvas.scaleFactor).Within(.001f));
        float Yaw(int sensitivity)
        {
            GameplaySettings.Sensitivity = sensitivity;
            var initial = player.transform.rotation;
            player.Tick(Vector2.zero, new Vector2(100, 0));
            return Quaternion.Angle(initial, player.transform.rotation);
        }
        float normal = Yaw(50);
        Assert.That(normal, Is.Positive);
        Assert.That(Yaw(0), Is.EqualTo(normal / 2).Within(.01f));
        Assert.That(Yaw(100), Is.EqualTo(normal * 2).Within(.01f));
        GameplaySettings.Subtitles = false;
        context.PresentSpeech("Мастер · Теперь у меня своя мастерская.");
        var dialogue = canvas.transform.Find("Dialogue");
        Assert.That(dialogue.gameObject.activeInHierarchy, Is.True);
        Canvas.ForceUpdateCanvases();
        foreach (var text in dialogue.GetComponentsInChildren<Text>())
            Assert.That(Mathf.Abs(text.rectTransform.anchoredPosition.x)
                + text.preferredWidth * text.rectTransform.localScale.x / 2,
                Is.LessThan(((RectTransform)dialogue).rect.width / 2));
    }

    [UnityTest]
    public IEnumerator WorkshopHintsKeepTheLastWordAndLeaveTheDriveStandClear()
    {
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        var context = Object.FindAnyObjectByType<PlayerController>().GetComponentInChildren<ContextHintView>(true);
        var panel = (RectTransform)context.transform;
        var hint = context.transform.Find("Hint").GetComponent<Text>();
        foreach (int scale in new[] { 80, 100, 150 })
        {
            GameplaySettings.UiScale = scale;
            yield return null;
            Canvas.ForceUpdateCanvases();
            foreach (bool placing in new[] { false, true })
            {
                string text = placing ? "ЛКМ · Установить в гнездо" : "Вторая рука · шов 43%";
                context.Present(text, amount: placing ? -1 : .43f, immediate: true, atBench: true, clearDriveStand: placing);
                Canvas.ForceUpdateCanvases();
                Assert.That(panel.anchorMin.y, Is.EqualTo(placing ? 1 : 0));
                Assert.That(hint.cachedTextGenerator.characterCountVisible, Is.EqualTo(text.Length), $"Scale {scale}, {text}");
            }
        }
    }

    [UnityTest]
    public IEnumerator RecordedSpeechCanLoseItsCaptionsWithoutInterruptingTheConversation()
    {
        var store = new WorkshopProgressStore(WorkshopProgressStore.CoastalPath, 2);
        Assert.That(store.TryReset(new WorkshopProgress
        {
            version = 2, nextOrder = "boris-introduction", activeOrder = "boris-introduction",
            activeInstance = System.Guid.NewGuid().ToString("N"), hasSolderingStation = true,
            introductionAtWorkbench = true, introductionCleanZones = 7,
            introductionRepair = new IntroductionRepair
            {
                drive = IntroductionDrive.Replacement, powerObserved = true, soldered = true, tested = true
            }
        }, out var reason), Is.True, reason);
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        var session = Object.FindAnyObjectByType<WorkshopSession>();
        var robot = session.ActiveRobot;
        GameplaySettings.Subtitles = false;
        Assert.That(robot.TryTalk(), Is.True, session.SaveStatus);
        yield return new WaitUntil(() => robot.BorisSubtitle.Length > 0, System.TimeSpan.FromSeconds(4),
            () => Assert.Fail("No dialogue at the bench"));
        var line = robot.BorisSubtitle;
        Assert.That(robot.IntroductionHint, Is.Empty);
        Assert.That(robot.HasSpoken, Is.True);
        Assert.That(robot.TalkAnchor.GetComponent<AudioSource>().clip.name, Is.EqualTo("BorisFirstLine"));
        GameplaySettings.Subtitles = true;
        Assert.That(robot.IntroductionHint, Is.EqualTo(line));
        Assert.That(robot.CanTalk, Is.False, "The same conversation should still be running");
    }
}
