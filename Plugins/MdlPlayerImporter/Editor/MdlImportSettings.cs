using System;
using System.Collections.Generic;
using System.IO;
using HalfLifeTools.MdlPlayerImporter.Unity;
using UnityEditor;

namespace HalfLifeTools.MdlPlayerImporter.Editor
{
    public sealed class MdlPWeaponInfo
    {
        public string Id { get; }
        public string Label { get; }
        public string FileName { get; }

        public MdlPWeaponInfo(string id, string label, string fileName)
        {
            Id = id;
            Label = label;
            FileName = fileName;
        }
    }

    /// <summary>
    /// Stores persistent default MDL import settings and p_weapon selection in EditorPrefs,
    /// and resolves p_*.mdl weapon files relative to the player model or configured Half-Life folder.
    /// </summary>
    public static class MdlImportSettings
    {
        public const string PrefHalfLifeFolder = "HalfLifeTools.HalfLifeFolder";
        public const string PrefModFolder = "HalfLifeTools.ModFolder";
        public const string PrefExtraWadFolders = "HalfLifeTools.ExtraWadFolders";

        public const string PrefDefaultModelOutputFolder = "HalfLifeTools.Mdl.DefaultOutputFolder";
        public const string PrefScale = "HalfLifeTools.Mdl.Scale";
        public const string PrefSkinFamily = "HalfLifeTools.Mdl.SkinFamily";
        public const string PrefOnlyDefaultBodyParts = "HalfLifeTools.Mdl.OnlyDefaultBodyPartModels";
        public const string PrefImportAnimations = "HalfLifeTools.Mdl.ImportAnimations";
        public const string PrefAnimationMode = "HalfLifeTools.Mdl.AnimationMode";
        public const string PrefZeroMotion = "HalfLifeTools.Mdl.ZeroMotionBoneMovement";
        public const string PrefImportAnimEvents = "HalfLifeTools.Mdl.ImportAnimationEvents";
        public const string PrefUseCutout = "HalfLifeTools.Mdl.UseCutoutForMaskedTextures";
        public const string PrefTextureFilterMode = "HalfLifeTools.Mdl.TextureFilterMode";
        public const string PrefImportHitBoxes = "HalfLifeTools.Mdl.ImportHitBoxes";
        public const string PrefHitBoxesAsTriggers = "HalfLifeTools.Mdl.HitBoxCollidersAsTriggers";
        public const string PrefImportAttachments = "HalfLifeTools.Mdl.ImportAttachments";
        public const string PrefImportPlayerWeapons = "HalfLifeTools.Mdl.ImportPlayerWeapons";
        public const string PrefSelectedPWeapons = "HalfLifeTools.Mdl.SelectedPWeapons";
        public const string PrefImportViewModelWeapons = "HalfLifeTools.Mdl.ImportViewModelWeapons";
        public const string PrefSelectedVWeapons = "HalfLifeTools.Mdl.SelectedVWeapons";

        /// <summary>
        /// Standard Half-Life 1 p_*.mdl weapons in canonical game slot/weapon order.
        /// </summary>
        public static readonly MdlPWeaponInfo[] StandardPWeapons =
        {
            new MdlPWeaponInfo("p_crowbar", "1. Crowbar (p_crowbar.mdl)", "p_crowbar.mdl"),
            new MdlPWeaponInfo("p_9mmhandgun", "2. 9mm Handgun / Glock (p_9mmhandgun.mdl)", "p_9mmhandgun.mdl"),
            new MdlPWeaponInfo("p_357", "2. .357 Magnum (p_357.mdl)", "p_357.mdl"),
            new MdlPWeaponInfo("p_9mmar", "3. MP5 / 9mm AR (p_9mmAR.mdl)", "p_9mmAR.mdl"),
            new MdlPWeaponInfo("p_shotgun", "3. Shotgun (p_shotgun.mdl)", "p_shotgun.mdl"),
            new MdlPWeaponInfo("p_crossbow", "3. Crossbow (p_crossbow.mdl)", "p_crossbow.mdl"),
            new MdlPWeaponInfo("p_rpg", "4. RPG (p_rpg.mdl)", "p_rpg.mdl"),
            new MdlPWeaponInfo("p_gauss", "4. Gauss / Tau Cannon (p_gauss.mdl)", "p_gauss.mdl"),
            new MdlPWeaponInfo("p_egon", "4. Egon / Gluon Gun (p_egon.mdl)", "p_egon.mdl"),
            new MdlPWeaponInfo("p_hgun", "4. Hornet Gun (p_hgun.mdl)", "p_hgun.mdl"),
            new MdlPWeaponInfo("p_grenade", "5. Hand Grenade (p_grenade.mdl)", "p_grenade.mdl"),
            new MdlPWeaponInfo("p_satchel", "5. Satchel Charge (p_satchel.mdl)", "p_satchel.mdl"),
            new MdlPWeaponInfo("p_tripmine", "5. Tripmine (p_tripmine.mdl)", "p_tripmine.mdl"),
            new MdlPWeaponInfo("p_squeak", "5. Snark (p_squeak.mdl)", "p_squeak.mdl"),
        };

        /// <summary>
        /// Standard Half-Life 1 v_*.mdl viewmodel weapons in canonical game slot/weapon order.
        /// </summary>
        public static readonly MdlPWeaponInfo[] StandardVWeapons =
        {
            new MdlPWeaponInfo("v_crowbar", "1. Crowbar (v_crowbar.mdl)", "v_crowbar.mdl"),
            new MdlPWeaponInfo("v_9mmhandgun", "2. 9mm Handgun / Glock (v_9mmhandgun.mdl)", "v_9mmhandgun.mdl"),
            new MdlPWeaponInfo("v_357", "2. .357 Magnum (v_357.mdl)", "v_357.mdl"),
            new MdlPWeaponInfo("v_9mmar", "3. MP5 / 9mm AR (v_9mmAR.mdl)", "v_9mmAR.mdl"),
            new MdlPWeaponInfo("v_shotgun", "3. Shotgun (v_shotgun.mdl)", "v_shotgun.mdl"),
            new MdlPWeaponInfo("v_crossbow", "3. Crossbow (v_crossbow.mdl)", "v_crossbow.mdl"),
            new MdlPWeaponInfo("v_rpg", "4. RPG (v_rpg.mdl)", "v_rpg.mdl"),
            new MdlPWeaponInfo("v_gauss", "4. Gauss / Tau Cannon (v_gauss.mdl)", "v_gauss.mdl"),
            new MdlPWeaponInfo("v_egon", "4. Egon / Gluon Gun (v_egon.mdl)", "v_egon.mdl"),
            new MdlPWeaponInfo("v_hgun", "4. Hornet Gun (v_hgun.mdl)", "v_hgun.mdl"),
            new MdlPWeaponInfo("v_grenade", "5. Hand Grenade (v_grenade.mdl)", "v_grenade.mdl"),
            new MdlPWeaponInfo("v_satchel", "5. Satchel Charge (v_satchel.mdl)", "v_satchel.mdl"),
            new MdlPWeaponInfo("v_satchel_radio", "5. Satchel Radio (v_satchel_radio.mdl)", "v_satchel_radio.mdl"),
            new MdlPWeaponInfo("v_tripmine", "5. Tripmine (v_tripmine.mdl)", "v_tripmine.mdl"),
            new MdlPWeaponInfo("v_squeak", "5. Snark (v_squeak.mdl)", "v_squeak.mdl"),
        };

        public static string DefaultModelOutputFolder
        {
            get
            {
                string folder = EditorPrefs.GetString(PrefDefaultModelOutputFolder, "Assets/HalfLifeModels");
                return string.IsNullOrWhiteSpace(folder) ? "Assets/HalfLifeModels" : folder.Trim();
            }
            set => EditorPrefs.SetString(PrefDefaultModelOutputFolder, string.IsNullOrWhiteSpace(value) ? "Assets/HalfLifeModels" : value.Trim());
        }

        public static List<string> GetDefaultPWeaponIds()
        {
            var ids = new List<string>(StandardPWeapons.Length);
            for (int i = 0; i < StandardPWeapons.Length; i++)
                ids.Add(StandardPWeapons[i].Id);
            return ids;
        }

        public static List<string> GetDefaultVWeaponIds()
        {
            var ids = new List<string>(StandardVWeapons.Length);
            for (int i = 0; i < StandardVWeapons.Length; i++)
                ids.Add(StandardVWeapons[i].Id);
            return ids;
        }

        public static HashSet<string> GetSelectedPWeaponIds()
        {
            return GetSelectedWeaponIds(PrefSelectedPWeapons, GetDefaultPWeaponIds);
        }

        public static HashSet<string> GetSelectedVWeaponIds()
        {
            return GetSelectedWeaponIds(PrefSelectedVWeapons, GetDefaultVWeaponIds);
        }

        private static HashSet<string> GetSelectedWeaponIds(string prefKey, Func<List<string>> defaultsProvider)
        {
            if (!EditorPrefs.HasKey(prefKey))
                return new HashSet<string>(defaultsProvider(), StringComparer.OrdinalIgnoreCase);

            string raw = EditorPrefs.GetString(prefKey, string.Empty);
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(raw))
            {
                string[] parts = raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++)
                {
                    string s = parts[i].Trim();
                    if (!string.IsNullOrEmpty(s))
                        set.Add(s);
                }
            }
            return set;
        }

        public static void SetSelectedPWeaponIds(IEnumerable<string> weaponIds)
        {
            SetSelectedWeaponIds(PrefSelectedPWeapons, weaponIds);
        }

        public static void SetSelectedVWeaponIds(IEnumerable<string> weaponIds)
        {
            SetSelectedWeaponIds(PrefSelectedVWeapons, weaponIds);
        }

        private static void SetSelectedWeaponIds(string prefKey, IEnumerable<string> weaponIds)
        {
            if (weaponIds == null)
            {
                EditorPrefs.SetString(prefKey, string.Empty);
                return;
            }

            var clean = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string id in weaponIds)
            {
                if (string.IsNullOrWhiteSpace(id))
                    continue;
                string trimmed = id.Trim().ToLowerInvariant();
                if (seen.Add(trimmed))
                    clean.Add(trimmed);
            }

            EditorPrefs.SetString(prefKey, string.Join(",", clean));
        }

        public static MdlImportOptions LoadDefaultOptions()
        {
            var defaults = new MdlImportOptions();
            return new MdlImportOptions
            {
                scale = EditorPrefs.GetFloat(PrefScale, defaults.scale),
                skinFamily = EditorPrefs.GetInt(PrefSkinFamily, defaults.skinFamily),
                onlyDefaultBodyPartModels = EditorPrefs.GetBool(PrefOnlyDefaultBodyParts, defaults.onlyDefaultBodyPartModels),
                importAnimations = EditorPrefs.GetBool(PrefImportAnimations, defaults.importAnimations),
                animationMode = (MdlAnimationMode)EditorPrefs.GetInt(PrefAnimationMode, (int)defaults.animationMode),
                zeroMotionBoneMovement = EditorPrefs.GetBool(PrefZeroMotion, defaults.zeroMotionBoneMovement),
                importAnimationEvents = EditorPrefs.GetBool(PrefImportAnimEvents, defaults.importAnimationEvents),
                useCutoutForMaskedTextures = EditorPrefs.GetBool(PrefUseCutout, defaults.useCutoutForMaskedTextures),
                textureFilterMode = (MdlTextureFilterMode)EditorPrefs.GetInt(PrefTextureFilterMode, (int)defaults.textureFilterMode),
                importHitBoxes = EditorPrefs.GetBool(PrefImportHitBoxes, defaults.importHitBoxes),
                hitBoxCollidersAsTriggers = EditorPrefs.GetBool(PrefHitBoxesAsTriggers, defaults.hitBoxCollidersAsTriggers),
                importAttachments = EditorPrefs.GetBool(PrefImportAttachments, defaults.importAttachments),
                importPlayerWeapons = EditorPrefs.GetBool(PrefImportPlayerWeapons, defaults.importPlayerWeapons),
                importViewModelWeapons = EditorPrefs.GetBool(PrefImportViewModelWeapons, defaults.importViewModelWeapons),
            };
        }

        public static void SaveDefaultOptions(MdlImportOptions options)
        {
            if (options == null)
                return;

            EditorPrefs.SetFloat(PrefScale, options.scale > 0f ? options.scale : GoldSrcCoordinates.DefaultScale);
            EditorPrefs.SetInt(PrefSkinFamily, options.skinFamily);
            EditorPrefs.SetBool(PrefOnlyDefaultBodyParts, options.onlyDefaultBodyPartModels);
            EditorPrefs.SetBool(PrefImportAnimations, options.importAnimations);
            EditorPrefs.SetInt(PrefAnimationMode, (int)options.animationMode);
            EditorPrefs.SetBool(PrefZeroMotion, options.zeroMotionBoneMovement);
            EditorPrefs.SetBool(PrefImportAnimEvents, options.importAnimationEvents);
            EditorPrefs.SetBool(PrefUseCutout, options.useCutoutForMaskedTextures);
            EditorPrefs.SetInt(PrefTextureFilterMode, (int)options.textureFilterMode);
            EditorPrefs.SetBool(PrefImportHitBoxes, options.importHitBoxes);
            EditorPrefs.SetBool(PrefHitBoxesAsTriggers, options.hitBoxCollidersAsTriggers);
            EditorPrefs.SetBool(PrefImportAttachments, options.importAttachments);
            EditorPrefs.SetBool(PrefImportPlayerWeapons, options.importPlayerWeapons);
            EditorPrefs.SetBool(PrefImportViewModelWeapons, options.importViewModelWeapons);
        }

        public static void ResetToDefaults()
        {
            SaveDefaultOptions(new MdlImportOptions());
            SetSelectedPWeaponIds(GetDefaultPWeaponIds());
            SetSelectedVWeaponIds(GetDefaultVWeaponIds());
            DefaultModelOutputFolder = "Assets/HalfLifeModels";
        }

        public static List<MdlPWeaponInfo> GetAvailablePWeapons()
        {
            return GetAvailableWeapons(StandardPWeapons, "p_");
        }

        public static List<MdlPWeaponInfo> GetAvailableVWeapons()
        {
            return GetAvailableWeapons(StandardVWeapons, "v_");
        }

        private static List<MdlPWeaponInfo> GetAvailableWeapons(MdlPWeaponInfo[] standardWeapons, string prefix)
        {
            var result = new List<MdlPWeaponInfo>(standardWeapons.Length);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < standardWeapons.Length; i++)
            {
                seen.Add(standardWeapons[i].Id);
                result.Add(standardWeapons[i]);
            }

            var extras = new List<MdlPWeaponInfo>();
            List<string> searchRoots = GetSearchFoldersForCurrentConfig(null);
            for (int r = 0; r < searchRoots.Count; r++)
            {
                string modelsDir = FindSubdirectoryCaseInsensitive(searchRoots[r], "models");
                if (string.IsNullOrEmpty(modelsDir) || !Directory.Exists(modelsDir))
                    continue;

                string[] files = Directory.GetFiles(modelsDir, "*.mdl");
                for (int f = 0; f < files.Length; f++)
                {
                    string fileName = Path.GetFileName(files[f]);
                    if (!fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string baseId = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
                    if (!seen.Add(baseId))
                        continue;

                    extras.Add(new MdlPWeaponInfo(
                        baseId,
                        $"{Path.GetFileNameWithoutExtension(fileName)} ({fileName})",
                        fileName));
                }
            }

            extras.Sort((a, b) => string.Compare(a.Id, b.Id, StringComparison.OrdinalIgnoreCase));
            result.AddRange(extras);
            return result;
        }

        public static List<MdlWeaponFileEntry> ResolveSelectedPWeaponEntries(string playerMdlPath = null)
        {
            return ResolveSelectedWeaponEntries(GetSelectedPWeaponIds(), GetAvailablePWeapons(), playerMdlPath);
        }

        public static List<MdlWeaponFileEntry> ResolveSelectedVWeaponEntries(string playerMdlPath = null)
        {
            return ResolveSelectedWeaponEntries(GetSelectedVWeaponIds(), GetAvailableVWeapons(), playerMdlPath);
        }

        private static List<MdlWeaponFileEntry> ResolveSelectedWeaponEntries(
            HashSet<string> selected,
            List<MdlPWeaponInfo> available,
            string playerMdlPath)
        {
            var entries = new List<MdlWeaponFileEntry>();
            if (selected.Count == 0)
                return entries;

            for (int i = 0; i < available.Count; i++)
            {
                MdlPWeaponInfo w = available[i];
                if (!selected.Contains(w.Id) && !selected.Contains(w.FileName))
                    continue;

                string diskPath = ResolvePWeaponFile(w.FileName, playerMdlPath);
                if (!string.IsNullOrEmpty(diskPath))
                    entries.Add(new MdlWeaponFileEntry(w.Id, diskPath));
            }

            return entries;
        }

        public static string ResolvePWeaponFile(string weaponFileName, string playerMdlPath = null)
        {
            if (string.IsNullOrWhiteSpace(weaponFileName))
                return null;

            string clean = weaponFileName.Trim();

            if (!string.IsNullOrWhiteSpace(playerMdlPath))
            {
                string mdlDir = Path.GetDirectoryName(playerMdlPath);
                if (!string.IsNullOrEmpty(mdlDir))
                {
                    string parent1 = Directory.GetParent(mdlDir)?.FullName;
                    string parent2 = !string.IsNullOrEmpty(parent1) ? Directory.GetParent(parent1)?.FullName : null;
                    string subModels = FindSubdirectoryCaseInsensitive(mdlDir, "models");

                    string[] candidateDirs = { mdlDir, parent1, parent2, subModels };
                    for (int i = 0; i < candidateDirs.Length; i++)
                    {
                        string match = FindFileCaseInsensitive(candidateDirs[i], clean);
                        if (!string.IsNullOrEmpty(match))
                            return match;
                    }
                }
            }

            List<string> searchRoots = GetSearchFoldersForCurrentConfig(playerMdlPath);
            for (int i = 0; i < searchRoots.Count; i++)
            {
                string modelsDir = FindSubdirectoryCaseInsensitive(searchRoots[i], "models");
                string match = FindFileCaseInsensitive(modelsDir, clean);
                if (!string.IsNullOrEmpty(match))
                    return match;
            }

            return null;
        }

        private static List<string> GetSearchFoldersForCurrentConfig(string mdlFilePath)
        {
            var folders = new List<string>();
            var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AddIfExists(string path)
            {
                if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
                    return;
                string full = Path.GetFullPath(path);
                if (added.Add(full))
                    folders.Add(full);
            }

            if (!string.IsNullOrEmpty(mdlFilePath))
            {
                string dir = Path.GetDirectoryName(mdlFilePath);
                for (int up = 0; up < 3 && !string.IsNullOrEmpty(dir); up++)
                {
                    AddIfExists(dir);
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            string hlRoot = EditorPrefs.GetString(PrefHalfLifeFolder, string.Empty).Trim();
            if (!string.IsNullOrEmpty(hlRoot) && Directory.Exists(hlRoot))
            {
                string mod = EditorPrefs.GetString(PrefModFolder, "valve").Trim();
                if (string.IsNullOrEmpty(mod))
                    mod = "valve";

                AddIfExists(Path.Combine(hlRoot, mod));
                AddIfExists(Path.Combine(hlRoot, mod + "_hd"));
                AddIfExists(Path.Combine(hlRoot, "valve"));
                AddIfExists(Path.Combine(hlRoot, "valve_hd"));
                AddIfExists(hlRoot);
            }

            string extra = EditorPrefs.GetString(PrefExtraWadFolders, string.Empty);
            if (!string.IsNullOrWhiteSpace(extra))
            {
                string[] parts = extra.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length; i++)
                    AddIfExists(parts[i].Trim());
            }

            return folders;
        }

        private static string FindSubdirectoryCaseInsensitive(string root, params string[] names)
        {
            string current = root;
            for (int n = 0; n < names.Length; n++)
            {
                if (string.IsNullOrEmpty(current) || !Directory.Exists(current))
                    return null;

                string exact = Path.Combine(current, names[n]);
                if (Directory.Exists(exact))
                {
                    current = exact;
                    continue;
                }

                string found = null;
                string[] dirs = Directory.GetDirectories(current);
                for (int i = 0; i < dirs.Length; i++)
                {
                    if (string.Equals(Path.GetFileName(dirs[i]), names[n], StringComparison.OrdinalIgnoreCase))
                    {
                        found = dirs[i];
                        break;
                    }
                }
                current = found;
            }
            return current;
        }

        private static string FindFileCaseInsensitive(string dir, string fileName)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
                return null;

            string exact = Path.Combine(dir, fileName);
            if (File.Exists(exact))
                return exact;

            string[] files = Directory.GetFiles(dir);
            for (int i = 0; i < files.Length; i++)
            {
                if (string.Equals(Path.GetFileName(files[i]), fileName, StringComparison.OrdinalIgnoreCase))
                    return files[i];
            }

            return null;
        }
    }
}
