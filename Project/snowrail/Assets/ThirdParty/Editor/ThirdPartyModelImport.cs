using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Snowrail.ThirdParty.EditorTools
{
    /// <summary>
    /// First-import defaults for models dropped under Assets/ThirdParty.
    /// Materials are written next to the pack as shared .mat files instead of being locked inside each FBX,
    /// so a whole pack can be restyled in one place (swap the shader, repaint the atlas), and they start matte
    /// because the art direction bans glossy PBR. Later manual changes to an importer or material are kept.
    /// </summary>
    public sealed class ThirdPartyModelImport : AssetPostprocessor
    {
        private const string Root = "Assets/ThirdParty/";

        // Run after URP's own FBX material conversion so the matte values are the ones that stick.
        public override int GetPostprocessOrder() { return 1000; }

        private void OnPreprocessModel()
        {
            var importer = (ModelImporter)assetImporter;
            if (!assetPath.StartsWith(Root) || !importer.importSettingsMissing) return;

            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.External;
            importer.materialName = ModelImporterMaterialName.BasedOnMaterialName;
            importer.materialSearch = ModelImporterMaterialSearch.RecursiveUp;
            importer.importCameras = false;
            importer.importLights = false;
        }

        private void OnPreprocessMaterialDescription(MaterialDescription description, Material material, AnimationClip[] clips)
        {
            if (!assetPath.StartsWith(Root)) return;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
        }
    }
}
