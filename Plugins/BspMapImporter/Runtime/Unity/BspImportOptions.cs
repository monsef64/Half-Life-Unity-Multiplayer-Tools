using System;
using UnityEngine;

namespace HalfLifeTools.BspMapImporter.Unity
{
    public enum BspTextureFilterMode
    {
        Bilinear = 0,
        Point = 1
    }

    public enum BspIllusionaryColliderMode
    {
        Solid = 0,
        Trigger = 1,
        None = 2
    }

    [Serializable]
    public sealed class BspImportOptions
    {
        [Tooltip("Scale applied to GoldSrc units (1 GoldSrc unit = 1 inch = 0.0254 meters).")]
        public float scale = 0.0254f;

        [Header("Geometry & Colliders")]
        [Tooltip("Hides GoldSrc 'sky' brush faces so the skybox shows through cleanly.")]
        public bool hideSkyBrushes = true;

        [Tooltip("Generates MeshColliders for world geometry and solid brush entities.")]
        public bool generateColliders = true;

        [Tooltip("Generates invisible MeshColliders for player 'clip' brushes.")]
        public bool generateClipColliders = true;

        [Tooltip("Collider behavior for func_illusionary brush entities (Solid adds a MeshCollider, Trigger allows pass-through with hit/trigger detection, None adds no collider).")]
        public BspIllusionaryColliderMode illusionaryColliderMode = BspIllusionaryColliderMode.Solid;

        [Header("Occlusion Culling & Map Splitting")]
        [Tooltip("Splits world geometry into spatial 3D chunks so Unity Occlusion Culling and frustum culling can cull unseen rooms and corridors.")]
        public bool splitWorldForOcclusionCulling = true;

        [Tooltip("Size of each spatial world chunk in Unity meters (smaller = finer occlusion culling, larger = fewer draw calls). Default 16m.")]
        [Range(4f, 64f)]
        public float worldChunkSize = 16f;

        [Tooltip("Marks imported world chunks as Occluder Static / Occludee Static in the Unity Editor so they work immediately with Unity's Occlusion Culling baker.")]
        public bool markStaticForOcclusionCulling = true;

        [Header("Exact Baked Lightmaps")]
        [Tooltip("Imports baked BSP LUMP_LIGHTING RGB lightmaps into packed atlases with exact UV2 coordinates.")]
        public bool importLightmaps = true;

        [Tooltip("Maximum width/height of each packed lightmap atlas texture.")]
        public int lightmapAtlasSize = 2048;

        [Tooltip("GoldSrc overbright multiplier (GoldSrc renders lightmaps at 2.0x scale).")]
        [Range(0.5f, 4.0f)]
        public float lightmapOverbright = 2.0f;

        [Tooltip("How much Unity scene dynamic lights affect lightmapped surfaces (0 = pure baked GoldSrc lightmaps).")]
        [Range(0.0f, 1.0f)]
        public float dynamicLightWeight = 0.25f;

        [Header("Textures & Skybox")]
        public BspTextureFilterMode textureFilterMode = BspTextureFilterMode.Bilinear;

        [Tooltip("Imports 6-sided skybox material from <Half-Life Folder>/<mod>/gfx/env/<skyname>*.tga if available.")]
        public bool importSkybox = true;

        [Tooltip("Assigns the imported skybox material to RenderSettings.skybox when spawning into a scene.")]
        public bool applySkyboxToScene = true;

        [Header("Entities")]
        [Tooltip("Imports all BSP entities from LUMP_ENTITIES (brush entities and point entities).")]
        public bool importEntities = true;

        [Tooltip("Attaches the BspEntity runtime metadata script component to the map root and imported entities (off by default).")]
        public bool includeBspEntityScript = false;

        [Tooltip("Also creates Unity Light components for light / light_spot / light_environment entities (off by default because BSP lightmaps are already baked).")]
        public bool createUnityLightsForLightEntities = false;

        [Tooltip("Detects GoldSrc light-emitting brush textures (~, +0~, lights.rad, info_texlights) and creates colored Unity Lights at those light brushes.")]
        public bool createLightsForLightBrushes = true;

        [Tooltip("Intensity multiplier for Unity Lights created from BSP light brushes.")]
        [Range(0.1f, 4.0f)]
        public float lightBrushIntensity = 1.0f;

        [Tooltip("Attempts to load .mdl models referenced by entities from the configured Half-Life folder (requires MdlPlayerImporter plugin).")]
        public bool importEntityModels = true;

        [Tooltip("Imports skeletal animations for entity .mdl models integrated on the map (off by default to keep map imports fast and static).")]
        public bool importEntityModelAnimations = false;

        public BspImportOptions Clone()
        {
            return (BspImportOptions)MemberwiseClone();
        }
    }
}
