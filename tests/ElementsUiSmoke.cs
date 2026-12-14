using System;
using System.Diagnostics;
using System.Reflection;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using sELedit;

internal static class ElementsUiSmoke
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Control.CheckForIllegalCrossThreadCalls = true;
            using (var main = new MainWindow(args[0]))
            {
                main.Opacity = 0;
                main.ShowInTaskbar = false;
                main.Show();
                Console.WriteLine("UI shown");
                var watch = Stopwatch.StartNew();
                while ((MainWindow.eLC == null || MainWindow.eLC.Lists == null) && watch.ElapsedMilliseconds < 30000)
                {
                    Application.DoEvents();
                    Thread.Sleep(10);
                }
                Application.DoEvents();
                Console.WriteLine("UI initial file loaded");
                if (!main.Enabled || MainWindow.eLC == null || MainWindow.eLC.Lists.Length != 445)
                    throw new Exception("Actual editor did not load the current elements file.");
                if (args.Length > 1 && args[1] == "configured")
                {
                    if (main.asm.LoadWarnings.Count > 0) throw new Exception(string.Join("\n", main.asm.LoadWarnings));
                    if (MainWindow.database.sourceBitmap == null || MainWindow.database.sourceBitmap.Width != 4096 ||
                        MainWindow.database.imageposition.Count < 10000 || MainWindow.database.item_color.Count < 1000 ||
                        MainWindow.database.item_ext_desc.Count < 1000 || MainWindow.skillstr.Length < 100 || MainWindow.buff_str.Length < 100)
                        throw new Exception("Configured PCK assets are incomplete.");
                    Console.WriteLine("PASS configured PCKs: 4096px atlas, icons, colors, descriptions, skills and buffs");
                }
                var list = (ComboBox)main.Controls.Find("comboBox_lists", true)[0];
                var grid = (DataGridView)main.Controls.Find("dataGridView_elems", true)[0];
                if (list.Items.Count != 445 || grid.Rows.Count != 3718) throw new Exception("Initial list is incomplete.");
                foreach (int index in new[] { 3, 22, 444, 0 })
                {
                    list.SelectedIndex = index;
                    Console.WriteLine("UI selected list " + index);
                    Application.DoEvents();
                    int expected = index == 444 ? 3425 : MainWindow.eLC.Lists[index].elementValues.Length;
                    if (grid.Rows.Count != expected) throw new Exception("List UI mismatch: " + index);
                    if (args.Length > 1 && args[1] == "configured" && index == 3)
                    {
                        int iconField = Array.IndexOf(MainWindow.eLC.Lists[index].elementFields, "file_icon");
                        string iconName = MainWindow.eLC.GetValue(index, 0, iconField);
                        var cache = MainWindow.database;
                        if (!cache.ContainsKey(iconName)) throw new Exception("Weapon icon is absent from the atlas: " + iconName);
                        Bitmap expectedIcon = cache.images(iconName);
                        if (!ReferenceEquals(expectedIcon, cache.images("SURFACES/ICONSET/" + CacheSave.NormalizeIconName(iconName).ToUpperInvariant())))
                            throw new Exception("Icon lookup must normalize paths and case.");
                        grid.FirstDisplayedScrollingRowIndex = 0;
                        grid.Refresh();
                        Application.DoEvents();
                        if (!grid.Columns[1].Visible || !ReferenceEquals(grid.Rows[0].Cells[1].Value, expectedIcon))
                            throw new Exception("The item list is not displaying the icon from surfaces.pck.");
                        var preview = (PictureBox)main.Controls.Find("pictureBox_icon", true)[0];
                        if (!ReferenceEquals(preview.BackgroundImage, expectedIcon))
                            throw new Exception("The selected item preview is not displaying the atlas icon.");
                        Point point = cache.imageposition[CacheSave.NormalizeIconName(iconName)];
                        for (int y = 0; y < 32; y++)
                            for (int x = 0; x < 32; x++)
                                if (expectedIcon.GetPixel(x, y).A == 255 && expectedIcon.GetPixel(x, y).ToArgb() != cache.sourceBitmap.GetPixel(point.X + x, point.Y + y).ToArgb())
                                    throw new Exception("The icon does not match its 32px atlas cell.");
                        Console.WriteLine("PASS weapon ID " + MainWindow.eLC.GetValue(index, 0, 0) + ": list and preview display atlas icon " + iconName);
                    }
                }
                var fields = (DataGridView)main.Controls.Find("dataGridView_item", true)[0];
                int nameField = Array.IndexOf(MainWindow.eLC.Lists[0].elementFields, "Name");
                fields.Rows[nameField].Cells[2].Value = "UI a\u00e7\u00e3o [teste] - manter";
                if (MainWindow.eLC.GetValue(0, 0, nameField) != "UI a\u00e7\u00e3o [teste] - manter")
                    throw new Exception("Editing a grid field did not update the model exactly.");
                list.SelectedIndex = 22;
                Application.DoEvents();
                int unknown = Array.IndexOf(MainWindow.eLC.Lists[22].elementFields, "unmapped_data");
                if (unknown < 0 || !fields.Rows[unknown].Cells[2].ReadOnly)
                    throw new Exception("Unmapped bytes must be preserved as read-only in the UI.");
                main.Close();
                Application.DoEvents();
            }
            Console.WriteLine("PASS actual editor: current file, 445 lists, addon/weapon/flysword/dialog navigation");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
