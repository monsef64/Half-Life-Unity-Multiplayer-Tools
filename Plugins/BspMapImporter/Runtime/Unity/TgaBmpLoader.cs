using System;
using System.IO;
using UnityEngine;

namespace HalfLifeTools.BspMapImporter.Unity
{
    /// <summary>
    /// Minimal safe TGA and BMP image loader for GoldSrc skybox textures (gfx/env/*.tga or *.bmp).
    /// </summary>
    public static class TgaBmpLoader
    {
        public static Texture2D LoadTexture(string filePath, string textureName = null)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return null;

            string ext = Path.GetExtension(filePath);
            if (string.Equals(ext, ".tga", StringComparison.OrdinalIgnoreCase))
                return LoadTga(filePath, textureName);
            if (string.Equals(ext, ".bmp", StringComparison.OrdinalIgnoreCase))
                return LoadBmp(filePath, textureName);

            return null;
        }

        private static Texture2D LoadTga(string filePath, string textureName)
        {
            byte[] data = File.ReadAllBytes(filePath);
            if (data.Length < 18)
                return null;

            byte idLength = data[0];
            byte colorMapType = data[1];
            byte imageType = data[2];
            int width = data[12] | (data[13] << 8);
            int height = data[14] | (data[15] << 8);
            byte bpp = data[16];
            byte descriptor = data[17];

            if (colorMapType != 0 || (imageType != 2 && imageType != 10) || width <= 0 || height <= 0)
                return null;
            if (bpp != 24 && bpp != 32)
                return null;

            int bytesPerPixel = bpp / 8;
            int offset = 18 + idLength;
            if (offset >= data.Length)
                return null;

            int pixelCount = width * height;
            var pixels = new Color32[pixelCount];
            bool topDown = (descriptor & 0x20) != 0;

            if (imageType == 2)
            {
                if (offset + pixelCount * bytesPerPixel > data.Length)
                    return null;

                for (int y = 0; y < height; y++)
                {
                    int dstY = topDown ? (height - 1 - y) : y;
                    for (int x = 0; x < width; x++)
                    {
                        int srcIdx = offset + (y * width + x) * bytesPerPixel;
                        byte b = data[srcIdx];
                        byte g = data[srcIdx + 1];
                        byte r = data[srcIdx + 2];
                        byte a = bytesPerPixel == 4 ? data[srcIdx + 3] : (byte)255;
                        pixels[dstY * width + x] = new Color32(r, g, b, a);
                    }
                }
            }
            else // RLE true-color (imageType == 10)
            {
                int p = 0;
                while (p < pixelCount && offset < data.Length)
                {
                    byte header = data[offset++];
                    int count = (header & 0x7F) + 1;
                    if ((header & 0x80) != 0)
                    {
                        if (offset + bytesPerPixel > data.Length) break;
                        byte b = data[offset++];
                        byte g = data[offset++];
                        byte r = data[offset++];
                        byte a = bytesPerPixel == 4 ? data[offset++] : (byte)255;
                        var c = new Color32(r, g, b, a);
                        for (int k = 0; k < count && p < pixelCount; k++, p++)
                        {
                            int y = p / width;
                            int x = p % width;
                            int dstY = topDown ? (height - 1 - y) : y;
                            pixels[dstY * width + x] = c;
                        }
                    }
                    else
                    {
                        for (int k = 0; k < count && p < pixelCount; k++, p++)
                        {
                            if (offset + bytesPerPixel > data.Length) break;
                            byte b = data[offset++];
                            byte g = data[offset++];
                            byte r = data[offset++];
                            byte a = bytesPerPixel == 4 ? data[offset++] : (byte)255;
                            int y = p / width;
                            int x = p % width;
                            int dstY = topDown ? (height - 1 - y) : y;
                            pixels[dstY * width + x] = new Color32(r, g, b, a);
                        }
                    }
                }
            }

            var tex = new Texture2D(width, height, bytesPerPixel == 4 ? TextureFormat.RGBA32 : TextureFormat.RGB24, true);
            tex.name = string.IsNullOrEmpty(textureName) ? Path.GetFileNameWithoutExtension(filePath) : textureName;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D LoadBmp(string filePath, string textureName)
        {
            byte[] data = File.ReadAllBytes(filePath);
            if (data.Length < 54 || data[0] != 'B' || data[1] != 'M')
                return null;

            int pixelOfs = BitConverter.ToInt32(data, 10);
            int width = BitConverter.ToInt32(data, 18);
            int rawHeight = BitConverter.ToInt32(data, 22);
            short bpp = BitConverter.ToInt16(data, 28);
            int compression = BitConverter.ToInt32(data, 30);

            if (compression != 0 || (bpp != 24 && bpp != 32) || width <= 0 || rawHeight == 0)
                return null;

            bool topDown = rawHeight < 0;
            int height = Math.Abs(rawHeight);
            int bytesPerPixel = bpp / 8;
            int rowStride = ((width * bpp + 31) / 32) * 4;
            if (pixelOfs + rowStride * height > data.Length)
                return null;

            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                int dstY = topDown ? (height - 1 - y) : y;
                int rowStart = pixelOfs + y * rowStride;
                for (int x = 0; x < width; x++)
                {
                    int srcIdx = rowStart + x * bytesPerPixel;
                    byte b = data[srcIdx];
                    byte g = data[srcIdx + 1];
                    byte r = data[srcIdx + 2];
                    byte a = bytesPerPixel == 4 ? data[srcIdx + 3] : (byte)255;
                    pixels[dstY * width + x] = new Color32(r, g, b, a);
                }
            }

            var tex = new Texture2D(width, height, bytesPerPixel == 4 ? TextureFormat.RGBA32 : TextureFormat.RGB24, true);
            tex.name = string.IsNullOrEmpty(textureName) ? Path.GetFileNameWithoutExtension(filePath) : textureName;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }
    }
}
