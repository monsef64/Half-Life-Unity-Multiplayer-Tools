using System;
using System.Collections.Generic;
using System.IO;
using HalfLifeTools.BspMapImporter.Bsp;
using HalfLifeTools.BspMapImporter.Unity;
using UnityEditor;
using UnityEngine;
#if UNITY_2020_2_OR_NEWER
using UnityEditor.AssetImporters;
#else
using UnityEditor.Experimental.AssetImporters;
#endif

namespace HalfLifeTools.BspMapImporter.Editor
{
    /// <summary>
    /// Unity ScriptedImporter for GoldSrc (.bsp v30) maps placed inside Assets/.
    /// </summary>
    [ScriptedImporter(1, "bsp")]
    public sealed class BspMapImporter : ScriptedImporter
    {
        public BspImportOptions options = new BspImportOptions();

        private void Reset()
        {
            options = HalfLifeToolsSettings.LoadBspImportOptions();
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            string fullPath = Path.GetFullPath(ctx.assetPath);
            if (!File.Exists(fullPath))
            {
                ctx.LogImportError($"BSP file not found: {fullPath}");
                return;
            }

            List<string> searchFolders = HalfLifeToolsSettings.GetSearchFoldersForCurrentConfig(fullPath);

            BspData bspData;
            try
            {
                var parser = new BspV30Parser();
                bspData = parser.Parse(fullPath, searchFolders);
            }
            catch (Exception ex)
            {
                ctx.LogImportError($"Failed to parse GoldSrc BSP '{ctx.assetPath}': {ex.Message}");
                return;
            }

            var resolver = new BspResourceResolver
            {
                ResolveSkyFaceFile = faceBaseName => HalfLifeToolsSettings.ResolveSkyFacePath(faceBaseName, fullPath),
                ResolveModelFile = relPath => HalfLifeToolsSettings.ResolveRelativeAssetFile(relPath, fullPath),
                ResolveRadFiles = () => HalfLifeToolsSettings.ResolveRadFiles(fullPath)
            };

            BspBuildResult result = BspMapBuilder.Build(
                bspData,
                options,
                resolver,
                (clip, events) => AnimationUtility.SetAnimationEvents(clip, events));

            ApplyOcclusionStaticFlags(result, options);

            ctx.AddObjectToAsset("root", result.Root);
            ctx.SetMainObject(result.Root);

            AddAssetsWithUniqueIds(ctx, "tex", result.Textures);
            AddAssetsWithUniqueIds(ctx, "lm", result.LightmapAtlases);
            AddAssetsWithUniqueIds(ctx, "mat", result.Materials);
            AddAssetsWithUniqueIds(ctx, "mesh", result.Meshes);
            AddAssetsWithUniqueIds(ctx, "clip", result.Clips);

            if (result.SkyboxMaterial != null)
                ctx.AddObjectToAsset("skybox_mat", result.SkyboxMaterial);

            if (bspData.MissingTextures != null && bspData.MissingTextures.Count > 0)
            {
                string reqWads = (bspData.RequiredWads != null && bspData.RequiredWads.Count > 0)
                    ? $" (referenced WADs: {string.Join(", ", bspData.RequiredWads)})"
                    : string.Empty;
                ctx.LogImportWarning(
                    $"Map '{bspData.MapName}' has {bspData.MissingTextures.Count} missing WAD texture(s): " +
                    string.Join(", ", bspData.MissingTextures) +
                    $"{reqWads}. Configure Half-Life Tools > Settings to resolve external WAD textures.");
            }

            if (result.MdlPluginMissing)
            {
                ctx.LogImportWarning(
                    "Entity .mdl models were found on disk, but the MDL Player Importer plugin (Plugins/MdlPlayerImporter) is not installed. " +
                    "Install com.halflifetools.mdl-player-importer to spawn weapon/item/prop .mdl meshes.");
            }
            else if (result.MissingEntityModels != null && result.MissingEntityModels.Count > 0)
            {
                ctx.LogImportWarning(
                    $"Could not locate {result.MissingEntityModels.Count} entity .mdl file(s): " +
                    string.Join(", ", result.MissingEntityModels) +
                    ". Check Half-Life Tools > Settings.");
            }
        }

        internal static void ApplyOcclusionStaticFlags(BspBuildResult result, BspImportOptions options)
        {
            if (result == null || options == null || !options.markStaticForOcclusionCulling)
                return;

            if (result.OccluderObjects != null)
            {
                for (int i = 0; i < result.OccluderObjects.Count; i++)
                {
                    GameObject go = result.OccluderObjects[i];
                    if (go != null)
                    {
                        GameObjectUtility.SetStaticEditorFlags(
                            go,
                            StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                    }
                }
            }

            if (result.OccludeeObjects != null)
            {
                for (int i = 0; i < result.OccludeeObjects.Count; i++)
                {
                    GameObject go = result.OccludeeObjects[i];
                    if (go != null)
                    {
                        GameObjectUtility.SetStaticEditorFlags(
                            go,
                            StaticEditorFlags.OccludeeStatic);
                    }
                }
            }
        }

        private static void AddAssetsWithUniqueIds<T>(AssetImportContext ctx, string prefix, List<T> objects)
            where T : UnityEngine.Object
        {
            if (objects == null)
                return;

            var seen = new HashSet<UnityEngine.Object>();
            for (int i = 0; i < objects.Count; i++)
            {
                T obj = objects[i];
                if (obj == null || !seen.Add(obj))
                    continue;

                string safeName = string.IsNullOrWhiteSpace(obj.name) ? $"{prefix}_{i}" : obj.name;
                ctx.AddObjectToAsset($"{prefix}_{i}_{safeName}", obj);
            }
        }
    }
}
