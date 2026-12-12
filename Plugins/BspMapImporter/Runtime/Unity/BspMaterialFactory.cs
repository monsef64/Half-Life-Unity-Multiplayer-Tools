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

                if (hasAlpha)
                {
                    CleanupChromaKeyBlueFringes(pixels, src.PaletteRgb, src.Width, src.Height);
                    DilateOpaqueRgbIntoTransparentPixels(pixels, src.Width, src.Height);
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
            HashSet<string> usedMaterialNames,
            float entityAlpha = 1f)
        {
            bool isMasked = bspTex != null && bspTex.IsMasked;
            bool isWater = bspTex != null && bspTex.IsWater;
            bool isTranslucentEntity = !isWater && entityAlpha < 0.995f;
            bool hasLightmap = lightmapAtlas != null && !isWater && !isTranslucentEntity;

            Shader shader;
            if (isWater || isTranslucentEntity)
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
            else if (isTranslucentEntity)
            {
                mat.color = new Color(1f, 1f, 1f, Mathf.Clamp01(entityAlpha));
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

        internal static bool IsPalette255ChromaKeyBlue(byte[] paletteRgb)
        {
            if (paletteRgb == null || paletteRgb.Length < 256 * 3)
                return false;

            int ofs = 255 * 3;
            byte r = paletteRgb[ofs];
            byte g = paletteRgb[ofs + 1];
            byte b = paletteRgb[ofs + 2];
            return IsNearChromaBlue(r, g, b);
        }

        private static bool IsNearChromaBlue(byte r, byte g, byte b)
        {
            return b >= 200 && r <= 48 && g <= 48 && b > r * 3 && b > g * 3;
        }

        private static void CleanupChromaKeyBlueFringes(Color32[] pixels, byte[] paletteRgb, int width, int height)
        {
            if (!IsPalette255ChromaKeyBlue(paletteRgb))
                return;

            int total = width * height;
            var queue = new Queue<int>();
            var visited = new bool[total];

            for (int i = 0; i < total; i++)
            {
                if (pixels[i].a == 0)
                {
                    visited[i] = true;
                    queue.Enqueue(i);
                }
            }

            while (queue.Count > 0)
            {
                int idx = queue.Dequeue();
                int x = idx % width;
                int y = idx / width;

                for (int dy = -1; dy <= 1; dy++)
                {
                    int ny = y + dy;
                    if (ny < 0 || ny >= height) continue;

                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = x + dx;
                        if (nx < 0 || nx >= width) continue;

                        int nIdx = ny * width + nx;
                        if (visited[nIdx]) continue;
                        visited[nIdx] = true;

                        Color32 c = pixels[nIdx];
                        if (c.a > 0 && IsNearChromaBlue(c.r, c.g, c.b))
                        {
                            pixels[nIdx] = new Color32(c.r, c.g, c.b, 0);
                            queue.Enqueue(nIdx);
                        }
                    }
                }
            }
        }

        private static void DilateOpaqueRgbIntoTransparentPixels(Color32[] pixels, int width, int height)
        {
            int total = width * height;
            var valid = new bool[total];
            int opaqueCount = 0;

            for (int i = 0; i < total; i++)
            {
                if (pixels[i].a > 0)
                {
                    valid[i] = true;
                    opaqueCount++;
                }
                else
                {
                    pixels[i] = new Color32(0, 0, 0, 0);
                }
            }

            if (opaqueCount == 0 || opaqueCount == total)
                return;

            var nextValid = new bool[total];
            Array.Copy(valid, nextValid, total);
            var nextPixels = new Color32[total];
            Array.Copy(pixels, nextPixels, total);

            int maxPasses = Math.Min(16, Math.Max(width, height));
            for (int pass = 0; pass < maxPasses; pass++)
            {
                bool anyFilled = false;

                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        int idx = y * width + x;
                        if (valid[idx])
                            continue;

                        int sumR = 0, sumG = 0, sumB = 0, count = 0;
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            int ny = (y + dy + height) % height;
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                if (dx == 0 && dy == 0) continue;
                                int nx = (x + dx + width) % width;
                                int nIdx = ny * width + nx;
                                if (valid[nIdx])
                                {
                                    Color32 nc = pixels[nIdx];
                                    sumR += nc.r;
                                    sumG += nc.g;
                                    sumB += nc.b;
                                    count++;
                                }
                            }
                        }

                        if (count > 0)
                        {
                            nextPixels[idx] = new Color32(
                                (byte)(sumR / count),
                                (byte)(sumG / count),
                                (byte)(sumB / count),
                                0);
                            nextValid[idx] = true;
                            anyFilled = true;
                        }
                    }
                }

                if (!anyFilled)
                    break;

                Array.Copy(nextPixels, pixels, total);
                Array.Copy(nextValid, valid, total);
            }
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
