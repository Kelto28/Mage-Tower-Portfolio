using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MageTower.EditorTools
{
    // Import defaults for Assets/_Project/Art. Only on the first import (no settings in the
    // .meta yet); after that, whatever is changed in the Inspector wins.
    public sealed class MageModelImporter : AssetPostprocessor
    {
        private const string ArtFolder = "Assets/_Project/Art/";

        // Jump too: it's the air pose held for the whole fall.
        private static readonly HashSet<string> LoopingClips = new HashSet<string> { "Idle", "Run", "Jump" };

        private bool ShouldProcess()
        {
            return assetPath.StartsWith(ArtFolder) && assetImporter.importSettingsMissing;
        }

        private void OnPreprocessModel()
        {
            if (!ShouldProcess()) return;

            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
        }

        private void OnPreprocessAnimation()
        {
            if (!ShouldProcess()) return;

            var importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;

            foreach (ModelImporterClipAnimation clip in clips)
            {
                // Blender exports them as "Armature|Idle".
                string name = clip.name;
                int bar = name.LastIndexOf('|');
                if (bar >= 0) name = name.Substring(bar + 1);
                clip.name = name;
                clip.loopTime = LoopingClips.Contains(name);
                clip.loopPose = false;
            }

            importer.clipAnimations = clips;
        }
    }
}
