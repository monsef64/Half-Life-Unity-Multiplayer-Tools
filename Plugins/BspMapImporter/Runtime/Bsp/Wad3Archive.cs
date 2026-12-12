using System;
using System.Collections.Generic;
using System.IO;

namespace HalfLifeTools.BspMapImporter.Bsp
{
    /// <summary>
    /// Reads GoldSrc WAD3 (.wad) texture archives.
    /// </summary>
    public sealed class Wad3Archive
    {
        private const byte TypeMipTex = 0x43; // 67

        private sealed class WadLumpEntry
        {
            public int FilePos;
            public int DiskSize;
            public byte Type;
            public byte Compression;
            public string Name;
        }

        public string FilePath { get; }
        private readonly Dictionary<string, WadLumpEntry> _entries =
            new Dictionary<string, WadLumpEntry>(StringComparer.OrdinalIgnoreCase);

        private Wad3Archive(string filePath)
        {
            FilePath = filePath;
        }

        public static Wad3Archive Open(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return null;

            using (var reader = new BspBinaryReader(filePath))
            {
                if (reader.Length < 12)
                    return null;

                string magic = reader.ReadFixedString(4);
                if (!string.Equals(magic, "WAD3", StringComparison.Ordinal))
                    return null;

                int numLumps = reader.ReadInt32();
                int infoTableOfs = reader.ReadInt32();
                if (numLumps <= 0 || infoTableOfs < 12 || infoTableOfs >= reader.Length)
                    return new Wad3Archive(filePath);

                var archive = new Wad3Archive(filePath);
                reader.Seek(infoTableOfs);

                for (int i = 0; i < numLumps; i++)
                {
                    if (reader.Position + 32 > reader.Length)
                        break;

                    var entry = new WadLumpEntry
                    {
                        FilePos = reader.ReadInt32(),
                        DiskSize = reader.ReadInt32(),
                        Type = 0
                    };
                    reader.ReadInt32(); // uncompressed size
                    entry.Type = reader.ReadByte();
                    entry.Compression = reader.ReadByte();
                    reader.ReadInt16(); // pad1, pad2
                    entry.Name = reader.ReadFixedString(16);

                    if (!string.IsNullOrEmpty(entry.Name) && !archive._entries.ContainsKey(entry.Name))
                        archive._entries[entry.Name] = entry;
                }

                return archive;
            }
        }

        public bool ContainsTexture(string textureName)
        {
            return !string.IsNullOrEmpty(textureName) && _entries.ContainsKey(textureName);
        }

        public bool TryReadMipTexture(string textureName, out BspTexture texture)
        {
            texture = null;
            if (string.IsNullOrEmpty(textureName) || !_entries.TryGetValue(textureName, out var entry))
                return false;

            if (entry.Compression != 0 || entry.Type != TypeMipTex)
                return false;

            using (var reader = new BspBinaryReader(FilePath))
            {
                if (entry.FilePos < 0 || entry.FilePos + 40 > reader.Length)
                    return false;

                texture = ReadMipTexAtOffset(reader, entry.FilePos, textureName);
                return texture != null;
            }
        }

        public static BspTexture ReadMipTexAtOffset(BspBinaryReader reader, long miptexStart, string fallbackName = null)
        {
            if (miptexStart < 0 || miptexStart + 40 > reader.Length)
                return null;

            reader.Seek(miptexStart);
            string name = reader.ReadFixedString(16);
            if (string.IsNullOrEmpty(name))
                name = fallbackName ?? "unnamed";

            uint width = reader.ReadUInt32();
            uint height = reader.ReadUInt32();
            uint ofs0 = reader.ReadUInt32();
            reader.ReadUInt32(); // ofs1
            reader.ReadUInt32(); // ofs2
            uint ofs3 = reader.ReadUInt32();

            int w = (int)width;
            int h = (int)height;
            bool isMasked = name.StartsWith("{", StringComparison.Ordinal);
            bool isWater = name.StartsWith("!", StringComparison.Ordinal);
            bool isSky = name.StartsWith("sky", StringComparison.OrdinalIgnoreCase);
            bool isTool = IsToolTextureName(name);

            if (ofs0 == 0 || w <= 0 || h <= 0 || w > 4096 || h > 4096)
            {
                return new BspTexture
                {
                    Name = name,
                    Width = w,
                    Height = h,
                    IsEmbedded = false,
                    IsMasked = isMasked,
                    IsWater = isWater,
                    IsSky = isSky,
                    IsToolTexture = isTool
                };
            }

            long mip0Abs = miptexStart + ofs0;
            int pixelCount = w * h;
            if (mip0Abs + pixelCount > reader.Length)
                return null;

            reader.Seek(mip0Abs);
            byte[] indices = reader.ReadBytes(pixelCount);

            int mip3Pixels = Math.Max(1, w / 8) * Math.Max(1, h / 8);
            long paletteCountAbs = miptexStart + ofs3 + mip3Pixels;

            byte[] paletteRgb = null;
            if (ofs3 > 0 && paletteCountAbs + 2 <= reader.Length)
            {
                reader.Seek(paletteCountAbs);
                ushort palColors = reader.ReadUInt16();
                int readColors = Math.Min((int)palColors, 256);
                long remainingBytes = reader.Length - reader.Position;
                if (readColors > 0 && remainingBytes >= readColors * 3)
                {
                    byte[] rawPal = reader.ReadBytes(readColors * 3);
                    paletteRgb = new byte[256 * 3];
                    Array.Copy(rawPal, 0, paletteRgb, 0, rawPal.Length);
                }
            }

            if (paletteRgb == null)
            {
                // Fallback grayscale palette if truncated
                paletteRgb = new byte[256 * 3];
                for (int i = 0; i < 256; i++)
                {
                    paletteRgb[i * 3 + 0] = (byte)i;
                    paletteRgb[i * 3 + 1] = (byte)i;
                    paletteRgb[i * 3 + 2] = (byte)i;
                }
            }

            return new BspTexture
            {
                Name = name,
                Width = w,
                Height = h,
                IsEmbedded = true,
                IsMasked = isMasked,
                IsWater = isWater,
                IsSky = isSky,
                IsToolTexture = isTool,
                PaletteIndices = indices,
                PaletteRgb = paletteRgb
            };
        }

        public static bool IsToolTextureName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;

            return string.Equals(name, "clip", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "origin", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "aaatrigger", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "hint", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "skip", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "null", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "bevel", StringComparison.OrdinalIgnoreCase);
        }
    }
}
