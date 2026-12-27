using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
static class BorisLifePlay
{
    const string Command = "BORis/Борис/Исправное тело";
    const string Card = "BORis/Борис/Подержи, Борь";
    const string Previous = "BORis.Life.PreviousScene";

    static BorisLifePlay()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state is PlayModeStateChange.EnteredPlayMode or PlayModeStateChange.EnteredEditMode)
                RestoreStartScene();
        };
    }

    [MenuItem(Card, true)]
    [MenuItem(Command, true)]
    static bool Available() => !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling;

    [MenuItem(Command)]
    static void Launch() => LaunchStand(false);

    [MenuItem(Card)]
    static void LaunchCard() => LaunchStand(true);

    static void LaunchStand(bool card)
    {
        if (!Available()) return;
        var trial = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/_Project/Scenes/BorisLife.unity");
        if (!trial) { Debug.LogError("Сцена пробы Бориса не найдена."); return; }

        var previous = EditorSceneManager.playModeStartScene;
        SessionState.SetBool(BORis.BorisLife.CardTrialKey, card);
        SessionState.SetString(Previous, previous ? AssetDatabase.GetAssetPath(previous) : "-");
        EditorSceneManager.playModeStartScene = trial;
        EditorApplication.EnterPlaymode();
        EditorApplication.delayCall += () =>
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) RestoreStartScene();
        };
    }

    static void RestoreStartScene()
    {
        SessionState.EraseBool(BORis.BorisLife.CardTrialKey);
        string path = SessionState.GetString(Previous, "");
        if (path.Length == 0) return;
        EditorSceneManager.playModeStartScene = path == "-" ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        SessionState.EraseString(Previous);
    }
}
