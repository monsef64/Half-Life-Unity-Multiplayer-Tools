using System;
using System.Collections.Generic;
using HalfLifeTools.MdlPlayerImporter.Mdl;
using UnityEngine;

namespace HalfLifeTools.MdlPlayerImporter.Unity
{
    /// <summary>
    /// Builds Unity Texture2D assets and Materials configured with Unity's Legacy Diffuse shaders.
    /// </summary>
    public static class MdlMaterialFactory
    {
        public const string LegacyDiffuseShaderName = "Legacy Shaders/Diffuse";
        public const string LegacyCutoutDiffuseShaderName = "Legacy Shaders/Transparent/Cutout/Diffuse";

        public static Shader FindLegacyDiffuseShader()
        {
            return Shader.Find(LegacyDiffuseShaderName)
                ?? Shader.Find("Diffuse")
                ?? Shader.Find("Standard");
        }

        public static Shader FindLegacyCutoutDiffuseShader()
        {
            return Shader.Find(LegacyCutoutDiffuseShaderName)
                ?? Shader.Find("Transparent/Cutout/Diffuse")
                ?? FindLegacyDiffuseShader();
        }

        public static List<Texture2D> BuildTextures(IReadOnlyList<MdlParsedTexture> parsedTextures, MdlImportOptions options)
        {
            var textures = new List<Texture2D>();
            if (parsedTextures == null || parsedTextures.Count == 0)
                return textures;

            options = options ?? new MdlImportOptions();
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < parsedTextures.Count; i++)
            {
                var src = parsedTextures[i];
                if (src.Width <= 0 || src.Height <= 0 || src.RgbPixels == null || src.RgbPixels.Length == 0)
                {
                    var fallbackTex = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    fallbackTex.name = MakeUniqueName(CleanTextureName(src.Name, i), usedNames);
                    fallbackTex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                    fallbackTex.Apply(false, false);
                    textures.Add(fallbackTex);
                    continue;
                }

                var flags = (MdlTextureFlags)src.Flags;
                bool hasAlpha = (flags & MdlTextureFlags.Alpha) != 0 ||
                                (flags & MdlTextureFlags.Masked) != 0;
                bool generateMips = (flags & MdlTextureFlags.NoMips) == 0;

                var format = hasAlpha ? TextureFormat.RGBA32 : TextureFormat.RGB24;
                var texture2d = new Texture2D(src.Width, src.Height, format, generateMips);
                texture2d.name = MakeUniqueName(CleanTextureName(src.Name, i), usedNames);
                texture2d.wrapMode = TextureWrapMode.Repeat;

                switch (options.textureFilterMode)
                {
                    case MdlTextureFilterMode.Point:
                        texture2d.filterMode = FilterMode.Point;
                        break;
                    case MdlTextureFilterMode.Bilinear:
                        texture2d.filterMode = FilterMode.Bilinear;
                        break;
                    default:
                        texture2d.filterMode = generateMips ? FilterMode.Bilinear : FilterMode.Point;
                        break;
                }

                var pixels = new Color32[src.Width * src.Height];
                for (int row = 0; row < src.Height; row++)
                {
                    int srcRow = src.Height - 1 - row;
                    for (int col = 0; col < src.Width; col++)
                    {
                        int srcPixel = srcRow * src.Width + col;
                        int dstPixel = row * src.Width + col;
                        int rgbIdx = srcPixel * 3;
                        if (rgbIdx + 2 >= src.RgbPixels.Length)
                            continue;

                        byte r = src.RgbPixels[rgbIdx];
                        byte g = src.RgbPixels[rgbIdx + 1];
                        byte b = src.RgbPixels[rgbIdx + 2];
                        byte a = 255;

                        if (hasAlpha && src.PaletteIndices != null && srcPixel < src.PaletteIndices.Length)
                        {
                            if (src.PaletteIndices[srcPixel] == 255)
                                a = 0;
                        }

                        pixels[dstPixel] = new Color32(r, g, b, a);
                    }
                }

                if (hasAlpha)
                {
                    CleanupChromaKeyBlueFringes(pixels, src.Width, src.Height);
                    DilateOpaqueRgbIntoTransparentPixels(pixels, src.Width, src.Height);
                }

                texture2d.SetPixels32(pixels);
                texture2d.Apply(generateMips, false);
                textures.Add(texture2d);
            }

            return textures;
        }

        public static List<Material> BuildMaterials(
            IReadOnlyList<Texture2D> textures,
            IReadOnlyList<MdlParsedTexture> parsedTextures,
            MdlImportOptions options)
        {
            var materials = new List<Material>();
            if (parsedTextures == null || parsedTextures.Count == 0)
                return materials;

            options = options ?? new MdlImportOptions();
            Shader diffuseShader = FindLegacyDiffuseShader();
            Shader cutoutShader = options.useCutoutForMaskedTextures
                ? FindLegacyCutoutDiffuseShader()
                : diffuseShader;

            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < parsedTextures.Count; i++)
            {
                var ptex = parsedTextures[i];
                var flags = (MdlTextureFlags)ptex.Flags;
                bool isCutout = options.useCutoutForMaskedTextures &&
                                ((flags & MdlTextureFlags.Alpha) != 0 || (flags & MdlTextureFlags.Masked) != 0);

                Shader shader = isCutout ? cutoutShader : diffuseShader;
                var mat = new Material(shader);
                string baseName = i < textures.Count && textures[i] != null
                    ? textures[i].name
                    : CleanTextureName(ptex.Name, i);
                mat.name = MakeUniqueName(baseName, usedNames);

                if (i < textures.Count && textures[i] != null)
                    mat.mainTexture = textures[i];

                mat.color = Color.white;

                if (isCutout && mat.HasProperty("_Cutoff"))
                    mat.SetFloat("_Cutoff", 0.5f);

                materials.Add(mat);
            }

            return materials;
        }

        private static bool IsNearChromaBlue(byte r, byte g, byte b)
        {
            return b >= 200 && r <= 48 && g <= 48 && b > r * 3 && b > g * 3;
        }

        private static void CleanupChromaKeyBlueFringes(Color32[] pixels, int width, int height)
        {
            int total = width * height;
            bool hasChromaBlueKey = false;
            var queue = new Queue<int>();
            var visited = new bool[total];

            for (int i = 0; i < total; i++)
            {
                if (pixels[i].a == 0)
                {
                    visited[i] = true;
                    queue.Enqueue(i);
                    if (IsNearChromaBlue(pixels[i].r, pixels[i].g, pixels[i].b))
                        hasChromaBlueKey = true;
                }
            }

            if (!hasChromaBlueKey)
                return;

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

        private static string CleanTextureName(string name, int fallbackIndex)
        {
            if (string.IsNullOrEmpty(name))
                return $"texture_{fallbackIndex}";

            int slashIdx = name.LastIndexOfAny(new[] { '/', '\\' });
            if (slashIdx >= 0)
                name = name.Substring(slashIdx + 1);

            int dotIdx = name.LastIndexOf('.');
            if (dotIdx >= 0)
                name = name.Substring(0, dotIdx);

            return string.IsNullOrEmpty(name) ? $"texture_{fallbackIndex}" : name;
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
