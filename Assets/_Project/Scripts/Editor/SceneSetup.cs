using System.IO;
using CarMatch.Game;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CarMatch.EditorTools {
    // The scene is generated, not hand-edited, so it can always be rebuilt from code.
    public static class SceneSetup {
        public const string ScenePath = "Assets/_Project/Scenes/Game.unity";

        const string MenuPath = "Assets/_Project/Scenes/Menu.unity";
        const string GradientPath = "Assets/_Project/Art/UI/MenuGradient.png";

        [MenuItem("Car Match/Create Game Scene")]
        public static void CreateGameScene() {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) {
                return;
            }

            System.IO.Directory.CreateDirectory("Assets/_Project/Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            new GameObject("Game").AddComponent<CarMatch.Game.GameController>();
            EditorSceneManager.SaveScene(scene, ScenePath);

            CreateMenuScene();
            EditorBuildSettings.scenes = new[] {
                new EditorBuildSettingsScene(MenuPath, true),
                new EditorBuildSettingsScene(ScenePath, true)
            };
            AssetDatabase.Refresh();
        }

        static void CreateMenuScene() {
            Scene menu = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camera camera = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(33, 39, 48, 255);

            var root = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(540, 960);
            scaler.matchWidthOrHeight = 0.5f;

            RawImage background = CreateGraphic<RawImage>("Background", root.transform);
            Stretch(background.rectTransform);
            background.texture = CreateGradient();
            background.raycastTarget = false;

            TMP_FontAsset font = TMP_Settings.instance != null ? TMP_Settings.defaultFontAsset : null;
            if (font == null) {
                Debug.LogWarning("Menu font missing. Use Window > TextMeshPro > Import TMP Essential Resources, then run Car Match > Create Game Scene again.");
            }
            TextMeshProUGUI title = CreateLabel("Car Match", root.transform, font, 96);
            title.rectTransform.anchorMin = new Vector2(0, 0.65f);
            title.rectTransform.anchorMax = new Vector2(1, 0.85f);
            title.rectTransform.sizeDelta = Vector2.zero;

            Button button = CreatePlayButton(root.transform, font);
            MenuController controller = root.AddComponent<MenuController>();
            using (var serialized = new SerializedObject(controller)) {
                serialized.FindProperty("_playButton").objectReferenceValue = button;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            UnityEventTools.AddPersistentListener(button.onClick, controller.Play);

            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            EditorSceneManager.SaveScene(menu, MenuPath);
        }

        static Button CreatePlayButton(Transform parent, TMP_FontAsset font) {
            Image image = CreateGraphic<Image>("Play Button", parent);
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.36f);
            rect.sizeDelta = new Vector2(300, 110);

            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Art.ColourOf('D');
            colors.selectedColor = colors.normalColor;
            colors.highlightedColor = new Color32(78, 190, 98, 255);
            colors.pressedColor = new Color32(37, 135, 62, 255);
            button.colors = colors;
            Stretch(CreateLabel("PLAY", rect, font, 54).rectTransform);
            return button;
        }

        static T CreateGraphic<T>(string name, Transform parent) where T : Graphic {
            var element = new GameObject(name, typeof(RectTransform));
            element.transform.SetParent(parent, false);
            return element.AddComponent<T>();
        }

        static TextMeshProUGUI CreateLabel(string text, Transform parent, TMP_FontAsset font, float size) {
            TextMeshProUGUI label = CreateGraphic<TextMeshProUGUI>(text, parent);
            label.font = font;
            label.fontSize = size;
            label.text = text;
            label.color = Color.white;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }

        static void Stretch(RectTransform rect) {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static Texture2D CreateGradient() {
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art")) {
                AssetDatabase.CreateFolder("Assets/_Project", "Art");
            }
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/UI")) {
                AssetDatabase.CreateFolder("Assets/_Project/Art", "UI");
            }
            var texture = new Texture2D(2, 64, TextureFormat.RGB24, false);
            Color bottom = new Color32(86, 78, 78, 255);
            Color top = new Color32(40, 56, 77, 255);
            for (int y = 0; y < texture.height; y++) {
                Color color = Color.Lerp(bottom, top, y / (texture.height - 1f));
                texture.SetPixel(0, y, color);
                texture.SetPixel(1, y, color);
            }
            texture.Apply();
            File.WriteAllBytes(GradientPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(GradientPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(GradientPath);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(GradientPath);
        }
    }
}
