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
        public int ImportedEntityCount { get; set; }
    }

    public sealed class BspResourceResolver
    {
        public Func<string, string> ResolveSkyFaceFile { get; set; }
        public Func<string, string> ResolveModelFile { get; set; }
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

            public bool Equals(MaterialBucketKey other)
            {
                return TexIndex == other.TexIndex &&
                       AtlasIndex == other.AtlasIndex &&
                       Category == other.Category;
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
                    return hash;
                }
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
                    usedMaterialNames);

                materialCache[key] = mat;
                allMaterials.Add(mat);
                return mat;
            }

            // World geometry (dmodels[0])
            if (data.Models != null && data.Models.Length > 0)
            {
                BuildModelGeometry(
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
                    GetOrCreateMaterial,
                    allMeshes);
            }

            // Worldspawn entity metadata + skybox
            BspEntityData worldspawn = FindWorldspawn(data.Entities);
            if (worldspawn != null)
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

                            if (ent.TryGetVector3("origin", out Vector3 gsOrigin))
                                entObj.transform.localPosition = PositionToUnity(gsOrigin, scale);

                            entObj.transform.localRotation = EntityAnglesToUnity(ent);
                            AttachEntityComponent(entObj, ent);

                            bool isTrigger = className.StartsWith("trigger_", StringComparison.OrdinalIgnoreCase);
                            bool isIllusionary = string.Equals(className, "func_illusionary", StringComparison.OrdinalIgnoreCase);
                            bool isLadder = string.Equals(className, "func_ladder", StringComparison.OrdinalIgnoreCase);

                            BuildModelGeometry(
                                entObj.transform,
                                null,
                                data,
                                data.Models[modelIdx],
                                lightmapResult.FaceEntries,
                                options,
                                scale,
                                isTriggerEntity: isTrigger || isLadder,
                                isSolidCollider: options.generateColliders && !isIllusionary && !isTrigger && !isLadder,
                                isInvisibleBrush: isTrigger || isLadder,
                                GetOrCreateMaterial,
                                allMeshes);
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
                            AttachEntityComponent(entObj, ent);

                            if (options.createUnityLightsForLightEntities &&
                                className.StartsWith("light", StringComparison.OrdinalIgnoreCase))
                            {
                                AttachUnityLight(entObj, ent, className);
                            }

                            if (options.importEntityModels &&
                                !string.IsNullOrEmpty(modelVal) &&
                                modelVal.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase) &&
                                resolver?.ResolveModelFile != null)
                            {
                                string mdlDiskPath = resolver.ResolveModelFile(modelVal);
                                if (!string.IsNullOrEmpty(mdlDiskPath))
                                {
                                    AttachEntityMdlVisual(
                                        entObj.transform,
                                        mdlDiskPath,
                                        scale,
                                        mdlTemplateCache,
                                        allTextures,
                                        allMaterials,
                                        allMeshes,
                                        allClips,
                                        setClipEvents);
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

            return new BspBuildResult
            {
                Root = root,
                SkyboxMaterial = skyboxMaterial,
                Textures = allTextures,
                LightmapAtlases = lightmapResult.Atlases,
                Materials = allMaterials,
                Meshes = allMeshes,
                Clips = allClips,
                ImportedEntityCount = entityCount
            };
        }

        private static void BuildModelGeometry(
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
            Func<MaterialBucketKey, Material> getMaterial,
            List<Mesh> builtMeshes)
        {
            if (model.NumFaces <= 0)
                return;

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
                    Category = category
                };

                var targetDict = category == FaceCategory.Water ? waterBuckets : solidBuckets;
                if (!targetDict.TryGetValue(key, out List<int> list))
                {
                    list = new List<int>();
                    targetDict[key] = list;
                }
                list.Add(f);
            }

            if (solidBuckets.Count > 0)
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

                    builtMeshes.Add(solidMesh);
                }
            }

            if (waterBuckets.Count > 0)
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
                    builtMeshes.Add(waterMesh);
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

        private static void AttachEntityMdlVisual(
            Transform parent,
            string mdlDiskPath,
            float scale,
            Dictionary<string, GameObject> templateCache,
            List<Texture2D> allTextures,
            List<Material> allMaterials,
            List<Mesh> allMeshes,
            List<AnimationClip> allClips,
            Action<AnimationClip, AnimationEvent[]> setClipEvents)
        {
            if (templateCache.TryGetValue(mdlDiskPath, out GameObject cachedTemplate))
            {
                if (cachedTemplate != null)
                {
                    var clone = UnityEngine.Object.Instantiate(cachedTemplate, parent, false);
                    clone.name = cachedTemplate.name;
                    clone.SetActive(true);
                }
                return;
            }

            try
            {
                Type parserType = Type.GetType("HalfLifeTools.MdlPlayerImporter.Mdl.MdlV10Parser, HalfLifeTools.MdlPlayerImporter.Runtime");
                Type optionsType = Type.GetType("HalfLifeTools.MdlPlayerImporter.Unity.MdlImportOptions, HalfLifeTools.MdlPlayerImporter.Runtime");
                Type builderType = Type.GetType("HalfLifeTools.MdlPlayerImporter.Unity.MdlPlayerModelBuilder, HalfLifeTools.MdlPlayerImporter.Runtime");

                if (parserType == null || optionsType == null || builderType == null)
                {
                    templateCache[mdlDiskPath] = null;
                    return;
                }

                object parser = Activator.CreateInstance(parserType);
                object mdlData = parserType.GetMethod("Parse", new[] { typeof(string) }).Invoke(parser, new object[] { mdlDiskPath });

                object mdlOptions = Activator.CreateInstance(optionsType);
                optionsType.GetField("scale")?.SetValue(mdlOptions, scale);
                optionsType.GetField("importHitBoxes")?.SetValue(mdlOptions, false);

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
                    templateCache[mdlDiskPath] = null;
                    return;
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
                templateCache[mdlDiskPath] = builtRoot;

                var instance = UnityEngine.Object.Instantiate(builtRoot, parent, false);
                instance.name = builtRoot.name;
                instance.SetActive(true);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BspMapBuilder] Failed to load entity MDL '{mdlDiskPath}': {ex.Message}");
                templateCache[mdlDiskPath] = null;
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
