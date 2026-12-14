using System;
using System.Collections.Generic;
using System.IO;

namespace sELedit
{
    // MPPC grammar used by cgame/common/mppc.h. Each record has its own history.
    internal static class MppcCodec
    {
        private sealed class Bits
        {
            private readonly byte[] data;
            private int position;
            public Bits(byte[] data) { this.data = data; }
            public int Remaining { get { return data.Length * 8 - position; } }
            public int Read(int count)
            {
                if (count > Remaining) throw new InvalidDataException("Token MPPC truncado.");
                int value = 0;
                while (count-- > 0)
                {
                    value = (value << 1) | ((data[position / 8] >> (7 - position % 8)) & 1);
                    position++;
                }
                return value;
            }
        }

        private sealed class BitWriter
        {
            private readonly List<byte> data = new List<byte>();
            private int value, count;
            public void Write(int bits, int length)
            {
                for (int i = length - 1; i >= 0; i--)
                {
                    value = (value << 1) | ((bits >> i) & 1);
                    if (++count == 8) { data.Add((byte)value); count = value = 0; }
                }
            }
            public byte[] Finish()
            {
                if (count > 0) data.Add((byte)(value << (8 - count)));
                return data.ToArray();
            }
        }

        private static byte[] DecodeBlock(byte[] data, int limit)
        {
            if (data.Length > 9217) throw new InvalidDataException("Bloco MPPC excede o limite.");
            var bits = new Bits(data);
            var output = new List<byte>();
            while (bits.Remaining >= 8)
            {
                if (bits.Read(1) == 0) output.Add((byte)bits.Read(7));
                else if (bits.Read(1) == 0) output.Add((byte)(128 | bits.Read(7)));
                else
                {
                    int offset;
                    if (bits.Read(1) == 0) offset = 320 + bits.Read(13);
                    else if (bits.Read(1) == 0) offset = 64 + bits.Read(8);
                    else offset = bits.Read(6);
                    int ones = 0;
                    while (bits.Read(1) != 0)
                        if (++ones > 11) throw new InvalidDataException("Comprimento MPPC invalido.");
                    int length = ones == 0 ? 3 : (1 << (ones + 1)) | bits.Read(ones + 1);
                    if (offset <= 0 || offset > output.Count || length > limit - output.Count)
                        throw new InvalidDataException("Referencia MPPC invalida.");
                    for (int i = 0; i < length; i++) output.Add(output[output.Count - offset]);
                }
                if (output.Count > limit) throw new InvalidDataException("Saida MPPC excede o limite.");
            }
            if (bits.Remaining > 0 && bits.Read(bits.Remaining) != 0)
                throw new InvalidDataException("Padding MPPC invalido.");
            return output.ToArray();
        }

        public static byte[] Decode(byte[] data, int expected)
        {
            byte[] output;
            if (expected <= 8192) output = DecodeBlock(data, expected);
            else
            {
                using (var input = new BinaryReader(new MemoryStream(data)))
                using (var stream = new MemoryStream())
                {
                    while (input.BaseStream.Position < data.Length)
                    {
                        if (data.Length - input.BaseStream.Position < 2) throw new InvalidDataException("Cabecalho MPPC2 truncado.");
                        int header = input.ReadUInt16(), count = header & 0x7fff;
                        if (count == 0 || count > 8192 || count > data.Length - input.BaseStream.Position)
                            throw new InvalidDataException("Bloco MPPC2 invalido.");
                        byte[] block = input.ReadBytes(count);
                        if ((header & 0x8000) != 0) block = DecodeBlock(block, 8192);
                        if (block.Length > expected - stream.Length) throw new InvalidDataException("Saida MPPC2 excede o limite.");
                        stream.Write(block, 0, block.Length);
                    }
                    output = stream.ToArray();
                }
            }
            if (output.Length != expected)
                throw new InvalidDataException("Tamanho descomprimido " + output.Length + "; esperado " + expected + ".");
            return output;
        }

        private static byte[] EncodeBlock(byte[] data)
        {
            var bits = new BitWriter();
            var history = new Dictionary<int, int>();
            int position = 0;
            while (position < data.Length)
            {
                int length = 0, offset = 0, previous;
                int key = position + 2 < data.Length ? (data[position] << 16) | (data[position + 1] << 8) | data[position + 2] : -1;
                if (key >= 0 && history.TryGetValue(key, out previous))
                {
                    offset = position - previous;
                    if (offset <= 8191)
                        while (position + length < data.Length && data[position + length] == data[position + length - offset]) length++;
                }
                if (length >= 3)
                {
                    if (offset < 64) { bits.Write(15, 4); bits.Write(offset, 6); }
                    else if (offset < 320) { bits.Write(14, 4); bits.Write(offset - 64, 8); }
                    else { bits.Write(6, 3); bits.Write(offset - 320, 13); }
                    if (length == 3) bits.Write(0, 1);
                    else
                    {
                        int power = 0;
                        while ((1 << (power + 1)) <= length) power++;
                        for (int i = 0; i < power - 1; i++) bits.Write(1, 1);
                        bits.Write(0, 1);
                        bits.Write(length - (1 << power), power);
                    }
                }
                else
                {
                    length = 1;
                    if (data[position] < 128) bits.Write(data[position], 8);
                    else { bits.Write(2, 2); bits.Write(data[position] & 127, 7); }
                }
                for (int i = 0; i < length; i++)
                {
                    int p = position + i;
                    if (p + 2 < data.Length) history[(data[p] << 16) | (data[p + 1] << 8) | data[p + 2]] = p;
                }
                position += length;
            }
            return bits.Finish();
        }

        public static byte[] Encode(byte[] data)
        {
            if (data.Length <= 8192) return EncodeBlock(data);
            using (var output = new MemoryStream())
            using (var writer = new BinaryWriter(output))
            {
                for (int start = 0; start < data.Length; start += 8192)
                {
                    byte[] raw = new byte[Math.Min(8192, data.Length - start)];
                    Buffer.BlockCopy(data, start, raw, 0, raw.Length);
                    byte[] packed = EncodeBlock(raw);
                    bool usePacked = packed.Length < raw.Length;
                    byte[] block = usePacked ? packed : raw;
                    writer.Write((ushort)(block.Length | (usePacked ? 0x8000 : 0)));
                    writer.Write(block);
                }
                return output.ToArray();
            }
        }
    }
}
