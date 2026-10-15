#if UNITY_EDITOR
using System.Linq;
using Camitan.Presentation.Board;
using Camitan.Presentation.UI;
using Camitan.Presentation.UI.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;

namespace Camitan.App.Editor
{
    /// <summary>Builds a reproducible playable graybox sample scene from package assets.</summary>
    public static class SampleSceneGenerator
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string PanelSettingsPath = "Assets/Camitan/App/CamitanPanelSettings.asset";

        [MenuItem("Camitan/App/Generate Playable Sample Scene")]
        public static void Generate()
        {
            EnsureFolder("Assets/Camitan");
            EnsureFolder("Assets/Camitan/App");
            EnsureFolder("Assets/Scenes");
            GameHudLocalizationBootstrapper.InstallUiTables();

            var panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (panelSettings == null)
            {
                panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
                panelSettings.name = "Camitan Match HUD Panel";
                panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                panelSettings.referenceResolution = new Vector2Int(1920, 1080);
                AssetDatabase.CreateAsset(panelSettings, PanelSettingsPath);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (panelSettings == null) throw new System.InvalidOperationException("The match HUD panel settings asset could not be loaded.");

            var visualTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                "Packages/com.camitan.presentation.ui/Runtime/GameHud.uxml");
            if (visualTree == null) throw new System.InvalidOperationException("The game HUD UXML asset could not be loaded.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.65f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.34f, 0.40f, 0.47f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.18f, 0.20f);

            var board = new GameObject("Match Board");
            var boardView = board.AddComponent<BoardView>();
            var highlighter = board.AddComponent<BoardLegalTargetHighlighter>();
            var animationQueue = board.AddComponent<BoardEventAnimationQueue>();

            var cameraRig = new GameObject("Board Camera Rig");
            cameraRig.transform.position = Vector3.zero;
            cameraRig.AddComponent<BoardCameraRig>();
            cameraRig.AddComponent<BoardCameraInput>();
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(cameraRig.transform, false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.fieldOfView = 42f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 200f;
            cameraObject.AddComponent<AudioListener>();

            var lightObject = new GameObject("Diorama Key Light");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.4f;
            light.color = new Color(1f, 0.91f, 0.75f);
            lightObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            var hudObject = new GameObject("Match HUD");
            var document = hudObject.AddComponent<UIDocument>();
            document.panelSettings = panelSettings;
            document.visualTreeAsset = visualTree;
            var documentSerialized = new SerializedObject(document);
            documentSerialized.FindProperty("m_PanelSettings").objectReferenceValue = panelSettings;
            documentSerialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(document);
            var hud = hudObject.AddComponent<GameHudController>();
            var app = hudObject.AddComponent<SampleMatchApp>();

            var hudSerialized = new SerializedObject(hud);
            hudSerialized.FindProperty("_document").objectReferenceValue = document;
            hudSerialized.ApplyModifiedPropertiesWithoutUndo();
            var appSerialized = new SerializedObject(app);
            appSerialized.FindProperty("boardView").objectReferenceValue = boardView;
            appSerialized.FindProperty("highlighter").objectReferenceValue = highlighter;
            appSerialized.FindProperty("animationQueue").objectReferenceValue = animationQueue;
            appSerialized.FindProperty("hud").objectReferenceValue = hud;
            appSerialized.FindProperty("uiDocument").objectReferenceValue = document;
            appSerialized.FindProperty("boardCamera").objectReferenceValue = camera;
            appSerialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            var buildScenes = EditorBuildSettings.scenes.ToList();
            if (buildScenes.All(entry => entry.path != ScenePath))
                buildScenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = buildScenes.ToArray();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var savedDocument = Object.FindAnyObjectByType<UIDocument>();
            if (savedDocument == null) throw new System.InvalidOperationException("The generated HUD document could not be reloaded.");
            var savedDocumentSerialized = new SerializedObject(savedDocument);
            savedDocumentSerialized.Update();
            savedDocumentSerialized.FindProperty("m_PanelSettings").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            savedDocumentSerialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(savedDocument);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            var name = System.IO.Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent!, name);
        }
    }
}
#endif
