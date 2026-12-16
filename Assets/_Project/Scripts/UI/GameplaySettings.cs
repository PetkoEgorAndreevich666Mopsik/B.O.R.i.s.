using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    // Shared across workshops. Save with the other preferences on Apply.
    public static class GameplaySettings
    {
        const string SensitivityKey = "BORis.Input.Sensitivity";
        const string SubtitlesKey = "BORis.UI.Subtitles";
        const string ScaleKey = "BORis.UI.Scale";
        internal static event System.Action ScaleChanged;

        public static int Sensitivity
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(SensitivityKey, 50), 0, 100);
            set => PlayerPrefs.SetInt(SensitivityKey, Mathf.Clamp(value, 0, 100));
        }

        // Equal travel on either side of the old default halves/doubles the turn.
        // Even at zero the player can still look around and reach the pause menu.
        internal static float TurnMultiplier => Mathf.Pow(2f, (Sensitivity - 50) / 50f);

        public static bool Subtitles
        {
            get => PlayerPrefs.GetInt(SubtitlesKey, 1) != 0;
            set => PlayerPrefs.SetInt(SubtitlesKey, value ? 1 : 0);
        }

        public static int UiScale
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(ScaleKey, 100), 80, 150);
            set
            {
                PlayerPrefs.SetInt(ScaleKey, Mathf.Clamp(value, 80, 150));
                ScaleChanged?.Invoke();
            }
        }

        internal static void ScaleHud(CanvasScaler scaler)
        {
            if (scaler == null) return;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = new Vector2(1280, 720) * (100f / UiScale);
        }

        // Tablet, terminal and card already fill the available height. Leave the
        // buttons on screen at large scales and honour a smaller size on request.
        internal static float DocumentScale => Mathf.Min(1f, UiScale / 100f);

        // The fixed rows of buttons must still fit in the same space as their hit targets.
        internal static float BenchScale(float width, float height)
        {
            float baseline = Mathf.Min(Screen.width / width, Screen.height / height);
            return Mathf.Min(baseline * (UiScale / 100f), Mathf.Min(Screen.width / width, Screen.height / 590f));
        }
    }
}
