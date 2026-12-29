using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

internal static class PlayInput
{
    // Legacy drag fixtures replay a press followed by a release, regardless of
    // the player's saved preference or the last batch of two-click tests.
    public static Action UseHoldMode()
    {
        const string key = "BORis.Input.ToggleHold";
        int previous = PlayerPrefs.GetInt(key, -1);
        PlayerPrefs.SetInt(key, 0);
        return () =>
        {
            if (previous < 0) PlayerPrefs.DeleteKey(key);
            else PlayerPrefs.SetInt(key, previous);
        };
    }

    // Partial-turn tests measure the stroke after the approach, which can
    // start at the tray or partway through a return.
    public static WaitUntil WaitForThread(BORis.ScrewdriverTool driver) =>
        new WaitUntil(() => driver.IsTurning && driver.ActionProgress >= .03f, TimeSpan.FromSeconds(2),
            () => NUnit.Framework.Assert.Fail("Driver did not engage the thread"));

    public static System.Collections.IEnumerator WaitForPlacement(BORis.InteractionController input)
    {
        yield return new WaitUntil(() => !input.IsPlacingPart, TimeSpan.FromSeconds(3),
            () => NUnit.Framework.Assert.Fail("Part did not finish seating"));
    }

    // Apply each simulated control change once in the gameplay frame. Editor events between
    // test coroutine steps can't consume the press before MonoBehaviour.Update sees it.
    static void NextFrame(Action send)
    {
        InputSystem.onAfterUpdate += Apply;
        void Apply()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            InputSystem.onAfterUpdate -= Apply;
            send();
        }
    }

    public static void Set(ButtonControl button, bool pressed) => NextFrame(() =>
    {
        using (DeltaStateEvent.From(button, out var change))
        {
            button.WriteValueIntoEvent(pressed ? 1f : 0f, change);
            InputState.Change(button.device, change);
        }
    });

    public static void Move(Mouse mouse, Vector2 position) =>
        NextFrame(() => InputState.Change(mouse.position, position));

    // Pick up / put down and start / end a stroke are distinct actions in toggle mode.
    public static System.Collections.IEnumerator Gesture(bool start, Vector2? point = null)
    {
        if (BORis.SettingsMenu.ToggleHoldEnabled)
        {
            yield return Click(point);
            yield break;
        }
        if (point.HasValue)
        {
            Move(Mouse.current, point.Value);
            yield return null;
            yield return null;
        }
        Set(Mouse.current.leftButton, start);
        yield return null;
        yield return null;
    }

    public static System.Collections.IEnumerator Click(Vector2? point = null)
    {
        var mouse = Mouse.current;
        if (point.HasValue)
        {
            Move(mouse, point.Value);
            yield return null;
        }
        Set(mouse.leftButton, true);
        yield return null;
        yield return null;
        Set(mouse.leftButton, false);
        yield return null;
        yield return null;
    }
}
