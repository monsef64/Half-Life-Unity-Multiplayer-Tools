using System;
using System.IO;
using HalfLifeTools.BspMapImporter.Unity;
using UnityEditor;
using UnityEngine;

namespace HalfLifeTools.BspMapImporter.Editor
{
    /// <summary>
    /// Settings window under Half-Life Tools > BSP Map Import Settings for configuring
    /// default GoldSrc BSP v30 map import options (including Include Bsp Entity script).
    /// </summary>
    public sealed class BspMapImportSettingsWindow : EditorWindow
    {
        private BspImportOptions _options;
        private string _defaultOutputFolder;
        private Vector2 _scrollPos;

        [MenuItem("Half-Life Tools/BSP Map Import Settings", priority = 102)]
        public static void ShowWindow()
        {
            var window = GetWindow<BspMapImportSettingsWindow>("BSP Map Import Settings");
            window.minSize = new Vector2(460f, 520f);
            window.Show();
        }

        private void OnEnable()
        {
            ReloadFromSettings();
        }

        private void ReloadFromSettings()
        {
            _options = HalfLifeToolsSettings.LoadBspImportOptions();
            _defaultOutputFolder = HalfLifeToolsSettings.DefaultMapOutputFolder;
        }

        private void OnGUI()
        {
            if (_options == null)
                ReloadFromSettings();

            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("BSP Map Import Settings (Defaults)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Default settings applied when opening Half-Life Tools > BSP Map Importer and when importing new .bsp assets into Assets/.",
                MessageType.Info);

            EditorGUILayout.Space(6f);

            EditorGUI.BeginChangeCheck();

            EditorGUILayout.LabelField("Destination", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            _defaultOutputFolder = EditorGUILayout.TextField("Default Map Output", _defaultOutputFolder);
            if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
            {
                string picked = EditorUtility.OpenFolderPanel("Select Default Output Folder Inside Assets", Application.dataPath, string.Empty);
                if (!string.IsNullOrEmpty(picked))
                {
                    string norm = Path.GetFullPath(picked).Replace('\\', '/').TrimEnd('/');
                    string data = Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/');
                    if (string.Equals(norm, data, StringComparison.OrdinalIgnoreCase))
                        _defaultOutputFolder = "Assets";
                    else if (norm.StartsWith(data + "/", StringComparison.OrdinalIgnoreCase))
                        _defaultOutputFolder = "Assets" + norm.Substring(data.Length);
                    else
                        EditorUtility.DisplayDialog("Invalid Folder", "Please select a folder inside this project's Assets directory.", "OK");
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Geometry & Colliders", EditorStyles.boldLabel);
            _options.scale = EditorGUILayout.FloatField("Scale (1 unit = 0.0254m)", _options.scale);
            _options.hideSkyBrushes = EditorGUILayout.Toggle("Hide Sky Brushes", _options.hideSkyBrushes);
            _options.generateColliders = EditorGUILayout.Toggle("Generate World Colliders", _options.generateColliders);
            _options.generateClipColliders = EditorGUILayout.Toggle("Generate Player Clip Colliders", _options.generateClipColliders);
            _options.illusionaryColliderMode = (BspIllusionaryColliderMode)EditorGUILayout.EnumPopup(
                "func_illusionary Colliders",
                _options.illusionaryColliderMode);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Occlusion Culling & Map Splitting", EditorStyles.boldLabel);
            _options.splitWorldForOcclusionCulling = EditorGUILayout.Toggle("Split World into Chunks", _options.splitWorldForOcclusionCulling);
            _options.worldChunkSize = EditorGUILayout.Slider("World Chunk Size (m)", _options.worldChunkSize, 4f, 64f);
            _options.markStaticForOcclusionCulling = EditorGUILayout.Toggle("Mark Occluder/Occludee Static", _options.markStaticForOcclusionCulling);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Exact Baked Lightmaps", EditorStyles.boldLabel);
            _options.importLightmaps = EditorGUILayout.Toggle("Import BSP Lightmaps", _options.importLightmaps);
            _options.lightmapAtlasSize = EditorGUILayout.IntPopup(
                "Lightmap Atlas Size",
                _options.lightmapAtlasSize,
                new[] { "512", "1024", "2048", "4096" },
                new[] { 512, 1024, 2048, 4096 });
            _options.lightmapOverbright = EditorGUILayout.Slider("GoldSrc Overbright", _options.lightmapOverbright, 0.5f, 4.0f);
            _options.dynamicLightWeight = EditorGUILayout.Slider("Dynamic Light Weight", _options.dynamicLightWeight, 0f, 1f);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Textures & Skybox", EditorStyles.boldLabel);
            _options.textureFilterMode = (BspTextureFilterMode)EditorGUILayout.EnumPopup("Texture Filter Mode", _options.textureFilterMode);
            _options.importSkybox = EditorGUILayout.Toggle("Import 6-Sided Skybox", _options.importSkybox);
            _options.applySkyboxToScene = EditorGUILayout.Toggle("Apply Skybox to Scene", _options.applySkyboxToScene);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Light Brushes", EditorStyles.boldLabel);
            _options.createLightsForLightBrushes = EditorGUILayout.Toggle("Create Lights for Light Brushes", _options.createLightsForLightBrushes);
            _options.lightBrushIntensity = EditorGUILayout.Slider("Light Brush Intensity", _options.lightBrushIntensity, 0.1f, 4.0f);

            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField("Entities", EditorStyles.boldLabel);
            _options.importEntities = EditorGUILayout.Toggle("Import All Entities", _options.importEntities);
            _options.includeBspEntityScript = EditorGUILayout.Toggle("Include Bsp Entity script", _options.includeBspEntityScript);
            _options.createUnityLightsForLightEntities = EditorGUILayout.Toggle("Create Unity Lights for light*", _options.createUnityLightsForLightEntities);
            _options.importEntityModels = EditorGUILayout.Toggle("Load Entity .mdl Models", _options.importEntityModels);
            _options.importEntityModelAnimations = EditorGUILayout.Toggle("Import Entity .mdl Animations", _options.importEntityModelAnimations);

            if (EditorGUI.EndChangeCheck())
            {
                HalfLifeToolsSettings.DefaultMapOutputFolder = _defaultOutputFolder;
                HalfLifeToolsSettings.SaveBspImportOptions(_options);
            }

            EditorGUILayout.Space(12f);
            if (GUILayout.Button("Reset BSP Map Settings to Defaults", GUILayout.Height(26f)))
            {
                HalfLifeToolsSettings.ResetBspImportOptions();
                ReloadFromSettings();
            }

            EditorGUILayout.EndScrollView();
        }
    }
}
