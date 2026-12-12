using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HalfLifeTools.BspMapImporter.Editor
{
    /// <summary>
    /// Settings window under Half-Life Tools > Settings for choosing the Half-Life
    /// installation folder and active mod folder (WADs, skyboxes, models, maps).
    /// </summary>
    public sealed class HalfLifeSettingsWindow : EditorWindow
    {
        private string _hlFolder;
        private string _modFolder;
        private string _extraWadFolders;
        private string _defaultOutputFolder;
        private List<string> _detectedMods = new List<string>();
        private Vector2 _scrollPos;

        [MenuItem("Half-Life Tools/Settings", priority = 100)]
        public static void ShowWindow()
        {
            var window = GetWindow<HalfLifeSettingsWindow>("Half-Life Settings");
            window.minSize = new Vector2(460f, 360f);
            window.Show();
        }

        private void OnEnable()
        {
            LoadFromPrefs();
        }

        private void LoadFromPrefs()
        {
            _hlFolder = HalfLifeToolsSettings.HalfLifeFolder;
            _modFolder = HalfLifeToolsSettings.ModFolder;
            _extraWadFolders = HalfLifeToolsSettings.ExtraWadFolders;
            _defaultOutputFolder = HalfLifeToolsSettings.DefaultMapOutputFolder;
            RefreshDetectedMods();
        }

        private void RefreshDetectedMods()
        {
            _detectedMods = HalfLifeToolsSettings.DetectModFolders(_hlFolder);
            if (_detectedMods.Count > 0 && !_detectedMods.Exists(m => string.Equals(m, _modFolder, StringComparison.OrdinalIgnoreCase)))
            {
                if (_detectedMods.Exists(m => string.Equals(m, "valve", StringComparison.OrdinalIgnoreCase)))
                    _modFolder = "valve";
                else
                    _modFolder = _detectedMods[0];
            }
        }

        private void OnGUI()
        {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Half-Life Tools Settings", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Select your Half-Life installation folder (containing 'valve', 'cstrike', etc.) so the BSP Map Importer " +
                "and Model Importer can automatically load WAD texture packs, skyboxes, and entity .mdl assets.",
                MessageType.Info);

            EditorGUILayout.Space(6f);

            // Half-Life Root Folder
            EditorGUILayout.LabelField("Half-Life Installation Folder", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            _hlFolder = EditorGUILayout.TextField("Half-Life Folder", _hlFolder);
            if (EditorGUI.EndChangeCheck())
            {
                HalfLifeToolsSettings.HalfLifeFolder = _hlFolder;
                RefreshDetectedMods();
            }

            if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
            {
                string initial = Directory.Exists(_hlFolder) ? _hlFolder : string.Empty;
                string picked = EditorUtility.OpenFolderPanel("Select Half-Life Installation Folder", initial, string.Empty);
                if (!string.IsNullOrEmpty(picked))
                {
                    _hlFolder = picked;
                    HalfLifeToolsSettings.HalfLifeFolder = _hlFolder;
                    RefreshDetectedMods();
                    HalfLifeToolsSettings.ModFolder = _modFolder;
                }
            }
            EditorGUILayout.EndHorizontal();

            bool isValid = HalfLifeToolsSettings.IsValidHalfLifeFolder(_hlFolder);
            if (string.IsNullOrWhiteSpace(_hlFolder))
            {
                EditorGUILayout.HelpBox("No Half-Life folder selected yet. Click Browse... to choose your Half-Life directory.", MessageType.Warning);
            }
            else if (!isValid)
            {
                EditorGUILayout.HelpBox(
                    "Could not find a 'valve' folder or Half-Life mod directories inside the selected path. " +
                    "Select the root Half-Life folder (for example: .../steamapps/common/Half-Life).",
                    MessageType.Warning);
            }

            EditorGUILayout.Space(6f);

            // Mod Folder Selection
            EditorGUILayout.LabelField("Active Mod / Game Folder", EditorStyles.boldLabel);
            if (_detectedMods.Count > 0)
            {
                int currentIdx = _detectedMods.FindIndex(m => string.Equals(m, _modFolder, StringComparison.OrdinalIgnoreCase));
                if (currentIdx < 0) currentIdx = 0;

                EditorGUI.BeginChangeCheck();
                int newIdx = EditorGUILayout.Popup("Detected Mod", currentIdx, _detectedMods.ToArray());
                if (EditorGUI.EndChangeCheck() && newIdx >= 0 && newIdx < _detectedMods.Count)
                {
                    _modFolder = _detectedMods[newIdx];
                    HalfLifeToolsSettings.ModFolder = _modFolder;
                }
            }

            EditorGUI.BeginChangeCheck();
            _modFolder = EditorGUILayout.TextField("Mod Subfolder", _modFolder);
            if (EditorGUI.EndChangeCheck())
                HalfLifeToolsSettings.ModFolder = _modFolder;

            EditorGUILayout.Space(6f);

            // Extra WAD search folders
            EditorGUILayout.LabelField("Additional Search Paths", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            _extraWadFolders = EditorGUILayout.TextField(
                new GUIContent("Extra WAD Folders (;)", "Semicolon-separated extra directories containing .wad files."),
                _extraWadFolders);
            if (EditorGUI.EndChangeCheck())
                HalfLifeToolsSettings.ExtraWadFolders = _extraWadFolders;

            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginChangeCheck();
            _defaultOutputFolder = EditorGUILayout.TextField("Default Map Output", _defaultOutputFolder);
            if (EditorGUI.EndChangeCheck())
                HalfLifeToolsSettings.DefaultMapOutputFolder = _defaultOutputFolder;
            if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
            {
                string picked = EditorUtility.OpenFolderPanel("Select Default Output Folder Inside Assets", Application.dataPath, string.Empty);
                if (!string.IsNullOrEmpty(picked))
                {
                    string norm = Path.GetFullPath(picked).Replace('\\', '/').TrimEnd('/');
                    string data = Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/');
                    if (string.Equals(norm, data, StringComparison.OrdinalIgnoreCase))
                    {
                        _defaultOutputFolder = "Assets";
                        HalfLifeToolsSettings.DefaultMapOutputFolder = _defaultOutputFolder;
                    }
                    else if (norm.StartsWith(data + "/", StringComparison.OrdinalIgnoreCase))
                    {
                        _defaultOutputFolder = "Assets" + norm.Substring(data.Length);
                        HalfLifeToolsSettings.DefaultMapOutputFolder = _defaultOutputFolder;
                    }
                    else
                    {
                        EditorUtility.DisplayDialog("Invalid Folder", "Please select a folder inside this Unity project's Assets folder.", "OK");
                    }
                }
            }
            EditorGUILayout.EndHorizontal();

            // Resource Summary Box
            if (isValid)
            {
                EditorGUILayout.Space(10f);
                DrawDetectedResourcesSummary();
            }

            EditorGUILayout.Space(10f);
            if (GUILayout.Button("Clear Settings"))
            {
                HalfLifeToolsSettings.HalfLifeFolder = string.Empty;
                HalfLifeToolsSettings.ModFolder = "valve";
                HalfLifeToolsSettings.ExtraWadFolders = string.Empty;
                HalfLifeToolsSettings.DefaultMapOutputFolder = "Assets/HalfLifeMaps";
                LoadFromPrefs();
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawDetectedResourcesSummary()
        {
            var searchFolders = HalfLifeToolsSettings.GetSearchFoldersForCurrentConfig();
            int wadCount = 0;
            int mapCount = 0;
            int modelCount = 0;
            int skyCount = 0;

            var seenWads = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < searchFolders.Count; i++)
            {
                string dir = searchFolders[i];
                if (!Directory.Exists(dir)) continue;

                string[] wads = Directory.GetFiles(dir, "*.wad");
                for (int w = 0; w < wads.Length; w++)
                {
                    if (seenWads.Add(Path.GetFileName(wads[w])))
                        wadCount++;
                }

                string mapsDir = Path.Combine(dir, "maps");
                if (Directory.Exists(mapsDir))
                    mapCount += Directory.GetFiles(mapsDir, "*.bsp").Length;

                string modelsDir = Path.Combine(dir, "models");
                if (Directory.Exists(modelsDir))
                    modelCount += Directory.GetFiles(modelsDir, "*.mdl", SearchOption.AllDirectories).Length;

                string envDir = Path.Combine(dir, "gfx", "env");
                if (Directory.Exists(envDir))
                    skyCount += Directory.GetFiles(envDir, "*up.tga").Length + Directory.GetFiles(envDir, "*up.bmp").Length;
            }

            EditorGUILayout.LabelField("Detected Half-Life Content", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                $"Active Mod: {_modFolder}  (Detected mods: {string.Join(", ", _detectedMods)})\n" +
                $"WAD Archives: {wadCount}  |  BSP Maps: {mapCount}  |  MDL Models: {modelCount}  |  Skyboxes: {skyCount}",
                MessageType.None);
        }
    }
}
