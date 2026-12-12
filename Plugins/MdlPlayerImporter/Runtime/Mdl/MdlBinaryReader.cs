using System;
using System.IO;
using System.Text;

namespace HalfLifeTools.MdlPlayerImporter.Mdl
{
    /// <summary>
    /// Safe BinaryReader wrapper for reading GoldSrc binary MDL structures without unsafe code.
    /// </summary>
    public sealed class MdlBinaryReader : IDisposable
    {
        private readonly BinaryReader _reader;
        private readonly bool _leaveOpen;

        public MdlBinaryReader(Stream stream, bool leaveOpen = false)
        {
            _reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen);
            _leaveOpen = leaveOpen;
        }

        public MdlBinaryReader(string filePath)
            : this(new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read), false)
        {
        }

        public long Position
        {
            get => _reader.BaseStream.Position;
            set => _reader.BaseStream.Position = value;
        }

        public long Length => _reader.BaseStream.Length;

        public void Seek(long offset)
        {
            if (offset < 0 || offset > Length)
                throw new EndOfStreamException($"Seek offset {offset} is out of bounds (file length: {Length}).");
            _reader.BaseStream.Seek(offset, SeekOrigin.Begin);
        }

        public byte ReadByte() => _reader.ReadByte();
        public short ReadInt16() => _reader.ReadInt16();
        public ushort ReadUInt16() => _reader.ReadUInt16();
        public int ReadInt32() => _reader.ReadInt32();
        public uint ReadUInt32() => _reader.ReadUInt32();
        public float ReadSingle() => _reader.ReadSingle();

        public byte[] ReadBytes(int count)
        {
            if (count <= 0) return Array.Empty<byte>();
            byte[] data = _reader.ReadBytes(count);
            if (data.Length < count)
                throw new EndOfStreamException($"Expected {count} bytes, got {data.Length}.");
            return data;
        }

        public short[] ReadInt16Array(int count)
        {
            if (count <= 0) return Array.Empty<short>();
            var values = new short[count];
            for (int i = 0; i < count; i++)
                values[i] = _reader.ReadInt16();
            return values;
        }

        public ushort[] ReadUInt16Array(int count)
        {
            if (count <= 0) return Array.Empty<ushort>();
            var values = new ushort[count];
            for (int i = 0; i < count; i++)
                values[i] = _reader.ReadUInt16();
            return values;
        }

        public int[] ReadInt32Array(int count)
        {
            if (count <= 0) return Array.Empty<int>();
            var values = new int[count];
            for (int i = 0; i < count; i++)
                values[i] = _reader.ReadInt32();
            return values;
        }

        public float[] ReadSingleArray(int count)
        {
            if (count <= 0) return Array.Empty<float>();
            var values = new float[count];
            for (int i = 0; i < count; i++)
                values[i] = _reader.ReadSingle();
            return values;
        }

        public Float3 ReadFloat3()
        {
            return new Float3(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
        }

        public Float3[] ReadFloat3Array(int count)
        {
            if (count <= 0) return Array.Empty<Float3>();
            var values = new Float3[count];
            for (int i = 0; i < count; i++)
                values[i] = ReadFloat3();
            return values;
        }

        public string ReadFixedString(int byteCount)
        {
            byte[] bytes = ReadBytes(byteCount);
            int nullIdx = Array.IndexOf(bytes, (byte)0);
            int len = nullIdx >= 0 ? nullIdx : byteCount;
            return Encoding.ASCII.GetString(bytes, 0, len);
        }

        public void Dispose()
        {
            if (!_leaveOpen)
                _reader.Dispose();
        }
    }
}
