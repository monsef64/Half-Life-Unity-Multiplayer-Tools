using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HalfLifeTools.BspMapImporter.Bsp;
using UnityEngine;

namespace HalfLifeTools.BspMapImporter.Unity
{
    /// <summary>
    /// Detects GoldSrc light-emitting brush textures (via lights.rad, &lt;map&gt;.rad, ZHLT info_texlights,
    /// and ~ / +0~ self-lit texture naming) and creates colored Unity Lights at those light brushes.
    /// </summary>
    public static class BspLightBrushBuilder
    {
        private struct TexLightDef
        {
            public Color Color;
            public float Intensity;
        }

        private struct LightFaceSample
        {
            public int OwnerModelIdx;
            public string TextureName;
            public Vector3 Center;
            public Vector3 Normal;
            public float Area;
            public Color Color;
            public float RawIntensity;
        }

        private sealed class LightCluster
        {
            public int OwnerModelIdx;
            public string TextureName;
            public Vector3 WeightedCenter;
            public Vector3 WeightedNormal;
            public float TotalArea;
            public Color Color;
            public float MaxRawIntensity;
        }

        public static int Build(
            Transform root,
            BspData data,
            BspImportOptions options,
            float scale,
            Func<string[]> resolveRadFiles,
            Dictionary<string, BspEntityData> targetNameLookup)
        {
            if (root == null || data == null || data.Faces == null || data.Models == null || data.Models.Length == 0)
                return 0;

            var radLights = LoadTexLights(data, resolveRadFiles);
            var texCache = new Dictionary<int, TexLightDef?>();
            var samples = new List<LightFaceSample>();

            // Map brush model index -> world offset in GoldSrc units
            var modelOffsets = new Dictionary<int, Vector3>
            {
                [0] = Vector3.zero
            };

            if (data.Entities != null)
            {
                for (int e = 0; e < data.Entities.Count; e++)
                {
                    var ent = data.Entities[e];
                    string modelVal = ent.GetString("model");
                    if (string.IsNullOrEmpty(modelVal) || !modelVal.StartsWith("*"))
                        continue;

                    if (!int.TryParse(modelVal.Substring(1), out int modelIdx) ||
                        modelIdx <= 0 || modelIdx >= data.Models.Length)
                        continue;

                    string className = ent.ClassName ?? string.Empty;
                    if (className.StartsWith("trigger_", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(className, "func_ladder", StringComparison.OrdinalIgnoreCase))
                        continue;

                    Vector3 gsOrigin = ent.TryGetVector3("origin", out Vector3 o)
                        ? o
                        : data.Models[modelIdx].Origin;

                    if (string.Equals(className, "func_train", StringComparison.OrdinalIgnoreCase) &&
                        targetNameLookup != null)
                    {
                        string target = ent.GetString("target");
                        if (!string.IsNullOrEmpty(target) &&
                            targetNameLookup.TryGetValue(target, out BspEntityData targetEnt) &&
                            targetEnt.TryGetVector3("origin", out Vector3 targetOrigin))
                        {
                            Vector3 center = (data.Models[modelIdx].Mins + data.Models[modelIdx].Maxs) * 0.5f;
                            gsOrigin = targetOrigin - center;
                        }
                    }

                    modelOffsets[modelIdx] = gsOrigin;
                }
            }

            foreach (var kvp in modelOffsets)
            {
                int modelIdx = kvp.Key;
                Vector3 gsOffset = kvp.Value;
                BspModel model = data.Models[modelIdx];
                int endFace = Math.Min(data.Faces.Length, model.FirstFace + model.NumFaces);

                for (int fIdx = model.FirstFace; fIdx < endFace; fIdx++)
                {
                    var face = data.Faces[fIdx];
                    if (face.NumEdges < 3 || face.TexInfoIndex < 0 || face.TexInfoIndex >= data.TexInfos.Length)
                        continue;

                    var texInfo = data.TexInfos[face.TexInfoIndex];
                    int texIdx = texInfo.MipTexIndex;
                    if (texIdx < 0 || data.Textures == null || texIdx >= data.Textures.Length)
                        continue;

                    BspTexture bspTex = data.Textures[texIdx];
                    if (bspTex == null || bspTex.IsSky || bspTex.IsToolTexture || bspTex.IsWater)
                        continue;

                    if (!texCache.TryGetValue(texIdx, out TexLightDef? lightDef))
                    {
                        lightDef = EvaluateTextureLight(bspTex, radLights);
                        texCache[texIdx] = lightDef;
                    }

                    if (!lightDef.HasValue)
                        continue;

                    if (!TryComputeFaceGeometry(data, face, gsOffset, scale, out Vector3 center, out Vector3 normal, out float area))
                        continue;

                    if (area < 0.005f)
                        continue;

                    samples.Add(new LightFaceSample
                    {
                        OwnerModelIdx = modelIdx,
                        TextureName = bspTex.Name ?? $"tex_{texIdx}",
                        Center = center,
                        Normal = normal,
                        Area = area,
                        Color = lightDef.Value.Color,
                        RawIntensity = lightDef.Value.Intensity
                    });
                }
            }

            if (samples.Count == 0)
                return 0;

            var clusters = ClusterSamples(samples);
            var folder = new GameObject("LightBrushes");
            folder.transform.SetParent(root, false);

            float offsetDist = 4f * scale;
            float intensityMul = options != null ? Mathf.Max(0.05f, options.lightBrushIntensity) : 1f;

            for (int i = 0; i < clusters.Count; i++)
            {
                var c = clusters[i];
                Vector3 center = c.WeightedCenter / Mathf.Max(0.0001f, c.TotalArea);
                Vector3 normal = c.WeightedNormal.sqrMagnitude > 0.0001f
                    ? c.WeightedNormal.normalized
                    : Vector3.down;

                var go = new GameObject($"LightBrush_{SanitizeName(c.TextureName)}_{i}");
                go.transform.SetParent(folder.transform, false);
                go.transform.localPosition = center + normal * offsetDist;

                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = c.Color;
                light.shadows = LightShadows.None;

                float normalizedPower = Mathf.Clamp(c.MaxRawIntensity / 255f, 0.25f, 5.0f);
                float areaBoost = Mathf.Sqrt(Mathf.Clamp(c.TotalArea, 0.15f, 12.0f));
                light.intensity = Mathf.Clamp(normalizedPower * areaBoost * 0.85f * intensityMul, 0.35f, 4.0f * intensityMul);
                light.range = Mathf.Clamp(4.5f + normalizedPower * 4.5f * Mathf.Pow(Mathf.Clamp(c.TotalArea, 0.25f, 8.0f), 0.25f), 4.0f, 22.0f);
            }

            return clusters.Count;
        }

        private static Dictionary<string, TexLightDef> LoadTexLights(BspData data, Func<string[]> resolveRadFiles)
        {
            var dict = new Dictionary<string, TexLightDef>(StringComparer.OrdinalIgnoreCase);

            // 1. Parse .rad files (lights.rad, <mapname>.rad)
            if (resolveRadFiles != null)
            {
                string[] files = resolveRadFiles();
                if (files != null)
                {
                    for (int i = 0; i < files.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(files[i]) && File.Exists(files[i]))
                            ParseRadFile(files[i], dict);
                    }
                }
            }

            // 2. Parse ZHLT info_texlights entity if embedded in LUMP_ENTITIES
            if (data.Entities != null)
            {
                for (int e = 0; e < data.Entities.Count; e++)
                {
                    var ent = data.Entities[e];
                    if (!string.Equals(ent.ClassName, "info_texlights", StringComparison.OrdinalIgnoreCase))
                        continue;

                    foreach (var kvp in ent.Properties)
                    {
                        string k = kvp.Key;
                        if (string.Equals(k, "classname", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(k, "origin", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(k, "targetname", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(k, "angles", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(k, "angle", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(k, "spawnflags", StringComparison.OrdinalIgnoreCase))
                            continue;

                        if (TryParseRadNumbers(kvp.Value, out TexLightDef def))
                            dict[k.Trim()] = def;
                    }
                }
            }

            return dict;
        }

        private static void ParseRadFile(string filePath, Dictionary<string, TexLightDef> dict)
        {
            try
            {
                string[] lines = File.ReadAllLines(filePath);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (string.IsNullOrEmpty(line) || line.StartsWith("//") || line.StartsWith(";") || line.StartsWith("#"))
                        continue;

                    int commentIdx = line.IndexOf("//", StringComparison.Ordinal);
                    if (commentIdx >= 0)
                        line = line.Substring(0, commentIdx).Trim();

                    string[] parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length < 2)
                        continue;

                    string texName = parts[0].Trim();
                    string nums = string.Join(" ", parts, 1, parts.Length - 1);
                    if (TryParseRadNumbers(nums, out TexLightDef def))
                        dict[texName] = def;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BspLightBrushBuilder] Failed to read RAD file '{filePath}': {ex.Message}");
            }
        }

        private static bool TryParseRadNumbers(string raw, out TexLightDef def)
        {
            def = default;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            string[] parts = raw.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1)
            {
                if (!TryParseFloat(parts[0], out float v) || v <= 0f)
                    return false;
                def = new TexLightDef { Color = Color.white, Intensity = v };
                return true;
            }

            if (parts.Length >= 3 &&
                TryParseFloat(parts[0], out float r) &&
                TryParseFloat(parts[1], out float g) &&
                TryParseFloat(parts[2], out float b))
            {
                float rScaled = r;
                float gScaled = g;
                float bScaled = b;

                if (parts.Length >= 4 && TryParseFloat(parts[3], out float scale))
                {
                    rScaled *= scale / 255f;
                    gScaled *= scale / 255f;
                    bScaled *= scale / 255f;
                }

                float maxC = Mathf.Max(rScaled, Mathf.Max(gScaled, bScaled));
                if (maxC <= 0.001f)
                    return false;

                def = new TexLightDef
                {
                    Color = new Color(
                        Mathf.Clamp01(rScaled / maxC),
                        Mathf.Clamp01(gScaled / maxC),
                        Mathf.Clamp01(bScaled / maxC),
                        1f),
                    Intensity = maxC
                };
                return true;
            }

            return false;
        }

        private static TexLightDef? EvaluateTextureLight(BspTexture tex, Dictionary<string, TexLightDef> radLights)
        {
            string name = tex.Name?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(name))
                return null;

            if (radLights.TryGetValue(name, out TexLightDef radDef))
                return radDef;

            // Some .rad files omit leading '~' or '+' frame prefix
            if (name.StartsWith("+") && name.Length > 2)
            {
                string strippedAnim = name.Substring(2);
                if (radLights.TryGetValue(strippedAnim, out radDef))
                    return radDef;
            }

            if (IsGoldSrcSelfLitTextureName(name))
            {
                Color sampled = SampleBrightTextureColor(tex);
                return new TexLightDef
                {
                    Color = sampled,
                    Intensity = 250f
                };
            }

            return null;
        }

        private static bool IsGoldSrcSelfLitTextureName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;

            // Standard GoldSrc glowing / light-brush naming: ~LIGHT*, +0~LIGHT*, +a~LIGHT*
            if (name[0] == '~')
                return true;

            if (name[0] == '+' && name.Length >= 3 && name[2] == '~')
                return true;

            return false;
        }

        private static Color SampleBrightTextureColor(BspTexture tex)
        {
            if (tex.PaletteIndices == null || tex.PaletteRgb == null || tex.PaletteIndices.Length == 0)
                return Color.white;

            int len = tex.PaletteIndices.Length;
            float maxLum = 0f;
            for (int i = 0; i < len; i++)
            {
                byte idx = tex.PaletteIndices[i];
                if (tex.IsMasked && idx == 255) continue;
                int ofs = idx * 3;
                if (ofs + 2 >= tex.PaletteRgb.Length) continue;

                float r = tex.PaletteRgb[ofs] / 255f;
                float g = tex.PaletteRgb[ofs + 1] / 255f;
                float b = tex.PaletteRgb[ofs + 2] / 255f;
                float lum = 0.299f * r + 0.587f * g + 0.114f * b;
                if (lum > maxLum)
                    maxLum = lum;
            }

            if (maxLum <= 0.05f)
                return Color.white;

            float threshold = maxLum * 0.55f;
            double sumR = 0, sumG = 0, sumB = 0;
            int count = 0;

            for (int i = 0; i < len; i++)
            {
                byte idx = tex.PaletteIndices[i];
                if (tex.IsMasked && idx == 255) continue;
                int ofs = idx * 3;
                if (ofs + 2 >= tex.PaletteRgb.Length) continue;

                float r = tex.PaletteRgb[ofs] / 255f;
                float g = tex.PaletteRgb[ofs + 1] / 255f;
                float b = tex.PaletteRgb[ofs + 2] / 255f;
                float lum = 0.299f * r + 0.587f * g + 0.114f * b;
                if (lum >= threshold)
                {
                    sumR += r;
                    sumG += g;
                    sumB += b;
                    count++;
                }
            }

            if (count == 0)
                return Color.white;

            float avgR = (float)(sumR / count);
            float avgG = (float)(sumG / count);
            float avgB = (float)(sumB / count);
            float maxC = Mathf.Max(avgR, Mathf.Max(avgG, avgB));
            if (maxC <= 0.001f)
                return Color.white;

            // Normalize so the light carries the full hue of the bulb/neon while keeping near-white lights neutral
            return new Color(
                Mathf.Clamp01(avgR / maxC),
                Mathf.Clamp01(avgG / maxC),
                Mathf.Clamp01(avgB / maxC),
                1f);
        }

        private static bool TryComputeFaceGeometry(
            BspData data,
            BspFace face,
            Vector3 gsOffset,
            float scale,
            out Vector3 center,
            out Vector3 normal,
            out float area)
        {
            center = Vector3.zero;
            normal = Vector3.down;
            area = 0f;

            var verts = new List<Vector3>(face.NumEdges);
            for (int e = 0; e < face.NumEdges; e++)
            {
                int seIdx = face.FirstEdge + e;
                if (seIdx < 0 || seIdx >= data.SurfEdges.Length)
                    return false;

                int se = data.SurfEdges[seIdx];
                int vIdx = se >= 0 ? data.Edges[se].V0 : data.Edges[-se].V1;
                if (vIdx < 0 || vIdx >= data.Vertices.Length)
                    return false;

                Vector3 gs = data.Vertices[vIdx] + gsOffset;
                verts.Add(new Vector3(-gs.y * scale, gs.z * scale, gs.x * scale));
            }

            if (verts.Count < 3)
                return false;

            if (face.PlaneNum >= 0 && face.PlaneNum < data.Planes.Length)
            {
                Vector3 gsN = data.Planes[face.PlaneNum].Normal;
                if (face.Side != 0) gsN = -gsN;
                normal = new Vector3(-gsN.y, gsN.z, gsN.x);
                if (normal.sqrMagnitude > 0.0001f)
                    normal.Normalize();
            }

            Vector3 v0 = verts[0];
            Vector3 weightedCenter = Vector3.zero;
            float totalArea = 0f;

            for (int i = 1; i < verts.Count - 1; i++)
            {
                Vector3 a = verts[i];
                Vector3 b = verts[i + 1];
                float triArea = Vector3.Cross(a - v0, b - v0).magnitude * 0.5f;
                if (triArea <= 0.000001f)
                    continue;

                Vector3 triCenter = (v0 + a + b) / 3f;
                weightedCenter += triCenter * triArea;
                totalArea += triArea;
            }

            if (totalArea <= 0.0001f)
                return false;

            center = weightedCenter / totalArea;
            area = totalArea;
            return true;
        }

        private static List<LightCluster> ClusterSamples(List<LightFaceSample> samples)
        {
            var clusters = new List<LightCluster>();
            const float mergeDistSq = 1.25f * 1.25f;

            for (int i = 0; i < samples.Count; i++)
            {
                var s = samples[i];
                LightCluster match = null;

                for (int c = 0; c < clusters.Count; c++)
                {
                    var cand = clusters[c];
                    if (cand.OwnerModelIdx != s.OwnerModelIdx)
                        continue;
                    if (!string.Equals(cand.TextureName, s.TextureName, StringComparison.OrdinalIgnoreCase))
                        continue;

                    Vector3 candNormal = cand.WeightedNormal.normalized;
                    if (Vector3.Dot(candNormal, s.Normal) < 0.85f)
                        continue;

                    Vector3 candCenter = cand.WeightedCenter / cand.TotalArea;
                    if ((candCenter - s.Center).sqrMagnitude <= mergeDistSq)
                    {
                        match = cand;
                        break;
                    }
                }

                if (match == null)
                {
                    clusters.Add(new LightCluster
                    {
                        OwnerModelIdx = s.OwnerModelIdx,
                        TextureName = s.TextureName,
                        WeightedCenter = s.Center * s.Area,
                        WeightedNormal = s.Normal * s.Area,
                        TotalArea = s.Area,
                        Color = s.Color,
                        MaxRawIntensity = s.RawIntensity
                    });
                }
                else
                {
                    match.WeightedCenter += s.Center * s.Area;
                    match.WeightedNormal += s.Normal * s.Area;
                    match.TotalArea += s.Area;
                    match.MaxRawIntensity = Mathf.Max(match.MaxRawIntensity, s.RawIntensity);
                }
            }

            return clusters;
        }

        private static bool TryParseFloat(string s, out float value)
        {
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private static string SanitizeName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "tex";
            return name.Replace('/', '_').Replace('\\', '_').Replace(':', '_').Trim();
        }
    }
}
