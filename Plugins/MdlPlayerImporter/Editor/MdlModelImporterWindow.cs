using System;
using System.IO;
using HalfLifeTools.MdlPlayerImporter.Mdl;
using HalfLifeTools.MdlPlayerImporter.Unity;
using UnityEditor;
using UnityEngine;

namespace HalfLifeTools.MdlPlayerImporter.Editor
{
    /// <summary>
    /// Unity Editor window accessible from Half-Life Tools > Model Importer.
    /// Allows picking any .mdl file and importing it as a Unity Prefab with Legacy Diffuse
    /// materials, optional animations, and optional hitboxes.
    /// </summary>
    public sealed class MdlModelImporterWindow : EditorWindow
    {
        [SerializeField] private string _mdlFilePath = string.Empty;
        [SerializeField] private string _outputFolder = "Assets/HalfLifeModels";

        [SerializeField] private bool _includeAnimations = true;
        [SerializeField] private bool _generateHitBoxes = false;
        [SerializeField] private bool _importPlayerWeapons = false;
        [SerializeField] private bool _importViewModelWeapons = false;
        [SerializeField] private bool _spawnInScene = true;

        [SerializeField] private bool _showAdvanced = false;
        [SerializeField] private MdlImportOptions _advancedOptions = new MdlImportOptions();

        private Vector2 _scrollPos;

        [MenuItem("Half-Life Tools/Model Importer", priority = 10)]
        public static void ShowWindow()
        {
            var window = GetWindow<MdlModelImporterWindow>("HL Model Importer");
            window.minSize = new Vector2(420f, 360f);
            window.Show();
        }

        private void OnEnable()
        {
            var defs = MdlImportSettings.LoadDefaultOptions();
            _outputFolder = MdlImportSettings.DefaultModelOutputFolder;
            _includeAnimations = defs.importAnimations;
            _generateHitBoxes = defs.importHitBoxes;
            _importPlayerWeapons = defs.importPlayerWeapons;
            _importViewModelWeapons = defs.importViewModelWeapons;
            _advancedOptions = defs;
        }

        private void OnGUI()
        {
            HandleDragAndDrop();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Half-Life Model Importer", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Select a GoldSrc (.mdl v10) player model file from anywhere on disk or in your project. " +
                "Companion *T.mdl textures and *01.mdl animation files are loaded automatically.",
                MessageType.Info);

            EditorGUILayout.Space(6f);

            // MDL File Picker
            EditorGUILayout.LabelField("Source MDL File", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            _mdlFilePath = EditorGUILayout.TextField("MDL Path", _mdlFilePath);
            if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
            {
                string initialDir = GetInitialMdlBrowseDirectory();
                string picked = EditorUtility.OpenFilePanel("Select Half-Life .mdl File", initialDir, "mdl");
                if (!string.IsNullOrEmpty(picked))
                    _mdlFilePath = picked;
            }
            EditorGUILayout.EndHorizontal();

            // Output Folder Picker
            EditorGUILayout.BeginHorizontal();
            _outputFolder = EditorGUILayout.TextField("Output Folder", _outputFolder);
            if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
            {
                string pickedFolder = EditorUtility.OpenFolderPanel("Select Output Folder Inside Assets", Application.dataPath, string.Empty);
                if (!string.IsNullOrEmpty(pickedFolder))
                {
                    string rel = ToProjectRelativeAssetsPath(pickedFolder);
                    if (!string.IsNullOrEmpty(rel))
                    {
                        _outputFolder = rel;
                    }
                    else
                    {
                        EditorUtility.DisplayDialog(
                            "Invalid Output Folder",
                            "Please select a folder inside this Unity project's Assets folder.",
                            "OK");
                    }
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8f);

            // Main Checkboxes
            EditorGUILayout.LabelField("Import Options", EditorStyles.boldLabel);
            _includeAnimations = EditorGUILayout.ToggleLeft("Include Animations", _includeAnimations);
            _generateHitBoxes = EditorGUILayout.ToggleLeft("Generate Hitboxes", _generateHitBoxes);
            _importPlayerWeapons = EditorGUILayout.ToggleLeft("Import Player p_weapons (if Player Model)", _importPlayerWeapons);
            if (_importPlayerWeapons)
            {
                int selectedCount = MdlImportSettings.GetSelectedPWeaponIds().Count;
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"Selected p_weapons: {selectedCount} (in game slot order)", EditorStyles.miniLabel);
                if (GUILayout.Button("Select Weapons...", GUILayout.Width(130f)))
                    MdlImportSettingsWindow.ShowWindow();
                EditorGUILayout.EndHorizontal();
            }
            _importViewModelWeapons = EditorGUILayout.ToggleLeft("Import Viewmodel v_weapons (adjusted to player eye)", _importViewModelWeapons);
            if (_importViewModelWeapons)
            {
                int selectedVCount = MdlImportSettings.GetSelectedVWeaponIds().Count;
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField($"Selected v_weapons: {selectedVCount} (in game slot order)", EditorStyles.miniLabel);
                if (GUILayout.Button("Select Viewmodels...", GUILayout.Width(140f)))
                    MdlImportSettingsWindow.ShowWindow();
                EditorGUILayout.EndHorizontal();
            }
            _spawnInScene = EditorGUILayout.ToggleLeft("Spawn Prefab Into Active Scene", _spawnInScene);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Save as Default Settings"))
            {
                var saved = _advancedOptions.Clone();
                saved.importAnimations = _includeAnimations;
                saved.importHitBoxes = _generateHitBoxes;
                saved.importPlayerWeapons = _importPlayerWeapons;
                saved.importViewModelWeapons = _importViewModelWeapons;
                MdlImportSettings.DefaultModelOutputFolder = _outputFolder;
                MdlImportSettings.SaveDefaultOptions(saved);
                Debug.Log("[Half-Life Tools] Saved current MDL import options as defaults.");
            }
            if (GUILayout.Button("MDL Settings...", GUILayout.Width(110f)))
                MdlImportSettingsWindow.ShowWindow();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6f);

            // Advanced Settings
            _showAdvanced = EditorGUILayout.Foldout(_showAdvanced, "Advanced Settings", true);
            if (_showAdvanced)
            {
                EditorGUI.indentLevel++;
                _advancedOptions.scale = EditorGUILayout.FloatField("Scale (GoldSrc -> Meters)", _advancedOptions.scale);
                _advancedOptions.skinFamily = EditorGUILayout.IntField("Skin Family", _advancedOptions.skinFamily);
                _advancedOptions.onlyDefaultBodyPartModels = EditorGUILayout.Toggle("Only Default BodyPart Models", _advancedOptions.onlyDefaultBodyPartModels);

                EditorGUILayout.Space(4f);
                using (new EditorGUI.DisabledScope(!_includeAnimations))
                {
                    _advancedOptions.animationMode = (MdlAnimationMode)EditorGUILayout.EnumPopup("Animation Mode", _advancedOptions.animationMode);
                    _advancedOptions.zeroMotionBoneMovement = EditorGUILayout.Toggle("Zero Motion Bone Movement", _advancedOptions.zeroMotionBoneMovement);
                    _advancedOptions.importAnimationEvents = EditorGUILayout.Toggle("Import Animation Events", _advancedOptions.importAnimationEvents);
                }

                EditorGUILayout.Space(4f);
                _advancedOptions.useCutoutForMaskedTextures = EditorGUILayout.Toggle("Cutout Diffuse For Masked", _advancedOptions.useCutoutForMaskedTextures);
                _advancedOptions.textureFilterMode = (MdlTextureFilterMode)EditorGUILayout.EnumPopup("Texture Filter Mode", _advancedOptions.textureFilterMode);

                EditorGUILayout.Space(4f);
                _advancedOptions.importAttachments = EditorGUILayout.Toggle("Import Attachments", _advancedOptions.importAttachments);
                using (new EditorGUI.DisabledScope(!_generateHitBoxes))
                {
                    _advancedOptions.hitBoxCollidersAsTriggers = EditorGUILayout.Toggle("HitBoxes As Triggers", _advancedOptions.hitBoxCollidersAsTriggers);
                }
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(12f);

            bool canImport = !string.IsNullOrWhiteSpace(_mdlFilePath) && File.Exists(_mdlFilePath);
            using (new EditorGUI.DisabledScope(!canImport))
            {
                if (GUILayout.Button("Import Model", GUILayout.Height(32f)))
                    ImportModel();
            }

            if (!string.IsNullOrWhiteSpace(_mdlFilePath) && !File.Exists(_mdlFilePath))
            {
                EditorGUILayout.HelpBox("Selected .mdl file does not exist.", MessageType.Warning);
            }

            EditorGUILayout.EndScrollView();
        }

        private void HandleDragAndDrop()
        {
            Event evt = Event.current;
            if (evt == null)
                return;

            if (evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform)
            {
                if (DragAndDrop.paths == null || DragAndDrop.paths.Length == 0)
                    return;

                string candidate = null;
                for (int i = 0; i < DragAndDrop.paths.Length; i++)
                {
                    if (DragAndDrop.paths[i].EndsWith(".mdl", StringComparison.OrdinalIgnoreCase))
                    {
                        candidate = DragAndDrop.paths[i];
                        break;
                    }
                }

                if (candidate == null)
                    return;

                DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                if (evt.type == EventType.DragPerform)
                {
                    DragAndDrop.AcceptDrag();
                    _mdlFilePath = candidate;
                    Repaint();
                }
                evt.Use();
            }
        }

        private void ImportModel()
        {
            string normalizedOutput = string.IsNullOrWhiteSpace(_outputFolder)
                ? "Assets/HalfLifeModels"
                : _outputFolder.Trim().Replace('\\', '/').TrimEnd('/');

            if (!normalizedOutput.Equals("Assets", StringComparison.OrdinalIgnoreCase) &&
                !normalizedOutput.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog(
                    "Invalid Output Folder",
                    "Output Folder must be inside 'Assets' (e.g. Assets/HalfLifeModels).",
                    "OK");
                return;
            }

            MdlData mdlData;
            try
            {
                var parser = new MdlV10Parser();
                mdlData = parser.Parse(_mdlFilePath);
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Failed to Parse MDL", ex.Message, "OK");
                Debug.LogException(ex);
                return;
            }

            if (mdlData.IsSequenceGroupFile)
            {
                EditorUtility.DisplayDialog(
                    "Sequence Group File",
                    "The selected file is a GoldSrc sequence group file (IDSQ). Please select the main .mdl model file instead.",
                    "OK");
                return;
            }

            var options = _advancedOptions.Clone();
            options.importAnimations = _includeAnimations;
            options.importHitBoxes = _generateHitBoxes;
            options.importPlayerWeapons = _importPlayerWeapons;
            options.importViewModelWeapons = _importViewModelWeapons;
            if (options.importPlayerWeapons)
                options.pWeaponFiles = MdlImportSettings.ResolveSelectedPWeaponEntries(_mdlFilePath);
            if (options.importViewModelWeapons)
                options.vWeaponFiles = MdlImportSettings.ResolveSelectedVWeaponEntries(_mdlFilePath);

            GameObject savedPrefab = ImportMdlToPrefabAsset(
                _mdlFilePath,
                normalizedOutput,
                options,
                out string prefabPath,
                out int clipCount,
                out int weaponCount);

            if (savedPrefab == null)
                return;

            if (_spawnInScene)
            {
                var instance = PrefabUtility.InstantiatePrefab(savedPrefab) as GameObject;
                if (instance != null)
                {
                    Undo.RegisterCreatedObjectUndo(instance, $"Import {savedPrefab.name}");
                    Selection.activeGameObject = instance;
                }
            }
            else
            {
                Selection.activeObject = savedPrefab;
                EditorGUIUtility.PingObject(savedPrefab);
            }

            Debug.Log($"[Half-Life Tools] Imported '{savedPrefab.name}' to '{prefabPath}' " +
                      $"(Animations: {clipCount}, HitBoxes: {_generateHitBoxes}, p_weapons: {weaponCount}).");
        }

        internal static GameObject ImportMdlToPrefabAsset(
            string mdlFilePath,
            string outputFolder,
            MdlImportOptions options,
            out string prefabPath,
            out int clipCount,
            out int weaponCount)
        {
            prefabPath = string.Empty;
            clipCount = 0;
            weaponCount = 0;

            string normalizedOutput = string.IsNullOrWhiteSpace(outputFolder)
                ? "Assets/HalfLifeModels"
                : outputFolder.Trim().Replace('\\', '/').TrimEnd('/');

            if (!normalizedOutput.Equals("Assets", StringComparison.OrdinalIgnoreCase) &&
                !normalizedOutput.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog(
                    "Invalid Output Folder",
                    "Output Folder must be inside 'Assets' (e.g. Assets/HalfLifeModels).",
                    "OK");
                return null;
            }

            MdlData mdlData;
            try
            {
                var parser = new MdlV10Parser();
                mdlData = parser.Parse(mdlFilePath);
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Failed to Parse MDL", ex.Message, "OK");
                Debug.LogException(ex);
                return null;
            }

            if (mdlData.IsSequenceGroupFile)
            {
                EditorUtility.DisplayDialog(
                    "Sequence Group File",
                    "The selected file is a GoldSrc sequence group file (IDSQ). Please select the main .mdl model file instead.",
                    "OK");
                return null;
            }

            MdlBuildResult build = null;
            try
            {
                build = MdlPlayerModelBuilder.Build(mdlData, options, AnimationUtility.SetAnimationEvents);
                clipCount = build.Clips != null ? build.Clips.Count : 0;
                weaponCount = build.AttachedWeapons != null ? build.AttachedWeapons.Count : 0;

                string modelFolderName = SanitizeAssetName(
                    !string.IsNullOrWhiteSpace(build.Root.name)
                        ? build.Root.name
                        : Path.GetFileNameWithoutExtension(mdlFilePath),
                    "HalfLifeModel");

                EnsureAssetFolder(normalizedOutput);
                string modelRootFolder = AssetDatabase.GenerateUniqueAssetPath($"{normalizedOutput}/{modelFolderName}");
                EnsureAssetFolder(modelRootFolder);

                SaveSubAssets(build, options, modelRootFolder, modelFolderName);

                prefabPath = AssetDatabase.GenerateUniqueAssetPath($"{modelRootFolder}/{modelFolderName}.prefab");
                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(build.Root, prefabPath);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                return savedPrefab;
            }
            catch (Exception ex)
            {
                EditorUtility.DisplayDialog("Import Failed", ex.Message, "OK");
                Debug.LogException(ex);
                return null;
            }
            finally
            {
                if (build != null && build.Root != null)
                    DestroyImmediate(build.Root);
            }
        }

        private static void SaveSubAssets(
            MdlBuildResult build,
            MdlImportOptions options,
            string modelRootFolder,
            string modelFolderName)
        {
            try
            {
                AssetDatabase.StartAssetEditing();

                if (build.Textures != null && build.Textures.Count > 0)
                {
                    string texFolder = $"{modelRootFolder}/Textures";
                    EnsureAssetFolder(texFolder);
                    for (int i = 0; i < build.Textures.Count; i++)
                    {
                        Texture2D tex = build.Textures[i];
                        if (tex == null) continue;
                        string texName = SanitizeAssetName(tex.name, $"tex_{i}");
                        string texPath = AssetDatabase.GenerateUniqueAssetPath($"{texFolder}/{texName}.asset");
                        AssetDatabase.CreateAsset(tex, texPath);
                    }
                }

                if (build.Materials != null && build.Materials.Count > 0)
                {
                    string matFolder = $"{modelRootFolder}/Materials";
                    EnsureAssetFolder(matFolder);
                    for (int i = 0; i < build.Materials.Count; i++)
                    {
                        Material mat = build.Materials[i];
                        if (mat == null) continue;
                        string matName = SanitizeAssetName(mat.name, $"mat_{i}");
                        string matPath = AssetDatabase.GenerateUniqueAssetPath($"{matFolder}/{matName}.mat");
                        AssetDatabase.CreateAsset(mat, matPath);
                    }
                }

                if (build.Meshes != null && build.Meshes.Count > 0)
                {
                    string meshFolder = $"{modelRootFolder}/Meshes";
                    EnsureAssetFolder(meshFolder);
                    for (int i = 0; i < build.Meshes.Count; i++)
                    {
                        Mesh mesh = build.Meshes[i];
                        if (mesh == null) continue;
                        string meshName = SanitizeAssetName(mesh.name, $"mesh_{i}");
                        string meshPath = AssetDatabase.GenerateUniqueAssetPath($"{meshFolder}/{meshName}.asset");
                        AssetDatabase.CreateAsset(mesh, meshPath);
                    }
                }

                if (build.GenericAvatar != null)
                {
                    string avatarPath = AssetDatabase.GenerateUniqueAssetPath($"{modelRootFolder}/{modelFolderName}_Avatar.asset");
                    AssetDatabase.CreateAsset(build.GenericAvatar, avatarPath);
                }

                if (build.Clips != null && build.Clips.Count > 0)
                {
                    string animFolder = $"{modelRootFolder}/Animations";
                    EnsureAssetFolder(animFolder);
                    for (int i = 0; i < build.Clips.Count; i++)
                    {
                        AnimationClip clip = build.Clips[i];
                        if (clip == null) continue;

                        if (options.animationMode == MdlAnimationMode.Generic)
                        {
                            var settings = AnimationUtility.GetAnimationClipSettings(clip);
                            settings.loopTime = clip.wrapMode == WrapMode.Loop;
                            AnimationUtility.SetAnimationClipSettings(clip, settings);
                        }

                        string clipName = SanitizeAssetName(clip.name, $"anim_{i}");
                        string clipPath = AssetDatabase.GenerateUniqueAssetPath($"{animFolder}/{clipName}.anim");
                        AssetDatabase.CreateAsset(clip, clipPath);
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        private static void EnsureAssetFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath))
                return;

            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        internal static string ToProjectRelativeAssetsPath(string absolutePath)
        {
            string normPath = Path.GetFullPath(absolutePath).Replace('\\', '/').TrimEnd('/');
            string normDataPath = Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/');

            if (string.Equals(normPath, normDataPath, StringComparison.OrdinalIgnoreCase))
                return "Assets";

            if (normPath.StartsWith(normDataPath + "/", StringComparison.OrdinalIgnoreCase))
                return "Assets" + normPath.Substring(normDataPath.Length);

            return null;
        }

        private string GetInitialMdlBrowseDirectory()
        {
            return GetInitialMdlBrowseDirectory(_mdlFilePath);
        }

        internal static string GetInitialMdlBrowseDirectory(string currentPath)
        {
            if (!string.IsNullOrEmpty(currentPath) && File.Exists(currentPath))
                return Path.GetDirectoryName(currentPath);

            string hlFolder = EditorPrefs.GetString("HalfLifeTools.HalfLifeFolder", string.Empty);
            if (!string.IsNullOrWhiteSpace(hlFolder) && Directory.Exists(hlFolder))
            {
                string mod = EditorPrefs.GetString("HalfLifeTools.ModFolder", "valve");
                if (!string.IsNullOrWhiteSpace(mod))
                {
                    string modModels = Path.Combine(hlFolder, mod.Trim(), "models");
                    if (Directory.Exists(modModels))
                        return modModels;
                }

                string valveModels = Path.Combine(hlFolder, "valve", "models");
                if (Directory.Exists(valveModels))
                    return valveModels;

                return hlFolder;
            }

            return Application.dataPath;
        }

        private static string SanitizeAssetName(string rawName, string fallback)
        {
            if (string.IsNullOrWhiteSpace(rawName))
                return fallback;

            char[] invalid = Path.GetInvalidFileNameChars();
            string cleaned = rawName.Trim();
            for (int i = 0; i < invalid.Length; i++)
                cleaned = cleaned.Replace(invalid[i], '_');

            cleaned = cleaned.Replace('/', '_').Replace('\\', '_').Trim('.');
            return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
        }
    }
}
