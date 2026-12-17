using System;
using System.IO;
using HalfLifeTools.MdlPlayerImporter.Mdl;
using HalfLifeTools.MdlPlayerImporter.Unity;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace HalfLifeTools.MdlPlayerImporter.Editor
{
    /// <summary>
    /// Unity ScriptedImporter for GoldSrc (Half-Life 1) player .mdl files with animations,
    /// hitboxes, attachments, bodygroups, and Unity Legacy Diffuse materials.
    /// </summary>
    [ScriptedImporter(3, "mdl")]
    public sealed class MdlPlayerImporter : ScriptedImporter
    {
        public MdlImportOptions options = new MdlImportOptions();

        private void Reset()
        {
            options = MdlImportSettings.LoadDefaultOptions();
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            try
            {
                var parser = new MdlV10Parser();
                MdlData mdlData = parser.Parse(ctx.assetPath);

                if (mdlData.IsSequenceGroupFile)
                {
                    var seqHolder = new GameObject(Path.GetFileNameWithoutExtension(ctx.assetPath) + " (Sequence Group)");
                    ctx.AddObjectToAsset("root", seqHolder);
                    ctx.SetMainObject(seqHolder);
                    return;
                }

                if (mdlData.ExternalFilesUsed != null)
                {
                    for (int i = 0; i < mdlData.ExternalFilesUsed.Count; i++)
                    {
                        string assetRelPath = mdlData.ExternalFilesUsed[i].Replace('\\', '/');
                        if (assetRelPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
                            assetRelPath.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
                        {
                            ctx.DependsOnSourceAsset(assetRelPath);
                        }
                    }
                }

                MdlImportOptions buildOptions = options != null ? options.Clone() : MdlImportSettings.LoadDefaultOptions();
                string fullMdlPath = Path.GetFullPath(ctx.assetPath);
                if (buildOptions.importPlayerWeapons)
                    buildOptions.pWeaponFiles = MdlImportSettings.ResolveSelectedPWeaponEntries(fullMdlPath);
                if (buildOptions.importViewModelWeapons)
                    buildOptions.vWeaponFiles = MdlImportSettings.ResolveSelectedVWeaponEntries(fullMdlPath);

                MdlBuildResult build = MdlPlayerModelBuilder.Build(mdlData, buildOptions, AnimationUtility.SetAnimationEvents);

                ctx.AddObjectToAsset("root", build.Root);
                ctx.SetMainObject(build.Root);

                if (build.GenericAvatar != null)
                    ctx.AddObjectToAsset("avatar", build.GenericAvatar);

                for (int i = 0; i < build.Textures.Count; i++)
                    ctx.AddObjectToAsset($"tex_{i}", build.Textures[i]);

                for (int i = 0; i < build.Materials.Count; i++)
                    ctx.AddObjectToAsset($"mat_{i}", build.Materials[i]);

                for (int i = 0; i < build.Meshes.Count; i++)
                    ctx.AddObjectToAsset($"mesh_{i}", build.Meshes[i]);

                for (int i = 0; i < build.Clips.Count; i++)
                {
                    var clip = build.Clips[i];
                    if (options.animationMode == MdlAnimationMode.Generic)
                    {
                        var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
                        clipSettings.loopTime = clip.wrapMode == WrapMode.Loop;
                        AnimationUtility.SetAnimationClipSettings(clip, clipSettings);
                    }
                    ctx.AddObjectToAsset($"clip_{i}", clip);
                }
            }
            catch (NotSupportedException ex)
            {
                ctx.LogImportWarning($"Unsupported MDL file '{ctx.assetPath}': {ex.Message}");
            }
            catch (Exception ex)
            {
                ctx.LogImportError($"Failed to import MDL '{ctx.assetPath}': {ex.Message}\n{ex.StackTrace}");
            }
        }
    }
}
