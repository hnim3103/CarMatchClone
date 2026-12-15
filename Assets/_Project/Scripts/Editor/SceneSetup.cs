using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace CarMatch.EditorTools {
    // The scene is generated, not hand-edited, so it can always be rebuilt from code.
    public static class SceneSetup {
        public const string ScenePath = "Assets/_Project/Scenes/Game.unity";

        [MenuItem("Car Match/Create Game Scene")]
        public static void CreateGameScene() {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) {
                return;
            }

            System.IO.Directory.CreateDirectory("Assets/_Project/Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            // shortcut: camera and light only; add the GameController object here once Game/GameController.cs exists.
            EditorSceneManager.SaveScene(scene, ScenePath);

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.Refresh();
        }
    }
}
