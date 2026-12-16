using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace BORis
{
    // A draft is shared across tabs, never across playthroughs or open dialogs.
    internal sealed class WorkshopSettings
    {
        const string Display = "BORis.Display.";
        internal const string Hold = "BORis.Input.ToggleHold";
        static readonly string[] Channels = { "Volume", "Music", "Effects", "Ambience", "Voices" };
        internal static readonly int[] FrameRates = { 30, 60, 120, -1 };
        internal readonly float[] volume = { 1, 1, 1, 1, 1 };
        internal int mode, quality = 2, fps = 3, brightness = 50, sensitivity = 50, scale = 100;
        internal bool sync, toggle, subtitles = true, hints = true;
        internal Vector2Int size;

        internal static List<Vector2Int> Sizes()
        {
            var sizes = new List<Vector2Int>();
            foreach (Resolution option in Screen.resolutions)
            {
                var size = new Vector2Int(option.width, option.height);
                if (!sizes.Contains(size)) sizes.Add(size);
            }
            var current = new Vector2Int(Screen.width, Screen.height);
            if (!sizes.Contains(current)) sizes.Add(current);
            return sizes;
        }

        internal static WorkshopSettings Defaults() => new()
        {
            size = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height)
        };

        internal static WorkshopSettings Read()
        {
            var value = new WorkshopSettings();
            var requested = new Vector2Int(PlayerPrefs.GetInt(Display + "Width"), PlayerPrefs.GetInt(Display + "Height"));
            var currentMode = Screen.fullScreenMode == FullScreenMode.Windowed ? 2 :
                Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen ? 1 : 0;
            value.size = Sizes().Contains(requested) ? requested : new Vector2Int(Screen.width, Screen.height);
            value.mode = Mathf.Clamp(PlayerPrefs.GetInt(Display + "Mode", currentMode), 0, 2);
            value.quality = Mathf.Clamp(PlayerPrefs.GetInt(Display + "Quality", 2), 0, 2);
            value.fps = Mathf.Clamp(PlayerPrefs.GetInt(Display + "Cap", 3), 0, 3);
            value.sync = PlayerPrefs.GetInt(Display + "Sync") == 1;
            value.brightness = Mathf.Clamp(PlayerPrefs.GetInt(Display + "Brightness", 50), 0, 100);
            for (int i = 0; i < Channels.Length; i++)
                value.volume[i] = Mathf.Clamp01(PlayerPrefs.GetFloat("BORis.Audio." + Channels[i], 1));
            value.toggle = SettingsMenu.ToggleHoldEnabled;
            value.sensitivity = GameplaySettings.Sensitivity;
            value.scale = GameplaySettings.UiScale;
            value.subtitles = GameplaySettings.Subtitles;
            value.hints = RepairHUD.ShowControlHints;
            return value;
        }

        internal void Commit()
        {
            PlayerPrefs.SetInt(Display + "Width", size.x);
            PlayerPrefs.SetInt(Display + "Height", size.y);
            PlayerPrefs.SetInt(Display + "Mode", mode);
            PlayerPrefs.SetInt(Display + "Quality", quality);
            PlayerPrefs.SetInt(Display + "Cap", fps);
            PlayerPrefs.SetInt(Display + "Sync", sync ? 1 : 0);
            PlayerPrefs.SetInt(Display + "Brightness", brightness);
            for (int i = 0; i < Channels.Length; i++)
                PlayerPrefs.SetFloat("BORis.Audio." + Channels[i], volume[i]);
            PlayerPrefs.SetInt(Hold, toggle ? 1 : 0);
            GameplaySettings.Sensitivity = sensitivity;
            GameplaySettings.UiScale = scale;
            GameplaySettings.Subtitles = subtitles;
            RepairHUD.ShowControlHints = hints;
            Apply();
        }

        internal void Preview()
        {
            WorkshopMix.Apply(volume[0], volume[1], volume[2], volume[3], volume[4]);
            SetBrightness(brightness);
        }

        static UniversalRenderPipelineAsset original, runtime;
        static Image filter;

        internal void Apply()
        {
            Preview();
            if (PlayerPrefs.HasKey(Display + "Width") && !Application.isEditor)
                Screen.SetResolution(size.x, size.y, mode switch {
                    1 => FullScreenMode.ExclusiveFullScreen, 2 => FullScreenMode.Windowed, _ => FullScreenMode.FullScreenWindow });
            QualitySettings.vSyncCount = sync ? 1 : 0;
            Application.targetFrameRate = sync ? -1 : FrameRates[fps];
            if (original == null) original = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (original == null) return;
            if (quality == 2)
            {
                if (runtime != null) RestorePipeline();
                return;
            }
            if (runtime == null)
            {
                runtime = Object.Instantiate(original);
                runtime.hideFlags = HideFlags.DontSave;
                QualitySettings.renderPipeline = runtime;
                Application.quitting += RestorePipeline;
            }
            runtime.renderScale = original.renderScale * (quality == 1 ? .85f : .7f);
            runtime.shadowDistance = original.shadowDistance * (quality == 1 ? .7f : .4f);
        }

        static void RestorePipeline()
        {
            QualitySettings.renderPipeline = original;
            Object.Destroy(runtime);
            runtime = null;
            Application.quitting -= RestorePipeline;
        }

        static void SetBrightness(int value)
        {
            if (filter == null)
            {
                if (value == 50) return;
                var layer = new GameObject("DisplayBrightness", typeof(Canvas)).GetComponent<Canvas>();
                layer.renderMode = RenderMode.ScreenSpaceOverlay;
                layer.sortingOrder = 32000;
                Object.DontDestroyOnLoad(layer);
                filter = new GameObject("Exposure", typeof(RectTransform)).AddComponent<Image>();
                filter.raycastTarget = false;
                var rect = filter.rectTransform;
                rect.SetParent(layer.transform, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            filter.enabled = value != 50;
            filter.color = value < 50 ? new Color(0, 0, 0, (50 - value) * .009f)
                : new Color(1, .97f, .9f, (value - 50) * .002f);
        }
    }
}
