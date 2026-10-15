using UnityEditor;

namespace Camitan.Content.Editor
{
    /// <summary>Applies the generated-art import contract to every FBX exported by art/blender.</summary>
    internal sealed class CamitanModelPostprocessor : AssetPostprocessor
    {
        internal const string ModelsRoot = "Packages/com.camitan.content/Models/";

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelsRoot, System.StringComparison.Ordinal)) return;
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
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.addCollider = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.optimizeMeshPolygons = true;
            importer.optimizeMeshVertices = true;
        }
    }
}
