#if UNITY_EDITOR
using System.Linq;
using Camitan.Content;
using Camitan.Content.Editor;
using Camitan.Presentation.Audio;
using Camitan.Presentation.Board;
using Camitan.Presentation.UI;
using Camitan.Presentation.UI.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;

namespace Camitan.App.Editor
{
    /// <summary>Builds a reproducible playable diorama sample scene from package assets.</summary>
    public static class SampleSceneGenerator
    {
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string PanelSettingsPath = "Assets/Camitan/App/CamitanPanelSettings.asset";
        private const string VolumeProfilePath = "Assets/Camitan/App/DioramaVolumeProfile.asset";
        private static readonly Color SeaHaze = new Color(0.36f, 0.56f, 0.66f);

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
                // The panel never gets smaller than the reference, so edge-anchored HUD regions cannot collide.
                panelSettings.screenMatchMode = PanelScreenMatchMode.Expand;
                AssetDatabase.CreateAsset(panelSettings, PanelSettingsPath);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (panelSettings == null) throw new System.InvalidOperationException("The match HUD panel settings asset could not be loaded.");

            var visualTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(GameHudController.DefaultVisualTreePath);
            if (visualTree == null) throw new System.InvalidOperationException("The game HUD UXML asset could not be loaded.");
            var menuTrees = MenuController.DefaultAssetPaths.Select(AssetDatabase.LoadAssetAtPath<VisualTreeAsset>).ToArray();
            if (menuTrees.Any(tree => tree == null)) throw new System.InvalidOperationException("The menu UXML assets could not be loaded.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.70f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.50f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.26f, 0.22f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = SeaHaze;
            RenderSettings.fogStartDistance = 16f;
            RenderSettings.fogEndDistance = 42f;

            var theme = AssetDatabase.LoadAssetAtPath<VisualTheme>(DioramaThemeBuilder.ThemePath);
            if (theme == null) DioramaThemeBuilder.Rebuild();
            theme = AssetDatabase.LoadAssetAtPath<VisualTheme>(DioramaThemeBuilder.ThemePath);
            if (theme == null) throw new System.InvalidOperationException("The Diorama visual theme could not be loaded.");

            var board = new GameObject("Match Board");
            var boardView = board.AddComponent<BoardView>();
            var boardSerialized = new SerializedObject(boardView);
            boardSerialized.FindProperty("theme").objectReferenceValue = theme;
            boardSerialized.ApplyModifiedPropertiesWithoutUndo();
            var highlighter = board.AddComponent<BoardLegalTargetHighlighter>();
            var animationQueue = board.AddComponent<BoardEventAnimationQueue>();
            var dice = board.AddComponent<DiceThrowView>();
            var diceSerialized = new SerializedObject(dice);
            diceSerialized.FindProperty("theme").objectReferenceValue = theme;
            diceSerialized.ApplyModifiedPropertiesWithoutUndo();

            var sequences = board.AddComponent<ActionSequenceView>();
            var soundObject = new GameObject("Game Audio");
            var sounds = soundObject.AddComponent<GameAudioPlayer>();
            var soundTheme = AssetDatabase.LoadAssetAtPath<SoundTheme>(SoundThemeBuilder.ThemePath);
            if (soundTheme == null) soundTheme = SoundThemeBuilder.Rebuild();
            var soundSerialized = new SerializedObject(sounds);
            soundSerialized.FindProperty("theme").objectReferenceValue = soundTheme;
            soundSerialized.ApplyModifiedPropertiesWithoutUndo();

            var cameraRig = new GameObject("Board Camera Rig");
            cameraRig.transform.position = Vector3.zero;
            cameraRig.AddComponent<BoardCameraRig>();
            cameraRig.AddComponent<BoardCameraInput>();
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(cameraRig.transform, false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = SeaHaze;
            camera.fieldOfView = 42f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 200f;
            camera.allowMSAA = true;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cameraData.antialiasingQuality = AntialiasingQuality.High;
            cameraData.dithering = true;
            cameraData.stopNaN = true;
            cameraObject.AddComponent<AudioListener>();

            var lightObject = new GameObject("Diorama Key Light");
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.25f;
            light.color = new Color(1f, 0.9f, 0.74f);
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.72f;
            light.shadowNormalBias = 0.2f;
            lightObject.transform.rotation = Quaternion.Euler(46f, -38f, 0f);

            var volumeObject = new GameObject("Diorama Post Processing");
            var volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = EnsureVolumeProfile();

            var hudObject = new GameObject("Match HUD");
            var document = hudObject.AddComponent<UIDocument>();
            document.panelSettings = panelSettings;
            document.visualTreeAsset = visualTree;
            var documentSerialized = new SerializedObject(document);
            documentSerialized.FindProperty("m_PanelSettings").objectReferenceValue = panelSettings;
            documentSerialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(document);
            var hud = hudObject.AddComponent<GameHudController>();

            var menuObject = new GameObject("Menus");
            var menuDocument = menuObject.AddComponent<UIDocument>();
            menuDocument.panelSettings = panelSettings;
            menuDocument.sortingOrder = 10;
            var menuDocumentSerialized = new SerializedObject(menuDocument);
            menuDocumentSerialized.FindProperty("m_PanelSettings").objectReferenceValue = panelSettings;
            menuDocumentSerialized.ApplyModifiedPropertiesWithoutUndo();
            var menus = menuObject.AddComponent<MenuController>();
            menus.SetAssets(menuTrees[0], menuTrees[1], menuTrees[2], menuTrees[3]);
            EditorUtility.SetDirty(menus);

            var app = hudObject.AddComponent<SampleMatchApp>();

            var hudSerialized = new SerializedObject(hud);
            hudSerialized.FindProperty("_document").objectReferenceValue = document;
            hudSerialized.ApplyModifiedPropertiesWithoutUndo();
            var appSerialized = new SerializedObject(app);
            appSerialized.FindProperty("boardView").objectReferenceValue = boardView;
            appSerialized.FindProperty("highlighter").objectReferenceValue = highlighter;
            appSerialized.FindProperty("animationQueue").objectReferenceValue = animationQueue;
            appSerialized.FindProperty("actionSequences").objectReferenceValue = sequences;
            appSerialized.FindProperty("sounds").objectReferenceValue = sounds;
            appSerialized.FindProperty("hud").objectReferenceValue = hud;
            appSerialized.FindProperty("uiDocument").objectReferenceValue = document;
            appSerialized.FindProperty("boardCamera").objectReferenceValue = camera;
            appSerialized.FindProperty("menus").objectReferenceValue = menus;
            appSerialized.FindProperty("menuDocument").objectReferenceValue = menuDocument;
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
            foreach (var savedDocument in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                var savedDocumentSerialized = new SerializedObject(savedDocument);
                savedDocumentSerialized.Update();
                savedDocumentSerialized.FindProperty("m_PanelSettings").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
                savedDocumentSerialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(savedDocument);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }

        private static VolumeProfile EnsureVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.ACES);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.1f);
            color.contrast.Override(10f);
            color.saturation.Override(8f);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.22f);
            bloom.threshold.Override(1.1f);
            bloom.scatter.Override(0.6f);
            bloom.highQualityFiltering.Override(true);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.16f);
            vignette.smoothness.Override(0.45f);
            foreach (var component in profile.components) AssetDatabase.AddObjectToAsset(component, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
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
