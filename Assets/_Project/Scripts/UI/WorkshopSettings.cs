using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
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
        internal int benchMotion = GameplaySettings.DefaultBenchMotion;
        internal bool sync, toggle, easyLine, subtitles = true, hints = true;
        internal int shadows = 3, antiAliasing = 2;
        internal bool postProcessing = true;
        internal Vector2Int size;

        internal void SelectPreset(int preset)
        {
            quality = preset;
            shadows = preset + 1;
            antiAliasing = preset;
            postProcessing = preset > 0;
        }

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
            value.SelectPreset(Mathf.Clamp(PlayerPrefs.GetInt(Display + "Quality", 2), 0, 2));
            value.shadows = Mathf.Clamp(PlayerPrefs.GetInt(Display + "Shadows", value.shadows), 0, 3);
            value.antiAliasing = Mathf.Clamp(PlayerPrefs.GetInt(Display + "AA", value.antiAliasing), 0, 2);
            value.postProcessing = PlayerPrefs.GetInt(Display + "Post", value.postProcessing ? 1 : 0) == 1;
            value.fps = Mathf.Clamp(PlayerPrefs.GetInt(Display + "Cap", 3), 0, 3);
            value.sync = PlayerPrefs.GetInt(Display + "Sync") == 1;
            value.brightness = Mathf.Clamp(PlayerPrefs.GetInt(Display + "Brightness", 50), 0, 100);
            for (int i = 0; i < Channels.Length; i++)
                value.volume[i] = Mathf.Clamp01(PlayerPrefs.GetFloat("BORis.Audio." + Channels[i], 1));
            value.toggle = SettingsMenu.ToggleHoldEnabled;
            value.easyLine = GameplaySettings.EasyLine;
            value.sensitivity = GameplaySettings.Sensitivity;
            value.benchMotion = GameplaySettings.BenchMotion;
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
            PlayerPrefs.SetInt(Display + "Shadows", shadows);
            PlayerPrefs.SetInt(Display + "AA", antiAliasing);
            PlayerPrefs.SetInt(Display + "Post", postProcessing ? 1 : 0);
            PlayerPrefs.SetInt(Display + "Cap", fps);
            PlayerPrefs.SetInt(Display + "Sync", sync ? 1 : 0);
            PlayerPrefs.SetInt(Display + "Brightness", brightness);
            for (int i = 0; i < Channels.Length; i++)
                PlayerPrefs.SetFloat("BORis.Audio." + Channels[i], volume[i]);
            PlayerPrefs.SetInt(Hold, toggle ? 1 : 0);
            GameplaySettings.EasyLine = easyLine;
            GameplaySettings.Sensitivity = sensitivity;
            GameplaySettings.BenchMotion = benchMotion;
            GameplaySettings.UiScale = scale;
            GameplaySettings.Subtitles = subtitles;
            RepairHUD.ShowControlHints = hints;
            Apply();
            PlayerPrefs.Save();
        }

        internal void Preview()
        {
            WorkshopMix.Apply(volume[0], volume[1], volume[2], volume[3], volume[4]);
            SetBrightness(brightness);
        }

        static UniversalRenderPipelineAsset original, runtime;
        static Image filter;
        static bool effects;
        static int samples;

        static void ConfigureCameras(Scene scene, LoadSceneMode mode)
        {
            foreach (var camera in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                if (camera.cameraType != CameraType.Game || camera.targetTexture || !camera.CompareTag("MainCamera")) continue;
                var data = camera.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = effects;
                data.antialiasing = AntialiasingMode.None;
                camera.allowMSAA = samples > 1;
            }
        }

        internal void Apply()
        {
            Preview();
            if (PlayerPrefs.HasKey(Display + "Width") && !Application.isEditor)
                Screen.SetResolution(size.x, size.y, mode switch {
                    1 => FullScreenMode.ExclusiveFullScreen, 2 => FullScreenMode.Windowed, _ => FullScreenMode.FullScreenWindow });
            QualitySettings.vSyncCount = sync ? 1 : 0;
            Application.targetFrameRate = sync ? -1 : FrameRates[fps];
            effects = postProcessing;
            samples = 1 << antiAliasing;
            SceneManager.sceneLoaded -= ConfigureCameras;
            SceneManager.sceneLoaded += ConfigureCameras;
            ConfigureCameras(default, LoadSceneMode.Single);
            if (original == null) original = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (original == null) return;
            if (quality == 2 && shadows == 3 && samples == original.msaaSampleCount)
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
            runtime.renderScale = original.renderScale * (quality == 2 ? 1f : quality == 1 ? .85f : .7f);
            runtime.msaaSampleCount = samples;
            runtime.shadowDistance = original.shadowDistance * (shadows switch { 0 => 0, 1 => .3f, 2 => .6f, _ => 1f });
            runtime.shadowCascadeCount = Mathf.Min(original.shadowCascadeCount, shadows == 3 ? 4 : shadows == 2 ? 2 : 1);
            int resolution = shadows == 3 ? 2048 : shadows == 2 ? 1024 : 512;
            runtime.mainLightShadowmapResolution = Mathf.Min(original.mainLightShadowmapResolution, resolution);
            runtime.additionalLightsShadowmapResolution = Mathf.Min(original.additionalLightsShadowmapResolution, resolution);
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
