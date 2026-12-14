using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using zlib;

namespace sELedit
{
    public class PCKs : IDisposable
    {
        private bool disposed;
        public PCKStream PckFile;
        public List<PCKFileEntry> Files;
        private int _CompressionLevel = 9;

        public int CompressionLevel
        {
            get => this._CompressionLevel;
            set
            {
                if (this._CompressionLevel == value)
                    return;
                this._CompressionLevel = value;
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            this.PckFile?.Dispose();
            disposed = true;
            GC.SuppressFinalize((object)this);
        }

        ~PCKs() => this.CleanUp(true);

        private void CleanUp(bool clean)
        {
            if (!this.disposed && clean)
                this.PckFile?.Dispose();
            this.disposed = true;
        }

        public int GetFilesCount(PCKStream stream)
        {
            stream.Seek(-8L, SeekOrigin.End);
            return stream.ReadInt32();
        }

        public PCKFileEntry[] ReadFileTable(PCKStream stream)
        {
            stream.Seek(-4L, SeekOrigin.End);
            uint version = stream.ReadUInt32();
            bool wide = version == 0x00020003;
            if (!wide && version != 0x00020002)
                throw new InvalidDataException("Versao de PCK nao suportada: 0x" + version.ToString("X8"));
            int footerSize = wide ? 288 : 280;
            long tableEnd = stream.GetLenght() - footerSize;
            stream.Seek(-8L, SeekOrigin.End);
            int length = stream.ReadInt32();
            stream.Seek(-footerSize + 8L, SeekOrigin.End);
            long offset = wide ? checked((long)(stream.ReadUInt64() ^ unchecked((ulong)(long)stream.key.KEY_1))) :
                (long)(stream.ReadUInt32() ^ unchecked((uint)stream.key.KEY_1));
            if (offset < 0 || offset > tableEnd || length < 0 || length > (tableEnd - offset) / 8)
                throw new InvalidDataException("Tabela de arquivos PCK invalida.");
            PCKFileEntry[] pckFileEntryArray = new PCKFileEntry[length];
            stream.Seek(offset, SeekOrigin.Begin);
            for (int index = 0; index < pckFileEntryArray.Length; ++index)
            {
                int count = stream.ReadInt32() ^ stream.key.KEY_1;
                int duplicate = stream.ReadInt32() ^ stream.key.KEY_2;
                int entrySize = wide ? 288 : 276;
                if (count != duplicate || count <= 0 || count > entrySize || count > tableEnd - stream.Position)
                    throw new InvalidDataException("Entrada PCK invalida: " + index);
                try { pckFileEntryArray[index] = new PCKFileEntry(stream.ReadBytes(count), wide); }
                catch (Exception ex) { throw new InvalidDataException("Entrada " + index + " do PCK (" + count + " bytes): " + ex.Message, ex); }
            }
            return pckFileEntryArray;
        }

        public PCKs(string path)
        {
            this.PckFile = new PCKStream(path);
            try { this.Files = this.ReadFileTable(this.PckFile).ToList(); }
            catch { this.PckFile.Dispose(); throw; }
        }

        public byte[] ReadFile(PCKStream stream, PCKFileEntry file)
        {
            if (file == null)
                throw new FileNotFoundException("Arquivo nao encontrado dentro do PCK.");
            if (file.Size < 0 || file.CompressedSize < 0 || file.Offset > (ulong)stream.GetLenght() ||
                file.CompressedSize > stream.GetLenght() - (long)file.Offset)
                throw new InvalidDataException("Limites invalidos no PCK: " + file.Path);
            stream.Seek((long)file.Offset, SeekOrigin.Begin);
            byte[] bytes = stream.ReadBytes(file.CompressedSize);
            return file.CompressedSize >= file.Size ? bytes : PCKZlib.Decompress(bytes, file.Size);
        }
    }

    public class PCKStream : IDisposable
    {
        protected BufferedStream pck;
        protected BufferedStream pkx;
        private string path = "";
        public long Position;
        public PCKKey key = new PCKKey();
        private const uint PCK_MAX_SIZE = 2147483392;
        private const int BUFFER_SIZE = 33554432;

        public PCKStream(string path, PCKKey key = null)
        {
            this.path = path;
            if (key != null)
                this.key = key;
            this.pck = new BufferedStream(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read), 65536);
            if (!File.Exists(path.Replace(".pck", ".pkx")) || !(Path.GetExtension(path) != ".cup"))
                return;
            this.pkx = new BufferedStream(new FileStream(path.Replace(".pck", ".pkx"), FileMode.Open, FileAccess.Read, FileShare.Read), 65536);
        }

        public void Seek(long offset, SeekOrigin origin)
        {
            switch (origin)
            {
                case SeekOrigin.Begin:
                    this.Position = offset;
                    break;
                case SeekOrigin.Current:
                    this.Position += offset;
                    break;
                case SeekOrigin.End:
                    this.Position = this.GetLenght() + offset;
                    break;
            }
            if (this.Position < 0 || this.Position > GetLenght()) throw new InvalidDataException("Posicao fora dos limites do PCK.");
            if (this.Position <= this.pck.Length)
                this.pck.Seek(this.Position, SeekOrigin.Begin);
            else if (this.pkx != null)
                this.pkx.Seek(this.Position - this.pck.Length, SeekOrigin.Begin);
            else throw new EndOfStreamException("Parte PKX ausente.");
        }

        public long GetLenght() => this.pkx == null ? this.pck.Length : this.pck.Length + this.pkx.Length;

        public byte[] ReadBytes(int count)
        {
            if (count < 0 || count > GetLenght() - Position) throw new EndOfStreamException("Leitura fora dos limites do PCK.");
            byte[] buffer = new byte[count];
            int done = 0;
            while (done < count)
            {
                bool first = Position < pck.Length;
                var input = first ? pck : pkx;
                if (input == null) throw new EndOfStreamException("Parte PKX ausente.");
                input.Seek(first ? Position : Position - pck.Length, SeekOrigin.Begin);
                int wanted = first ? (int)Math.Min(count - done, pck.Length - Position) : count - done;
                int read = input.Read(buffer, done, wanted);
                if (read == 0) throw new EndOfStreamException("PCK truncado.");
                done += read;
                Position += read;
            }
            return buffer;
        }

        public void WriteBytes(byte[] array)
        {
            if (this.Position + (long)array.Length < 2147483392L)
                this.pck.Write(array, 0, array.Length);
            else if (this.Position + (long)array.Length > 2147483392L)
            {
                if (this.pkx == null)
                    this.pkx = new BufferedStream((Stream)new FileStream(this.path.Replace(".pck", ".pkx"), FileMode.Create, FileAccess.ReadWrite), 33554432);
                if (this.Position > 2147483392L)
                {
                    this.pkx.Write(array, 0, array.Length);
                }
                else
                {
                    if (this.pkx == null)
                        this.pkx = new BufferedStream((Stream)new FileStream(this.path.Replace(".pck", ".pkx"), FileMode.Create, FileAccess.ReadWrite), 33554432);
                    this.pck.Write(array, 0, (int)(2147483392L - this.Position));
                    this.pkx.Write(array, (int)(2147483392L - this.Position), array.Length - (int)(2147483392L - this.Position));
                }
            }
            this.Position += (long)array.Length;
        }

        public uint ReadUInt32() => BitConverter.ToUInt32(this.ReadBytes(4), 0);
        public ulong ReadUInt64() => BitConverter.ToUInt64(this.ReadBytes(8), 0);

        public int ReadInt32() => BitConverter.ToInt32(this.ReadBytes(4), 0);

        public void WriteUInt32(uint value) => this.WriteBytes(BitConverter.GetBytes(value));

        public void WriteInt32(int value) => this.WriteBytes(BitConverter.GetBytes(value));

        public void WriteInt16(short value) => this.WriteBytes(BitConverter.GetBytes(value));

        public void Dispose()
        {
            this.pck?.Close();
            this.pkx?.Close();
        }
    }

    public class PCKKey
    {
        public int KEY_1 = -1466731422;
        public int KEY_2 = -240896429;
        public int ASIG_1 = -33685778;
        public int ASIG_2 = -267534609;
        public int FSIG_1 = 1305093103;
        public int FSIG_2 = 1453361591;

        public PCKKey()
        {
        }

        public PCKKey(int key1, int key2)
        {
            this.KEY_1 = key1;
            this.KEY_2 = key2;
        }

        public PCKKey(int key1, int key2, int asig1, int asig2, int fsig1, int fsig2)
        {
            this.KEY_1 = key1;
            this.KEY_2 = key2;
            this.ASIG_1 = asig1;
            this.ASIG_2 = asig2;
            this.FSIG_1 = fsig1;
            this.FSIG_2 = fsig2;
        }
    }

    public class PCKFileEntry
    {
        public string Path { get; set; }

        public ulong Offset { get; set; }

        public int Size { get; set; }

        public int CompressedSize { get; set; }

        public PCKFileEntry()
        {
        }

        public PCKFileEntry(byte[] bytes) => this.Read(bytes);
        public PCKFileEntry(byte[] bytes, bool wide) => this.Read(bytes, wide);

        public void Read(byte[] bytes, bool wide = false)
        {
            bool zlibHeader = bytes.Length >= 2 && (bytes[0] & 15) == 8 && ((bytes[0] << 8) + bytes[1]) % 31 == 0;
            if (zlibHeader || (bytes.Length != 276 && bytes.Length != 284 && bytes.Length != 288))
                bytes = PCKZlib.DecompressBounded(bytes, wide ? 288 : 276);
            if (wide ? bytes.Length != 284 && bytes.Length != 288 : bytes.Length != 276)
                throw new InvalidDataException("Tamanho de entrada PCK incorreto.");
            BinaryReader binaryReader = new BinaryReader((Stream)new MemoryStream(bytes));
            this.Path = Encoding.GetEncoding(936).GetString(binaryReader.ReadBytes(260)).Split(new string[1]
            {
        "\0"
            }, StringSplitOptions.RemoveEmptyEntries)[0].Replace("/", "\\").ToLower();
            if (wide) binaryReader.ReadUInt32(); // alignment before the 64-bit offset
            this.Offset = wide ? binaryReader.ReadUInt64() : binaryReader.ReadUInt32();
            this.Size = binaryReader.ReadInt32();
            this.CompressedSize = binaryReader.ReadInt32();
            binaryReader.Close();
        }

        public byte[] Write(int CompressionLevel)
        {
            byte[] numArray1 = new byte[276];
            BinaryWriter binaryWriter = new BinaryWriter((Stream)new MemoryStream(numArray1));
            binaryWriter.Write(Encoding.GetEncoding("GB2312").GetBytes(this.Path.Replace("/", "\\")));
            binaryWriter.BaseStream.Seek(260L, SeekOrigin.Begin);
            binaryWriter.Write(checked((uint)this.Offset));
            binaryWriter.Write(this.Size);
            binaryWriter.Write(this.CompressedSize);
            binaryWriter.Write(0);
            binaryWriter.BaseStream.Seek(0L, SeekOrigin.Begin);
            binaryWriter.Close();
            byte[] numArray2 = PCKZlib.Compress(numArray1, CompressionLevel);
            return numArray2.Length >= 276 ? numArray1 : numArray2;
        }
    }

    public static class PCKZlib
    {
        public static byte[] Decompress(byte[] bytes, int size)
        {
            byte[] result = DecompressBounded(bytes, size);
            if (result.Length != size) throw new InvalidDataException("Conteudo zlib truncado.");
            return result;
        }

        public static byte[] DecompressBounded(byte[] bytes, int size)
        {
            if (size < 0) throw new InvalidDataException("Tamanho zlib invalido.");
            byte[] buffer = new byte[size];
            using (var input = new ZInputStream(new MemoryStream(bytes)))
            {
                int done = 0;
                while (done < size)
                {
                    // zlib.net derives from BinaryReader: lowercase read inflates;
                    // inherited Read(byte[],...) reads the compressed stream directly.
                    int read = input.read(buffer, done, size - done);
                    if (read <= 0) break;
                    done += read;
                }
                if (input.read(new byte[1], 0, 1) > 0) throw new InvalidDataException("Tamanho zlib maior que o declarado.");
                if (done < size) Array.Resize(ref buffer, done);
            }
            return buffer;
        }

        public static byte[] Compress(byte[] bytes, int CompressionLevel)
        {
            MemoryStream memoryStream = new MemoryStream();
            ZOutputStream zoutputStream = new ZOutputStream((Stream)memoryStream, CompressionLevel);
            PCKZlib.CopyStream((Stream)new MemoryStream(bytes), (Stream)zoutputStream, bytes.Length);
            zoutputStream.finish();
            return memoryStream.ToArray().Length >= bytes.Length ? bytes : memoryStream.ToArray();
        }

        public static void CopyStream(Stream input, Stream output, int Size)
        {
            byte[] buffer = new byte[Size];
            int count;
            while ((count = input.Read(buffer, 0, Size)) > 0)
                output.Write(buffer, 0, count);
            output.Flush();
        }
    }
}
