using System;
using System.Collections.Generic;

namespace HalfLifeTools.MdlPlayerImporter.Mdl
{
    public static class MdlConstants
    {
        public const uint MagicIdst = 0x54534449; // "IDST"
        public const uint MagicIdsq = 0x51534449; // "IDSQ"
        public const int VersionGoldSrc = 10;

        public const int SequenceLoopingFlag = 0x0001;

        public const int MotionX = 0x0001;
        public const int MotionY = 0x0002;
        public const int MotionZ = 0x0004;
        public const int MotionLinearX = 0x0040;
        public const int MotionLinearY = 0x0080;
        public const int MotionLinearZ = 0x0100;
    }

    [Flags]
    public enum MdlTextureFlags
    {
        None = 0x0000,
        FlatShade = 0x0001,
        Chrome = 0x0002,
        FullBright = 0x0004,
        NoMips = 0x0008,
        Alpha = 0x0010,
        Additive = 0x0020,
        Masked = 0x0040
    }

    public struct Float3
    {
        public float X;
        public float Y;
        public float Z;

        public Float3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    public sealed class MdlHeader
    {
        public uint Id;
        public int Version;
        public string Name;
        public int Length;

        public Float3 EyePosition;
        public Float3 Min;
        public Float3 Max;
        public Float3 BbMin;
        public Float3 BbMax;

        public int Flags;

        public int NumBones;
        public int BoneIndex;

        public int NumBoneControllers;
        public int BoneControllerIndex;

        public int NumHitBoxes;
        public int HitBoxIndex;

        public int NumSeq;
        public int SeqIndex;

        public int NumSeqGroups;
        public int SeqGroupIndex;

        public int NumTextures;
        public int TextureIndex;
        public int TextureDataIndex;

        public int NumSkinRef;
        public int NumSkinFamilies;
        public int SkinIndex;

        public int NumBodyParts;
        public int BodyPartIndex;

        public int NumAttachments;
        public int AttachmentIndex;

        public int SoundTable;
        public int SoundIndex;
        public int SoundGroups;
        public int SoundGroupIndex;

        public int NumTransitions;
        public int TransitionIndex;
    }

    public sealed class MdlBone
    {
        public string Name;
        public int Parent;
        public int Flags;
        public int[] BoneController;
        public float[] Value;
        public float[] Scale;
    }

    public sealed class MdlBoneController
    {
        public int Bone;
        public int Type;
        public float Start;
        public float End;
        public int Rest;
        public int Index;
    }

    public sealed class MdlHitBox
    {
        public int Bone;
        public int Group;
        public Float3 BbMin;
        public Float3 BbMax;
    }

    public sealed class MdlAttachment
    {
        public string Name;
        public int Type;
        public int Bone;
        public Float3 Org;
        public Float3 Vector0;
        public Float3 Vector1;
        public Float3 Vector2;
    }

    public sealed class MdlSequenceDesc
    {
        public string Label;
        public float Fps;
        public int Flags;
        public int Activity;
        public int ActWeight;
        public int NumEvents;
        public int EventIndex;
        public int NumFrames;
        public int NumPivots;
        public int PivotIndex;
        public int MotionType;
        public int MotionBone;
        public Float3 LinearMovement;
        public int AutoMovePosIndex;
        public int AutoMoveAngleIndex;
        public Float3 BbMin;
        public Float3 BbMax;
        public int NumBlends;
        public int AnimIndex;
        public int[] BlendType;
        public float[] BlendStart;
        public float[] BlendEnd;
        public int BlendParent;
        public int SeqGroup;
        public int EntryNode;
        public int ExitNode;
        public int NodeFlags;
        public int NextSeq;
    }

    public sealed class MdlSequenceGroup
    {
        public string Label;
        public string Name;
        public int Unused1;
        public int Unused2;
    }

    public sealed class MdlEvent
    {
        public int Frame;
        public int EventId;
        public int Type;
        public string Options;
    }

    public sealed class MdlTextureInfo
    {
        public string Name;
        public int Flags;
        public int Width;
        public int Height;
        public int Index;
    }

    public sealed class MdlBodyPartInfo
    {
        public string Name;
        public int NumModels;
        public int Base;
        public int ModelIndex;
    }

    public sealed class MdlModelInfo
    {
        public string Name;
        public int Type;
        public float BoundingRadius;
        public int NumMesh;
        public int MeshIndex;
        public int NumVerts;
        public int VertInfoIndex;
        public int VertIndex;
        public int NumNorms;
        public int NormInfoIndex;
        public int NormIndex;
        public int NumGroups;
        public int GroupIndex;
    }

    public sealed class MdlMeshInfo
    {
        public int NumTris;
        public int TriIndex;
        public int SkinRef;
        public int NumNorms;
        public int NormIndex;
    }

    public struct MdlTriVertex
    {
        public short VertexIndex;
        public short NormalIndex;
        public short S;
        public short T;
    }

    public struct MdlTriangle
    {
        public MdlTriVertex V0;
        public MdlTriVertex V1;
        public MdlTriVertex V2;
    }

    public sealed class MdlParsedTexture
    {
        public string Name;
        public int Width;
        public int Height;
        public int Flags;
        public byte[] RgbPixels;
        public byte[] PaletteIndices;
    }

    public sealed class MdlParsedMesh
    {
        public MdlMeshInfo Info;
        public List<MdlTriangle> Triangles;
    }

    public sealed class MdlParsedModel
    {
        public string Name;
        public MdlModelInfo Info;
        public Float3[] Vertices;
        public Float3[] Normals;
        public byte[] VertexBoneIndices;
        public byte[] NormalBoneIndices;
        public List<MdlParsedMesh> Meshes;
    }

    public sealed class MdlParsedBodyPart
    {
        public string Name;
        public int Base;
        public List<MdlParsedModel> Models;
    }

    public struct MdlBoneFrame
    {
        public Float3 Position;
        public Float3 Rotation;
    }

    public sealed class MdlParsedSequence
    {
        public string Name;
        public MdlSequenceDesc Descriptor;
        public float Fps;
        public int NumFrames;
        public bool IsLooping;
        public MdlBoneFrame[][] BoneFrames;
        public List<MdlEvent> Events;
    }

    public sealed class MdlData
    {
        public MdlHeader Header;
        public bool IsSequenceGroupFile;
        public string ModelName;
        public MdlBone[] Bones;
        public MdlBoneController[] BoneControllers;
        public MdlHitBox[] HitBoxes;
        public MdlAttachment[] Attachments;
        public MdlParsedTexture[] Textures;
        public MdlParsedBodyPart[] BodyParts;
        public MdlParsedSequence[] Sequences;
        public short[] SkinRefTable;
        public int NumSkinRef;
        public int NumSkinFamilies;
        public List<string> ExternalFilesUsed;
    }
}
