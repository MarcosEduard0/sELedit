using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace sELedit
{
    public partial class eListCollection
    {
        private byte[] compressedHeader;
        private readonly Dictionary<object[], byte[]> originalRecords = new Dictionary<object[], byte[]>();
        public bool IsCompressed { get { return compressedHeader != null; } }

        private static byte[] ReadExact(BinaryReader reader, int count)
        {
            if (count < 0 || count > reader.BaseStream.Length - reader.BaseStream.Position)
                throw new InvalidDataException("elements.data truncado ou tamanho invalido.");
            byte[] result = reader.ReadBytes(count);
            if (result.Length != count) throw new EndOfStreamException();
            return result;
        }

        private static int FieldSize(string type)
        {
            switch (type)
            {
                case "int16": return 2;
                case "int32": case "float": return 4;
                case "int64": case "double": return 8;
                default:
                    int size;
                    if ((type.StartsWith("byte:") || type.StartsWith("string:") || type.StartsWith("wstring:")) &&
                        int.TryParse(type.Substring(type.IndexOf(':') + 1), out size) && size > 0) return size;
                    throw new InvalidDataException("Tipo de campo invalido: " + type);
            }
        }

        private eList[] LoadCompressed(string path, ref ColorProgressBar.ColorProgressBar progress)
        {
            ConfigFile = Path.Combine(Application.StartupPath, "configs", "PW_1.8.9_v604.cfg");
            if (!File.Exists(ConfigFile)) throw new FileNotFoundException("Perfil de elements.data v604 nao encontrado.", ConfigFile);
            var lists = loadConfiguration(ConfigFile);
            if (lists.Length != 445 || ConversationListIndex != 444)
                throw new InvalidDataException("Perfil v604 invalido: esperadas 444 listas e a secao de dialogos.");
            Version = 604;
            Signature = 0x3000;
            VersionData = "0x3000025C (MPPC)";
            addonIndex = new Dictionary<int, int>();
            originalRecords.Clear();
            using (var reader = new BinaryReader(File.OpenRead(path)))
            {
                if (reader.ReadUInt32() != 0x3000025c) throw new InvalidDataException("Versao incorreta.");
                reader.ReadUInt32(); // timestamp
                ReadExact(reader, reader.ReadInt32()); // opaque metadata, preserved verbatim
                reader.ReadUInt32();
                ReadExact(reader, reader.ReadInt32()); // exporter name
                reader.ReadUInt32();
                reader.ReadUInt32();
                ReadExact(reader, reader.ReadInt32()); // hardware metadata
                long start = reader.BaseStream.Position;
                reader.BaseStream.Position = 0;
                compressedHeader = ReadExact(reader, checked((int)start));
                progress.Minimum = 0;
                progress.Value = 0;
                progress.Maximum = lists.Length;
                for (int index = 0; index < ConversationListIndex; index++)
                {
                    var list = lists[index];
                    list.listOffset = new byte[0];
                    if (list.elementFields.Length != list.elementTypes.Length)
                        throw new InvalidDataException("Campos/tipos divergentes na lista " + index);
                    list.elementSize = list.elementTypes.Sum(FieldSize);
                    int count = reader.ReadInt32();
                    if (count < 0 || count > 1000000 || count > (reader.BaseStream.Length - reader.BaseStream.Position) / 6)
                        throw new InvalidDataException("Contagem invalida na lista " + index);
                    uint[] ids = new uint[count];
                    ushort[] sizes = new ushort[count];
                    var unique = new HashSet<uint>();
                    int total = 0;
                    for (int r = 0; r < count; r++)
                    {
                        ids[r] = reader.ReadUInt32();
                        sizes[r] = reader.ReadUInt16();
                        if (sizes[r] == 0 || !unique.Add(ids[r])) throw new InvalidDataException("ID duplicado ou tamanho vazio na lista " + index);
                        total = checked(total + sizes[r]);
                    }
                    if (count > 0 && reader.ReadInt32() != total)
                        throw new InvalidDataException("Tamanho comprimido divergente na lista " + index);
                    if (total > reader.BaseStream.Length - reader.BaseStream.Position) throw new InvalidDataException("Lista truncada: " + index);
                    list.elementValues = new object[count][];
                    for (int r = 0; r < count; r++)
                    {
                        byte[] encoded = ReadExact(reader, sizes[r]);
                        byte[] raw;
                        try { raw = MppcCodec.Decode(encoded, list.elementSize); }
                        catch (InvalidDataException ex) { throw new InvalidDataException("Lista " + index + ", ID " + ids[r] + ": " + ex.Message, ex); }
                        if (BitConverter.ToUInt32(raw, 0) != ids[r]) throw new InvalidDataException("ID descomprimido divergente na lista " + index);
                        var values = new object[list.elementTypes.Length];
                        using (var fields = new BinaryReader(new MemoryStream(raw)))
                            for (int f = 0; f < values.Length; f++) values[f] = readValue(fields, list.elementTypes[f]);
                        list.elementValues[r] = values;
                        originalRecords.Add(values, encoded);
                        if (index == 0) addonIndex.Add(unchecked((int)ids[r]), r);
                    }
                    progress.Value = index + 1;
                    // Let the progress repaint without re-entering editing commands.
                    progress.Refresh();
                }
                var dialogs = lists[ConversationListIndex];
                byte[] tail = ReadExact(reader, checked((int)(reader.BaseStream.Length - reader.BaseStream.Position)));
                ValidateDialogs(tail);
                dialogs.listOffset = new byte[0];
                dialogs.elementTypes = new[] { "byte:" + tail.Length };
                dialogs.elementValues = new[] { new object[] { tail } };
                progress.Value = lists.Length;
            }
            return lists;
        }

        private static void ValidateDialogs(byte[] bytes)
        {
            using (var reader = new BinaryReader(new MemoryStream(bytes)))
            {
                int count = reader.ReadInt32();
                if (count < 0 || count > bytes.Length / 136) throw new InvalidDataException("Contagem de dialogos invalida.");
                for (int i = 0; i < count; i++)
                {
                    ReadExact(reader, 132); // ID + UTF-16 title
                    int windows = reader.ReadInt32();
                    if (windows < 0 || windows > (bytes.Length - reader.BaseStream.Position) / 16)
                        throw new InvalidDataException("Contagem de janelas invalida.");
                    for (int w = 0; w < windows; w++)
                    {
                        ReadExact(reader, 8);
                        int chars = reader.ReadInt32();
                        if (chars < 0 || chars > (bytes.Length - reader.BaseStream.Position) / 2)
                            throw new InvalidDataException("Texto de dialogo invalido.");
                        ReadExact(reader, checked(chars * 2));
                        int options = reader.ReadInt32();
                        if (options < 0 || options > (bytes.Length - reader.BaseStream.Position) / 136)
                            throw new InvalidDataException("Opcoes de dialogo invalidas.");
                        ReadExact(reader, checked(options * 136));
                    }
                }
                if (reader.BaseStream.Position != bytes.Length) throw new InvalidDataException("Dados adicionais apos os dialogos.");
            }
        }

        private void SaveCompressed(string path)
        {
            string destination = Path.GetFullPath(path);
            string temporary = destination + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                using (var writer = new BinaryWriter(new FileStream(temporary, FileMode.CreateNew, FileAccess.Write)))
                {
                    writer.Write(compressedHeader);
                    for (int index = 0; index < ConversationListIndex; index++)
                    {
                        var list = Lists[index];
                        var ids = new HashSet<uint>();
                        var packed = new List<byte[]>();
                        writer.Write(list.elementValues.Length);
                        int total = 0;
                        foreach (var values in list.elementValues)
                        {
                            byte[] raw;
                            using (var stream = new MemoryStream())
                            using (var fields = new BinaryWriter(stream))
                            {
                                if (values.Length != list.elementTypes.Length) throw new InvalidDataException("Quantidade de campos incorreta.");
                                for (int f = 0; f < values.Length; f++) writeValue(fields, values[f], list.elementTypes[f]);
                                raw = stream.ToArray();
                            }
                            if (raw.Length != list.elementSize) throw new InvalidDataException("Tamanho de registro alterado na lista " + index);
                            uint id = BitConverter.ToUInt32(raw, 0);
                            if (!ids.Add(id)) throw new InvalidDataException("ID duplicado na lista " + index + ": " + id);
                            byte[] encoded;
                            if (!originalRecords.TryGetValue(values, out encoded) || !raw.SequenceEqual(MppcCodec.Decode(encoded, list.elementSize)))
                            {
                                encoded = MppcCodec.Encode(raw);
                                if (!raw.SequenceEqual(MppcCodec.Decode(encoded, list.elementSize))) throw new InvalidDataException("Falha na verificacao MPPC apos gravacao.");
                            }
                            if (encoded.Length == 0 || encoded.Length > ushort.MaxValue)
                                throw new InvalidDataException("Registro comprimido excede 65535 bytes: lista " + index + ", ID " + id);
                            writer.Write(id);
                            writer.Write((ushort)encoded.Length);
                            packed.Add(encoded);
                            total = checked(total + encoded.Length);
                        }
                        if (packed.Count > 0) writer.Write(total);
                        foreach (byte[] encoded in packed) writer.Write(encoded);
                    }
                    byte[] dialogs = (byte[])Lists[ConversationListIndex].elementValues[0][0];
                    ValidateDialogs(dialogs);
                    writer.Write(dialogs);
                }
                if (File.Exists(destination)) File.Replace(temporary, destination, null);
                else File.Move(temporary, destination);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
    }
}
