using System;
using System.Collections.Generic;
using UnityEngine;

namespace HalfLifeTools.BspMapImporter.Bsp
{
    public static class BspConstants
    {
        public const int VersionGoldSrc = 30;
        public const int HeaderLumps = 15;

        public const int LumpEntities = 0;
        public const int LumpPlanes = 1;
        public const int LumpTextures = 2;
        public const int LumpVertexes = 3;
        public const int LumpVisibility = 4;
        public const int LumpNodes = 5;
        public const int LumpTexInfo = 6;
        public const int LumpFaces = 7;
        public const int LumpLighting = 8;
        public const int LumpClipNodes = 9;
        public const int LumpLeafs = 10;
        public const int LumpMarkSurfaces = 11;
        public const int LumpEdges = 12;
        public const int LumpSurfEdges = 13;
        public const int LumpModels = 14;

        public const int TexSpecialFlag = 1;
        public const int MaxLightmaps = 4;
    }

    public struct BspLump
    {
        public int FileOfs;
        public int FileLen;
    }

    public struct BspPlane
    {
        public Vector3 Normal;
        public float Dist;
        public int Type;
    }

    public sealed class BspTexInfo
    {
        public Vector3 SAxis;
        public float SOffset;
        public Vector3 TAxis;
        public float TOffset;
        public int MipTexIndex;
        public int Flags;
    }

    public struct BspEdge
    {
        public ushort V0;
        public ushort V1;
    }

    public sealed class BspFace
    {
        public short PlaneNum;
        public short Side;
        public int FirstEdge;
        public short NumEdges;
        public short TexInfoIndex;
        public byte[] Styles;
        public int LightOfs;
    }

    public sealed class BspModel
    {
        public Vector3 Mins;
        public Vector3 Maxs;
        public Vector3 Origin;
        public int[] HeadNodes;
        public int VisLeafs;
        public int FirstFace;
        public int NumFaces;
    }

    public sealed class BspTexture
    {
        public string Name;
        public int Width;
        public int Height;
        public bool IsEmbedded;
        public bool IsMasked;
        public bool IsWater;
        public bool IsSky;
        public bool IsToolTexture;
        public byte[] PaletteIndices;
        public byte[] PaletteRgb;
    }

    public sealed class BspEntityData
    {
        public string ClassName;
        public Dictionary<string, string> Properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public string GetString(string key, string fallback = "")
        {
            return Properties.TryGetValue(key, out string val) ? val : fallback;
        }

        public float GetFloat(string key, float fallback = 0f)
        {
            if (Properties.TryGetValue(key, out string val) &&
                float.TryParse(val, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float parsed))
                return parsed;
            return fallback;
        }

        public int GetInt(string key, int fallback = 0)
        {
            if (Properties.TryGetValue(key, out string val) &&
                int.TryParse(val, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out int parsed))
                return parsed;
            return fallback;
        }

        public bool TryGetVector3(string key, out Vector3 vec)
        {
            vec = Vector3.zero;
            if (!Properties.TryGetValue(key, out string raw) || string.IsNullOrWhiteSpace(raw))
                return false;

            string[] parts = raw.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3)
                return false;

            if (!float.TryParse(parts[0], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float x)) return false;
            if (!float.TryParse(parts[1], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float y)) return false;
            if (!float.TryParse(parts[2], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float z)) return false;

            vec = new Vector3(x, y, z);
            return true;
        }
    }

    public sealed class BspData
    {
        public int Version;
        public string MapName;
        public string SourceFilePath;
        public BspPlane[] Planes;
        public Vector3[] Vertices;
        public BspTexInfo[] TexInfos;
        public BspFace[] Faces;
        public BspEdge[] Edges;
        public int[] SurfEdges;
        public BspModel[] Models;
        public BspTexture[] Textures;
        public byte[] LightingData;
        public List<BspEntityData> Entities;
        public List<string> RequiredWads;
        public List<string> ResolvedWadFiles;
        public List<string> MissingTextures;
    }
}
