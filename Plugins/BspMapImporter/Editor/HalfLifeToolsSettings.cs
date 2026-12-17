using System;
using System.Collections.Generic;
using System.IO;
using HalfLifeTools.BspMapImporter.Unity;
using UnityEditor;

namespace HalfLifeTools.BspMapImporter.Editor
{
    /// <summary>
    /// Stores and resolves Half-Life installation paths (WADs, skyboxes, models, maps)
    /// and default BSP map import settings via Unity EditorPrefs.
    /// </summary>
    public static class HalfLifeToolsSettings
    {
        public const string PrefHalfLifeFolder = "HalfLifeTools.HalfLifeFolder";
        public const string PrefModFolder = "HalfLifeTools.ModFolder";
        public const string PrefExtraWadFolders = "HalfLifeTools.ExtraWadFolders";
        public const string PrefDefaultMapOutputFolder = "HalfLifeTools.DefaultMapOutputFolder";

        public const string PrefBspScale = "HalfLifeTools.Bsp.Scale";
        public const string PrefBspHideSkyBrushes = "HalfLifeTools.Bsp.HideSkyBrushes";
        public const string PrefBspGenerateColliders = "HalfLifeTools.Bsp.GenerateColliders";
        public const string PrefBspGenerateClipColliders = "HalfLifeTools.Bsp.GenerateClipColliders";
        public const string PrefBspIllusionaryColliderMode = "HalfLifeTools.Bsp.IllusionaryColliderMode";
        public const string PrefBspSplitWorld = "HalfLifeTools.Bsp.SplitWorldForOcclusionCulling";
        public const string PrefBspWorldChunkSize = "HalfLifeTools.Bsp.WorldChunkSize";
        public const string PrefBspMarkStaticOcclusion = "HalfLifeTools.Bsp.MarkStaticForOcclusionCulling";
        public const string PrefBspImportLightmaps = "HalfLifeTools.Bsp.ImportLightmaps";
        public const string PrefBspLightmapAtlasSize = "HalfLifeTools.Bsp.LightmapAtlasSize";
        public const string PrefBspLightmapOverbright = "HalfLifeTools.Bsp.LightmapOverbright";
        public const string PrefBspDynamicLightWeight = "HalfLifeTools.Bsp.DynamicLightWeight";
        public const string PrefBspTextureFilterMode = "HalfLifeTools.Bsp.TextureFilterMode";
        public const string PrefBspImportSkybox = "HalfLifeTools.Bsp.ImportSkybox";
        public const string PrefBspApplySkyboxToScene = "HalfLifeTools.Bsp.ApplySkyboxToScene";
        public const string PrefBspImportEntities = "HalfLifeTools.Bsp.ImportEntities";
        public const string PrefBspIncludeEntityScript = "HalfLifeTools.Bsp.IncludeBspEntityScript";
        public const string PrefBspCreateLightsForLightEntities = "HalfLifeTools.Bsp.CreateUnityLightsForLightEntities";
        public const string PrefBspCreateLightsForLightBrushes = "HalfLifeTools.Bsp.CreateLightsForLightBrushes";
        public const string PrefBspLightBrushIntensity = "HalfLifeTools.Bsp.LightBrushIntensity";
        public const string PrefBspImportEntityModels = "HalfLifeTools.Bsp.ImportEntityModels";
        public const string PrefBspImportEntityModelAnims = "HalfLifeTools.Bsp.ImportEntityModelAnimations";

        public static string HalfLifeFolder
        {
            get => EditorPrefs.GetString(PrefHalfLifeFolder, string.Empty);
            set => EditorPrefs.SetString(PrefHalfLifeFolder, value != null ? value.Trim() : string.Empty);
        }

        public static string ModFolder
        {
            get
            {
                string mod = EditorPrefs.GetString(PrefModFolder, "valve");
                return string.IsNullOrWhiteSpace(mod) ? "valve" : mod.Trim();
            }
            set => EditorPrefs.SetString(PrefModFolder, string.IsNullOrWhiteSpace(value) ? "valve" : value.Trim());
        }

        public static string ExtraWadFolders
        {
            get => EditorPrefs.GetString(PrefExtraWadFolders, string.Empty);
            set => EditorPrefs.SetString(PrefExtraWadFolders, value != null ? value.Trim() : string.Empty);
        }

        public static string DefaultMapOutputFolder
        {
            get
            {
                string folder = EditorPrefs.GetString(PrefDefaultMapOutputFolder, "Assets/HalfLifeMaps");
                return string.IsNullOrWhiteSpace(folder) ? "Assets/HalfLifeMaps" : folder.Trim();
            }
            set => EditorPrefs.SetString(PrefDefaultMapOutputFolder, string.IsNullOrWhiteSpace(value) ? "Assets/HalfLifeMaps" : value.Trim());
        }

        public static BspImportOptions LoadBspImportOptions()
        {
            var defaults = new BspImportOptions();
            return new BspImportOptions
            {
                scale = EditorPrefs.GetFloat(PrefBspScale, defaults.scale),
                hideSkyBrushes = EditorPrefs.GetBool(PrefBspHideSkyBrushes, defaults.hideSkyBrushes),
                generateColliders = EditorPrefs.GetBool(PrefBspGenerateColliders, defaults.generateColliders),
                generateClipColliders = EditorPrefs.GetBool(PrefBspGenerateClipColliders, defaults.generateClipColliders),
                illusionaryColliderMode = (BspIllusionaryColliderMode)EditorPrefs.GetInt(PrefBspIllusionaryColliderMode, (int)defaults.illusionaryColliderMode),
                splitWorldForOcclusionCulling = EditorPrefs.GetBool(PrefBspSplitWorld, defaults.splitWorldForOcclusionCulling),
                worldChunkSize = EditorPrefs.GetFloat(PrefBspWorldChunkSize, defaults.worldChunkSize),
                markStaticForOcclusionCulling = EditorPrefs.GetBool(PrefBspMarkStaticOcclusion, defaults.markStaticForOcclusionCulling),
                importLightmaps = EditorPrefs.GetBool(PrefBspImportLightmaps, defaults.importLightmaps),
                lightmapAtlasSize = EditorPrefs.GetInt(PrefBspLightmapAtlasSize, defaults.lightmapAtlasSize),
                lightmapOverbright = EditorPrefs.GetFloat(PrefBspLightmapOverbright, defaults.lightmapOverbright),
                dynamicLightWeight = EditorPrefs.GetFloat(PrefBspDynamicLightWeight, defaults.dynamicLightWeight),
                textureFilterMode = (BspTextureFilterMode)EditorPrefs.GetInt(PrefBspTextureFilterMode, (int)defaults.textureFilterMode),
                importSkybox = EditorPrefs.GetBool(PrefBspImportSkybox, defaults.importSkybox),
                applySkyboxToScene = EditorPrefs.GetBool(PrefBspApplySkyboxToScene, defaults.applySkyboxToScene),
                importEntities = EditorPrefs.GetBool(PrefBspImportEntities, defaults.importEntities),
                includeBspEntityScript = EditorPrefs.GetBool(PrefBspIncludeEntityScript, defaults.includeBspEntityScript),
                createUnityLightsForLightEntities = EditorPrefs.GetBool(PrefBspCreateLightsForLightEntities, defaults.createUnityLightsForLightEntities),
                createLightsForLightBrushes = EditorPrefs.GetBool(PrefBspCreateLightsForLightBrushes, defaults.createLightsForLightBrushes),
                lightBrushIntensity = EditorPrefs.GetFloat(PrefBspLightBrushIntensity, defaults.lightBrushIntensity),
                importEntityModels = EditorPrefs.GetBool(PrefBspImportEntityModels, defaults.importEntityModels),
                importEntityModelAnimations = EditorPrefs.GetBool(PrefBspImportEntityModelAnims, defaults.importEntityModelAnimations),
            };
        }

        public static void SaveBspImportOptions(BspImportOptions options)
        {
            if (options == null)
                return;

            EditorPrefs.SetFloat(PrefBspScale, options.scale > 0f ? options.scale : 0.0254f);
            EditorPrefs.SetBool(PrefBspHideSkyBrushes, options.hideSkyBrushes);
            EditorPrefs.SetBool(PrefBspGenerateColliders, options.generateColliders);
            EditorPrefs.SetBool(PrefBspGenerateClipColliders, options.generateClipColliders);
            EditorPrefs.SetInt(PrefBspIllusionaryColliderMode, (int)options.illusionaryColliderMode);
            EditorPrefs.SetBool(PrefBspSplitWorld, options.splitWorldForOcclusionCulling);
            EditorPrefs.SetFloat(PrefBspWorldChunkSize, options.worldChunkSize);
            EditorPrefs.SetBool(PrefBspMarkStaticOcclusion, options.markStaticForOcclusionCulling);
            EditorPrefs.SetBool(PrefBspImportLightmaps, options.importLightmaps);
            EditorPrefs.SetInt(PrefBspLightmapAtlasSize, options.lightmapAtlasSize);
            EditorPrefs.SetFloat(PrefBspLightmapOverbright, options.lightmapOverbright);
            EditorPrefs.SetFloat(PrefBspDynamicLightWeight, options.dynamicLightWeight);
            EditorPrefs.SetInt(PrefBspTextureFilterMode, (int)options.textureFilterMode);
            EditorPrefs.SetBool(PrefBspImportSkybox, options.importSkybox);
            EditorPrefs.SetBool(PrefBspApplySkyboxToScene, options.applySkyboxToScene);
            EditorPrefs.SetBool(PrefBspImportEntities, options.importEntities);
            EditorPrefs.SetBool(PrefBspIncludeEntityScript, options.includeBspEntityScript);
            EditorPrefs.SetBool(PrefBspCreateLightsForLightEntities, options.createUnityLightsForLightEntities);
            EditorPrefs.SetBool(PrefBspCreateLightsForLightBrushes, options.createLightsForLightBrushes);
            EditorPrefs.SetFloat(PrefBspLightBrushIntensity, options.lightBrushIntensity);
            EditorPrefs.SetBool(PrefBspImportEntityModels, options.importEntityModels);
            EditorPrefs.SetBool(PrefBspImportEntityModelAnims, options.importEntityModelAnimations);
        }

        public static void ResetBspImportOptions()
        {
            SaveBspImportOptions(new BspImportOptions());
            DefaultMapOutputFolder = "Assets/HalfLifeMaps";
        }

        public static bool IsValidHalfLifeFolder(string folderPath = null)
        {
            string root = string.IsNullOrEmpty(folderPath) ? HalfLifeFolder : folderPath;
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
                return false;

            return Directory.Exists(Path.Combine(root, "valve")) ||
                   File.Exists(Path.Combine(root, "hl.exe")) ||
                   DetectModFolders(root).Count > 0;
        }

        public static List<string> DetectModFolders(string rootPath = null)
        {
            var mods = new List<string>();
            string root = string.IsNullOrEmpty(rootPath) ? HalfLifeFolder : rootPath;
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
                return mods;

            string[] dirs = Directory.GetDirectories(root);
            for (int i = 0; i < dirs.Length; i++)
            {
                string dir = dirs[i];
                string name = Path.GetFileName(dir);
                if (string.IsNullOrEmpty(name) || name.StartsWith("."))
                    continue;

                bool looksLikeMod =
                    File.Exists(Path.Combine(dir, "liblist.gam")) ||
                    File.Exists(Path.Combine(dir, "halflife.wad")) ||
                    Directory.Exists(Path.Combine(dir, "maps")) ||
                    Directory.GetFiles(dir, "*.wad").Length > 0;

                if (looksLikeMod)
                    mods.Add(name);
            }

            mods.Sort(StringComparer.OrdinalIgnoreCase);
            return mods;
        }

        public static List<string> GetSearchFoldersForCurrentConfig(string bspFilePath = null)
        {
            var folders = new List<string>();
            var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AddIfExists(string path)
            {
                if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
                    return;
                string full = Path.GetFullPath(path);
                if (added.Add(full))
                    folders.Add(full);
            }

            // 1. BSP directory & parent mod directory
            if (!string.IsNullOrEmpty(bspFilePath))
            {
                string bspDir = Path.GetDirectoryName(bspFilePath);
                AddIfExists(bspDir);
                if (!string.IsNullOrEmpty(bspDir))
                    AddIfExists(Directory.GetParent(bspDir)?.FullName);
            }

            // 2. Configured Half-Life active mod folder + valve base fallback
            string hlRoot = HalfLifeFolder;
            if (!string.IsNullOrWhiteSpace(hlRoot) && Directory.Exists(hlRoot))
            {
                string mod = ModFolder;
                AddIfExists(Path.Combine(hlRoot, mod));
                AddIfExists(Path.Combine(hlRoot, mod + "_hd"));
                AddIfExists(Path.Combine(hlRoot, "valve"));
                AddIfExists(Path.Combine(hlRoot, "valve_hd"));
                AddIfExists(hlRoot);
            }

            // 3. Extra custom WAD folders
            string extra = ExtraWadFolders;
            if (!string.IsNullOrWhiteSpace(extra))
            {
                string[] parts = extra.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++)
                    AddIfExists(parts[i].Trim());
            }

            return folders;
        }

        public static string ResolveSkyFacePath(string skyFaceBaseName, string bspFilePath = null)
        {
            if (string.IsNullOrWhiteSpace(skyFaceBaseName))
                return null;

            string[] exts = { ".tga", ".bmp" };
            List<string> searchRoots = GetSearchFoldersForCurrentConfig(bspFilePath);

            for (int i = 0; i < searchRoots.Count; i++)
            {
                string envDir = FindSubdirectoryCaseInsensitive(searchRoots[i], "gfx", "env");
                if (string.IsNullOrEmpty(envDir))
                    continue;

                for (int e = 0; e < exts.Length; e++)
                {
                    string match = FindFileCaseInsensitive(envDir, skyFaceBaseName + exts[e]);
                    if (!string.IsNullOrEmpty(match))
                        return match;
                }
            }

            return null;
        }

        public static string[] ResolveRadFiles(string bspFilePath = null)
        {
            var results = new List<string>();
            var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void TryAdd(string path)
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    string full = Path.GetFullPath(path);
                    if (added.Add(full))
                        results.Add(full);
                }
            }

            List<string> searchRoots = GetSearchFoldersForCurrentConfig(bspFilePath);
            // Reverse order so map-specific / active-mod .rad files override base valve/lights.rad when parsed sequentially
            for (int i = searchRoots.Count - 1; i >= 0; i--)
            {
                TryAdd(FindFileCaseInsensitive(searchRoots[i], "lights.rad"));
            }

            if (!string.IsNullOrEmpty(bspFilePath))
            {
                string bspDir = Path.GetDirectoryName(bspFilePath);
                string mapRadName = Path.GetFileNameWithoutExtension(bspFilePath) + ".rad";
                if (!string.IsNullOrEmpty(bspDir))
                    TryAdd(FindFileCaseInsensitive(bspDir, mapRadName));
            }

            return results.ToArray();
        }

        public static string ResolveRelativeAssetFile(string relativePath, string bspFilePath = null)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                return null;

            string norm = relativePath.Trim().Replace('\\', '/').TrimStart('/');
            string[] segments = norm.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (segments.Length == 0)
                return null;

            List<string> searchRoots = GetSearchFoldersForCurrentConfig(bspFilePath);
            for (int i = 0; i < searchRoots.Count; i++)
            {
                string current = searchRoots[i];
                for (int s = 0; s < segments.Length - 1; s++)
                {
                    current = FindSubdirectoryCaseInsensitive(current, segments[s]);
                    if (string.IsNullOrEmpty(current))
                        break;
                }

                if (!string.IsNullOrEmpty(current))
                {
                    string file = FindFileCaseInsensitive(current, segments[segments.Length - 1]);
                    if (!string.IsNullOrEmpty(file))
                        return file;
                }
            }

            return null;
        }

        private static string FindSubdirectoryCaseInsensitive(string root, params string[] names)
        {
            string current = root;
            for (int n = 0; n < names.Length; n++)
            {
                if (string.IsNullOrEmpty(current) || !Directory.Exists(current))
                    return null;

                string exact = Path.Combine(current, names[n]);
                if (Directory.Exists(exact))
                {
                    current = exact;
                    continue;
                }

                string found = null;
                string[] dirs = Directory.GetDirectories(current);
                for (int i = 0; i < dirs.Length; i++)
                {
                    if (string.Equals(Path.GetFileName(dirs[i]), names[n], StringComparison.OrdinalIgnoreCase))
                    {
                        found = dirs[i];
                        break;
                    }
                }
                current = found;
            }
            return current;
        }

        private static string FindFileCaseInsensitive(string dir, string fileName)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                return null;

            string exact = Path.Combine(dir, fileName);
            if (File.Exists(exact))
                return exact;

            string[] files = Directory.GetFiles(dir);
            for (int i = 0; i < files.Length; i++)
            {
                if (string.Equals(Path.GetFileName(files[i]), fileName, StringComparison.OrdinalIgnoreCase))
                    return files[i];
            }

            return null;
        }
    }
}
