using UnityEditor;

namespace Camitan.Content.Editor
{
    /// <summary>Applies the generated-art import contract to every FBX exported by art/blender.</summary>
    internal sealed class CamitanModelPostprocessor : AssetPostprocessor
    {
        internal const string ModelsRoot = "Packages/com.camitan.content/Models/";
        internal const string AnimationsRoot = "Packages/com.camitan.content/Animations/";

        private void OnPreprocessModel()
        {
            var animated = assetPath.StartsWith(AnimationsRoot, System.StringComparison.Ordinal);
            if (!animated && !assetPath.StartsWith(ModelsRoot, System.StringComparison.Ordinal)) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.importNormals = ModelImporterNormals.Calculate;
            importer.normalSmoothingAngle = 35f;
            importer.importTangents = ModelImporterTangents.None;
            importer.importBlendShapes = false;
            importer.importVisibility = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.addCollider = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.optimizeMeshPolygons = true;
            importer.optimizeMeshVertices = true;
            // Baked transform clips (dice throws) play through the legacy path: presentation samples
            // them at its own pace, so 1x/2x/skip need no Animator. Keys are kept exactly as simulated.
            importer.animationType = animated ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None;
            importer.importAnimation = animated;
            if (animated)
            {
                importer.animationCompression = ModelImporterAnimationCompression.Off;
                importer.resampleCurves = false;
            }
        }
    }
}
