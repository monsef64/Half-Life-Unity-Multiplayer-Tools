using System;
using System.Collections.Generic;
using HalfLifeTools.BspMapImporter.Bsp;
using UnityEngine;

namespace HalfLifeTools.BspMapImporter.Unity
{
    /// <summary>
    /// Decodes GoldSrc BSP/WAD3 textures into Unity Texture2D assets and constructs
    /// GoldSrc Lightmapped, Cutout, Legacy Diffuse, Water, and 6-Sided Skybox materials.
    /// </summary>
    public static class BspMaterialFactory
    {
        public const string LightmappedShaderName = "HalfLifeTools/GoldSrc Lightmapped";
        public const string LightmappedCutoutShaderName = "HalfLifeTools/GoldSrc Lightmapped Cutout";

        public static Shader FindLightmappedShader()
        {
            return Shader.Find(LightmappedShaderName)
                ?? Shader.Find("Legacy Shaders/Lightmapped/Diffuse")
                ?? FindLegacyDiffuseShader();
        }

        public static Shader FindLightmappedCutoutShader()
        {
            return Shader.Find(LightmappedCutoutShaderName)
                ?? Shader.Find("Legacy Shaders/Transparent/Cutout/Diffuse")
                ?? FindLightmappedShader();
        }

        public static Shader FindLegacyDiffuseShader()
        {
            return Shader.Find("Legacy Shaders/Diffuse")
                ?? Shader.Find("Diffuse")
                ?? Shader.Find("Standard");
        }

        public static Shader FindLegacyTransparentShader()
        {
            return Shader.Find("Legacy Shaders/Transparent/Diffuse")
                ?? Shader.Find("Transparent/Diffuse")
                ?? FindLegacyDiffuseShader();
        }

        public static List<Texture2D> BuildDiffuseTextures(BspData data, BspImportOptions options)
        {
            var result = new List<Texture2D>();
            if (data?.Textures == null || data.Textures.Length == 0)
                return result;

            options = options ?? new BspImportOptions();
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < data.Textures.Length; i++)
            {
                var src = data.Textures[i];
                if (src == null || src.PaletteIndices == null || src.PaletteRgb == null || src.Width <= 0 || src.Height <= 0)
                {
                    result.Add(null);
                    continue;
                }

                bool hasAlpha = src.IsMasked;
                var tex = new Texture2D(src.Width, src.Height, hasAlpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, true);
                tex.name = MakeUniqueName(SanitizeTexName(src.Name, $"tex_{i}"), usedNames);
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.filterMode = options.textureFilterMode == BspTextureFilterMode.Point
                    ? FilterMode.Point
                    : FilterMode.Bilinear;

                var pixels = new Color32[src.Width * src.Height];
                for (int row = 0; row < src.Height; row++)
                {
                    int srcRow = src.Height - 1 - row;
                    for (int col = 0; col < src.Width; col++)
                    {
                        int srcPixel = srcRow * src.Width + col;
                        int dstPixel = row * src.Width + col;

                        byte palIdx = src.PaletteIndices[srcPixel];
                        int rgbOfs = palIdx * 3;
                        byte r = rgbOfs + 2 < src.PaletteRgb.Length ? src.PaletteRgb[rgbOfs] : (byte)255;
                        byte g = rgbOfs + 2 < src.PaletteRgb.Length ? src.PaletteRgb[rgbOfs + 1] : (byte)255;
                        byte b = rgbOfs + 2 < src.PaletteRgb.Length ? src.PaletteRgb[rgbOfs + 2] : (byte)255;
                        byte a = (hasAlpha && palIdx == 255) ? (byte)0 : (byte)255;

                        pixels[dstPixel] = new Color32(r, g, b, a);
                    }
                }

                tex.SetPixels32(pixels);
                tex.Apply(true, false);
                result.Add(tex);
            }

            return result;
        }

        public static Material CreateSurfaceMaterial(
            BspTexture bspTex,
            Texture2D diffuseTex,
            Texture2D lightmapAtlas,
            int texIdx,
            int atlasIdx,
            BspImportOptions options,
            HashSet<string> usedMaterialNames)
        {
            bool isMasked = bspTex != null && bspTex.IsMasked;
            bool isWater = bspTex != null && bspTex.IsWater;
            bool hasLightmap = lightmapAtlas != null && !isWater;

            Shader shader;
            if (isWater)
                shader = FindLegacyTransparentShader();
            else if (hasLightmap && isMasked)
                shader = FindLightmappedCutoutShader();
            else if (hasLightmap)
                shader = FindLightmappedShader();
            else if (isMasked)
                shader = Shader.Find("Legacy Shaders/Transparent/Cutout/Diffuse") ?? FindLegacyDiffuseShader();
            else
                shader = FindLegacyDiffuseShader();

            var mat = new Material(shader);
            string baseName = bspTex != null && !string.IsNullOrEmpty(bspTex.Name)
                ? bspTex.Name
                : $"mat_{texIdx}";
            if (hasLightmap)
                baseName = $"{baseName}_lm{atlasIdx}";

            mat.name = MakeUniqueName(SanitizeTexName(baseName, $"mat_{texIdx}"), usedMaterialNames);

            if (diffuseTex != null)
                mat.mainTexture = diffuseTex;

            if (isWater)
            {
                mat.color = new Color(1f, 1f, 1f, 0.75f);
            }
            else
            {
                mat.color = Color.white;
            }

            if (hasLightmap && mat.HasProperty("_LightMap"))
                mat.SetTexture("_LightMap", lightmapAtlas);

            if (mat.HasProperty("_LightmapScale"))
                mat.SetFloat("_LightmapScale", options.lightmapOverbright);

            if (mat.HasProperty("_DynamicLightWeight"))
                mat.SetFloat("_DynamicLightWeight", options.dynamicLightWeight);

            if (isMasked && mat.HasProperty("_Cutoff"))
                mat.SetFloat("_Cutoff", 0.5f);

            return mat;
        }

        public static Material CreateSkyboxMaterial(
            string skyName,
            Func<string, string> resolveSkyFaceFilePath,
            List<Texture2D> createdTextures)
        {
            if (string.IsNullOrWhiteSpace(skyName) || resolveSkyFaceFilePath == null)
                return null;

            Shader skyShader = Shader.Find("Skybox/6 Sided");
            if (skyShader == null)
                return null;

            // GoldSrc (+X ft, -X bk, +Y lf, -Y rt, +Z up, -Z dn) -> Unity (+Z front, -Z back, -X left, +X right, +Y up, -Y down)
            string[] suffixes = { "ft", "bk", "lf", "rt", "up", "dn" };
            string[] shaderProps = { "_FrontTex", "_BackTex", "_LeftTex", "_RightTex", "_UpTex", "_DownTex" };

            var loaded = new Texture2D[6];
            int foundCount = 0;
            for (int i = 0; i < 6; i++)
            {
                string path = resolveSkyFaceFilePath($"{skyName}{suffixes[i]}");
                if (!string.IsNullOrEmpty(path))
                {
                    Texture2D tex = TgaBmpLoader.LoadTexture(path, $"{skyName}_{suffixes[i]}");
                    if (tex != null)
                    {
                        loaded[i] = tex;
                        createdTextures?.Add(tex);
                        foundCount++;
                    }
                }
            }

            if (foundCount == 0)
                return null;

            var skyMat = new Material(skyShader);
            skyMat.name = $"Skybox_{skyName}";
            for (int i = 0; i < 6; i++)
            {
                if (loaded[i] != null)
                    skyMat.SetTexture(shaderProps[i], loaded[i]);
            }

            return skyMat;
        }

        private static string SanitizeTexName(string rawName, string fallback)
        {
            if (string.IsNullOrWhiteSpace(rawName))
                return fallback;

            string cleaned = rawName.Trim().Replace('{', '_').Replace('!', '_').Replace('/', '_').Replace('\\', '_');
            return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
        }

        private static string MakeUniqueName(string baseName, HashSet<string> usedNames)
        {
            if (usedNames.Add(baseName))
                return baseName;

            int suffix = 1;
            while (!usedNames.Add($"{baseName}_{suffix}"))
                suffix++;

            return $"{baseName}_{suffix}";
        }
    }
}
