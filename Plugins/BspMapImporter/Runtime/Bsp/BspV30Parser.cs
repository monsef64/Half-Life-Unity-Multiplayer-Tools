using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace HalfLifeTools.BspMapImporter.Bsp
{
    /// <summary>
    /// Parses GoldSrc (Half-Life 1) BSP v30 binary files including geometry, exact lightmap data,
    /// embedded and external WAD3 textures, sub-models, and all entity definitions.
    /// </summary>
    public sealed class BspV30Parser
    {
        public BspData Parse(string filePath, IEnumerable<string> wadSearchFolders = null)
        {
            if (string.IsNullOrEmpty(filePath))
                throw new ArgumentException("BSP file path cannot be null or empty.", nameof(filePath));

            using (var reader = new BspBinaryReader(filePath))
            {
                return Parse(reader, filePath, wadSearchFolders);
            }
        }

        public BspData Parse(BspBinaryReader reader, string filePath = null, IEnumerable<string> wadSearchFolders = null)
        {
            reader.Seek(0);
            int version = reader.ReadInt32();
            if (version != BspConstants.VersionGoldSrc)
            {
                throw new NotSupportedException(
                    $"Unsupported BSP version {version}. Only GoldSrc BSP v{BspConstants.VersionGoldSrc} (Half-Life 1) is supported.");
            }

            var lumps = new BspLump[BspConstants.HeaderLumps];
            for (int i = 0; i < BspConstants.HeaderLumps; i++)
            {
                lumps[i] = new BspLump
                {
                    FileOfs = reader.ReadInt32(),
                    FileLen = reader.ReadInt32()
                };
            }

            var entities = ReadEntities(reader, lumps[BspConstants.LumpEntities]);
            var planes = ReadPlanes(reader, lumps[BspConstants.LumpPlanes]);
            var vertices = ReadVertices(reader, lumps[BspConstants.LumpVertexes]);
            var texInfos = ReadTexInfos(reader, lumps[BspConstants.LumpTexInfo]);
            var faces = ReadFaces(reader, lumps[BspConstants.LumpFaces]);
            var edges = ReadEdges(reader, lumps[BspConstants.LumpEdges]);
            var surfEdges = ReadSurfEdges(reader, lumps[BspConstants.LumpSurfEdges]);
            var models = ReadModels(reader, lumps[BspConstants.LumpModels]);
            var lighting = ReadLighting(reader, lumps[BspConstants.LumpLighting]);

            var requiredWads = ExtractRequiredWadNames(entities);
            var resolvedWadFiles = new List<string>();
            var missingTextures = new List<string>();
            var textures = ReadTextures(
                reader,
                lumps[BspConstants.LumpTextures],
                filePath,
                requiredWads,
                wadSearchFolders,
                resolvedWadFiles,
                missingTextures);

            return new BspData
            {
                Version = version,
                MapName = !string.IsNullOrEmpty(filePath) ? Path.GetFileNameWithoutExtension(filePath) : "HalfLifeMap",
                SourceFilePath = filePath,
                Planes = planes,
                Vertices = vertices,
                TexInfos = texInfos,
                Faces = faces,
                Edges = edges,
                SurfEdges = surfEdges,
                Models = models,
                Textures = textures,
                LightingData = lighting,
                Entities = entities,
                RequiredWads = requiredWads,
                ResolvedWadFiles = resolvedWadFiles,
                MissingTextures = missingTextures
            };
        }

        private static List<BspEntityData> ReadEntities(BspBinaryReader reader, BspLump lump)
        {
            if (lump.FileLen <= 0 || lump.FileOfs <= 0 || lump.FileOfs + lump.FileLen > reader.Length)
                return new List<BspEntityData>();

            reader.Seek(lump.FileOfs);
            byte[] bytes = reader.ReadBytes(lump.FileLen);
            int nullIdx = Array.IndexOf(bytes, (byte)0);
            int len = nullIdx >= 0 ? nullIdx : bytes.Length;
            string text = Encoding.ASCII.GetString(bytes, 0, len);
            return BspEntityParser.Parse(text);
        }

        private static BspPlane[] ReadPlanes(BspBinaryReader reader, BspLump lump)
        {
            int count = lump.FileLen / 20;
            if (count <= 0) return Array.Empty<BspPlane>();
            reader.Seek(lump.FileOfs);
            var planes = new BspPlane[count];
            for (int i = 0; i < count; i++)
            {
                planes[i] = new BspPlane
                {
                    Normal = reader.ReadVector3(),
                    Dist = reader.ReadSingle(),
                    Type = reader.ReadInt32()
                };
            }
            return planes;
        }

        private static Vector3[] ReadVertices(BspBinaryReader reader, BspLump lump)
        {
            int count = lump.FileLen / 12;
            if (count <= 0) return Array.Empty<Vector3>();
            reader.Seek(lump.FileOfs);
            var verts = new Vector3[count];
            for (int i = 0; i < count; i++)
                verts[i] = reader.ReadVector3();
            return verts;
        }

        private static BspTexInfo[] ReadTexInfos(BspBinaryReader reader, BspLump lump)
        {
            int count = lump.FileLen / 40;
            if (count <= 0) return Array.Empty<BspTexInfo>();
            reader.Seek(lump.FileOfs);
            var list = new BspTexInfo[count];
            for (int i = 0; i < count; i++)
            {
                list[i] = new BspTexInfo
                {
                    SAxis = reader.ReadVector3(),
                    SOffset = reader.ReadSingle(),
                    TAxis = reader.ReadVector3(),
                    TOffset = reader.ReadSingle(),
                    MipTexIndex = reader.ReadInt32(),
                    Flags = reader.ReadInt32()
                };
            }
            return list;
        }

        private static BspFace[] ReadFaces(BspBinaryReader reader, BspLump lump)
        {
            int count = lump.FileLen / 20;
            if (count <= 0) return Array.Empty<BspFace>();
            reader.Seek(lump.FileOfs);
            var list = new BspFace[count];
            for (int i = 0; i < count; i++)
            {
                list[i] = new BspFace
                {
                    PlaneNum = reader.ReadInt16(),
                    Side = reader.ReadInt16(),
                    FirstEdge = reader.ReadInt32(),
                    NumEdges = reader.ReadInt16(),
                    TexInfoIndex = reader.ReadInt16(),
                    Styles = reader.ReadBytes(BspConstants.MaxLightmaps),
                    LightOfs = reader.ReadInt32()
                };
            }
            return list;
        }

        private static BspEdge[] ReadEdges(BspBinaryReader reader, BspLump lump)
        {
            int count = lump.FileLen / 4;
            if (count <= 0) return Array.Empty<BspEdge>();
            reader.Seek(lump.FileOfs);
            var list = new BspEdge[count];
            for (int i = 0; i < count; i++)
            {
                list[i] = new BspEdge
                {
                    V0 = reader.ReadUInt16(),
                    V1 = reader.ReadUInt16()
                };
            }
            return list;
        }

        private static int[] ReadSurfEdges(BspBinaryReader reader, BspLump lump)
        {
            int count = lump.FileLen / 4;
            if (count <= 0) return Array.Empty<int>();
            reader.Seek(lump.FileOfs);
            var list = new int[count];
            for (int i = 0; i < count; i++)
                list[i] = reader.ReadInt32();
            return list;
        }

        private static BspModel[] ReadModels(BspBinaryReader reader, BspLump lump)
        {
            int count = lump.FileLen / 64;
            if (count <= 0) return Array.Empty<BspModel>();
            reader.Seek(lump.FileOfs);
            var list = new BspModel[count];
            for (int i = 0; i < count; i++)
            {
                list[i] = new BspModel
                {
                    Mins = reader.ReadVector3(),
                    Maxs = reader.ReadVector3(),
                    Origin = reader.ReadVector3(),
                    HeadNodes = new[]
                    {
                        reader.ReadInt32(),
                        reader.ReadInt32(),
                        reader.ReadInt32(),
                        reader.ReadInt32()
                    },
                    VisLeafs = reader.ReadInt32(),
                    FirstFace = reader.ReadInt32(),
                    NumFaces = reader.ReadInt32()
                };
            }
            return list;
        }

        private static byte[] ReadLighting(BspBinaryReader reader, BspLump lump)
        {
            if (lump.FileLen <= 0 || lump.FileOfs <= 0 || lump.FileOfs + lump.FileLen > reader.Length)
                return Array.Empty<byte>();

            reader.Seek(lump.FileOfs);
            return reader.ReadBytes(lump.FileLen);
        }

        private static List<string> ExtractRequiredWadNames(List<BspEntityData> entities)
        {
            var result = new List<string>();
            if (entities == null || entities.Count == 0)
                return result;

            for (int e = 0; e < entities.Count; e++)
            {
                if (!string.Equals(entities[e].ClassName, "worldspawn", StringComparison.OrdinalIgnoreCase))
                    continue;

                string wadRaw = entities[e].GetString("wad");
                if (string.IsNullOrWhiteSpace(wadRaw))
                    continue;

                string[] parts = wadRaw.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                for (int p = 0; p < parts.Length; p++)
                {
                    string fileName = Path.GetFileName(parts[p].Trim().Replace('\\', '/'));
                    if (!string.IsNullOrEmpty(fileName) &&
                        !result.Exists(x => string.Equals(x, fileName, StringComparison.OrdinalIgnoreCase)))
                    {
                        result.Add(fileName);
                    }
                }
            }

            return result;
        }

        private static BspTexture[] ReadTextures(
            BspBinaryReader reader,
            BspLump lump,
            string bspFilePath,
            List<string> requiredWads,
            IEnumerable<string> wadSearchFolders,
            List<string> resolvedWadFiles,
            List<string> missingTextures)
        {
            if (lump.FileLen <= 4 || lump.FileOfs <= 0)
                return Array.Empty<BspTexture>();

            reader.Seek(lump.FileOfs);
            int numMipTex = reader.ReadInt32();
            if (numMipTex <= 0)
                return Array.Empty<BspTexture>();

            var offsets = new int[numMipTex];
            for (int i = 0; i < numMipTex; i++)
                offsets[i] = reader.ReadInt32();

            var textures = new BspTexture[numMipTex];
            bool needsExternalWad = false;

            for (int i = 0; i < numMipTex; i++)
            {
                if (offsets[i] < 0)
                    continue;

                long absOfs = (long)lump.FileOfs + offsets[i];
                var tex = Wad3Archive.ReadMipTexAtOffset(reader, absOfs);
                textures[i] = tex;
                if (tex != null && !tex.IsEmbedded && !tex.IsSky && !tex.IsToolTexture)
                    needsExternalWad = true;
            }

            if (needsExternalWad)
            {
                var wads = LoadCandidateWads(bspFilePath, requiredWads, wadSearchFolders);
                for (int w = 0; w < wads.Count; w++)
                    resolvedWadFiles.Add(wads[w].FilePath);

                for (int i = 0; i < numMipTex; i++)
                {
                    var tex = textures[i];
                    if (tex == null || tex.IsEmbedded || tex.IsSky || tex.IsToolTexture)
                        continue;

                    bool resolved = false;
                    for (int w = 0; w < wads.Count; w++)
                    {
                        if (wads[w].TryReadMipTexture(tex.Name, out BspTexture wadTex))
                        {
                            textures[i] = wadTex;
                            resolved = true;
                            break;
                        }
                    }

                    if (!resolved)
                        missingTextures.Add(tex.Name);
                }
            }

            return textures;
        }

        private static List<Wad3Archive> LoadCandidateWads(
            string bspFilePath,
            List<string> requiredWads,
            IEnumerable<string> wadSearchFolders)
        {
            var searchDirs = new List<string>();
            var addedDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AddDir(string dir)
            {
                if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
                    return;
                string full = Path.GetFullPath(dir);
                if (addedDirs.Add(full))
                    searchDirs.Add(full);
            }

            if (!string.IsNullOrEmpty(bspFilePath))
            {
                string bspDir = Path.GetDirectoryName(bspFilePath);
                AddDir(bspDir);
                if (!string.IsNullOrEmpty(bspDir))
                    AddDir(Directory.GetParent(bspDir)?.FullName);
            }

            if (wadSearchFolders != null)
            {
                foreach (string folder in wadSearchFolders)
                    AddDir(folder);
            }

            var loadedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var archives = new List<Wad3Archive>();

            void TryLoadFile(string wadPath)
            {
                if (string.IsNullOrEmpty(wadPath) || !File.Exists(wadPath))
                    return;
                string full = Path.GetFullPath(wadPath);
                if (!loadedPaths.Add(full))
                    return;
                var archive = Wad3Archive.Open(full);
                if (archive != null)
                    archives.Add(archive);
            }

            // Priority 1: WADs explicitly listed by worldspawn in priority search dirs
            for (int r = 0; r < requiredWads.Count; r++)
            {
                string wadName = requiredWads[r];
                for (int d = 0; d < searchDirs.Count; d++)
                {
                    string candidate = Path.Combine(searchDirs[d], wadName);
                    if (File.Exists(candidate))
                    {
                        TryLoadFile(candidate);
                        continue;
                    }

                    // Case-insensitive lookup on Linux/macOS
                    string[] files = Directory.GetFiles(searchDirs[d], "*.wad");
                    for (int f = 0; f < files.Length; f++)
                    {
                        if (string.Equals(Path.GetFileName(files[f]), wadName, StringComparison.OrdinalIgnoreCase))
                            TryLoadFile(files[f]);
                    }
                }
            }

            // Priority 2: Any remaining *.wad in search dirs as fallback
            for (int d = 0; d < searchDirs.Count; d++)
            {
                string[] files = Directory.GetFiles(searchDirs[d], "*.wad");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                for (int f = 0; f < files.Length; f++)
                    TryLoadFile(files[f]);
            }

            return archives;
        }
    }
}
