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

        // Jump and Fall too: air poses held while rising or falling. Cast and Land play once.
        private static readonly HashSet<string> LoopingClips = new HashSet<string>
        {
            "Idle", "Walk", "Run", "Jump", "Fall", "Channel"
        };

        internal static bool IsLoopingClip(string clipName) => LoopingClips.Contains(clipName);

        // Blender exports them as "Armature|Idle".
        internal static string CleanClipName(string takeName)
        {
            int bar = takeName.LastIndexOf('|');
            return bar >= 0 ? takeName.Substring(bar + 1) : takeName;
        }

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
                string name = CleanClipName(clip.name);
                clip.name = name;
                clip.loopTime = LoopingClips.Contains(name);
                clip.loopPose = false;
            }

            importer.clipAnimations = clips;
        }
    }
}
