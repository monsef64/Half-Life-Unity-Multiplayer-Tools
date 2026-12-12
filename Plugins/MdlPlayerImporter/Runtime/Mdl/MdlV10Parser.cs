using System;
using System.Collections.Generic;
using System.IO;

namespace HalfLifeTools.MdlPlayerImporter.Mdl
{
    /// <summary>
    /// Parses GoldSrc (Half-Life 1) MDL v10 binary files including bones, meshes,
    /// palette textures (embedded or *T.mdl), skin families, hitboxes, attachments,
    /// and skeletal animations (embedded or *01.mdl sequence groups).
    /// </summary>
    public sealed class MdlV10Parser
    {
        private const int MdlAnimStructSize = 12; // 6 * sizeof(ushort)

        public MdlData Parse(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
                throw new ArgumentException("MDL file path cannot be null or empty.", nameof(filePath));

            using (var reader = new MdlBinaryReader(filePath))
            {
                return Parse(reader, filePath);
            }
        }

        public MdlData Parse(Stream stream, string logicalFilePath = null)
        {
            if (stream == null)
                throw new ArgumentNullException(nameof(stream));

            using (var reader = new MdlBinaryReader(stream, leaveOpen: true))
            {
                return Parse(reader, logicalFilePath);
            }
        }

        public MdlData Parse(MdlBinaryReader reader, string filePath = null)
        {
            var header = ReadHeader(reader);

            if (header.Id == MdlConstants.MagicIdsq)
            {
                return new MdlData
                {
                    Header = header,
                    IsSequenceGroupFile = true,
                    ModelName = header.Name,
                    Bones = Array.Empty<MdlBone>(),
                    BoneControllers = Array.Empty<MdlBoneController>(),
                    HitBoxes = Array.Empty<MdlHitBox>(),
                    Attachments = Array.Empty<MdlAttachment>(),
                    Textures = Array.Empty<MdlParsedTexture>(),
                    BodyParts = Array.Empty<MdlParsedBodyPart>(),
                    Sequences = Array.Empty<MdlParsedSequence>(),
                    SkinRefTable = Array.Empty<short>(),
                    ExternalFilesUsed = new List<string>()
                };
            }

            if (header.Id != MdlConstants.MagicIdst)
            {
                throw new InvalidDataException(
                    $"Invalid MDL header magic 0x{header.Id:X8}. Expected GoldSrc IDST (0x{MdlConstants.MagicIdst:X8}).");
            }

            if (header.Version != MdlConstants.VersionGoldSrc)
            {
                throw new NotSupportedException(
                    $"Unsupported MDL version {header.Version}. Only GoldSrc MDL v{MdlConstants.VersionGoldSrc} is supported.");
            }

            var externalFiles = new List<string>();

            var bones = ReadBones(reader, header.BoneIndex, header.NumBones);
            var boneControllers = ReadBoneControllers(reader, header.BoneControllerIndex, header.NumBoneControllers);
            var hitBoxes = ReadHitBoxes(reader, header.HitBoxIndex, header.NumHitBoxes);
            var sequenceDescs = ReadSequenceDescs(reader, header.SeqIndex, header.NumSeq);
            var sequenceGroups = ReadSequenceGroups(reader, header.SeqGroupIndex, header.NumSeqGroups);
            var textureInfos = ReadTextureInfos(reader, header.TextureIndex, header.NumTextures);
            var bodyPartInfos = ReadBodyPartInfos(reader, header.BodyPartIndex, header.NumBodyParts);
            var attachments = ReadAttachments(reader, header.AttachmentIndex, header.NumAttachments);

            var textures = ParseTextures(reader, header, textureInfos, filePath, externalFiles);
            var bodyParts = ParseBodyParts(reader, bodyPartInfos);
            var sequences = ParseSequences(reader, sequenceDescs, sequenceGroups, bones.Length, filePath, externalFiles);
            var skinRefTable = ReadSkinRefTable(reader, header);

            return new MdlData
            {
                Header = header,
                IsSequenceGroupFile = false,
                ModelName = string.IsNullOrEmpty(header.Name) && !string.IsNullOrEmpty(filePath)
                    ? Path.GetFileNameWithoutExtension(filePath)
                    : header.Name,
                Bones = bones,
                BoneControllers = boneControllers,
                HitBoxes = hitBoxes,
                Attachments = attachments,
                Textures = textures,
                BodyParts = bodyParts,
                Sequences = sequences,
                SkinRefTable = skinRefTable,
                NumSkinRef = header.NumSkinRef,
                NumSkinFamilies = header.NumSkinFamilies,
                ExternalFilesUsed = externalFiles
            };
        }

        private static MdlHeader ReadHeader(MdlBinaryReader reader)
        {
            reader.Seek(0);
            return new MdlHeader
            {
                Id = reader.ReadUInt32(),
                Version = reader.ReadInt32(),
                Name = reader.ReadFixedString(64),
                Length = reader.ReadInt32(),

                EyePosition = reader.ReadFloat3(),
                Min = reader.ReadFloat3(),
                Max = reader.ReadFloat3(),
                BbMin = reader.ReadFloat3(),
                BbMax = reader.ReadFloat3(),

                Flags = reader.ReadInt32(),

                NumBones = reader.ReadInt32(),
                BoneIndex = reader.ReadInt32(),

                NumBoneControllers = reader.ReadInt32(),
                BoneControllerIndex = reader.ReadInt32(),

                NumHitBoxes = reader.ReadInt32(),
                HitBoxIndex = reader.ReadInt32(),

                NumSeq = reader.ReadInt32(),
                SeqIndex = reader.ReadInt32(),

                NumSeqGroups = reader.ReadInt32(),
                SeqGroupIndex = reader.ReadInt32(),

                NumTextures = reader.ReadInt32(),
                TextureIndex = reader.ReadInt32(),
                TextureDataIndex = reader.ReadInt32(),

                NumSkinRef = reader.ReadInt32(),
                NumSkinFamilies = reader.ReadInt32(),
                SkinIndex = reader.ReadInt32(),

                NumBodyParts = reader.ReadInt32(),
                BodyPartIndex = reader.ReadInt32(),

                NumAttachments = reader.ReadInt32(),
                AttachmentIndex = reader.ReadInt32(),

                SoundTable = reader.ReadInt32(),
                SoundIndex = reader.ReadInt32(),
                SoundGroups = reader.ReadInt32(),
                SoundGroupIndex = reader.ReadInt32(),

                NumTransitions = reader.ReadInt32(),
                TransitionIndex = reader.ReadInt32()
            };
        }

        private static MdlBone[] ReadBones(MdlBinaryReader reader, int offset, int count)
        {
            if (count <= 0 || offset <= 0) return Array.Empty<MdlBone>();
            reader.Seek(offset);
            var bones = new MdlBone[count];
            for (int i = 0; i < count; i++)
            {
                bones[i] = new MdlBone
                {
                    Name = reader.ReadFixedString(32),
                    Parent = reader.ReadInt32(),
                    Flags = reader.ReadInt32(),
                    BoneController = reader.ReadInt32Array(6),
                    Value = reader.ReadSingleArray(6),
                    Scale = reader.ReadSingleArray(6)
                };
            }
            return bones;
        }

        private static MdlBoneController[] ReadBoneControllers(MdlBinaryReader reader, int offset, int count)
        {
            if (count <= 0 || offset <= 0) return Array.Empty<MdlBoneController>();
            reader.Seek(offset);
            var list = new MdlBoneController[count];
            for (int i = 0; i < count; i++)
            {
                list[i] = new MdlBoneController
                {
                    Bone = reader.ReadInt32(),
                    Type = reader.ReadInt32(),
                    Start = reader.ReadSingle(),
                    End = reader.ReadSingle(),
                    Rest = reader.ReadInt32(),
                    Index = reader.ReadInt32()
                };
            }
            return list;
        }

        private static MdlHitBox[] ReadHitBoxes(MdlBinaryReader reader, int offset, int count)
        {
            if (count <= 0 || offset <= 0) return Array.Empty<MdlHitBox>();
            reader.Seek(offset);
            var list = new MdlHitBox[count];
            for (int i = 0; i < count; i++)
            {
                list[i] = new MdlHitBox
                {
                    Bone = reader.ReadInt32(),
                    Group = reader.ReadInt32(),
                    BbMin = reader.ReadFloat3(),
                    BbMax = reader.ReadFloat3()
                };
            }
            return list;
        }

        private static MdlSequenceDesc[] ReadSequenceDescs(MdlBinaryReader reader, int offset, int count)
        {
            if (count <= 0 || offset <= 0) return Array.Empty<MdlSequenceDesc>();
            reader.Seek(offset);
            var list = new MdlSequenceDesc[count];
            for (int i = 0; i < count; i++)
            {
                list[i] = new MdlSequenceDesc
                {
                    Label = reader.ReadFixedString(32),
                    Fps = reader.ReadSingle(),
                    Flags = reader.ReadInt32(),
                    Activity = reader.ReadInt32(),
                    ActWeight = reader.ReadInt32(),
                    NumEvents = reader.ReadInt32(),
                    EventIndex = reader.ReadInt32(),
                    NumFrames = reader.ReadInt32(),
                    NumPivots = reader.ReadInt32(),
                    PivotIndex = reader.ReadInt32(),
                    MotionType = reader.ReadInt32(),
                    MotionBone = reader.ReadInt32(),
                    LinearMovement = reader.ReadFloat3(),
                    AutoMovePosIndex = reader.ReadInt32(),
                    AutoMoveAngleIndex = reader.ReadInt32(),
                    BbMin = reader.ReadFloat3(),
                    BbMax = reader.ReadFloat3(),
                    NumBlends = reader.ReadInt32(),
                    AnimIndex = reader.ReadInt32(),
                    BlendType = reader.ReadInt32Array(2),
                    BlendStart = reader.ReadSingleArray(2),
                    BlendEnd = reader.ReadSingleArray(2),
                    BlendParent = reader.ReadInt32(),
                    SeqGroup = reader.ReadInt32(),
                    EntryNode = reader.ReadInt32(),
                    ExitNode = reader.ReadInt32(),
                    NodeFlags = reader.ReadInt32(),
                    NextSeq = reader.ReadInt32()
                };
            }
            return list;
        }

        private static MdlSequenceGroup[] ReadSequenceGroups(MdlBinaryReader reader, int offset, int count)
        {
            if (count <= 0 || offset <= 0) return Array.Empty<MdlSequenceGroup>();
            reader.Seek(offset);
            var list = new MdlSequenceGroup[count];
            for (int i = 0; i < count; i++)
            {
                list[i] = new MdlSequenceGroup
                {
                    Label = reader.ReadFixedString(32),
                    Name = reader.ReadFixedString(64),
                    Unused1 = reader.ReadInt32(),
                    Unused2 = reader.ReadInt32()
                };
            }
            return list;
        }

        private static MdlTextureInfo[] ReadTextureInfos(MdlBinaryReader reader, int offset, int count)
        {
            if (count <= 0 || offset <= 0) return Array.Empty<MdlTextureInfo>();
            reader.Seek(offset);
            var list = new MdlTextureInfo[count];
            for (int i = 0; i < count; i++)
            {
                list[i] = new MdlTextureInfo
                {
                    Name = reader.ReadFixedString(64),
                    Flags = reader.ReadInt32(),
                    Width = reader.ReadInt32(),
                    Height = reader.ReadInt32(),
                    Index = reader.ReadInt32()
                };
            }
            return list;
        }

        private static MdlBodyPartInfo[] ReadBodyPartInfos(MdlBinaryReader reader, int offset, int count)
        {
            if (count <= 0 || offset <= 0) return Array.Empty<MdlBodyPartInfo>();
            reader.Seek(offset);
            var list = new MdlBodyPartInfo[count];
            for (int i = 0; i < count; i++)
            {
                list[i] = new MdlBodyPartInfo
                {
                    Name = reader.ReadFixedString(64),
                    NumModels = reader.ReadInt32(),
                    Base = reader.ReadInt32(),
                    ModelIndex = reader.ReadInt32()
                };
            }
            return list;
        }

        private static MdlAttachment[] ReadAttachments(MdlBinaryReader reader, int offset, int count)
        {
            if (count <= 0 || offset <= 0) return Array.Empty<MdlAttachment>();
            reader.Seek(offset);
            var list = new MdlAttachment[count];
            for (int i = 0; i < count; i++)
            {
                list[i] = new MdlAttachment
                {
                    Name = reader.ReadFixedString(32),
                    Type = reader.ReadInt32(),
                    Bone = reader.ReadInt32(),
                    Org = reader.ReadFloat3(),
                    Vector0 = reader.ReadFloat3(),
                    Vector1 = reader.ReadFloat3(),
                    Vector2 = reader.ReadFloat3()
                };
            }
            return list;
        }

        #region Textures

        private static MdlParsedTexture[] ParseTextures(
            MdlBinaryReader reader,
            MdlHeader header,
            MdlTextureInfo[] textureInfos,
            string filePath,
            List<string> externalFiles)
        {
            MdlBinaryReader texReader = reader;
            bool ownsTexReader = false;

            if (textureInfos.Length == 0 && header.NumTextures == 0 && !string.IsNullOrEmpty(filePath))
            {
                string extTexPath = FindCompanionTextureFile(filePath);
                if (!string.IsNullOrEmpty(extTexPath))
                {
                    externalFiles.Add(extTexPath);
                    texReader = new MdlBinaryReader(extTexPath);
                    ownsTexReader = true;

                    var extHeader = ReadHeader(texReader);
                    if (extHeader.Id == MdlConstants.MagicIdst && extHeader.Version == MdlConstants.VersionGoldSrc)
                    {
                        textureInfos = ReadTextureInfos(texReader, extHeader.TextureIndex, extHeader.NumTextures);
                    }
                    else
                    {
                        textureInfos = Array.Empty<MdlTextureInfo>();
                    }
                }
            }

            try
            {
                if (textureInfos.Length == 0)
                    return Array.Empty<MdlParsedTexture>();

                var parsed = new MdlParsedTexture[textureInfos.Length];
                for (int i = 0; i < textureInfos.Length; i++)
                {
                    parsed[i] = ParseSingleTexture(texReader, textureInfos[i]);
                }
                return parsed;
            }
            finally
            {
                if (ownsTexReader)
                    texReader.Dispose();
            }
        }

        private static MdlParsedTexture ParseSingleTexture(MdlBinaryReader reader, MdlTextureInfo tex)
        {
            int pixelCount = Math.Max(0, tex.Width * tex.Height);
            if (pixelCount == 0 || tex.Index <= 0)
            {
                return new MdlParsedTexture
                {
                    Name = tex.Name,
                    Width = tex.Width,
                    Height = tex.Height,
                    Flags = tex.Flags,
                    RgbPixels = Array.Empty<byte>(),
                    PaletteIndices = Array.Empty<byte>()
                };
            }

            reader.Seek(tex.Index);
            byte[] indices = reader.ReadBytes(pixelCount);
            byte[] palette = reader.ReadBytes(256 * 3);

            byte[] rgb = new byte[pixelCount * 3];
            for (int i = 0; i < pixelCount; i++)
            {
                int palOffset = indices[i] * 3;
                rgb[i * 3 + 0] = palette[palOffset + 0];
                rgb[i * 3 + 1] = palette[palOffset + 1];
                rgb[i * 3 + 2] = palette[palOffset + 2];
            }

            return new MdlParsedTexture
            {
                Name = tex.Name,
                Width = tex.Width,
                Height = tex.Height,
                Flags = tex.Flags,
                RgbPixels = rgb,
                PaletteIndices = indices
            };
        }

        #endregion

        #region BodyParts / Models / Meshes

        private static MdlParsedBodyPart[] ParseBodyParts(MdlBinaryReader reader, MdlBodyPartInfo[] bodyPartInfos)
        {
            if (bodyPartInfos.Length == 0) return Array.Empty<MdlParsedBodyPart>();

            var result = new MdlParsedBodyPart[bodyPartInfos.Length];
            for (int i = 0; i < bodyPartInfos.Length; i++)
            {
                var bpInfo = bodyPartInfos[i];
                var modelInfos = ReadModelInfos(reader, bpInfo.ModelIndex, bpInfo.NumModels);
                var parsedModels = new List<MdlParsedModel>(modelInfos.Length);

                for (int m = 0; m < modelInfos.Length; m++)
                {
                    parsedModels.Add(ParseModel(reader, modelInfos[m]));
                }

                result[i] = new MdlParsedBodyPart
                {
                    Name = bpInfo.Name,
                    Base = bpInfo.Base,
                    Models = parsedModels
                };
            }

            return result;
        }

        private static MdlModelInfo[] ReadModelInfos(MdlBinaryReader reader, int offset, int count)
        {
            if (count <= 0 || offset <= 0) return Array.Empty<MdlModelInfo>();
            reader.Seek(offset);
            var list = new MdlModelInfo[count];
            for (int i = 0; i < count; i++)
            {
                list[i] = new MdlModelInfo
                {
                    Name = reader.ReadFixedString(64),
                    Type = reader.ReadInt32(),
                    BoundingRadius = reader.ReadSingle(),
                    NumMesh = reader.ReadInt32(),
                    MeshIndex = reader.ReadInt32(),
                    NumVerts = reader.ReadInt32(),
                    VertInfoIndex = reader.ReadInt32(),
                    VertIndex = reader.ReadInt32(),
                    NumNorms = reader.ReadInt32(),
                    NormInfoIndex = reader.ReadInt32(),
                    NormIndex = reader.ReadInt32(),
                    NumGroups = reader.ReadInt32(),
                    GroupIndex = reader.ReadInt32()
                };
            }
            return list;
        }

        private static MdlParsedModel ParseModel(MdlBinaryReader reader, MdlModelInfo model)
        {
            Float3[] vertices = Array.Empty<Float3>();
            if (model.NumVerts > 0 && model.VertIndex > 0)
            {
                reader.Seek(model.VertIndex);
                vertices = reader.ReadFloat3Array(model.NumVerts);
            }

            Float3[] normals = Array.Empty<Float3>();
            if (model.NumNorms > 0 && model.NormIndex > 0)
            {
                reader.Seek(model.NormIndex);
                normals = reader.ReadFloat3Array(model.NumNorms);
            }

            byte[] vertBoneIndices = Array.Empty<byte>();
            if (model.NumVerts > 0 && model.VertInfoIndex > 0)
            {
                reader.Seek(model.VertInfoIndex);
                vertBoneIndices = reader.ReadBytes(model.NumVerts);
            }

            byte[] normBoneIndices = Array.Empty<byte>();
            if (model.NumNorms > 0 && model.NormInfoIndex > 0)
            {
                reader.Seek(model.NormInfoIndex);
                normBoneIndices = reader.ReadBytes(model.NumNorms);
            }

            var meshInfos = ReadMeshInfos(reader, model.MeshIndex, model.NumMesh);
            var parsedMeshes = new List<MdlParsedMesh>(meshInfos.Length);
            for (int i = 0; i < meshInfos.Length; i++)
            {
                reader.Seek(meshInfos[i].TriIndex);
                parsedMeshes.Add(new MdlParsedMesh
                {
                    Info = meshInfos[i],
                    Triangles = DecodeTriangleCommands(reader)
                });
            }

            return new MdlParsedModel
            {
                Name = model.Name,
                Info = model,
                Vertices = vertices,
                Normals = normals,
                VertexBoneIndices = vertBoneIndices,
                NormalBoneIndices = normBoneIndices,
                Meshes = parsedMeshes
            };
        }

        private static MdlMeshInfo[] ReadMeshInfos(MdlBinaryReader reader, int offset, int count)
        {
            if (count <= 0 || offset <= 0) return Array.Empty<MdlMeshInfo>();
            reader.Seek(offset);
            var list = new MdlMeshInfo[count];
            for (int i = 0; i < count; i++)
            {
                list[i] = new MdlMeshInfo
                {
                    NumTris = reader.ReadInt32(),
                    TriIndex = reader.ReadInt32(),
                    SkinRef = reader.ReadInt32(),
                    NumNorms = reader.ReadInt32(),
                    NormIndex = reader.ReadInt32()
                };
            }
            return list;
        }

        private static List<MdlTriangle> DecodeTriangleCommands(MdlBinaryReader reader)
        {
            var triangles = new List<MdlTriangle>();

            while (true)
            {
                short cmd = reader.ReadInt16();
                if (cmd == 0)
                    break;

                bool isStrip = cmd > 0;
                int count = Math.Abs((int)cmd);
                var verts = new MdlTriVertex[count];

                for (int i = 0; i < count; i++)
                {
                    verts[i] = new MdlTriVertex
                    {
                        VertexIndex = reader.ReadInt16(),
                        NormalIndex = reader.ReadInt16(),
                        S = reader.ReadInt16(),
                        T = reader.ReadInt16()
                    };
                }

                if (isStrip)
                {
                    for (int i = 2; i < count; i++)
                    {
                        MdlTriangle tri;
                        if ((i & 1) == 0)
                        {
                            tri.V0 = verts[i - 2];
                            tri.V1 = verts[i - 1];
                            tri.V2 = verts[i];
                        }
                        else
                        {
                            tri.V0 = verts[i];
                            tri.V1 = verts[i - 1];
                            tri.V2 = verts[i - 2];
                        }
                        triangles.Add(tri);
                    }
                }
                else
                {
                    for (int i = 2; i < count; i++)
                    {
                        triangles.Add(new MdlTriangle
                        {
                            V0 = verts[0],
                            V1 = verts[i - 1],
                            V2 = verts[i]
                        });
                    }
                }
            }

            return triangles;
        }

        #endregion

        #region Sequences & Animations

        private static MdlParsedSequence[] ParseSequences(
            MdlBinaryReader reader,
            MdlSequenceDesc[] seqDescs,
            MdlSequenceGroup[] seqGroups,
            int numBones,
            string filePath,
            List<string> externalFiles)
        {
            if (seqDescs.Length == 0) return Array.Empty<MdlParsedSequence>();

            var result = new MdlParsedSequence[seqDescs.Length];
            var externalReaders = new Dictionary<int, MdlBinaryReader>();

            try
            {
                for (int s = 0; s < seqDescs.Length; s++)
                {
                    var seq = seqDescs[s];
                    string seqName = string.IsNullOrEmpty(seq.Label) ? $"sequence_{s}" : seq.Label;
                    bool isLooping = (seq.Flags & MdlConstants.SequenceLoopingFlag) != 0;
                    var events = ReadSequenceEvents(reader, seq);

                    if (seq.NumFrames <= 0 || numBones <= 0)
                    {
                        result[s] = new MdlParsedSequence
                        {
                            Name = seqName,
                            Descriptor = seq,
                            Fps = seq.Fps,
                            NumFrames = 0,
                            IsLooping = isLooping,
                            BoneFrames = Array.Empty<MdlBoneFrame[]>(),
                            Events = events
                        };
                        continue;
                    }

                    MdlBinaryReader animReader = reader;
                    if (seq.SeqGroup > 0)
                    {
                        if (!externalReaders.TryGetValue(seq.SeqGroup, out animReader))
                        {
                            string seqGroupName = seq.SeqGroup < seqGroups.Length
                                ? seqGroups[seq.SeqGroup].Name
                                : null;
                            string extSeqPath = !string.IsNullOrEmpty(filePath)
                                ? FindCompanionSequenceFile(filePath, seq.SeqGroup, seqGroupName)
                                : null;

                            if (string.IsNullOrEmpty(extSeqPath))
                            {
                                result[s] = new MdlParsedSequence
                                {
                                    Name = seqName,
                                    Descriptor = seq,
                                    Fps = seq.Fps,
                                    NumFrames = 0,
                                    IsLooping = isLooping,
                                    BoneFrames = Array.Empty<MdlBoneFrame[]>(),
                                    Events = events
                                };
                                continue;
                            }

                            externalFiles.Add(extSeqPath);
                            animReader = new MdlBinaryReader(extSeqPath);
                            externalReaders[seq.SeqGroup] = animReader;
                        }
                    }

                    var boneFrames = DecompressAnimation(animReader, seq, numBones);

                    result[s] = new MdlParsedSequence
                    {
                        Name = seqName,
                        Descriptor = seq,
                        Fps = seq.Fps,
                        NumFrames = seq.NumFrames,
                        IsLooping = isLooping,
                        BoneFrames = boneFrames,
                        Events = events
                    };
                }
            }
            finally
            {
                foreach (var extReader in externalReaders.Values)
                    extReader.Dispose();
            }

            return result;
        }

        private static MdlBoneFrame[][] DecompressAnimation(
            MdlBinaryReader reader,
            MdlSequenceDesc seq,
            int numBones)
        {
            var frames = new MdlBoneFrame[seq.NumFrames][];
            for (int f = 0; f < seq.NumFrames; f++)
                frames[f] = new MdlBoneFrame[numBones];

            long animBaseOffset = seq.AnimIndex;

            for (int bone = 0; bone < numBones; bone++)
            {
                long animStructOffset = animBaseOffset + (long)bone * MdlAnimStructSize;
                reader.Seek(animStructOffset);
                ushort[] offsets = reader.ReadUInt16Array(6);

                var posValues = new float[seq.NumFrames * 3];
                var rotValues = new float[seq.NumFrames * 3];

                for (int channel = 0; channel < 6; channel++)
                {
                    ushort chOffset = offsets[channel];
                    if (chOffset == 0)
                        continue;

                    reader.Seek(animStructOffset + chOffset);

                    for (int frame = 0; frame < seq.NumFrames;)
                    {
                        byte valid = reader.ReadByte();
                        byte total = reader.ReadByte();

                        if (total == 0)
                            break;

                        int validCount = valid;
                        int totalCount = total;
                        if (totalCount < validCount)
                            validCount = totalCount;

                        short lastValue = 0;
                        for (int j = 0; j < totalCount && frame < seq.NumFrames; j++, frame++)
                        {
                            if (j < validCount)
                                lastValue = reader.ReadInt16();

                            if (channel < 3)
                                posValues[frame * 3 + channel] = lastValue;
                            else
                                rotValues[frame * 3 + (channel - 3)] = lastValue;
                        }
                    }
                }

                for (int f = 0; f < seq.NumFrames; f++)
                {
                    frames[f][bone] = new MdlBoneFrame
                    {
                        Position = new Float3(posValues[f * 3], posValues[f * 3 + 1], posValues[f * 3 + 2]),
                        Rotation = new Float3(rotValues[f * 3], rotValues[f * 3 + 1], rotValues[f * 3 + 2])
                    };
                }
            }

            return frames;
        }

        private static List<MdlEvent> ReadSequenceEvents(MdlBinaryReader reader, MdlSequenceDesc seq)
        {
            if (seq.NumEvents <= 0 || seq.EventIndex <= 0)
                return new List<MdlEvent>(0);

            reader.Seek(seq.EventIndex);
            var events = new List<MdlEvent>(seq.NumEvents);
            for (int i = 0; i < seq.NumEvents; i++)
            {
                events.Add(new MdlEvent
                {
                    Frame = reader.ReadInt32(),
                    EventId = reader.ReadInt32(),
                    Type = reader.ReadInt32(),
                    Options = reader.ReadFixedString(64)
                });
            }
            return events;
        }

        #endregion

        #region Skin Table & Companion Files

        private static short[] ReadSkinRefTable(MdlBinaryReader reader, MdlHeader header)
        {
            int count = header.NumSkinRef * header.NumSkinFamilies;
            if (count <= 0 || header.SkinIndex <= 0)
                return Array.Empty<short>();

            reader.Seek(header.SkinIndex);
            return reader.ReadInt16Array(count);
        }

        private static string FindCompanionTextureFile(string mainFilePath)
        {
            string dir = Path.GetDirectoryName(mainFilePath);
            string baseName = Path.GetFileNameWithoutExtension(mainFilePath);
            string ext = Path.GetExtension(mainFilePath);

            if (string.IsNullOrEmpty(dir))
                dir = ".";

            return FindFileCaseInsensitive(dir, new[]
            {
                baseName + "T" + ext,
                baseName + "t" + ext
            });
        }

        private static string FindCompanionSequenceFile(string mainFilePath, int groupIndex, string seqGroupName)
        {
            string dir = Path.GetDirectoryName(mainFilePath);
            string baseName = Path.GetFileNameWithoutExtension(mainFilePath);
            string ext = Path.GetExtension(mainFilePath);

            if (string.IsNullOrEmpty(dir))
                dir = ".";

            var candidates = new List<string>
            {
                baseName + groupIndex.ToString("D2") + ext
            };

            if (!string.IsNullOrEmpty(seqGroupName))
            {
                string fileName = Path.GetFileName(seqGroupName.Replace('\\', '/'));
                if (!string.IsNullOrEmpty(fileName))
                    candidates.Add(fileName);
            }

            return FindFileCaseInsensitive(dir, candidates);
        }

        private static string FindFileCaseInsensitive(string directory, IEnumerable<string> candidateNames)
        {
            foreach (string name in candidateNames)
            {
                string exact = Path.Combine(directory, name);
                if (File.Exists(exact))
                    return exact;
            }

            if (!Directory.Exists(directory))
                return null;

            string[] existing = Directory.GetFiles(directory);
            foreach (string candidate in candidateNames)
            {
                for (int i = 0; i < existing.Length; i++)
                {
                    if (string.Equals(Path.GetFileName(existing[i]), candidate, StringComparison.OrdinalIgnoreCase))
                        return existing[i];
                }
            }

            return null;
        }

        #endregion
    }
}
