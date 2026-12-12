using System;
using UnityEngine;

namespace HalfLifeTools.MdlPlayerImporter.Unity
{
    public enum MdlAnimationMode
    {
        /// <summary>Creates legacy AnimationClips and attaches Unity's Animation component.</summary>
        Legacy = 0,
        /// <summary>Creates Generic AnimationClips, builds a Generic Avatar, and attaches an Animator component.</summary>
        Generic = 1
    }

    public enum MdlTextureFilterMode
    {
        Auto = 0,
        Point = 1,
        Bilinear = 2
    }

    [Serializable]
    public sealed class MdlImportOptions
    {
        [Tooltip("Scale applied to GoldSrc units (1 GoldSrc unit = 1 inch = 0.0254 meters).")]
        public float scale = GoldSrcCoordinates.DefaultScale;

        [Tooltip("Skin family index to apply when the MDL defines multiple skins.")]
        public int skinFamily = 0;

        [Tooltip("If enabled, only imports sub-model 0 of each bodypart. If disabled, imports all bodygroup variants with index 0 active and others inactive.")]
        public bool onlyDefaultBodyPartModels = false;

        [Header("Animations")]
        [Tooltip("Imports MDL skeletal animations as Unity AnimationClips.")]
        public bool importAnimations = true;

        [Tooltip("Legacy attaches Unity's Animation component for direct playback. Generic creates a Generic Avatar + Animator.")]
        public MdlAnimationMode animationMode = MdlAnimationMode.Legacy;

        [Tooltip("Zeroes out GoldSrc STUDIO_X/Y/Z root motion translation on the motion bone so walk/run animations stay centered on your player capsule.")]
        public bool zeroMotionBoneMovement = true;

        [Tooltip("Imports MDL sequence events as Unity AnimationEvents.")]
        public bool importAnimationEvents = true;

        [Header("Textures & Legacy Diffuse Materials")]
        [Tooltip("Uses Legacy Shaders/Transparent/Cutout/Diffuse for Masked/Alpha MDL textures (palette index 255 transparency). Disable to force Legacy Shaders/Diffuse on all materials.")]
        public bool useCutoutForMaskedTextures = true;

        [Tooltip("Texture filtering mode. Auto uses Point when NoMips flag is set, otherwise Bilinear.")]
        public MdlTextureFilterMode textureFilterMode = MdlTextureFilterMode.Auto;

        [Header("Player Metadata")]
        [Tooltip("Imports MDL hitboxes as BoxColliders on their corresponding bones.")]
        public bool importHitBoxes = true;

        [Tooltip("Marks imported HitBox BoxColliders as triggers so they don't collide with player movement physics.")]
        public bool hitBoxCollidersAsTriggers = true;

        [Tooltip("Imports MDL attachment points as child Transform markers.")]
        public bool importAttachments = true;

        [Tooltip("Generates a physics Ragdoll (Rigidbodies, Colliders, and CharacterJoints) on standard Half-Life Bip01 player bones.")]
        public bool generateRagdoll = false;

        public MdlImportOptions Clone()
        {
            return (MdlImportOptions)MemberwiseClone();
        }
    }
}
