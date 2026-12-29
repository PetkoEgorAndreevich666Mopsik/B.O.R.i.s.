using UnityEngine;
using UnityEngine.UI;

namespace BORis
{
    // Shared across workshops. Save with the other preferences on Apply.
    public static class GameplaySettings
    {
        const string SensitivityKey = "BORis.Input.Sensitivity";
        const string BenchMotionKey = "BORis.Input.BenchMotion";
        internal const int DefaultBenchMotion = 65;
        const string SubtitlesKey = "BORis.UI.Subtitles";
        const string ScaleKey = "BORis.UI.Scale";
        internal static event System.Action ScaleChanged;

        public static bool EasyLine
        {
            get => PlayerPrefs.GetInt("BORis.Input.EasyLine") == 1;
            set => PlayerPrefs.SetInt("BORis.Input.EasyLine", value ? 1 : 0);
        }

        public static int Sensitivity
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(SensitivityKey, 50), 0, 100);
            set => PlayerPrefs.SetInt(SensitivityKey, Mathf.Clamp(value, 0, 100));
        }

        // Equal travel on either side of the old default halves/doubles the turn.
        // Even at zero the player can still look around and reach the pause menu.
        internal static float TurnMultiplier => Mathf.Pow(2f, (Sensitivity - 50) / 50f);

        public static int BenchMotion
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(BenchMotionKey, DefaultBenchMotion), 0, 100);
            set => PlayerPrefs.SetInt(BenchMotionKey, Mathf.Clamp(value, 0, 100));
        }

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

        // Above 100% reclaim margins and let the existing best-fit labels use
        // spare room. Keep the authored fontSize as the baseline for live changes.
        internal static float DocumentZoom => Mathf.InverseLerp(100, 150, UiScale);
        internal static void FitDocumentText(RectTransform panel, ref int appliedScale)
        {
            int scale = UiScale;
            if (scale == appliedScale) return;
            appliedScale = scale;
            float factor = Mathf.Lerp(1f, 1.22f, DocumentZoom);
            foreach (var label in panel.GetComponentsInChildren<Text>(true))
                if (label.resizeTextForBestFit)
                    label.resizeTextMaxSize = Mathf.RoundToInt(label.fontSize * factor);
        }

        // The fixed rows of buttons must still fit in the same space as their hit targets.
        internal static float BenchScale(float width, float height)
        {
            float baseline = Mathf.Min(Screen.width / width, Screen.height / height);
            return Mathf.Min(baseline * (UiScale / 100f), Mathf.Min(Screen.width / width, Screen.height / 590f));
        }
    }
}
