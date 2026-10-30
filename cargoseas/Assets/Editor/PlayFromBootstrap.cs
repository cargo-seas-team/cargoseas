using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>
/// This class is responsible for setting the first scene in the build settings as the play mode start scene in Unity.
/// </summary>
[InitializeOnLoad]
public static class PlayFromBootstrap
{
    /// <summary>
    /// Initializes the PlayFromBootstrap class and 
    /// sets up the event handlers for applying the first scene in the build settings as the play mode start scene.
    /// </summary>
    static PlayFromBootstrap()
    {
        EditorApplication.delayCall += Apply;
        EditorBuildSettings.sceneListChanged += Apply;
    }

    /// <summary>
    /// Applies the first scene in the build settings as the play mode start scene.
    /// </summary>
    private static void Apply()
    {
        EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
        EditorSceneManager.playModeStartScene = scenes.Length > 0
            ? AssetDatabase.LoadAssetAtPath<SceneAsset>(scenes[0].path)
            : null;
    }
}
