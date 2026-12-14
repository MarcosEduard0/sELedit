using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Windows.Forms;
using sELedit;

internal static class ElementsRoundTrip
{
    private static string Hash(string path)
    {
        using (var sha = SHA256.Create())
        using (var file = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(file));
    }
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
        Console.WriteLine("PASS " + message);
    }
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            var random = new Random(604);
            foreach (int size in new[] { 1, 3, 63, 319, 8191, 8192, 8193, 16384, 82508 })
            {
                byte[] bytes = new byte[size];
                random.NextBytes(bytes);
                Check(bytes.SequenceEqual(MppcCodec.Decode(MppcCodec.Encode(bytes), size)), "MPPC random " + size);
                for (int i = 0; i < size; i++) bytes[i] = (byte)(i % 13);
                Check(bytes.SequenceEqual(MppcCodec.Decode(MppcCodec.Encode(bytes), size)), "MPPC references " + size);
            }
            string source = Path.GetFullPath(args[0]);
            string originalHash = Hash(source);
            var progress = new ColorProgressBar.ColorProgressBar();
            var model = new eListCollection(source, ref progress);
            Check(model.IsCompressed && model.Lists.Length == 445, "444 data lists and dialog section");
            Check(model.Lists.Take(444).Sum(list => list.elementValues.Length) == 121502, "121502 records decoded and ID-checked");
            var dialogs = new eListConversation((byte[])model.Lists[444].elementValues[0][0]);
            Check(dialogs.talk_proc_count == 3425, "3425 dialogs parsed");
            Check(((byte[])model.Lists[444].elementValues[0][0]).SequenceEqual(dialogs.GetBytes()), "dialog round trip");
            string identical = Path.Combine(Application.StartupPath, "roundtrip.data");
            model.Save(identical);
            Check(Hash(identical) == originalHash, "unedited save is byte-identical to original");
            int[] editedLists = { 0, 3, 22, 351 };
            foreach (int index in editedLists)
            {
                int field = Array.IndexOf(model.Lists[index].elementFields, "Name");
                Check(field >= 0, "name exposed in list " + index);
                model.SetValue(index, 0, field, "Teste sELedit a\u00e7\u00e3o " + index);
            }
            string edited = Path.Combine(Application.StartupPath, "edited.data");
            model.Save(edited);
            model = null;
            GC.Collect();
            GC.WaitForPendingFinalizers();
            var reloaded = new eListCollection(edited, ref progress);
            foreach (int index in editedLists)
            {
                int field = Array.IndexOf(reloaded.Lists[index].elementFields, "Name");
                Check(reloaded.GetValue(index, 0, field) == "Teste sELedit a\u00e7\u00e3o " + index, "edited name reloads in list " + index);
            }
            var addon = reloaded.Lists[0];
            addon.AddItem((object[])addon.elementValues[0].Clone());
            string protectedPath = Path.Combine(Application.StartupPath, "protected.data");
            File.WriteAllText(protectedPath, "must stay untouched");
            bool rejected = false;
            try { reloaded.Save(protectedPath); }
            catch (InvalidDataException) { rejected = true; }
            Check(rejected && File.ReadAllText(protectedPath) == "must stay untouched", "duplicate ID rejected without changing destination");
            rejected = false;
            try { reloaded.Export("missing.rules", protectedPath); }
            catch (NotSupportedException) { rejected = true; }
            Check(rejected && File.ReadAllText(protectedPath) == "must stay untouched", "legacy conversion cannot overwrite compressed data");
            Check(Hash(source) == originalHash, "source elements.data remains untouched");
            Console.WriteLine("OUTPUT " + Application.StartupPath);
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
