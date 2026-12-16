using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

internal static class PlayInput
{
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
