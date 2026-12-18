using System.Collections.Generic;
using MageTower.Abilities;
using MageTower.Feedback;
using MageTower.Player;
using MageTower.Spells;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MageTower.EditorTools
{
    // Animation side of the generator: the mage's Animator Controller (locomotion blend, air,
    // landing and an upper-body Casting layer), its torso mask, the FBX clip list, and the visual
    // components on the Mage prefab (SpellFocus at the gem, MageBodyOrientation).
    public static partial class PrototypeSceneBuilder
    {
        private const string MageTorsoMaskPath = RootFolder + "/Art/Mage/Mage_Torso.mask";
        private const string StaffTipBoneName = "StaffTip";
        // Below this ground speed (m/s) a landing plays the full Land clip; above it the run carries on.
        private const float LandMoveSpeedLimit = 1.5f;

        [MenuItem("Mage Tower/Update Mage Animations", priority = 22)]
        public static void UpdateMageAnimationsMenu()
        {
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MageModelPath);
            if (modelAsset == null)
            {
                EditorUtility.DisplayDialog("Mage Tower",
                    $"Model not found: {MageModelPath}.\n\n" +
                    "Generate it with Tools/Blender/build_mage.py or export it from Tools/Blender/Mage.blend.", "OK");
                return;
            }

            if (!EditorUtility.DisplayDialog("Mage Tower",
                    "This will:\n\n" +
                    "- Add the model's clips missing from Mage.fbx's import settings (Walk, Fall, Land, Cast, " +
                    "Channel) and match the existing clips' frame ranges to the file. Other clip settings are kept.\n" +
                    "- Rebuild Art/Mage/Mage.controller and its torso mask: locomotion (idle, walk, run), air " +
                    "(rising, falling), landing and an upper-body Casting layer. Hand changes to the controller are lost.\n" +
                    "- Add a SpellFocus on the staff gem and MageBodyOrientation to the Mage prefab if missing.\n\n" +
                    "The rest of the prefab is left alone.",
                    "Update", "Cancel"))
            {
                return;
            }

            UpdateMageModelClips();

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(MageControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(MageControllerPath);
            BuildMageAnimatorController(controller, BuildTorsoMask(modelAsset));

            if (AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath) == null)
            {
                Debug.Log("[Mage Tower] Animations updated. There's no Mage prefab yet; it will be created with them.");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                Transform visual = root.transform.Find("Visual");
                Animator animator = visual != null ? visual.GetComponentInChildren<Animator>(true) : null;
                if (animator == null)
                {
                    Debug.LogWarning("[Mage Tower] The Mage prefab has no animated model. Run " +
                                     "Mage Tower > Use 3D Mage Model in Prefab first.");
                    return;
                }

                animator.runtimeAnimatorController = controller;
                ConfigureMageVisual(root, visual, animator);
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                Debug.Log("[Mage Tower] Mage animations updated (clips, Animator Controller and prefab).");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // Only if missing: an existing controller is the source of truth.
        private static RuntimeAnimatorController GetOrCreateMageAnimatorController()
        {
            var existing = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MageControllerPath);
            if (existing != null) return existing;

            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MageModelPath);
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MageTorsoMaskPath);
            if (mask == null && modelAsset != null) mask = BuildTorsoMask(modelAsset);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(MageControllerPath);
            BuildMageAnimatorController(controller, mask);
            return controller;
        }

        // Adds the takes missing from the importer's clip list and keeps every clip's frame range
        // in step with the file (a rebuilt clip can be shorter than the one first imported).
        private static void UpdateMageModelClips()
        {
            if (!(AssetImporter.GetAtPath(MageModelPath) is ModelImporter importer)) return;

            var clips = new List<ModelImporterClipAnimation>(importer.clipAnimations);
            bool changed = false;
            foreach (ModelImporterClipAnimation take in importer.defaultClipAnimations)
            {
                string name = MageModelImporter.CleanClipName(take.takeName);
                ModelImporterClipAnimation existing = clips.Find(c => c.takeName == take.takeName || c.name == name);
                if (existing != null)
                {
                    if (Mathf.Approximately(existing.firstFrame, take.firstFrame) &&
                        Mathf.Approximately(existing.lastFrame, take.lastFrame)) continue;
                    existing.firstFrame = take.firstFrame;
                    existing.lastFrame = take.lastFrame;
                }
                else
                {
                    take.name = name;
                    take.loopTime = MageModelImporter.IsLoopingClip(name);
                    take.loopPose = false;
                    clips.Add(take);
                }
                changed = true;
            }

            if (!changed) return;
            importer.clipAnimations = clips.ToArray();
            importer.SaveAndReimport();
        }

        // Chest and everything under it (neck, head, arms, staff): the Spine stays with the
        // locomotion so the run's forward lean survives a cast.
        private static AvatarMask BuildTorsoMask(GameObject modelAsset)
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MageTorsoMaskPath);
            if (mask == null)
            {
                mask = new AvatarMask { name = "Mage_Torso" };
                AssetDatabase.CreateAsset(mask, MageTorsoMaskPath);
            }

            Transform[] transforms = modelAsset.GetComponentsInChildren<Transform>(true);
            Transform chest = FindChildRecursive(modelAsset.transform, "Chest");
            mask.transformCount = transforms.Length;
            for (int i = 0; i < transforms.Length; i++)
            {
                Transform t = transforms[i];
                mask.SetTransformPath(i, AnimationUtility.CalculateTransformPath(t, modelAsset.transform));
                mask.SetTransformActive(i, chest != null && t.IsChildOf(chest));
            }

            EditorUtility.SetDirty(mask);
            AssetDatabase.SaveAssets();
            return mask;
        }

        private static void BuildMageAnimatorController(AnimatorController controller, AvatarMask torsoMask)
        {
            while (controller.layers.Length > 0) controller.RemoveLayer(0);
            foreach (AnimatorControllerParameter parameter in controller.parameters) controller.RemoveParameter(parameter);

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "LocomotionRate",
                type = AnimatorControllerParameterType.Float,
                defaultFloat = 1f
            });
            controller.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = "Grounded",
                type = AnimatorControllerParameterType.Bool,
                defaultBool = true
            });
            controller.AddParameter("Cast", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Channeling", AnimatorControllerParameterType.Bool);

            controller.AddLayer("Base Layer");
            BuildBaseLayer(controller);
            BuildCastingLayer(controller, torsoMask);

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }

        private static void BuildBaseLayer(AnimatorController controller)
        {
            AnimationClip idle = FindModelClip("Idle");
            AnimationClip walk = FindModelClip("Walk");
            AnimationClip run = FindModelClip("Run");
            AnimationClip jump = FindModelClip("Jump");
            AnimationClip fall = FindModelClip("Fall");
            AnimationClip land = FindModelClip("Land");
            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree moveTree, 0);
            moveTree.blendType = BlendTreeType.Simple1D;
            moveTree.blendParameter = "MoveSpeed";
            moveTree.useAutomaticThresholds = false;
            // Thresholds at each clip's own ground speed, so blends in between skate as little as possible.
            if (idle != null) moveTree.AddChild(idle, 0f);
            if (walk != null) moveTree.AddChild(walk, MageAnimationDriver.WalkClipSpeed);
            if (run != null) moveTree.AddChild(run, MageAnimationDriver.RunClipSpeed);
            locomotion.speedParameter = "LocomotionRate";
            locomotion.speedParameterActive = true;
            EditorUtility.SetDirty(moveTree);

            AnimatorState air = controller.CreateBlendTreeInController("Air", out BlendTree airTree, 0);
            airTree.blendType = BlendTreeType.Simple1D;
            airTree.blendParameter = "VerticalSpeed";
            airTree.useAutomaticThresholds = false;
            if (fall != null) airTree.AddChild(fall, -4f);
            if (jump != null) airTree.AddChild(jump, 3f);
            EditorUtility.SetDirty(airTree);

            machine.defaultState = locomotion;

            AnimatorStateTransition toAir = locomotion.AddTransition(air);
            Configure(toAir, 0.1f);
            toAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");

            AnimatorStateTransition airToMove = air.AddTransition(locomotion);
            Configure(airToMove, land != null ? 0.12f : 0.15f);
            airToMove.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");

            if (land != null)
            {
                airToMove.AddCondition(AnimatorConditionMode.Greater, LandMoveSpeedLimit, "MoveSpeed");

                AnimatorState landing = machine.AddState("Land");
                landing.motion = land;

                AnimatorStateTransition airToLand = air.AddTransition(landing);
                Configure(airToLand, 0.05f);
                airToLand.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
                airToLand.AddCondition(AnimatorConditionMode.Less, LandMoveSpeedLimit, "MoveSpeed");

                AnimatorStateTransition landDone = landing.AddTransition(locomotion);
                landDone.hasExitTime = true;
                landDone.exitTime = 0.6f;
                landDone.duration = 0.15f;

                // Starting to run cuts the landing short.
                AnimatorStateTransition landToMove = landing.AddTransition(locomotion);
                Configure(landToMove, 0.15f);
                landToMove.AddCondition(AnimatorConditionMode.Greater, LandMoveSpeedLimit, "MoveSpeed");

                AnimatorStateTransition landToAir = landing.AddTransition(air);
                Configure(landToAir, 0.08f);
                landToAir.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
            }

            if (idle == null || walk == null || run == null || jump == null)
            {
                Debug.LogWarning("[Mage Tower] Missing animations (Idle, Walk, Run or Jump) in " + MageModelPath +
                                 ". Run Mage Tower > Update Mage Animations, or check " + MageControllerPath + ".");
            }
        }

        // Override layer for the chest and arms; MageAnimationDriver fades its weight in and out.
        private static void BuildCastingLayer(AnimatorController controller, AvatarMask torsoMask)
        {
            var machine = new AnimatorStateMachine
            {
                name = MageAnimationDriver.CastingLayerName,
                hideFlags = HideFlags.HideInHierarchy
            };
            AssetDatabase.AddObjectToAsset(machine, controller);
            controller.AddLayer(new AnimatorControllerLayer
            {
                name = MageAnimationDriver.CastingLayerName,
                stateMachine = machine,
                avatarMask = torsoMask,
                blendingMode = AnimatorLayerBlendingMode.Override,
                defaultWeight = 0f
            });

            AnimatorState empty = machine.AddState("Empty");
            machine.defaultState = empty;

            AnimationClip castClip = FindModelClip("Cast");
            if (castClip != null)
            {
                AnimatorState cast = machine.AddState("Cast");
                cast.motion = castClip;
                AnimatorStateTransition toCast = machine.AddAnyStateTransition(cast);
                Configure(toCast, 0.04f);
                toCast.canTransitionToSelf = true;  // every shot of a held spell restarts the thrust
                toCast.AddCondition(AnimatorConditionMode.If, 0f, "Cast");

                AnimatorStateTransition castDone = cast.AddTransition(empty);
                castDone.hasExitTime = true;
                castDone.exitTime = 0.95f;
                castDone.duration = 0.1f;
            }

            AnimationClip channelClip = FindModelClip("Channel");
            if (channelClip != null)
            {
                AnimatorState channel = machine.AddState("Channel");
                channel.motion = channelClip;
                AnimatorStateTransition toChannel = machine.AddAnyStateTransition(channel);
                Configure(toChannel, 0.08f);
                toChannel.canTransitionToSelf = false;
                toChannel.AddCondition(AnimatorConditionMode.If, 0f, "Channeling");

                AnimatorStateTransition channelDone = channel.AddTransition(empty);
                Configure(channelDone, 0.15f);
                channelDone.AddCondition(AnimatorConditionMode.IfNot, 0f, "Channeling");
            }
        }

        private static void Configure(AnimatorStateTransition transition, float duration)
        {
            transition.hasExitTime = false;
            transition.duration = duration;
        }

        // SpellFocus on the gem bone and MageBodyOrientation on the root, only if missing.
        private static void ConfigureMageVisual(GameObject player, Transform visual, Animator animator)
        {
            Transform tip = FindChildRecursive(animator.transform, StaffTipBoneName);
            if (tip == null)
            {
                Debug.LogWarning($"[Mage Tower] The model has no '{StaffTipBoneName}' bone; spells keep the " +
                                 "SpellCaster's offset. Regenerate Mage.fbx with Tools/Blender/build_mage.py.");
            }
            else if (player.GetComponentInChildren<SpellFocus>(true) == null)
            {
                tip.gameObject.AddComponent<SpellFocus>();
            }

            var orientation = player.GetComponent<MageBodyOrientation>();
            if (orientation == null) orientation = player.AddComponent<MageBodyOrientation>();
            SetReference(orientation, "visualRoot", visual);
            SetReference(orientation, "animator", animator);
            SetReference(orientation, "motor", player.GetComponent<MageMotor>());
            SetReference(orientation, "caster", player.GetComponent<SpellCaster>());
            SetReference(orientation, "shield", player.GetComponent<SpellShield>());

            var driver = player.GetComponent<MageAnimationDriver>();
            if (driver == null) return;
            SetReference(driver, "caster", player.GetComponent<SpellCaster>());
            SetReference(driver, "bodyOrientation", orientation);
        }

        private static Transform FindChildRecursive(Transform root, string childName)
        {
            if (root.name == childName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildRecursive(root.GetChild(i), childName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
