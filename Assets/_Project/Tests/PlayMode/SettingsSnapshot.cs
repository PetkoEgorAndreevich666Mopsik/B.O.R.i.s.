using System;
using System.Collections.Generic;
using UnityEngine;
using BORis;

internal sealed class SettingsSnapshot : IDisposable
{
    readonly List<Action> restore = new();
    readonly float volume = AudioListener.volume;
    readonly int fps = Application.targetFrameRate;
    readonly int vSync = QualitySettings.vSyncCount;

    internal SettingsSnapshot()
    {
        foreach (string name in new[] { "Display.Width", "Display.Height", "Display.Mode", "Display.Quality",
            "Display.Cap", "Display.Sync", "Display.Brightness", "Display.AA", "Display.Post", "Display.Shadows",
            "Input.ToggleHold", "Input.ControlHints", "Input.EasyLine",
            "Input.Sensitivity", "Input.BenchMotion", "UI.Scale", "UI.Subtitles" })
        {
            var key = "BORis." + name;
            int v = PlayerPrefs.GetInt(key);
            restore.Add(PlayerPrefs.HasKey(key) ? () => PlayerPrefs.SetInt(key, v) : () => PlayerPrefs.DeleteKey(key));
        }
        foreach (string name in new[] { "Volume", "Music", "Effects", "Ambience", "Voices" })
        {
            var key = "BORis.Audio." + name;
            float v = PlayerPrefs.GetFloat(key);
            restore.Add(PlayerPrefs.HasKey(key) ? () => PlayerPrefs.SetFloat(key, v) : () => PlayerPrefs.DeleteKey(key));
        }
    }

    public void Dispose()
    {
        foreach (var action in restore) action();
        PlayerPrefs.Save();
        SettingsMenu.RestorePreferences();
        Application.targetFrameRate = fps;
        QualitySettings.vSyncCount = vSync;
        float Level(string name) => PlayerPrefs.GetFloat("BORis.Audio." + name, 1);
        WorkshopMix.Apply(volume, Level("Music"), Level("Effects"), Level("Ambience"), Level("Voices"));
    }
}
