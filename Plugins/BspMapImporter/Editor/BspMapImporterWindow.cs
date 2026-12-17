using System;
using System.Collections.Generic;
using System.IO;
using HalfLifeTools.BspMapImporter.Bsp;
using HalfLifeTools.BspMapImporter.Unity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfLifeTools.BspMapImporter.Editor
{
    /// <summary>
    /// Editor window under Half-Life Tools > BSP Map Importer for importing any GoldSrc (.bsp v30)
    /// map from disk into the active scene or as saved Unity prefab + lightmap/material assets.
    /// </summary>
    public sealed class BspMapImporterWindow : EditorWindow
    {
        private string _bspFilePath = string.Empty;
        private string _outputFolder = "Assets/HalfLifeMaps";
        private BspImportOptions _options = new BspImportOptions();
        private bool _spawnInActiveScene = true;
        private bool _savePrefabAndAssets = true;
        private Vector2 _scrollPos;
        private string _lastStatus;
        private MessageType _lastStatusType = MessageType.Info;

        [MenuItem("Half-Life Tools/BSP Map Importer", priority = 20)]
        public static void ShowWindow()
        {
            var window = GetWindow<BspMapImporterWindow>("BSP Map Importer");
            window.minSize = new Vector2(460f, 520f);
            window.Show();
        }

        private void OnEnable()
        {
            _outputFolder = HalfLifeToolsSettings.DefaultMapOutputFolder;
            _options = HalfLifeToolsSettings.LoadBspImportOptions();
        }

        private void OnGUI()
        {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("GoldSrc BSP v30 Map Importer", EditorStyles.boldLabel);

            if (!HalfLifeToolsSettings.IsValidHalfLifeFolder())
            {
                EditorGUILayout.HelpBox(
                    "Half-Life installation folder is not set. Configure Half-Life Tools > Settings so external WAD textures, " +
                    "skyboxes (gfx/env), and entity .mdl models can be resolved automatically.",
                    MessageType.Warning);
                if (GUILayout.Button("Open Half-Life Settings..."))
                    HalfLifeSettingsWindow.ShowWindow();
                EditorGUILayout.Space(6f);
            }
            else
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(
                    $"Half-Life Folder: {HalfLifeToolsSettings.HalfLifeFolder}  [{HalfLifeToolsSettings.ModFolder}]",
                    EditorStyles.miniLabel);
                if (GUILayout.Button("Settings...", GUILayout.Width(80f)))
                    HalfLifeSettingsWindow.ShowWindow();
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.Space(4f);
            }

            // Source BSP file
            EditorGUILayout.LabelField("Source Map (.bsp)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            _bspFilePath = EditorGUILayout.TextField("BSP File Path", _bspFilePath);
            if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
            {
                string initialDir = GetInitialBrowseDirectory();
                string picked = EditorUtility.OpenFilePanel("Select GoldSrc BSP Map", initialDir, "bsp");
                if (!string.IsNullOrEmpty(picked))
                    _bspFilePath = picked;
            }
            EditorGUILayout.EndHorizontal();

            // Drag and drop area
            Rect dropArea = GUILayoutUtility.GetRect(0f, 36f, GUILayout.ExpandWidth(true));
            GUI.Box(dropArea, "Drag and drop a .bsp file here", EditorStyles.helpBox);
            HandleDragAndDrop(dropArea);

            EditorGUILayout.Space(8f);

            // Output options
            EditorGUILayout.LabelField("Import Destination", EditorStyles.boldLabel);
            _spawnInActiveScene = EditorGUILayout.Toggle("Spawn in Active Scene", _spawnInActiveScene);
            _savePrefabAndAssets = EditorGUILayout.Toggle("Save Prefab & Assets", _savePrefabAndAssets);

            if (_savePrefabAndAssets)
            {
                EditorGUILayout.BeginHorizontal();
                _outputFolder = EditorGUILayout.TextField("Output Folder", _outputFolder);
                if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
                {
                    string picked = EditorUtility.OpenFolderPanel("Select Output Folder Inside Assets", Application.dataPath, string.Empty);
                    if (!string.IsNullOrEmpty(picked))
                    {
                        string norm = Path.GetFullPath(picked).Replace('\\', '/').TrimEnd('/');
                        string data = Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/');
                        if (string.Equals(norm, data, StringComparison.OrdinalIgnoreCase))
                            _outputFolder = "Assets";
                        else if (norm.StartsWith(data + "/", StringComparison.OrdinalIgnoreCase))
                            _outputFolder = "Assets" + norm.Substring(data.Length);
                        else
                            EditorUtility.DisplayDialog("Invalid Folder", "Output folder must be inside this project's Assets directory.", "OK");
                    }
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.Space(8f);

            // Map import options
            EditorGUILayout.LabelField("Map Import Options", EditorStyles.boldLabel);
            _options.scale = EditorGUILayout.FloatField("Scale (1 unit = 0.0254m)", _options.scale);
            _options.hideSkyBrushes = EditorGUILayout.Toggle("Hide Sky Brushes", _options.hideSkyBrushes);
            _options.generateColliders = EditorGUILayout.Toggle("Generate World Colliders", _options.generateColliders);
            _options.generateClipColliders = EditorGUILayout.Toggle("Generate Player Clip Colliders", _options.generateClipColliders);
            _options.illusionaryColliderMode = (BspIllusionaryColliderMode)EditorGUILayout.EnumPopup(
                "func_illusionary Colliders",
                _options.illusionaryColliderMode);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Occlusion Culling & Map Splitting", EditorStyles.boldLabel);
            _options.splitWorldForOcclusionCulling = EditorGUILayout.Toggle(
                "Split World into Chunks",
                _options.splitWorldForOcclusionCulling);
            if (_options.splitWorldForOcclusionCulling)
            {
                _options.worldChunkSize = EditorGUILayout.Slider(
                    "World Chunk Size (m)",
                    _options.worldChunkSize,
                    4f,
                    64f);
            }
            _options.markStaticForOcclusionCulling = EditorGUILayout.Toggle(
                "Mark Occluder/Occludee Static",
                _options.markStaticForOcclusionCulling);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Exact Baked Lightmaps", EditorStyles.boldLabel);
            _options.importLightmaps = EditorGUILayout.Toggle("Import BSP Lightmaps", _options.importLightmaps);
            if (_options.importLightmaps)
            {
                _options.lightmapAtlasSize = EditorGUILayout.IntPopup(
                    "Lightmap Atlas Size",
                    _options.lightmapAtlasSize,
                    new[] { "512", "1024", "2048", "4096" },
                    new[] { 512, 1024, 2048, 4096 });
                _options.lightmapOverbright = EditorGUILayout.Slider("GoldSrc Overbright", _options.lightmapOverbright, 0.5f, 4.0f);
                _options.dynamicLightWeight = EditorGUILayout.Slider("Dynamic Light Weight", _options.dynamicLightWeight, 0f, 1f);
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Textures & Skybox", EditorStyles.boldLabel);
            _options.textureFilterMode = (BspTextureFilterMode)EditorGUILayout.EnumPopup("Texture Filter Mode", _options.textureFilterMode);
            _options.importSkybox = EditorGUILayout.Toggle("Import 6-Sided Skybox", _options.importSkybox);
            if (_options.importSkybox)
                _options.applySkyboxToScene = EditorGUILayout.Toggle("Apply Skybox to Scene", _options.applySkyboxToScene);

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Light Brushes", EditorStyles.boldLabel);
            _options.createLightsForLightBrushes = EditorGUILayout.Toggle(
                "Create Lights for Light Brushes",
                _options.createLightsForLightBrushes);
            if (_options.createLightsForLightBrushes)
            {
                _options.lightBrushIntensity = EditorGUILayout.Slider(
                    "Light Brush Intensity",
                    _options.lightBrushIntensity,
                    0.1f,
                    4.0f);
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("Entities", EditorStyles.boldLabel);
            _options.importEntities = EditorGUILayout.Toggle("Import All Entities", _options.importEntities);
            if (_options.importEntities)
            {
                _options.includeBspEntityScript = EditorGUILayout.Toggle(
                    "Include Bsp Entity script",
                    _options.includeBspEntityScript);
                _options.createUnityLightsForLightEntities = EditorGUILayout.Toggle(
                    "Create Unity Lights for light*",
                    _options.createUnityLightsForLightEntities);
                _options.importEntityModels = EditorGUILayout.Toggle(
                    "Load Entity .mdl Models",
                    _options.importEntityModels);
                if (_options.importEntityModels)
                {
                    _options.importEntityModelAnimations = EditorGUILayout.Toggle(
                        "Import Entity .mdl Animations",
                        _options.importEntityModelAnimations);
                }
            }

            EditorGUILayout.Space(8f);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Save as Default Settings"))
            {
                HalfLifeToolsSettings.DefaultMapOutputFolder = _outputFolder;
                HalfLifeToolsSettings.SaveBspImportOptions(_options);
                Debug.Log("[Half-Life Tools] Saved current BSP map import options as defaults.");
            }
            if (GUILayout.Button("Map Settings...", GUILayout.Width(110f)))
                BspMapImportSettingsWindow.ShowWindow();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(12f);

            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_bspFilePath) || (!_spawnInActiveScene && !_savePrefabAndAssets)))
            {
                if (GUILayout.Button("Import BSP Map", GUILayout.Height(34f)))
                    ImportBspMap();
            }

            if (!string.IsNullOrEmpty(_lastStatus))
            {
                EditorGUILayout.Space(8f);
                EditorGUILayout.HelpBox(_lastStatus, _lastStatusType);
            }

            EditorGUILayout.EndScrollView();
        }

        private string GetInitialBrowseDirectory()
        {
            if (!string.IsNullOrWhiteSpace(_bspFilePath))
            {
                string dir = Path.GetDirectoryName(_bspFilePath);
                if (Directory.Exists(dir))
                    return dir;
            }

            string hlRoot = HalfLifeToolsSettings.HalfLifeFolder;
            if (!string.IsNullOrWhiteSpace(hlRoot) && Directory.Exists(hlRoot))
            {
                string modMaps = Path.Combine(hlRoot, HalfLifeToolsSettings.ModFolder, "maps");
                if (Directory.Exists(modMaps))
                    return modMaps;

                string valveMaps = Path.Combine(hlRoot, "valve", "maps");
                if (Directory.Exists(valveMaps))
                    return valveMaps;

                return hlRoot;
            }

            return string.Empty;
        }

        private void HandleDragAndDrop(Rect dropArea)
        {
            Event evt = Event.current;
            if ((evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform) && dropArea.Contains(evt.mousePosition))
            {
                string[] paths = DragAndDrop.paths;
                if (paths != null && paths.Length > 0 && paths[0].EndsWith(".bsp", StringComparison.OrdinalIgnoreCase))
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                    if (evt.type == EventType.DragPerform)
                    {
                        DragAndDrop.AcceptDrag();
                        _bspFilePath = paths[0];
                        evt.Use();
                    }
                }
            }
        }

        private void ImportBspMap()
        {
            string fullPath = Path.GetFullPath(_bspFilePath);
            if (!File.Exists(fullPath))
            {
                _lastStatus = $"BSP file not found: {fullPath}";
                _lastStatusType = MessageType.Error;
                return;
            }

            try
            {
                EditorUtility.DisplayProgressBar("Importing GoldSrc BSP", "Parsing BSP & WAD3 textures...", 0.2f);
                List<string> searchFolders = HalfLifeToolsSettings.GetSearchFoldersForCurrentConfig(fullPath);
                var parser = new BspV30Parser();
                BspData bspData = parser.Parse(fullPath, searchFolders);

                EditorUtility.DisplayProgressBar("Importing GoldSrc BSP", "Building geometry, lightmaps & entities...", 0.55f);
                var resolver = new BspResourceResolver
                {
                    ResolveSkyFaceFile = faceBaseName => HalfLifeToolsSettings.ResolveSkyFacePath(faceBaseName, fullPath),
                    ResolveModelFile = relPath => HalfLifeToolsSettings.ResolveRelativeAssetFile(relPath, fullPath),
                    ResolveRadFiles = () => HalfLifeToolsSettings.ResolveRadFiles(fullPath)
                };

                BspBuildResult result = BspMapBuilder.Build(
                    bspData,
                    _options,
                    resolver,
                    (clip, events) => AnimationUtility.SetAnimationEvents(clip, events));

                BspMapImporter.ApplyOcclusionStaticFlags(result, _options);

                string savedPrefabPath = null;
                if (_savePrefabAndAssets)
                {
                    EditorUtility.DisplayProgressBar("Importing GoldSrc BSP", "Saving assets and prefab...", 0.85f);
                    savedPrefabPath = SaveResultAsAssetsAndPrefab(result, _outputFolder);
                }

                if (_spawnInActiveScene)
                {
                    if (_options.importSkybox && _options.applySkyboxToScene && result.SkyboxMaterial != null)
                        RenderSettings.skybox = result.SkyboxMaterial;

                    Selection.activeGameObject = result.Root;
                    EditorSceneManager.MarkSceneDirty(result.Root.scene);
                }
                else
                {
                    DestroyImmediate(result.Root);
                }

                string missingTexMsg = (bspData.MissingTextures != null && bspData.MissingTextures.Count > 0)
                    ? $"\nMissing WAD textures ({bspData.MissingTextures.Count}): {string.Join(", ", bspData.MissingTextures)}"
                    : string.Empty;

                string mdlWarningMsg = string.Empty;
                if (result.MdlPluginMissing)
                {
                    mdlWarningMsg = "\nEntity .mdl models skipped: install Plugins/MdlPlayerImporter to instantiate weapon/item/prop models.";
                }
                else if (result.MissingEntityModels != null && result.MissingEntityModels.Count > 0)
                {
                    mdlWarningMsg = $"\nMissing .mdl files ({result.MissingEntityModels.Count}): {string.Join(", ", result.MissingEntityModels)}";
                }

                _lastStatus =
                    $"Imported '{bspData.MapName}': {result.Meshes.Count} meshes ({result.WorldChunkCount} world chunk(s)), {result.Materials.Count} materials, " +
                    $"{result.LightmapAtlases.Count} lightmap atlas(es), {result.CreatedLightBrushCount} light brush(es), " +
                    $"{result.ImportedEntityCount} entities ({result.LoadedEntityModelCount} .mdl props)." +
                    (savedPrefabPath != null ? $"\nSaved Prefab: {savedPrefabPath}" : string.Empty) +
                    missingTexMsg +
                    mdlWarningMsg;
                _lastStatusType = (string.IsNullOrEmpty(missingTexMsg) && string.IsNullOrEmpty(mdlWarningMsg))
                    ? MessageType.Info
                    : MessageType.Warning;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                _lastStatus = $"Import failed: {ex.Message}";
                _lastStatusType = MessageType.Error;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private static string SaveResultAsAssetsAndPrefab(BspBuildResult result, string baseOutputFolder)
        {
            string mapName = SanitizeFileName(result.Root.name);
            string mapFolder = EnsureAssetFolder($"{baseOutputFolder.TrimEnd('/')}/{mapName}");
            string texFolder = EnsureAssetFolder($"{mapFolder}/Textures");
            string matFolder = EnsureAssetFolder($"{mapFolder}/Materials");
            string meshFolder = EnsureAssetFolder($"{mapFolder}/Meshes");

            AssetDatabase.StartAssetEditing();
            try
            {
                SaveAssetList(result.Textures, texFolder, ".asset");
                SaveAssetList(result.LightmapAtlases, texFolder, ".asset");
                SaveAssetList(result.Materials, matFolder, ".mat");
                if (result.SkyboxMaterial != null)
                {
                    string skyPath = AssetDatabase.GenerateUniqueAssetPath($"{matFolder}/{SanitizeFileName(result.SkyboxMaterial.name)}.mat");
                    AssetDatabase.CreateAsset(result.SkyboxMaterial, skyPath);
                }
                SaveAssetList(result.Meshes, meshFolder, ".asset");

                if (result.Clips != null && result.Clips.Count > 0)
                {
                    string clipFolder = EnsureAssetFolder($"{mapFolder}/Animations");
                    SaveAssetList(result.Clips, clipFolder, ".anim");
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                AssetDatabase.SaveAssets();
            }

            string prefabPath = AssetDatabase.GenerateUniqueAssetPath($"{mapFolder}/{mapName}.prefab");
            PrefabUtility.SaveAsPrefabAssetAndConnect(result.Root, prefabPath, InteractionMode.AutomatedAction);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return prefabPath;
        }

        private static void SaveAssetList<T>(List<T> list, string folder, string extension)
            where T : UnityEngine.Object
        {
            if (list == null)
                return;

            var seen = new HashSet<UnityEngine.Object>();
            var usedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < list.Count; i++)
            {
                T obj = list[i];
                if (obj == null || !seen.Add(obj))
                    continue;

                if (!string.IsNullOrEmpty(AssetDatabase.GetAssetPath(obj)))
                    continue;

                string baseName = SanitizeFileName(string.IsNullOrWhiteSpace(obj.name) ? $"Asset_{i}" : obj.name);
                string candidate = $"{folder}/{baseName}{extension}";
                int suffix = 1;
                while (usedPaths.Contains(candidate) || File.Exists(candidate))
                {
                    candidate = $"{folder}/{baseName}_{suffix}{extension}";
                    suffix++;
                }

                usedPaths.Add(candidate);
                AssetDatabase.CreateAsset(obj, candidate);
            }
        }

        private static string EnsureAssetFolder(string assetPath)
        {
            string norm = assetPath.Replace('\\', '/').TrimEnd('/');
            if (AssetDatabase.IsValidFolder(norm))
                return norm;

            string[] parts = norm.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
            return norm;
        }

        private static string SanitizeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "Unnamed";

            char[] invalid = Path.GetInvalidFileNameChars();
            string cleaned = name;
            for (int i = 0; i < invalid.Length; i++)
                cleaned = cleaned.Replace(invalid[i], '_');

            cleaned = cleaned.Replace('/', '_').Replace('\\', '_').Trim();
            return string.IsNullOrEmpty(cleaned) ? "Unnamed" : cleaned;
        }
    }
}
