using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace HalfLifeTools.BspMapImporter.Bsp
{
    public sealed class BspBinaryReader : IDisposable
    {
        private readonly BinaryReader _reader;
        private readonly bool _leaveOpen;

        public BspBinaryReader(Stream stream, bool leaveOpen = false)
        {
            _reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen);
            _leaveOpen = leaveOpen;
        }

        public BspBinaryReader(string filePath)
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
                throw new EndOfStreamException($"Seek offset {offset} is out of bounds (length: {Length}).");
            _reader.BaseStream.Seek(offset, SeekOrigin.Begin);
        }

        public byte ReadByte() => _reader.ReadByte();
        public short ReadInt16() => _reader.ReadInt16();
        public ushort ReadUInt16() => _reader.ReadUInt16();
        public int ReadInt32() => _reader.ReadInt32();
        public uint ReadUInt32() => _reader.ReadUInt32();
        public float ReadSingle() => _reader.ReadSingle();

        public Vector3 ReadVector3()
        {
            return new Vector3(_reader.ReadSingle(), _reader.ReadSingle(), _reader.ReadSingle());
        }

        public byte[] ReadBytes(int count)
        {
            if (count <= 0) return Array.Empty<byte>();
            byte[] data = _reader.ReadBytes(count);
            if (data.Length < count)
                throw new EndOfStreamException($"Expected {count} bytes, got {data.Length}.");
            return data;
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
