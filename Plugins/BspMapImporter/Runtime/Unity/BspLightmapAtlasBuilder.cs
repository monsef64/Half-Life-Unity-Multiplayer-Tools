using System;
using System.Collections.Generic;
using HalfLifeTools.BspMapImporter.Bsp;
using UnityEngine;

namespace HalfLifeTools.BspMapImporter.Unity
{
    public sealed class FaceLightmapEntry
    {
        public bool HasLightmap;
        public int AtlasIndex;
        public int AtlasX;
        public int AtlasY;
        public int AtlasWidth;
        public int AtlasHeight;
        public int BMinS;
        public int BMinT;
        public int LmWidth;
        public int LmHeight;
    }

    public sealed class LightmapAtlasResult
    {
        public List<Texture2D> Atlases { get; set; }
        public FaceLightmapEntry[] FaceEntries { get; set; }
    }

    /// <summary>
    /// Computes exact GoldSrc face extents (matching utils/qrad/lightmap.c) and packs
    /// LUMP_LIGHTING RGB888 samples into bilinear-safe padded Texture2D atlases.
    /// </summary>
    public static class BspLightmapAtlasBuilder
    {
        private const int Padding = 1;

        private sealed class PendingFaceLightmap
        {
            public int FaceIndex;
            public int LightOfs;
            public int BMinS;
            public int BMinT;
            public int Width;
            public int Height;
        }

        private sealed class AtlasPage
        {
            public int Width;
            public int Height;
            public int CursorX;
            public int CursorY;
            public int RowHeight;
            public Color32[] Pixels;
            public List<PendingFaceLightmap> Assigned = new List<PendingFaceLightmap>();
            public List<(int x, int y)> Placements = new List<(int x, int y)>();
        }

        public static LightmapAtlasResult Build(BspData data, BspImportOptions options)
        {
            int faceCount = data?.Faces?.Length ?? 0;
            var faceEntries = new FaceLightmapEntry[faceCount];
            var atlases = new List<Texture2D>();

            if (data == null || !options.importLightmaps ||
                data.LightingData == null || data.LightingData.Length == 0 ||
                faceCount == 0)
            {
                return new LightmapAtlasResult { Atlases = atlases, FaceEntries = faceEntries };
            }

            int maxAtlasSize = Mathf.Clamp(Mathf.NextPowerOfTwo(options.lightmapAtlasSize), 256, 4096);
            var pending = new List<PendingFaceLightmap>();

            for (int f = 0; f < faceCount; f++)
            {
                var face = data.Faces[f];
                if (face.NumEdges < 3 ||
                    face.TexInfoIndex < 0 || face.TexInfoIndex >= data.TexInfos.Length ||
                    face.LightOfs < 0 ||
                    face.Styles == null || face.Styles.Length == 0 || face.Styles[0] == 255)
                {
                    continue;
                }

                var texInfo = data.TexInfos[face.TexInfoIndex];
                if ((texInfo.Flags & BspConstants.TexSpecialFlag) != 0)
                    continue;

                if (texInfo.MipTexIndex >= 0 && texInfo.MipTexIndex < data.Textures.Length)
                {
                    var bspTex = data.Textures[texInfo.MipTexIndex];
                    if (bspTex != null && (bspTex.IsSky || bspTex.IsToolTexture || bspTex.IsWater))
                        continue;
                }

                if (!TryComputeExtents(data, face, texInfo, out int bminS, out int bminT, out int lmW, out int lmH))
                    continue;

                if (lmW + Padding * 2 > maxAtlasSize || lmH + Padding * 2 > maxAtlasSize)
                    continue;

                long requiredEnd = (long)face.LightOfs + (long)lmW * lmH * 3L;
                if (requiredEnd > data.LightingData.Length)
                    continue;

                pending.Add(new PendingFaceLightmap
                {
                    FaceIndex = f,
                    LightOfs = face.LightOfs,
                    BMinS = bminS,
                    BMinT = bminT,
                    Width = lmW,
                    Height = lmH
                });
            }

            if (pending.Count == 0)
                return new LightmapAtlasResult { Atlases = atlases, FaceEntries = faceEntries };

            // Sort tallest first for tighter shelf packing
            pending.Sort((a, b) =>
            {
                int cmp = b.Height.CompareTo(a.Height);
                return cmp != 0 ? cmp : b.Width.CompareTo(a.Width);
            });

            var pages = new List<AtlasPage>();
            AtlasPage current = CreatePage(maxAtlasSize);
            pages.Add(current);

            for (int i = 0; i < pending.Count; i++)
            {
                var item = pending[i];
                int slotW = item.Width + Padding * 2;
                int slotH = item.Height + Padding * 2;

                if (!TryPlaceInPage(current, slotW, slotH, out int slotX, out int slotY))
                {
                    current = CreatePage(maxAtlasSize);
                    pages.Add(current);
                    TryPlaceInPage(current, slotW, slotH, out slotX, out slotY);
                }

                current.Assigned.Add(item);
                current.Placements.Add((slotX + Padding, slotY + Padding));
            }

            // Build Texture2D per page (shrink last page height to power of two if helpful)
            for (int p = 0; p < pages.Count; p++)
            {
                var page = pages[p];
                int usedHeight = Math.Max(4, page.CursorY + page.RowHeight);
                int finalHeight = Mathf.NextPowerOfTwo(usedHeight);
                if (finalHeight > page.Height)
                    finalHeight = page.Height;

                var pixels = new Color32[page.Width * finalHeight];
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32(255, 255, 255, 255);

                for (int idx = 0; idx < page.Assigned.Count; idx++)
                {
                    var item = page.Assigned[idx];
                    var pos = page.Placements[idx];

                    CopyWithClampedBorder(data.LightingData, item, pixels, page.Width, finalHeight, pos.x, pos.y);

                    faceEntries[item.FaceIndex] = new FaceLightmapEntry
                    {
                        HasLightmap = true,
                        AtlasIndex = p,
                        AtlasX = pos.x,
                        AtlasY = pos.y,
                        AtlasWidth = page.Width,
                        AtlasHeight = finalHeight,
                        BMinS = item.BMinS,
                        BMinT = item.BMinT,
                        LmWidth = item.Width,
                        LmHeight = item.Height
                    };
                }

                var tex = new Texture2D(page.Width, finalHeight, TextureFormat.RGB24, false);
                tex.name = $"{data.MapName}_Lightmap_{p}";
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                tex.SetPixels32(pixels);
                tex.Apply(false, false);
                atlases.Add(tex);
            }

            return new LightmapAtlasResult { Atlases = atlases, FaceEntries = faceEntries };
        }

        private static bool TryComputeExtents(
            BspData data,
            BspFace face,
            BspTexInfo texInfo,
            out int bminS,
            out int bminT,
            out int lmWidth,
            out int lmHeight)
        {
            float minS = float.MaxValue;
            float maxS = float.MinValue;
            float minT = float.MaxValue;
            float maxT = float.MinValue;

            for (int i = 0; i < face.NumEdges; i++)
            {
                int surfEdgeIdx = face.FirstEdge + i;
                if (surfEdgeIdx < 0 || surfEdgeIdx >= data.SurfEdges.Length)
                {
                    bminS = bminT = lmWidth = lmHeight = 0;
                    return false;
                }

                int surfEdge = data.SurfEdges[surfEdgeIdx];
                int edgeIdx = surfEdge >= 0 ? surfEdge : -surfEdge;
                if (edgeIdx < 0 || edgeIdx >= data.Edges.Length)
                {
                    bminS = bminT = lmWidth = lmHeight = 0;
                    return false;
                }

                int vertIdx = surfEdge >= 0 ? data.Edges[edgeIdx].V0 : data.Edges[edgeIdx].V1;
                if (vertIdx < 0 || vertIdx >= data.Vertices.Length)
                {
                    bminS = bminT = lmWidth = lmHeight = 0;
                    return false;
                }

                Vector3 v = data.Vertices[vertIdx];
                float s = Vector3.Dot(v, texInfo.SAxis) + texInfo.SOffset;
                float t = Vector3.Dot(v, texInfo.TAxis) + texInfo.TOffset;

                if (s < minS) minS = s;
                if (s > maxS) maxS = s;
                if (t < minT) minT = t;
                if (t > maxT) maxT = t;
            }

            bminS = Mathf.FloorToInt(minS / 16f);
            int bmaxS = Mathf.CeilToInt(maxS / 16f);
            bminT = Mathf.FloorToInt(minT / 16f);
            int bmaxT = Mathf.CeilToInt(maxT / 16f);

            lmWidth = bmaxS - bminS + 1;
            lmHeight = bmaxT - bminT + 1;
            return lmWidth > 0 && lmHeight > 0;
        }

        private static AtlasPage CreatePage(int size)
        {
            return new AtlasPage
            {
                Width = size,
                Height = size,
                CursorX = 0,
                CursorY = 0,
                RowHeight = 0
            };
        }

        private static bool TryPlaceInPage(AtlasPage page, int slotW, int slotH, out int slotX, out int slotY)
        {
            if (page.CursorX + slotW > page.Width)
            {
                page.CursorX = 0;
                page.CursorY += page.RowHeight;
                page.RowHeight = 0;
            }

            if (page.CursorY + slotH > page.Height)
            {
                slotX = 0;
                slotY = 0;
                return false;
            }

            slotX = page.CursorX;
            slotY = page.CursorY;
            page.CursorX += slotW;
            if (slotH > page.RowHeight)
                page.RowHeight = slotH;

            return true;
        }

        private static void CopyWithClampedBorder(
            byte[] lightingData,
            PendingFaceLightmap item,
            Color32[] dst,
            int dstWidth,
            int dstHeight,
            int dstX,
            int dstY)
        {
            for (int py = -Padding; py < item.Height + Padding; py++)
            {
                int srcY = Mathf.Clamp(py, 0, item.Height - 1);
                int targetY = dstY + py;
                if (targetY < 0 || targetY >= dstHeight) continue;

                for (int px = -Padding; px < item.Width + Padding; px++)
                {
                    int srcX = Mathf.Clamp(px, 0, item.Width - 1);
                    int targetX = dstX + px;
                    if (targetX < 0 || targetX >= dstWidth) continue;

                    int srcOfs = item.LightOfs + (srcY * item.Width + srcX) * 3;
                    byte r = lightingData[srcOfs];
                    byte g = lightingData[srcOfs + 1];
                    byte b = lightingData[srcOfs + 2];
                    dst[targetY * dstWidth + targetX] = new Color32(r, g, b, 255);
                }
            }
        }
    }
}
