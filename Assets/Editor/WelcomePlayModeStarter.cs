using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class WelcomePlayModeStarter
{
    private const string WelcomeScenePath = "Assets/Scenes/WelcomeScene.unity";
    private const string PrefKey = "Museum_AlwaysStartInWelcomeScene";

    static WelcomePlayModeStarter()
    {
        EditorApplication.delayCall += ApplyStartScene;
    }

    private static void ApplyStartScene()
    {
        bool enabled = EditorPrefs.GetBool(PrefKey, true);
        if (enabled)
        {
            SceneAsset scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(WelcomeScenePath);
            if (scene != null)
                EditorSceneManager.playModeStartScene = scene;
        }
        else
        {
            EditorSceneManager.playModeStartScene = null;
        }
    }

    [MenuItem("Museum/Always Start Preview in WelcomeScene")]
    private static void ToggleStartInWelcomeScene()
    {
        bool next = !EditorPrefs.GetBool(PrefKey, true);
        EditorPrefs.SetBool(PrefKey, next);
        ApplyStartScene();
    }

    [MenuItem("Museum/Always Start Preview in WelcomeScene", true)]
    private static bool ValidateToggleStartInWelcomeScene()
    {
        Menu.SetChecked("Museum/Always Start Preview in WelcomeScene", EditorPrefs.GetBool(PrefKey, true));
        return true;
    }
}
