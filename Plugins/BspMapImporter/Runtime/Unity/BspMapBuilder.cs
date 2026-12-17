using System;
using System.Collections.Generic;
using System.Reflection;
using HalfLifeTools.BspMapImporter.Bsp;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfLifeTools.BspMapImporter.Unity
{
    public sealed class BspBuildResult
    {
        public GameObject Root { get; set; }
        public Material SkyboxMaterial { get; set; }
        public List<Texture2D> Textures { get; set; }
        public List<Texture2D> LightmapAtlases { get; set; }
        public List<Material> Materials { get; set; }
        public List<Mesh> Meshes { get; set; }
        public List<AnimationClip> Clips { get; set; }
        public List<GameObject> OccluderObjects { get; set; }
        public List<GameObject> OccludeeObjects { get; set; }
        public int WorldChunkCount { get; set; }
        public int ImportedEntityCount { get; set; }
        public int LoadedEntityModelCount { get; set; }
        public int CreatedLightBrushCount { get; set; }
        public bool MdlPluginMissing { get; set; }
        public List<string> MissingEntityModels { get; set; }
    }

    public sealed class BspResourceResolver
    {
        public Func<string, string> ResolveSkyFaceFile { get; set; }
        public Func<string, string> ResolveModelFile { get; set; }
        public Func<string[]> ResolveRadFiles { get; set; }
    }

    /// <summary>
    /// Converts parsed GoldSrc BSP v30 data into a complete Unity GameObject hierarchy
    /// with lightmapped world geometry, brush entities, point entities with BspEntity metadata,
    /// skybox material, and optional .mdl entity visuals.
    /// </summary>
    public static class BspMapBuilder
    {
        private enum FaceCategory
        {
            Solid,
            Water,
            Sky,
            Clip,
            Trigger
        }

        private struct MaterialBucketKey : IEquatable<MaterialBucketKey>
        {
            public int TexIndex;
            public int AtlasIndex;
            public FaceCategory Category;
            public byte AlphaByte;

            public bool Equals(MaterialBucketKey other)
            {
                return TexIndex == other.TexIndex &&
                       AtlasIndex == other.AtlasIndex &&
                       Category == other.Category &&
                       AlphaByte == other.AlphaByte;
            }

            public override bool Equals(object obj)
            {
                return obj is MaterialBucketKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = TexIndex;
                    hash = (hash * 397) ^ AtlasIndex;
                    hash = (hash * 397) ^ (int)Category;
                    hash = (hash * 397) ^ AlphaByte;
                    return hash;
                }
            }
        }

        private struct ChunkCoord : IEquatable<ChunkCoord>, IComparable<ChunkCoord>
        {
            public int X;
            public int Y;
            public int Z;

            public bool Equals(ChunkCoord other)
            {
                return X == other.X && Y == other.Y && Z == other.Z;
            }

            public override bool Equals(object obj)
            {
                return obj is ChunkCoord other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = X;
                    hash = (hash * 397) ^ Y;
                    hash = (hash * 397) ^ Z;
                    return hash;
                }
            }

            public int CompareTo(ChunkCoord other)
            {
                int c = X.CompareTo(other.X);
                if (c != 0) return c;
                c = Y.CompareTo(other.Y);
                if (c != 0) return c;
                return Z.CompareTo(other.Z);
            }
        }

        public static BspBuildResult Build(
            BspData data,
            BspImportOptions options = null,
            BspResourceResolver resolver = null,
            Action<AnimationClip, AnimationEvent[]> setClipEvents = null)
        {
            if (data == null)
                throw new ArgumentNullException(nameof(data));

            options = options ?? new BspImportOptions();
            float scale = options.scale > 0f ? options.scale : 0.0254f;

            string mapName = string.IsNullOrWhiteSpace(data.MapName) ? "HalfLifeMap" : data.MapName.Trim();
            var root = new GameObject(mapName);

            MarkRenderModeAlphaTextures(data);
            var diffuseTextures = BspMaterialFactory.BuildDiffuseTextures(data, options);
            var lightmapResult = BspLightmapAtlasBuilder.Build(data, options);

            var allTextures = new List<Texture2D>();
            for (int i = 0; i < diffuseTextures.Count; i++)
            {
                if (diffuseTextures[i] != null)
                    allTextures.Add(diffuseTextures[i]);
            }

            var allMaterials = new List<Material>();
            var usedMaterialNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var materialCache = new Dictionary<MaterialBucketKey, Material>();
            var allMeshes = new List<Mesh>();
            var allClips = new List<AnimationClip>();
            var occluderObjects = new List<GameObject>();
            var occludeeObjects = new List<GameObject>();
            int worldChunkCount = 0;

            Material GetOrCreateMaterial(MaterialBucketKey key)
            {
                if (materialCache.TryGetValue(key, out Material cached))
                    return cached;

                BspTexture bspTex = (key.TexIndex >= 0 && data.Textures != null && key.TexIndex < data.Textures.Length)
                    ? data.Textures[key.TexIndex]
                    : null;
                Texture2D diffTex = (key.TexIndex >= 0 && key.TexIndex < diffuseTextures.Count)
                    ? diffuseTextures[key.TexIndex]
                    : null;
                Texture2D lmAtlas = (key.AtlasIndex >= 0 && key.AtlasIndex < lightmapResult.Atlases.Count)
                    ? lightmapResult.Atlases[key.AtlasIndex]
                    : null;

                Material mat = BspMaterialFactory.CreateSurfaceMaterial(
                    bspTex,
                    diffTex,
                    lmAtlas,
                    key.TexIndex,
                    key.AtlasIndex,
                    options,
                    usedMaterialNames,
                    key.AlphaByte / 255f);

                materialCache[key] = mat;
                allMaterials.Add(mat);
                return mat;
            }

            // World geometry (dmodels[0])
            if (data.Models != null && data.Models.Length > 0)
            {
                worldChunkCount = BuildModelGeometry(
                    root.transform,
                    "WorldGeometry",
                    data,
                    data.Models[0],
                    lightmapResult.FaceEntries,
                    options,
                    scale,
                    isTriggerEntity: false,
                    isSolidCollider: options.generateColliders,
                    isInvisibleBrush: false,
                    splitForOcclusion: options.splitWorldForOcclusionCulling,
                    entityAlphaByte: 255,
                    GetOrCreateMaterial,
                    allMeshes,
                    occluderObjects,
                    occludeeObjects);
            }

            // Worldspawn entity metadata + skybox
            BspEntityData worldspawn = FindWorldspawn(data.Entities);
            if (options.includeBspEntityScript && worldspawn != null)
                AttachEntityComponent(root, worldspawn);

            Material skyboxMaterial = null;
            if (options.importSkybox && resolver?.ResolveSkyFaceFile != null)
            {
                string skyName = worldspawn != null ? worldspawn.GetString("skyname", "desert") : "desert";
                if (string.IsNullOrWhiteSpace(skyName))
                    skyName = "desert";
                skyboxMaterial = BspMaterialFactory.CreateSkyboxMaterial(skyName, resolver.ResolveSkyFaceFile, allTextures);
            }

            // All entities (brush entities + point entities)
            int entityCount = 0;
            int loadedEntityModelCount = 0;
            bool mdlPluginMissing = false;
            var missingEntityModelsSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var targetNameLookup = BuildTargetNameLookup(data.Entities);

            if (options.importEntities && data.Entities != null)
            {
                Transform brushEntitiesRoot = null;
                Transform pointEntitiesRoot = null;
                var categoryFolders = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
                var mdlTemplateCache = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

                try
                {
                    for (int e = 0; e < data.Entities.Count; e++)
                    {
                        var ent = data.Entities[e];
                        if (string.Equals(ent.ClassName, "worldspawn", StringComparison.OrdinalIgnoreCase))
                            continue;

                        entityCount++;
                        string className = string.IsNullOrWhiteSpace(ent.ClassName) ? "unknown_entity" : ent.ClassName.Trim();
                        string modelVal = ent.GetString("model");

                        if (!string.IsNullOrEmpty(modelVal) && modelVal.StartsWith("*") &&
                            int.TryParse(modelVal.Substring(1), out int modelIdx) &&
                            data.Models != null && modelIdx > 0 && modelIdx < data.Models.Length)
                        {
                            if (brushEntitiesRoot == null)
                            {
                                var go = new GameObject("BrushEntities");
                                go.transform.SetParent(root.transform, false);
                                brushEntitiesRoot = go.transform;
                            }

                            var entObj = new GameObject($"{className}_{e}");
                            entObj.transform.SetParent(brushEntitiesRoot, false);

                            BspModel bspModel = data.Models[modelIdx];
                            Vector3 gsOrigin = ResolveBrushEntityOrigin(ent, className, bspModel, targetNameLookup);
                            entObj.transform.localPosition = PositionToUnity(gsOrigin, scale);

                            // GoldSrc brush model geometry is pre-oriented in BSP space.
                            // Entity 'angle'/'angles' on doors, plats, buttons, and triggers specifies
                            // movement direction (SetMovedir), NOT visual rotation of the mesh.
                            entObj.transform.localRotation = Quaternion.identity;
                            if (options.includeBspEntityScript)
                                AttachEntityComponent(entObj, ent);

                            bool isTrigger = className.StartsWith("trigger_", StringComparison.OrdinalIgnoreCase);
                            bool isIllusionary = string.Equals(className, "func_illusionary", StringComparison.OrdinalIgnoreCase);
                            bool isLadder = string.Equals(className, "func_ladder", StringComparison.OrdinalIgnoreCase);
                            bool illusionarySolid = isIllusionary && options.illusionaryColliderMode == BspIllusionaryColliderMode.Solid;
                            bool illusionaryTrigger = isIllusionary && options.illusionaryColliderMode == BspIllusionaryColliderMode.Trigger;
                            int renderMode = ent.GetInt("rendermode", 0);
                            int renderAmt = ent.GetInt("renderamt", 255);
                            byte entityAlphaByte = (renderMode == 2 && renderAmt > 0 && renderAmt < 255)
                                ? (byte)renderAmt
                                : (byte)255;

                            BuildModelGeometry(
                                entObj.transform,
                                null,
                                data,
                                bspModel,
                                lightmapResult.FaceEntries,
                                options,
                                scale,
                                isTriggerEntity: isTrigger || isLadder || illusionaryTrigger,
                                isSolidCollider: options.generateColliders && !isTrigger && !isLadder && (!isIllusionary || illusionarySolid),
                                isInvisibleBrush: isTrigger || isLadder,
                                splitForOcclusion: false,
                                entityAlphaByte: entityAlphaByte,
                                GetOrCreateMaterial,
                                allMeshes,
                                null,
                                null);
                        }
                        else
                        {
                            if (pointEntitiesRoot == null)
                            {
                                var go = new GameObject("Entities");
                                go.transform.SetParent(root.transform, false);
                                pointEntitiesRoot = go.transform;
                            }

                            if (!categoryFolders.TryGetValue(className, out Transform catFolder))
                            {
                                var catGo = new GameObject(className);
                                catGo.transform.SetParent(pointEntitiesRoot, false);
                                catFolder = catGo.transform;
                                categoryFolders[className] = catFolder;
                            }

                            string targetName = ent.GetString("targetname");
                            string entObjName = string.IsNullOrWhiteSpace(targetName)
                                ? $"{className}_{e}"
                                : $"{className}_{targetName}_{e}";

                            var entObj = new GameObject(entObjName);
                            entObj.transform.SetParent(catFolder, false);

                            if (ent.TryGetVector3("origin", out Vector3 gsOrigin))
                                entObj.transform.localPosition = PositionToUnity(gsOrigin, scale);

                            entObj.transform.localRotation = EntityAnglesToUnity(ent);
                            if (options.includeBspEntityScript)
                                AttachEntityComponent(entObj, ent);

                            if (options.createUnityLightsForLightEntities &&
                                className.StartsWith("light", StringComparison.OrdinalIgnoreCase))
                            {
                                AttachUnityLight(entObj, ent, className);
                            }

                            if (options.importEntityModels && resolver?.ResolveModelFile != null)
                            {
                                string[] candidateModels = ResolveCandidateEntityModelPaths(ent, className, modelVal);
                                if (candidateModels != null && candidateModels.Length > 0)
                                {
                                    string mdlDiskPath = null;
                                    for (int c = 0; c < candidateModels.Length; c++)
                                    {
                                        mdlDiskPath = resolver.ResolveModelFile(candidateModels[c]);
                                        if (!string.IsNullOrEmpty(mdlDiskPath))
                                            break;
                                    }

                                    if (!string.IsNullOrEmpty(mdlDiskPath))
                                    {
                                        bool isStaticPickup = IsStaticPickupClass(className);
                                        bool importModelAnimations = options.importEntityModelAnimations && !isStaticPickup;
                                        bool attached = AttachEntityMdlVisual(
                                            entObj.transform,
                                            mdlDiskPath,
                                            scale,
                                            isStaticPickup,
                                            importModelAnimations,
                                            mdlTemplateCache,
                                            allTextures,
                                            allMaterials,
                                            allMeshes,
                                            allClips,
                                            setClipEvents,
                                            out bool pluginMissing);

                                        if (attached)
                                            loadedEntityModelCount++;
                                        else if (pluginMissing)
                                            mdlPluginMissing = true;
                                    }
                                    else
                                    {
                                        missingEntityModelsSet.Add(candidateModels[0]);
                                    }
                                }
                            }
                        }
                    }
                }
                finally
                {
                    foreach (var template in mdlTemplateCache.Values)
                    {
                        if (template != null)
                        {
                            if (Application.isPlaying)
                                UnityEngine.Object.Destroy(template);
                            else
                                UnityEngine.Object.DestroyImmediate(template);
                        }
                    }
                }
            }

            int lightBrushCount = 0;
            if (options.createLightsForLightBrushes)
            {
                lightBrushCount = BspLightBrushBuilder.Build(
                    root.transform,
                    data,
                    options,
                    scale,
                    resolver?.ResolveRadFiles,
                    targetNameLookup);
            }

            return new BspBuildResult
            {
                Root = root,
                SkyboxMaterial = skyboxMaterial,
                Textures = allTextures,
                LightmapAtlases = lightmapResult.Atlases,
                Materials = allMaterials,
                Meshes = allMeshes,
                Clips = allClips,
                OccluderObjects = occluderObjects,
                OccludeeObjects = occludeeObjects,
                WorldChunkCount = worldChunkCount,
                ImportedEntityCount = entityCount,
                LoadedEntityModelCount = loadedEntityModelCount,
                CreatedLightBrushCount = lightBrushCount,
                MdlPluginMissing = mdlPluginMissing,
                MissingEntityModels = new List<string>(missingEntityModelsSet)
            };
        }

        private static void MarkRenderModeAlphaTextures(BspData data)
        {
            if (data?.Entities == null || data.Models == null || data.Faces == null || data.TexInfos == null || data.Textures == null)
                return;

            for (int e = 0; e < data.Entities.Count; e++)
            {
                var ent = data.Entities[e];
                if (ent.GetInt("rendermode", 0) != 4) // kRenderTransAlpha (Solid masked)
                    continue;

                string modelVal = ent.GetString("model");
                if (string.IsNullOrEmpty(modelVal) || !modelVal.StartsWith("*"))
                    continue;

                if (!int.TryParse(modelVal.Substring(1), out int modelIdx) || modelIdx <= 0 || modelIdx >= data.Models.Length)
                    continue;

                var model = data.Models[modelIdx];
                int endFace = Math.Min(data.Faces.Length, model.FirstFace + model.NumFaces);
                for (int f = model.FirstFace; f < endFace; f++)
                {
                    var face = data.Faces[f];
                    if (face.TexInfoIndex < 0 || face.TexInfoIndex >= data.TexInfos.Length)
                        continue;

                    int texIdx = data.TexInfos[face.TexInfoIndex].MipTexIndex;
                    if (texIdx < 0 || texIdx >= data.Textures.Length)
                        continue;

                    var tex = data.Textures[texIdx];
                    if (tex != null && !tex.IsMasked && !tex.IsWater && !tex.IsSky && !tex.IsToolTexture &&
                        BspMaterialFactory.IsPalette255ChromaKeyBlue(tex.PaletteRgb))
                    {
                        tex.IsMasked = true;
                    }
                }
            }
        }

        private static int BuildModelGeometry(
            Transform parent,
            string childNameOverride,
            BspData data,
            BspModel model,
            FaceLightmapEntry[] faceLightmaps,
            BspImportOptions options,
            float scale,
            bool isTriggerEntity,
            bool isSolidCollider,
            bool isInvisibleBrush,
            bool splitForOcclusion,
            byte entityAlphaByte,
            Func<MaterialBucketKey, Material> getMaterial,
            List<Mesh> builtMeshes,
            List<GameObject> occluderObjects,
            List<GameObject> occludeeObjects)
        {
            if (model.NumFaces <= 0)
                return 0;

            var solidBuckets = new Dictionary<MaterialBucketKey, List<int>>();
            var waterBuckets = new Dictionary<MaterialBucketKey, List<int>>();
            var clipFaces = new List<int>();
            var triggerFaces = new List<int>();
            var skyFaces = new List<int>();

            int endFace = Math.Min(data.Faces.Length, model.FirstFace + model.NumFaces);
            for (int f = model.FirstFace; f < endFace; f++)
            {
                var face = data.Faces[f];
                if (face.NumEdges < 3 || face.TexInfoIndex < 0 || face.TexInfoIndex >= data.TexInfos.Length)
                    continue;

                var texInfo = data.TexInfos[face.TexInfoIndex];
                int texIdx = texInfo.MipTexIndex;
                BspTexture bspTex = (texIdx >= 0 && data.Textures != null && texIdx < data.Textures.Length)
                    ? data.Textures[texIdx]
                    : null;

                FaceCategory category = ClassifyFace(bspTex, isInvisibleBrush);
                if (category == FaceCategory.Clip)
                {
                    clipFaces.Add(f);
                    continue;
                }
                if (category == FaceCategory.Trigger)
                {
                    triggerFaces.Add(f);
                    continue;
                }
                if (category == FaceCategory.Sky)
                {
                    if (options.hideSkyBrushes)
                    {
                        skyFaces.Add(f);
                        continue;
                    }
                }

                int atlasIdx = -1;
                if (faceLightmaps != null && f < faceLightmaps.Length && faceLightmaps[f] != null && faceLightmaps[f].HasLightmap)
                    atlasIdx = faceLightmaps[f].AtlasIndex;

                var key = new MaterialBucketKey
                {
                    TexIndex = texIdx,
                    AtlasIndex = atlasIdx,
                    Category = category,
                    AlphaByte = entityAlphaByte
                };

                var targetDict = category == FaceCategory.Water ? waterBuckets : solidBuckets;
                if (!targetDict.TryGetValue(key, out List<int> list))
                {
                    list = new List<int>();
                    targetDict[key] = list;
                }
                list.Add(f);
            }

            int builtChunkCount = 0;

            if (solidBuckets.Count > 0)
            {
                if (splitForOcclusion)
                {
                    float chunkSize = Mathf.Max(2f, options.worldChunkSize);
                    var chunkedSolid = PartitionBucketsIntoChunks(data, solidBuckets, scale, chunkSize);

                    string rootName = string.IsNullOrEmpty(childNameOverride) ? "WorldGeometry" : childNameOverride;
                    var chunksRoot = new GameObject(rootName);
                    chunksRoot.transform.SetParent(parent, false);

                    var sortedCoords = new List<ChunkCoord>(chunkedSolid.Keys);
                    sortedCoords.Sort();

                    for (int c = 0; c < sortedCoords.Count; c++)
                    {
                        ChunkCoord coord = sortedCoords[c];
                        Dictionary<MaterialBucketKey, List<int>> chunkBuckets = chunkedSolid[coord];
                        string chunkName = $"Chunk_{coord.X}_{coord.Y}_{coord.Z}";

                        var chunkObj = new GameObject(chunkName);
                        chunkObj.transform.SetParent(chunksRoot.transform, false);

                        Mesh chunkMesh = BuildMeshFromBuckets(
                            $"{rootName}_{chunkName}",
                            data,
                            faceLightmaps,
                            chunkBuckets,
                            scale,
                            getMaterial,
                            out Material[] mats);

                        if (chunkMesh != null)
                        {
                            var mf = chunkObj.AddComponent<MeshFilter>();
                            mf.sharedMesh = chunkMesh;
                            var mr = chunkObj.AddComponent<MeshRenderer>();
                            mr.sharedMaterials = mats;

                            if (isSolidCollider)
                            {
                                var mc = chunkObj.AddComponent<MeshCollider>();
                                mc.sharedMesh = chunkMesh;
                            }

                            if (HasAnyOpaqueBucket(chunkBuckets, data))
                                occluderObjects?.Add(chunkObj);
                            else
                                occludeeObjects?.Add(chunkObj);

                            builtMeshes.Add(chunkMesh);
                            builtChunkCount++;
                        }
                    }
                }
                else
                {
                    GameObject targetObj;
                    if (!string.IsNullOrEmpty(childNameOverride))
                    {
                        targetObj = new GameObject(childNameOverride);
                        targetObj.transform.SetParent(parent, false);
                    }
                    else
                    {
                        targetObj = parent.gameObject;
                    }

                    Mesh solidMesh = BuildMeshFromBuckets(
                        string.IsNullOrEmpty(childNameOverride) ? parent.name : childNameOverride,
                        data,
                        faceLightmaps,
                        solidBuckets,
                        scale,
                        getMaterial,
                        out Material[] mats);

                    if (solidMesh != null)
                    {
                        var mf = targetObj.AddComponent<MeshFilter>();
                        mf.sharedMesh = solidMesh;
                        var mr = targetObj.AddComponent<MeshRenderer>();
                        mr.sharedMaterials = mats;

                        if (isSolidCollider)
                        {
                            var mc = targetObj.AddComponent<MeshCollider>();
                            mc.sharedMesh = solidMesh;
                        }

                        if (HasAnyOpaqueBucket(solidBuckets, data))
                            occluderObjects?.Add(targetObj);
                        else
                            occludeeObjects?.Add(targetObj);

                        builtMeshes.Add(solidMesh);
                        builtChunkCount = 1;
                    }
                }
            }

            if (waterBuckets.Count > 0)
            {
                if (splitForOcclusion)
                {
                    float chunkSize = Mathf.Max(2f, options.worldChunkSize);
                    var chunkedWater = PartitionBucketsIntoChunks(data, waterBuckets, scale, chunkSize);

                    var waterRoot = new GameObject("Water");
                    waterRoot.transform.SetParent(parent, false);

                    var sortedCoords = new List<ChunkCoord>(chunkedWater.Keys);
                    sortedCoords.Sort();

                    for (int c = 0; c < sortedCoords.Count; c++)
                    {
                        ChunkCoord coord = sortedCoords[c];
                        Dictionary<MaterialBucketKey, List<int>> chunkBuckets = chunkedWater[coord];
                        string chunkName = $"Water_{coord.X}_{coord.Y}_{coord.Z}";

                        var waterObj = new GameObject(chunkName);
                        waterObj.transform.SetParent(waterRoot.transform, false);

                        Mesh waterMesh = BuildMeshFromBuckets(
                            $"{parent.name}_{chunkName}",
                            data,
                            faceLightmaps,
                            chunkBuckets,
                            scale,
                            getMaterial,
                            out Material[] mats);

                        if (waterMesh != null)
                        {
                            var mf = waterObj.AddComponent<MeshFilter>();
                            mf.sharedMesh = waterMesh;
                            var mr = waterObj.AddComponent<MeshRenderer>();
                            mr.sharedMaterials = mats;
                            occludeeObjects?.Add(waterObj);
                            builtMeshes.Add(waterMesh);
                        }
                    }
                }
                else
                {
                    var waterObj = new GameObject("Water");
                    waterObj.transform.SetParent(parent, false);

                    Mesh waterMesh = BuildMeshFromBuckets(
                        $"{parent.name}_Water",
                        data,
                        faceLightmaps,
                        waterBuckets,
                        scale,
                        getMaterial,
                        out Material[] mats);

                    if (waterMesh != null)
                    {
                        var mf = waterObj.AddComponent<MeshFilter>();
                        mf.sharedMesh = waterMesh;
                        var mr = waterObj.AddComponent<MeshRenderer>();
                        mr.sharedMaterials = mats;
                        occludeeObjects?.Add(waterObj);
                        builtMeshes.Add(waterMesh);
                    }
                }
            }

            if (triggerFaces.Count > 0 || isTriggerEntity)
            {
                List<int> colFaces = triggerFaces.Count > 0 ? triggerFaces : CollectAllModelFaces(data, model);
                if (colFaces.Count > 0)
                {
                    Mesh trigMesh = BuildCollisionOnlyMesh($"{parent.name}_Trigger", data, colFaces, scale, out int triCount);
                    if (trigMesh != null)
                    {
                        if (triCount <= 255)
                        {
                            var mc = parent.gameObject.AddComponent<MeshCollider>();
                            mc.sharedMesh = trigMesh;
                            mc.convex = true;
                            mc.isTrigger = true;
                            builtMeshes.Add(trigMesh);
                        }
                        else
                        {
                            // Fallback BoxCollider for complex triggers (>255 tris cannot be convex in PhysX)
                            var box = parent.gameObject.AddComponent<BoxCollider>();
                            box.isTrigger = true;
                            box.center = trigMesh.bounds.center;
                            box.size = trigMesh.bounds.size;
                            if (Application.isPlaying)
                                UnityEngine.Object.Destroy(trigMesh);
                            else
                                UnityEngine.Object.DestroyImmediate(trigMesh);
                        }
                    }
                }
            }

            if (options.generateClipColliders && clipFaces.Count > 0)
            {
                Mesh clipMesh = BuildCollisionOnlyMesh($"{parent.name}_Clip", data, clipFaces, scale, out _);
                if (clipMesh != null)
                {
                    var clipObj = new GameObject("PlayerClip");
                    clipObj.transform.SetParent(parent, false);
                    var mc = clipObj.AddComponent<MeshCollider>();
                    mc.sharedMesh = clipMesh;
                    builtMeshes.Add(clipMesh);
                }
            }

            if (options.generateColliders && options.hideSkyBrushes && skyFaces.Count > 0)
            {
                Mesh skyMesh = BuildCollisionOnlyMesh($"{parent.name}_SkyCollider", data, skyFaces, scale, out _);
                if (skyMesh != null)
                {
                    var skyObj = new GameObject("SkyCollider");
                    skyObj.transform.SetParent(parent, false);
                    var mc = skyObj.AddComponent<MeshCollider>();
                    mc.sharedMesh = skyMesh;
                    builtMeshes.Add(skyMesh);
                }
            }

            return builtChunkCount;
        }

        private static Dictionary<ChunkCoord, Dictionary<MaterialBucketKey, List<int>>> PartitionBucketsIntoChunks(
            BspData data,
            Dictionary<MaterialBucketKey, List<int>> sourceBuckets,
            float scale,
            float chunkSize)
        {
            var chunked = new Dictionary<ChunkCoord, Dictionary<MaterialBucketKey, List<int>>>();
            float invChunk = 1f / Mathf.Max(0.1f, chunkSize);

            foreach (var kvp in sourceBuckets)
            {
                MaterialBucketKey key = kvp.Key;
                List<int> faceList = kvp.Value;

                for (int i = 0; i < faceList.Count; i++)
                {
                    int faceIdx = faceList[i];
                    Vector3 center = ComputeFaceCenterUnity(data, data.Faces[faceIdx], scale);
                    var coord = new ChunkCoord
                    {
                        X = Mathf.FloorToInt(center.x * invChunk),
                        Y = Mathf.FloorToInt(center.y * invChunk),
                        Z = Mathf.FloorToInt(center.z * invChunk)
                    };

                    if (!chunked.TryGetValue(coord, out Dictionary<MaterialBucketKey, List<int>> chunkDict))
                    {
                        chunkDict = new Dictionary<MaterialBucketKey, List<int>>();
                        chunked[coord] = chunkDict;
                    }

                    if (!chunkDict.TryGetValue(key, out List<int> chunkFaces))
                    {
                        chunkFaces = new List<int>();
                        chunkDict[key] = chunkFaces;
                    }

                    chunkFaces.Add(faceIdx);
                }
            }

            return chunked;
        }

        private static Vector3 ComputeFaceCenterUnity(BspData data, BspFace face, float scale)
        {
            if (face == null || face.NumEdges <= 0 || data.SurfEdges == null || data.Edges == null || data.Vertices == null)
                return Vector3.zero;

            Vector3 sum = Vector3.zero;
            int count = 0;
            for (int i = 0; i < face.NumEdges; i++)
            {
                int seIdx = face.FirstEdge + i;
                if (seIdx < 0 || seIdx >= data.SurfEdges.Length)
                    continue;

                int surfEdge = data.SurfEdges[seIdx];
                int vIdx = surfEdge >= 0 ? data.Edges[surfEdge].V0 : data.Edges[-surfEdge].V1;
                if (vIdx < 0 || vIdx >= data.Vertices.Length)
                    continue;

                sum += PositionToUnity(data.Vertices[vIdx], scale);
                count++;
            }

            return count > 0 ? sum / count : Vector3.zero;
        }

        private static bool HasAnyOpaqueBucket(Dictionary<MaterialBucketKey, List<int>> buckets, BspData data)
        {
            foreach (var key in buckets.Keys)
            {
                if (key.AlphaByte < 255 || key.Category == FaceCategory.Water)
                    continue;

                BspTexture tex = (key.TexIndex >= 0 && data.Textures != null && key.TexIndex < data.Textures.Length)
                    ? data.Textures[key.TexIndex]
                    : null;

                if (tex == null || !tex.IsMasked)
                    return true;
            }

            return false;
        }

        private static FaceCategory ClassifyFace(BspTexture tex, bool forceTriggerOrInvisible)
        {
            if (forceTriggerOrInvisible)
                return FaceCategory.Trigger;

            if (tex == null)
                return FaceCategory.Solid;

            if (tex.IsSky)
                return FaceCategory.Sky;

            if (string.Equals(tex.Name, "aaatrigger", StringComparison.OrdinalIgnoreCase))
                return FaceCategory.Trigger;

            if (tex.IsToolTexture)
                return FaceCategory.Clip;

            if (tex.IsWater)
                return FaceCategory.Water;

            return FaceCategory.Solid;
        }

        private static Mesh BuildMeshFromBuckets(
            string meshName,
            BspData data,
            FaceLightmapEntry[] faceLightmaps,
            Dictionary<MaterialBucketKey, List<int>> buckets,
            float scale,
            Func<MaterialBucketKey, Material> getMaterial,
            out Material[] outMaterials)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var uv2s = new List<Vector2>();
            var subMeshIndices = new List<List<int>>();
            var materials = new List<Material>();

            foreach (var kvp in buckets)
            {
                var faceList = kvp.Value;
                var indices = new List<int>();

                for (int fIdx = 0; fIdx < faceList.Count; fIdx++)
                {
                    int faceIndex = faceList[fIdx];
                    var face = data.Faces[faceIndex];
                    var texInfo = data.TexInfos[face.TexInfoIndex];

                    int texW = 64;
                    int texH = 64;
                    if (texInfo.MipTexIndex >= 0 && texInfo.MipTexIndex < data.Textures.Length && data.Textures[texInfo.MipTexIndex] != null)
                    {
                        texW = Math.Max(1, data.Textures[texInfo.MipTexIndex].Width);
                        texH = Math.Max(1, data.Textures[texInfo.MipTexIndex].Height);
                    }

                    Vector3 gsNormal = Vector3.up;
                    if (face.PlaneNum >= 0 && face.PlaneNum < data.Planes.Length)
                    {
                        gsNormal = data.Planes[face.PlaneNum].Normal;
                        if (face.Side != 0)
                            gsNormal = -gsNormal;
                    }
                    Vector3 unityNormal = DirectionToUnity(gsNormal).normalized;

                    FaceLightmapEntry lmEntry = (faceLightmaps != null && faceIndex < faceLightmaps.Length)
                        ? faceLightmaps[faceIndex]
                        : null;
                    bool hasLm = lmEntry != null && lmEntry.HasLightmap;

                    int polyCount = face.NumEdges;
                    int baseVertex = vertices.Count;

                    for (int i = 0; i < polyCount; i++)
                    {
                        int surfEdge = data.SurfEdges[face.FirstEdge + i];
                        int vIdx = surfEdge >= 0 ? data.Edges[surfEdge].V0 : data.Edges[-surfEdge].V1;
                        Vector3 gsPos = data.Vertices[vIdx];

                        vertices.Add(PositionToUnity(gsPos, scale));
                        normals.Add(unityNormal);

                        float s = Vector3.Dot(gsPos, texInfo.SAxis) + texInfo.SOffset;
                        float t = Vector3.Dot(gsPos, texInfo.TAxis) + texInfo.TOffset;
                        uvs.Add(new Vector2(s / texW, 1f - (t / texH)));

                        if (hasLm)
                        {
                            float lmS = (s / 16f) - lmEntry.BMinS + 0.5f;
                            float lmT = (t / 16f) - lmEntry.BMinT + 0.5f;
                            uv2s.Add(new Vector2(
                                (lmEntry.AtlasX + lmS) / lmEntry.AtlasWidth,
                                (lmEntry.AtlasY + lmT) / lmEntry.AtlasHeight));
                        }
                        else
                        {
                            uv2s.Add(Vector2.zero);
                        }
                    }

                    // Fan triangulate convex BSP polygon with normal-verified winding
                    for (int i = 1; i < polyCount - 1; i++)
                    {
                        int i0 = baseVertex;
                        int i1 = baseVertex + i;
                        int i2 = baseVertex + i + 1;

                        Vector3 cross = Vector3.Cross(vertices[i1] - vertices[i0], vertices[i2] - vertices[i0]);
                        if (Vector3.Dot(cross, unityNormal) >= 0f)
                        {
                            indices.Add(i0);
                            indices.Add(i1);
                            indices.Add(i2);
                        }
                        else
                        {
                            indices.Add(i0);
                            indices.Add(i2);
                            indices.Add(i1);
                        }
                    }
                }

                if (indices.Count > 0)
                {
                    subMeshIndices.Add(indices);
                    materials.Add(getMaterial(kvp.Key));
                }
            }

            if (vertices.Count == 0 || subMeshIndices.Count == 0)
            {
                outMaterials = Array.Empty<Material>();
                return null;
            }

            var mesh = new Mesh { name = meshName };
            if (vertices.Count > 65535)
                mesh.indexFormat = IndexFormat.UInt32;

            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, uv2s);

            mesh.subMeshCount = subMeshIndices.Count;
            for (int s = 0; s < subMeshIndices.Count; s++)
                mesh.SetTriangles(subMeshIndices[s], s);

            mesh.RecalculateBounds();
            outMaterials = materials.ToArray();
            return mesh;
        }

        private static Mesh BuildCollisionOnlyMesh(
            string meshName,
            BspData data,
            List<int> faceIndices,
            float scale,
            out int triCount)
        {
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            triCount = 0;

            for (int fIdx = 0; fIdx < faceIndices.Count; fIdx++)
            {
                var face = data.Faces[faceIndices[fIdx]];
                if (face.NumEdges < 3) continue;

                Vector3 gsNormal = Vector3.up;
                if (face.PlaneNum >= 0 && face.PlaneNum < data.Planes.Length)
                {
                    gsNormal = data.Planes[face.PlaneNum].Normal;
                    if (face.Side != 0)
                        gsNormal = -gsNormal;
                }
                Vector3 unityNormal = DirectionToUnity(gsNormal).normalized;

                int baseVertex = vertices.Count;
                for (int i = 0; i < face.NumEdges; i++)
                {
                    int surfEdge = data.SurfEdges[face.FirstEdge + i];
                    int vIdx = surfEdge >= 0 ? data.Edges[surfEdge].V0 : data.Edges[-surfEdge].V1;
                    vertices.Add(PositionToUnity(data.Vertices[vIdx], scale));
                }

                for (int i = 1; i < face.NumEdges - 1; i++)
                {
                    int i0 = baseVertex;
                    int i1 = baseVertex + i;
                    int i2 = baseVertex + i + 1;

                    Vector3 cross = Vector3.Cross(vertices[i1] - vertices[i0], vertices[i2] - vertices[i0]);
                    if (Vector3.Dot(cross, unityNormal) >= 0f)
                    {
                        indices.Add(i0);
                        indices.Add(i1);
                        indices.Add(i2);
                    }
                    else
                    {
                        indices.Add(i0);
                        indices.Add(i2);
                        indices.Add(i1);
                    }
                    triCount++;
                }
            }

            if (vertices.Count == 0 || indices.Count == 0)
                return null;

            var mesh = new Mesh { name = meshName };
            if (vertices.Count > 65535)
                mesh.indexFormat = IndexFormat.UInt32;

            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static List<int> CollectAllModelFaces(BspData data, BspModel model)
        {
            var list = new List<int>(model.NumFaces);
            int end = Math.Min(data.Faces.Length, model.FirstFace + model.NumFaces);
            for (int f = model.FirstFace; f < end; f++)
                list.Add(f);
            return list;
        }

        private static BspEntityData FindWorldspawn(List<BspEntityData> entities)
        {
            if (entities == null) return null;
            for (int i = 0; i < entities.Count; i++)
            {
                if (string.Equals(entities[i].ClassName, "worldspawn", StringComparison.OrdinalIgnoreCase))
                    return entities[i];
            }
            return null;
        }

        private static void AttachEntityComponent(GameObject go, BspEntityData ent)
        {
            var comp = go.AddComponent<BspEntity>();
            comp.className = ent.ClassName;
            comp.targetName = ent.GetString("targetname");
            comp.target = ent.GetString("target");
            comp.model = ent.GetString("model");
            comp.spawnFlags = ent.GetInt("spawnflags");

            if (ent.TryGetVector3("origin", out Vector3 origin))
                comp.goldSrcOrigin = origin;

            if (ent.TryGetVector3("angles", out Vector3 angles))
                comp.goldSrcAngles = angles;
            else
                comp.goldSrcAngles = new Vector3(0f, ent.GetFloat("angle"), 0f);

            foreach (var kvp in ent.Properties)
                comp.properties.Add(new BspEntityProperty { key = kvp.Key, value = kvp.Value });
        }

        private static void AttachUnityLight(GameObject go, BspEntityData ent, string className)
        {
            var light = go.AddComponent<Light>();
            if (string.Equals(className, "light_environment", StringComparison.OrdinalIgnoreCase))
                light.type = LightType.Directional;
            else if (string.Equals(className, "light_spot", StringComparison.OrdinalIgnoreCase))
                light.type = LightType.Spot;
            else
                light.type = LightType.Point;

            string lightProp = ent.GetString("_light");
            if (!string.IsNullOrWhiteSpace(lightProp))
            {
                string[] parts = lightProp.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 3 &&
                    float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float r) &&
                    float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float g) &&
                    float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float b))
                {
                    light.color = new Color(r / 255f, g / 255f, b / 255f, 1f);
                    if (parts.Length >= 4 &&
                        float.TryParse(parts[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float intensity))
                    {
                        light.intensity = Mathf.Clamp(intensity / 200f, 0.2f, 4f);
                        light.range = Mathf.Clamp(intensity * 0.05f, 3f, 30f);
                    }
                }
            }
        }

        private static Dictionary<string, BspEntityData> BuildTargetNameLookup(List<BspEntityData> entities)
        {
            var lookup = new Dictionary<string, BspEntityData>(StringComparer.OrdinalIgnoreCase);
            if (entities == null)
                return lookup;

            for (int i = 0; i < entities.Count; i++)
            {
                string tn = entities[i].GetString("targetname");
                if (!string.IsNullOrWhiteSpace(tn) && !lookup.ContainsKey(tn))
                    lookup[tn] = entities[i];
            }

            return lookup;
        }

        private static Vector3 ResolveBrushEntityOrigin(
            BspEntityData ent,
            string className,
            BspModel bspModel,
            Dictionary<string, BspEntityData> targetNameLookup)
        {
            Vector3 gsOrigin = ent.TryGetVector3("origin", out Vector3 entOrigin)
                ? entOrigin
                : (bspModel != null ? bspModel.Origin : Vector3.zero);

            if (bspModel == null)
                return gsOrigin;

            if (string.Equals(className, "func_train", StringComparison.OrdinalIgnoreCase))
            {
                string target = ent.GetString("target");
                if (!string.IsNullOrEmpty(target) &&
                    targetNameLookup.TryGetValue(target, out BspEntityData targetEnt) &&
                    targetEnt.TryGetVector3("origin", out Vector3 targetOrigin))
                {
                    Vector3 modelCenter = (bspModel.Mins + bspModel.Maxs) * 0.5f;
                    gsOrigin = targetOrigin - modelCenter;
                }
            }
            else if (string.Equals(className, "func_tracktrain", StringComparison.OrdinalIgnoreCase))
            {
                string target = ent.GetString("target");
                if (!string.IsNullOrEmpty(target) &&
                    targetNameLookup.TryGetValue(target, out BspEntityData targetEnt) &&
                    targetEnt.TryGetVector3("origin", out Vector3 targetOrigin))
                {
                    float height = ent.GetFloat("height", 0f);
                    gsOrigin = targetOrigin + new Vector3(0f, 0f, height);
                }
            }

            return gsOrigin;
        }

        private static bool IsStaticPickupClass(string className)
        {
            return className.StartsWith("weapon_", StringComparison.OrdinalIgnoreCase) ||
                   className.StartsWith("ammo_", StringComparison.OrdinalIgnoreCase) ||
                   className.StartsWith("item_", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(className, "weaponbox", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(className, "armoury_entity", StringComparison.OrdinalIgnoreCase);
        }

        private static readonly Dictionary<string, string[]> DefaultEntityModels =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                // Half-Life 1 Weapons
                { "weapon_crowbar", new[] { "models/w_crowbar.mdl" } },
                { "weapon_glock", new[] { "models/w_9mmhandgun.mdl" } },
                { "weapon_9mmhandgun", new[] { "models/w_9mmhandgun.mdl" } },
                { "weapon_mp5", new[] { "models/w_9mmAR.mdl" } },
                { "weapon_9mmAR", new[] { "models/w_9mmAR.mdl" } },
                { "weapon_python", new[] { "models/w_357.mdl" } },
                { "weapon_357", new[] { "models/w_357.mdl" } },
                { "weapon_shotgun", new[] { "models/w_shotgun.mdl" } },
                { "weapon_crossbow", new[] { "models/w_crossbow.mdl" } },
                { "weapon_rpg", new[] { "models/w_rpg.mdl" } },
                { "weapon_gauss", new[] { "models/w_gauss.mdl" } },
                { "weapon_egon", new[] { "models/w_egon.mdl" } },
                { "weapon_hornetgun", new[] { "models/w_hgun.mdl" } },
                { "weapon_handgrenade", new[] { "models/w_grenade.mdl" } },
                { "weapon_satchel", new[] { "models/w_satchel.mdl" } },
                { "weapon_tripmine", new[] { "models/w_tripmine.mdl", "models/p_tripmine.mdl" } },
                { "weapon_snark", new[] { "models/w_sqknest.mdl" } },
                { "weaponbox", new[] { "models/w_weaponbox.mdl" } },

                // Half-Life 1 Ammo
                { "ammo_glockclip", new[] { "models/w_9mmclip.mdl" } },
                { "ammo_9mmclip", new[] { "models/w_9mmclip.mdl" } },
                { "ammo_mp5clip", new[] { "models/w_9mmARclip.mdl" } },
                { "ammo_9mmAR", new[] { "models/w_9mmARclip.mdl" } },
                { "ammo_9mmbox", new[] { "models/w_chainammo.mdl" } },
                { "ammo_mp5grenades", new[] { "models/w_ARgrenade.mdl" } },
                { "ammo_ARgrenades", new[] { "models/w_ARgrenade.mdl" } },
                { "ammo_357", new[] { "models/w_357ammobox.mdl" } },
                { "ammo_buckshot", new[] { "models/w_shotbox.mdl" } },
                { "ammo_crossbow", new[] { "models/w_crossbow_clip.mdl" } },
                { "ammo_rpgclip", new[] { "models/w_rpgammo.mdl" } },
                { "ammo_gaussclip", new[] { "models/w_gaussammo.mdl" } },
                { "ammo_egonclip", new[] { "models/w_gaussammo.mdl" } },

                // Half-Life 1 Items
                { "item_healthkit", new[] { "models/w_medkit.mdl" } },
                { "item_battery", new[] { "models/w_battery.mdl" } },
                { "item_suit", new[] { "models/w_suit.mdl" } },
                { "item_antidote", new[] { "models/w_antidote.mdl" } },
                { "item_security", new[] { "models/w_security.mdl" } },
                { "item_longjump", new[] { "models/w_longjump.mdl" } },

                // Opposing Force Weapons & Ammo
                { "weapon_pipewrench", new[] { "models/w_pipe_wrench.mdl" } },
                { "weapon_knife", new[] { "models/w_knife.mdl" } },
                { "weapon_eagle", new[] { "models/w_desert_eagle.mdl" } },
                { "weapon_m249", new[] { "models/w_saw.mdl" } },
                { "weapon_sniperrifle", new[] { "models/w_m40a1.mdl" } },
                { "weapon_grapple", new[] { "models/w_bgrap.mdl" } },
                { "weapon_sporelauncher", new[] { "models/w_spore_launcher.mdl" } },
                { "weapon_displacer", new[] { "models/w_displacer.mdl" } },
                { "weapon_shockrifle", new[] { "models/w_shock.mdl" } },
                { "weapon_penguin", new[] { "models/w_penguin.mdl" } },
                { "ammo_556", new[] { "models/w_saw_clip.mdl" } },
                { "ammo_762", new[] { "models/w_m40a1clip.mdl" } },
                { "ammo_spore", new[] { "models/spore_ammo.mdl" } },

                // Xen Props
                { "xen_plantlight", new[] { "models/light.mdl" } },
                { "xen_hair", new[] { "models/hair.mdl" } },
                { "xen_tree", new[] { "models/tree.mdl" } },
                { "xen_spore_small", new[] { "models/fungus(small).mdl" } },
                { "xen_spore_medium", new[] { "models/fungus.mdl" } },
                { "xen_spore_large", new[] { "models/fungus(large).mdl" } },

                // Half-Life 1 NPCs & Monsters
                { "monster_scientist", new[] { "models/scientist.mdl" } },
                { "monster_scientist_dead", new[] { "models/scientist.mdl" } },
                { "monster_sitting_scientist", new[] { "models/scientist.mdl" } },
                { "monster_barney", new[] { "models/barney.mdl" } },
                { "monster_barney_dead", new[] { "models/barney.mdl" } },
                { "monster_human_grunt", new[] { "models/hgrunt.mdl" } },
                { "monster_hgrunt_dead", new[] { "models/hgrunt.mdl" } },
                { "monster_human_assassin", new[] { "models/hassassin.mdl" } },
                { "monster_headcrab", new[] { "models/headcrab.mdl" } },
                { "monster_babycrab", new[] { "models/baby_headcrab.mdl" } },
                { "monster_zombie", new[] { "models/zombie.mdl" } },
                { "monster_bullchicken", new[] { "models/bullsquid.mdl" } },
                { "monster_houndeye", new[] { "models/houndeye.mdl" } },
                { "monster_alien_grunt", new[] { "models/agrunt.mdl" } },
                { "monster_alien_slave", new[] { "models/islave.mdl" } },
                { "monster_vortigaunt", new[] { "models/islave.mdl" } },
                { "monster_alien_controller", new[] { "models/controller.mdl" } },
                { "monster_gargantua", new[] { "models/garg.mdl" } },
                { "monster_nihilanth", new[] { "models/nihilanth.mdl" } },
                { "monster_apache", new[] { "models/apache.mdl" } },
                { "monster_osprey", new[] { "models/osprey.mdl" } },
                { "monster_gman", new[] { "models/gman.mdl" } },
                { "monster_tentacle", new[] { "models/tentacle2.mdl" } },
                { "monster_barnacle", new[] { "models/barnacle.mdl" } },
                { "monster_leech", new[] { "models/leech.mdl" } },
                { "monster_ichthyosaur", new[] { "models/icky.mdl" } },
                { "monster_bigmomma", new[] { "models/big_mom.mdl" } },
                { "monster_turret", new[] { "models/turret.mdl" } },
                { "monster_miniturret", new[] { "models/miniturret.mdl" } },
                { "monster_sentry", new[] { "models/sentry.mdl" } },
                { "monster_cockroach", new[] { "models/roach.mdl" } },
                { "monster_rat", new[] { "models/bigrat.mdl" } },
                { "monster_snark", new[] { "models/w_squeak.mdl" } },
                { "monster_satchel", new[] { "models/w_satchel.mdl" } },
                { "monster_tripmine", new[] { "models/p_tripmine.mdl" } }
            };

        private static readonly string[] CsArmouryModels =
        {
            "models/w_mp5.mdl",
            "models/w_tmp.mdl",
            "models/w_p90.mdl",
            "models/w_mac10.mdl",
            "models/w_ak47.mdl",
            "models/w_sg552.mdl",
            "models/w_m4a1.mdl",
            "models/w_aug.mdl",
            "models/w_scout.mdl",
            "models/w_g3sg1.mdl",
            "models/w_awp.mdl",
            "models/w_m3.mdl",
            "models/w_xm1014.mdl",
            "models/w_m249.mdl",
            "models/w_flashbang.mdl",
            "models/w_hegrenade.mdl",
            "models/w_kevlar.mdl",
            "models/w_assault.mdl",
            "models/w_smokegrenade.mdl"
        };

        private static string[] ResolveCandidateEntityModelPaths(BspEntityData ent, string className, string explicitModelVal)
        {
            if (!string.IsNullOrWhiteSpace(explicitModelVal) &&
                explicitModelVal.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase))
            {
                return new[] { explicitModelVal };
            }

            if (string.Equals(className, "armoury_entity", StringComparison.OrdinalIgnoreCase))
            {
                int itemIdx = ent.GetInt("item", 0);
                if (itemIdx >= 0 && itemIdx < CsArmouryModels.Length)
                    return new[] { CsArmouryModels[itemIdx] };
            }

            if (DefaultEntityModels.TryGetValue(className, out string[] mapped))
                return mapped;

            return null;
        }

        private static Type FindMdlType(string fullTypeName)
        {
            Type t = Type.GetType($"{fullTypeName}, HalfLifeTools.MdlPlayerImporter.Runtime");
            if (t != null)
                return t;

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                t = assemblies[i].GetType(fullTypeName, false);
                if (t != null)
                    return t;
            }

            return null;
        }

        private static bool AttachEntityMdlVisual(
            Transform parent,
            string mdlDiskPath,
            float scale,
            bool isStaticPickup,
            bool importModelAnimations,
            Dictionary<string, GameObject> templateCache,
            List<Texture2D> allTextures,
            List<Material> allMaterials,
            List<Mesh> allMeshes,
            List<AnimationClip> allClips,
            Action<AnimationClip, AnimationEvent[]> setClipEvents,
            out bool pluginMissing)
        {
            pluginMissing = false;
            string cacheKey = $"{mdlDiskPath}|{isStaticPickup}|{importModelAnimations}";

            if (templateCache.TryGetValue(cacheKey, out GameObject cachedTemplate))
            {
                if (cachedTemplate != null)
                {
                    var clone = UnityEngine.Object.Instantiate(cachedTemplate, parent, false);
                    clone.name = cachedTemplate.name;
                    clone.SetActive(true);
                    return true;
                }
                return false;
            }

            try
            {
                Type parserType = FindMdlType("HalfLifeTools.MdlPlayerImporter.Mdl.MdlV10Parser");
                Type optionsType = FindMdlType("HalfLifeTools.MdlPlayerImporter.Unity.MdlImportOptions");
                Type builderType = FindMdlType("HalfLifeTools.MdlPlayerImporter.Unity.MdlPlayerModelBuilder");

                if (parserType == null || optionsType == null || builderType == null)
                {
                    pluginMissing = true;
                    templateCache[cacheKey] = null;
                    return false;
                }

                object parser = Activator.CreateInstance(parserType);
                object mdlData = parserType.GetMethod("Parse", new[] { typeof(string) }).Invoke(parser, new object[] { mdlDiskPath });

                object mdlOptions = Activator.CreateInstance(optionsType);
                optionsType.GetField("scale")?.SetValue(mdlOptions, scale);
                optionsType.GetField("importHitBoxes")?.SetValue(mdlOptions, false);
                optionsType.GetField("importAnimations")?.SetValue(mdlOptions, importModelAnimations);
                if (isStaticPickup)
                {
                    optionsType.GetField("onlyDefaultBodyPartModels")?.SetValue(mdlOptions, true);
                    optionsType.GetField("importAttachments")?.SetValue(mdlOptions, false);
                }

                MethodInfo buildMethod = builderType.GetMethod("Build", new[]
                {
                    mdlData.GetType(),
                    optionsType,
                    typeof(Action<AnimationClip, AnimationEvent[]>)
                });

                object buildResult = buildMethod.Invoke(null, new[] { mdlData, mdlOptions, setClipEvents });
                Type resType = buildResult.GetType();
                var builtRoot = resType.GetProperty("Root")?.GetValue(buildResult) as GameObject;
                if (builtRoot == null)
                {
                    templateCache[cacheKey] = null;
                    return false;
                }

                if (resType.GetProperty("Textures")?.GetValue(buildResult) is List<Texture2D> texs)
                    allTextures.AddRange(texs);
                if (resType.GetProperty("Materials")?.GetValue(buildResult) is List<Material> mats)
                    allMaterials.AddRange(mats);
                if (resType.GetProperty("Meshes")?.GetValue(buildResult) is List<Mesh> meshes)
                    allMeshes.AddRange(meshes);
                if (resType.GetProperty("Clips")?.GetValue(buildResult) is List<AnimationClip> clips)
                    allClips.AddRange(clips);

                // Keep inactive template for reuse and instantiate on entity
                builtRoot.SetActive(false);
                templateCache[cacheKey] = builtRoot;

                var instance = UnityEngine.Object.Instantiate(builtRoot, parent, false);
                instance.name = builtRoot.name;
                instance.SetActive(true);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BspMapBuilder] Failed to load entity MDL '{mdlDiskPath}': {ex.Message}");
                templateCache[cacheKey] = null;
                return false;
            }
        }

        private static Vector3 PositionToUnity(Vector3 gs, float scale)
        {
            return new Vector3(-gs.y * scale, gs.z * scale, gs.x * scale);
        }

        private static Vector3 DirectionToUnity(Vector3 gs)
        {
            return new Vector3(-gs.y, gs.z, gs.x);
        }

        private static Quaternion EntityAnglesToUnity(BspEntityData ent)
        {
            if (ent.TryGetVector3("angles", out Vector3 angles))
                return Quaternion.Euler(angles.x, -angles.y, -angles.z);

            float angle = ent.GetFloat("angle", 0f);
            if (Mathf.Approximately(angle, -1f))
                return Quaternion.Euler(-90f, 0f, 0f);
            if (Mathf.Approximately(angle, -2f))
                return Quaternion.Euler(90f, 0f, 0f);

            return Quaternion.Euler(0f, -angle, 0f);
        }
    }
}
