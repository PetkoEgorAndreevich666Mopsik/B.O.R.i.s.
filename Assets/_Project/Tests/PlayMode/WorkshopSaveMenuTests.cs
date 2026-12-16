using System.Collections;
using System.IO;
using BORis;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class WorkshopSaveMenuTests
{
    readonly InputTestFixture input = new();
    WorkshopSession session;
    WorkshopSaveMenu menu;

    [UnitySetUp]
    public IEnumerator OpenWorkshop()
    {
        Assert.That(System.Environment.GetEnvironmentVariable("BORIS_SAVE_PATH"), Is.Not.Null.And.Not.Empty);
        input.Setup();
        InputSystem.AddDevice<Keyboard>();
        InputSystem.AddDevice<Mouse>();
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        menu = Object.FindAnyObjectByType<WorkshopSaveMenu>();
        session = Object.FindAnyObjectByType<WorkshopSession>();
        Assert.That(session.IsProgressReady, Is.True, session.SaveStatus);
        session.Arrival.SkipPrelude();
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator CloseWorkshop()
    {
        if (SceneManager.GetActiveScene().name != "main_menu")
            yield return SceneManager.LoadSceneAsync("main_menu");
        Time.timeScale = 1;
        AudioListener.pause = false;
        input.TearDown();
    }

    IEnumerator Tap(Key key)
    {
        var button = Keyboard.current[key];
        PlayInput.Set(button, true);
        yield return new WaitUntil(() => button.isPressed, System.TimeSpan.FromSeconds(2),
            () => Assert.Fail("Missing press " + key));
        yield return null;
        PlayInput.Set(button, false);
        yield return new WaitUntil(() => !button.isPressed, System.TimeSpan.FromSeconds(2),
            () => Assert.Fail("Missing release " + key));
        yield return null;
    }

    static void Click(string name) => ExecuteEvents.Execute(GameObject.Find(name),
        new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
        ExecuteEvents.pointerClickHandler);

    [UnityTest]
    public IEnumerator QuickSaveAndPauseBlockMovementAndPreserveTheCamera()
    {
        yield return Tap(Key.F5);
        var store = new WorkshopProgressStore(session.SavePath, 2);
        Assert.That(store.TryLoad(out var state, out var reason), Is.True, reason);
        Assert.That(state.savedUtcTicks, Is.EqualTo(session.LastSavedUtcTicks).And.Positive);
        Assert.That(GameObject.Find("QuickSaveStatus").GetComponent<Text>().text, Does.Contain("сохранена"));
        var cursor = Cursor.lockState;
        yield return Tap(Key.P);
        Assert.That(menu.IsOpen && AudioListener.pause, Is.True);
        Assert.That(Time.timeScale, Is.Zero);
        Assert.That(Cursor.visible, Is.True);
        var view = Object.FindAnyObjectByType<PlayerController>().View;
        var eye = view.transform.position;
        var rotation = view.transform.rotation;
        double play = session.PlaySeconds;
        yield return Tap(Key.W);
        yield return new WaitForSecondsRealtime(.22f);
        Assert.That(session.PlaySeconds, Is.EqualTo(play));
        Assert.That(view.transform.position, Is.EqualTo(eye));
        Assert.That(view.transform.rotation, Is.EqualTo(rotation));
        Click("SaveWorkshop");
        Assert.That(store.TryLoad(out state, out reason), Is.True, reason);
        Assert.That(state.playSeconds, Is.EqualTo(play).Within(.001));
        MainMenuFlowTests.SaveFrame(view, GameObject.Find("Pause/C-07/SaveStatus")
            .GetComponent<Text>(), "pause", true);
        yield return Tap(Key.Escape);
        Assert.That(menu.IsOpen || AudioListener.pause, Is.False);
        Assert.That(Time.timeScale, Is.EqualTo(1));
        Assert.That(Cursor.lockState, Is.EqualTo(cursor));
        yield return Tap(Key.P);
        Click("ResumeWorkshop");
        yield return null;
        Assert.That(menu.IsOpen, Is.False);
    }

    [UnityTest]
    public IEnumerator UnreadableSaveCanReturnToMenuWithoutOverwritingIt()
    {
        string path = session.SavePath;
        yield return SceneManager.LoadSceneAsync("main_menu");
        var store = new WorkshopProgressStore(path, 2);
        Assert.That(store.TryReset("missing-order", out var reason), Is.True, reason);
        var original = File.ReadAllBytes(path);
        yield return SceneManager.LoadSceneAsync("CoastalWorkshop");
        yield return null;
        Assert.That(Object.FindAnyObjectByType<WorkshopSession>().IsProgressReady, Is.False);
        yield return Tap(Key.P);
        Assert.That(GameObject.Find("SaveWorkshop").GetComponent<Button>().interactable, Is.False);
        Assert.That(GameObject.Find("SaveAndLeave").GetComponentInChildren<Text>().text, Does.Contain("без сохранения"));
        Click("SaveAndLeave");
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "main_menu",
            System.TimeSpan.FromSeconds(15), () => Assert.Fail("An unloaded workshop could not be closed"));
        Assert.That(File.ReadAllBytes(path), Is.EqualTo(original));
    }

    [UnityTest]
    public IEnumerator SaveAndLeaveRequiresSuccessfulWriteAndAllowsRetry()
    {
        yield return Tap(Key.F5);
        yield return Tap(Key.P);
        Assert.That(menu.IsOpen, Is.True, "Open before the file lock");
        var saved = File.ReadAllBytes(session.SavePath);
        using (new FileStream(session.SavePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Click("SaveAndLeave");
        yield return null;
        Assert.That(menu.IsOpen, Is.True);
        Assert.That(GameObject.Find("Pause/C-07/SaveStatus").GetComponent<Text>().text, Does.Contain("Не удалось"));
        Assert.That(File.ReadAllBytes(session.SavePath), Is.EqualTo(saved));
        Click("SaveAndLeave");
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "main_menu",
            System.TimeSpan.FromSeconds(15), () => Assert.Fail("Could not return to the main menu"));
        yield return null;
        Assert.That(AudioListener.pause, Is.False);
        Assert.That(Time.timeScale, Is.EqualTo(1));
        Assert.That(WorkshopProfiles.LastSlot, Is.EqualTo(1));
    }
}
