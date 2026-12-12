// Copyright (c) 2026 The Classic Geek. Created using Claude.
// SPDX-License-Identifier: MIT  (see LICENSE.txt)
//
// Simple Retro Hardware and Games Collection Tracking - a small portable program.
// Written for the C# compiler that ships with the .NET Framework (C# 5).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Serialization;

namespace RetroTracker
{
    public class Item
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string Title = "";
        [XmlElement("System")]
        public string GameSystem = "";
        public string Version = "";
        public string Publisher = "";
        public string Developer = "";
        public string Category = "";
        public string ReleaseDate = "";    // free text, so a year alone is fine
        public string Condition = "";
        public int Quantity = 1;
        public string StorageLocation = "";
        public string PurchaseDate = "";   // yyyy-MM-dd, or empty
        public string PurchaseValue = "";
        public string PurchaseLocation = "";
        public string SaleDate = "";       // yyyy-MM-dd, or empty
        public string SaleValue = "";
        public string SaleLocation = "";
        public string Notes = "";
        public List<string> Images = new List<string>();
        public List<PictureTag> ImageTags = new List<PictureTag>();   // optional names for pictures

        public string TagOf(string file)
        {
            PictureTag found = ImageTags.Find(delegate(PictureTag t) { return t.File == file; });
            return found == null ? "" : found.Tag;
        }

        // An empty tag removes it.
        public void SetTag(string file, string tag)
        {
            ImageTags.RemoveAll(delegate(PictureTag t) { return t.File == file; });
            if (tag.Length == 0) return;
            PictureTag added = new PictureTag();
            added.File = file;
            added.Tag = tag;
            ImageTags.Add(added);
        }
    }

    public class PictureTag
    {
        [XmlAttribute]
        public string File = "";
        [XmlAttribute]
        public string Tag = "";
    }

    public class Collection
    {
        public List<Item> Items = new List<Item>();
        public List<OptionList> Options = new List<OptionList>();
        public List<string> QuickNotes = new List<string>();   // your saved phrases for Notes
        public int OptionsVersion = 0;

        // Adds new built-in choices to an existing collection, one time only,
        // so a choice you later remove with Manage Options stays removed.
        public void UpgradeOptions()
        {
            if (OptionsVersion >= 1) return;
            List<string> values = GetOptions("Condition").Values;
            values.RemoveAll(delegate(string v) { return string.Equals(v, "Very Good", StringComparison.CurrentCultureIgnoreCase); });
            int after = values.IndexOf("Excellent");
            int before = values.IndexOf("Good");
            int position = after >= 0 ? after + 1 : (before >= 0 ? before : values.Count);
            values.Insert(position, "Very Good");
            OptionsVersion = 1;
        }

        // The remembered drop-down choices for one field.
        public OptionList GetOptions(string field)
        {
            OptionList list = Options.Find(delegate(OptionList o) { return o.Field == field; });
            if (list == null)
            {
                list = new OptionList();
                list.Field = field;
                Options.Add(list);
                string[] defaults = new string[0];
                if (field == "System") defaults = new string[] { "Atari 2600", "Atari 5200", "Atari 7800",
                    "Atari+", "Atari Lynx", "Atari Jaguar", "Atari 8-Bit", "Atari ST", "TI-99/4A",
                    "Commodore VIC 20", "Commodore 64", "Commodore Amiga", "Tandy TRS-80 Color Computer",
                    "Nintendo", "Super Nintendo", "Sega Master System", "Sega Genesis", "TurboGrafx-16",
                    "Neo Geo" };
                else if (field == "Category") defaults = new string[] { "Computer", "Console",
                    "Game Cartridge", "Game Disk", "Game CD" };
                else if (field == "Condition") defaults = new string[] { "New", "Used", "Excellent", "Very Good",
                    "Good", "Fair", "Poor" };
                foreach (string d in defaults) list.Add(d);
            }
            return list;
        }
    }

    public class OptionList
    {
        [XmlAttribute]
        public string Field = "";
        [XmlElement("Value")]
        public List<string> Values = new List<string>();

        public void Add(string value)
        {
            if (value.Length == 0) return;
            if (!Values.Exists(delegate(string v) { return string.Equals(v, value, StringComparison.CurrentCultureIgnoreCase); }))
                Values.Add(value);
        }
    }

    // All reading and writing of files happens here.
    public static class Store
    {
        public static readonly string DataDir = Path.Combine(Application.StartupPath, "data");
        public static readonly string ImageDir = Path.Combine(DataDir, "images");
        public static readonly string DataFile = Path.Combine(DataDir, "collection.xml");
        public static readonly string BackupFile = Path.Combine(DataDir, "collection.backup.xml");

        public static Collection Load()
        {
            Directory.CreateDirectory(ImageDir);
            if (!File.Exists(DataFile))
            {
                if (File.Exists(BackupFile))
                    throw new IOException("collection.xml is missing, but a backup exists.");
                return new Collection();
            }
            Collection data;
            using (FileStream fs = File.OpenRead(DataFile))
                data = (Collection)new XmlSerializer(typeof(Collection)).Deserialize(fs);
            foreach (Item p in data.Items)
            {
                // XML reads line breaks as "\n"; Windows text boxes need "\r\n".
                p.Notes = (p.Notes ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");
            }
            return data;
        }

        public static void Save(Collection data)
        {
            Directory.CreateDirectory(ImageDir);
            string temp = DataFile + ".tmp";
            XmlWriterSettings settings = new XmlWriterSettings();
            settings.Indent = true;
            settings.Encoding = new UTF8Encoding(false);
            using (XmlWriter w = XmlWriter.Create(temp, settings))
                new XmlSerializer(typeof(Collection)).Serialize(w, data);
            // Swap in the new file only after it was written completely.
            if (File.Exists(DataFile)) File.Replace(temp, DataFile, BackupFile);
            else File.Move(temp, DataFile);
        }

        // Removes characters that are not allowed in an XML file (can arrive by pasting).
        public static string Clean(string s)
        {
            StringBuilder b = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (XmlConvert.IsXmlChar(c)) b.Append(c);
                else if (i + 1 < s.Length && char.IsSurrogatePair(c, s[i + 1]))
                {
                    b.Append(c).Append(s[i + 1]);
                    i++;
                }
            }
            return b.ToString();
        }

        public static string ImagePath(string fileName)
        {
            return Path.Combine(ImageDir, Path.GetFileName(fileName));
        }

        // ---------- Remembered folders ----------

        // Kept beside the program, not in "data", so restoring a backup leaves it alone.
        // Each line is: name=folder
        private static readonly string FoldersFile = Path.Combine(Application.StartupPath, "folders.txt");

        private static Dictionary<string, string> ReadFolders()
        {
            Dictionary<string, string> folders = new Dictionary<string, string>();
            try
            {
                if (File.Exists(FoldersFile))
                    foreach (string line in File.ReadAllLines(FoldersFile))
                    {
                        int split = line.IndexOf('=');
                        if (split > 0) folders[line.Substring(0, split)] = line.Substring(split + 1);
                    }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return folders;
        }

        // Points a file window at the folder used last time, if it is still there.
        public static void UseLastFolder(FileDialog dialog, string name)
        {
            string folder;
            if (ReadFolders().TryGetValue(name, out folder) && Directory.Exists(folder))
                dialog.InitialDirectory = folder;
            dialog.RestoreDirectory = true;
        }

        public static void RememberFolder(string name, string chosenFile)
        {
            // Forgetting a folder is harmless, so failures here are ignored.
            try
            {
                Dictionary<string, string> folders = ReadFolders();
                folders[name] = Path.GetDirectoryName(chosenFile);
                List<string> lines = new List<string>();
                foreach (KeyValuePair<string, string> pair in folders)
                    lines.Add(pair.Key + "=" + pair.Value);
                File.WriteAllLines(FoldersFile, lines.ToArray());
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // ---------- Backup and restore ----------

        // The first line of this entry shows which program made a backup.
        private const string InfoEntry = "backup-info.txt";
        private const string BackupId = "Program=RetroTracker";

        // Writes everything into one zip file. Returns the number of pictures that were missing.
        // "progress" receives 0 to 99 as pictures are added; "cancelled" is checked between files.
        public static int CreateBackup(Collection data, string destination,
            Action<int> progress, Func<bool> cancelled)
        {
            string temp = destination + ".tmp";
            int missing = 0;
            bool complete = false;
            try
            {
                if (File.Exists(temp)) File.Delete(temp);
                using (ZipArchive zip = ZipFile.Open(temp, ZipArchiveMode.Create))
                {
                    using (StreamWriter w = new StreamWriter(zip.CreateEntry(InfoEntry).Open()))
                    {
                        w.WriteLine(BackupId);
                        w.WriteLine("Created=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
                    }
                    using (Stream stream = zip.CreateEntry("collection.xml").Open())
                    {
                        XmlWriterSettings settings = new XmlWriterSettings();
                        settings.Indent = true;
                        settings.Encoding = new UTF8Encoding(false);
                        using (XmlWriter w = XmlWriter.Create(stream, settings))
                            new XmlSerializer(typeof(Collection)).Serialize(w, data);
                    }
                    // Progress is measured by size, so large pictures count for more.
                    long total = 0, done = 0;
                    foreach (Item p in data.Items)
                        foreach (string image in p.Images)
                        {
                            FileInfo file = new FileInfo(ImagePath(image));
                            if (file.Exists) total += file.Length;
                        }
                    foreach (Item p in data.Items)
                        foreach (string image in p.Images)
                        {
                            if (cancelled()) throw new OperationCanceledException();
                            FileInfo file = new FileInfo(ImagePath(image));
                            if (file.Exists)
                            {
                                long length = file.Length;
                                zip.CreateEntryFromFile(file.FullName, "images/" + Path.GetFileName(image));
                                done += length;
                                if (total > 0) progress((int)Math.Min(99.0, done * 100.0 / total));
                            }
                            else missing++;
                        }
                    string widths = Path.Combine(DataDir, "columns.txt");
                    if (File.Exists(widths)) zip.CreateEntryFromFile(widths, "columns.txt");
                    string words = Path.Combine(DataDir, "dictionary.txt");
                    if (File.Exists(words)) zip.CreateEntryFromFile(words, "dictionary.txt");
                }
                // Last chance to cancel, before any older backup of this name is replaced.
                if (cancelled()) throw new OperationCanceledException();
                complete = true;
                // An older file of the same name is replaced only after the new one is complete.
                if (File.Exists(destination)) File.Delete(destination);
                File.Move(temp, destination);
            }
            finally
            {
                // Remove an unfinished file. A finished one is kept if renaming it failed.
                if (!complete && File.Exists(temp)) File.Delete(temp);
            }
            return missing;
        }

        // Checks a backup without changing anything. Throws if it cannot be used.
        public static Collection ReadBackup(string source, out string created, out int missing)
        {
            using (ZipArchive zip = ZipFile.OpenRead(source))
            {
                ZipArchiveEntry info = zip.GetEntry(InfoEntry);
                ZipArchiveEntry xml = zip.GetEntry("collection.xml");
                if (info == null || xml == null)
                    throw new InvalidDataException("This is not a backup made by this program.");
                using (StreamReader r = new StreamReader(info.Open()))
                {
                    if (r.ReadLine() != BackupId)
                        throw new InvalidDataException("This backup was made by a different program.");
                    created = (r.ReadLine() ?? "").Replace("Created=", "");
                }
                Collection data;
                using (Stream stream = xml.Open())
                    data = (Collection)new XmlSerializer(typeof(Collection)).Deserialize(stream);
                missing = 0;
                foreach (Item p in data.Items)
                    foreach (string image in p.Images)
                        if (zip.GetEntry("images/" + Path.GetFileName(image)) == null) missing++;
                return data;
            }
        }

        // Replaces the data folder with the backup's contents.
        // Returns the folder where the previous data was kept.
        public static string RestoreBackup(string source)
        {
            string created;
            int missing;
            Collection data = ReadBackup(source, out created, out missing);

            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture);
            string staging = DataDir + ".restore-temp-" + stamp;
            string previous = DataDir + ".before-restore-" + stamp;
            try
            {
                // Step 1: unpack everything into a separate folder.
                string stagingImages = Path.Combine(staging, "images");
                Directory.CreateDirectory(stagingImages);
                using (ZipArchive zip = ZipFile.OpenRead(source))
                {
                    zip.GetEntry("collection.xml").ExtractToFile(Path.Combine(staging, "collection.xml"));
                    // Only pictures used by an entry are unpacked, using the bare file name,
                    // so nothing in a zip file can be written outside this folder.
                    foreach (Item p in data.Items)
                        foreach (string image in p.Images)
                        {
                            string fileName = Path.GetFileName(image);
                            ZipArchiveEntry entry = zip.GetEntry("images/" + fileName);
                            string target = Path.Combine(stagingImages, fileName);
                            if (entry != null && !File.Exists(target)) entry.ExtractToFile(target);
                        }
                    ZipArchiveEntry widths = zip.GetEntry("columns.txt");
                    if (widths != null) widths.ExtractToFile(Path.Combine(staging, "columns.txt"));
                    ZipArchiveEntry words = zip.GetEntry("dictionary.txt");
                    if (words != null) words.ExtractToFile(Path.Combine(staging, "dictionary.txt"));
                }

                // Step 2: set the current data aside, then move the restored data into place.
                Directory.Move(DataDir, previous);
                try
                {
                    Directory.Move(staging, DataDir);
                }
                catch (Exception)
                {
                    Directory.Move(previous, DataDir);
                    throw;
                }
            }
            finally
            {
                if (Directory.Exists(staging))
                {
                    // A leftover temporary folder is harmless.
                    try { Directory.Delete(staging, true); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            return previous;
        }

        // Loads a picture into memory so the file on disk is not left locked.
        public static Bitmap LoadImage(string path)
        {
            using (MemoryStream ms = new MemoryStream(File.ReadAllBytes(path)))
            using (Image img = Image.FromStream(ms))
            {
                // Respect the rotation that phone cameras store in photos.
                if (Array.IndexOf(img.PropertyIdList, 0x0112) >= 0)
                {
                    int o = img.GetPropertyItem(0x0112).Value[0];
                    if (o == 3) img.RotateFlip(RotateFlipType.Rotate180FlipNone);
                    else if (o == 6) img.RotateFlip(RotateFlipType.Rotate90FlipNone);
                    else if (o == 8) img.RotateFlip(RotateFlipType.Rotate270FlipNone);
                }
                return new Bitmap(img);
            }
        }

        public static void DeleteImage(string fileName)
        {
            // A leftover picture file is harmless, so failures here are ignored.
            try { File.Delete(ImagePath(fileName)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    public partial class MainForm : Form
    {
        public const string AppName = "Simple Retro Hardware and Games Collection Tracking";

        private Collection inventory;        // replaced when a backup is restored
        private Item current;            // the saved item being edited, or null for a new one
        private bool dirty;              // true when there are unsaved edits
        private bool loading;            // true while the program itself fills in controls
        private int sortColumn = 1;     // Title
        private bool sortAscending = true;

        // Picture changes are only made permanent when the item is saved.
        private readonly List<string> editImages = new List<string>();
        private readonly List<string> addedImages = new List<string>();

        private SplitContainer split;
        private TextBox searchBox, notesBox;
        private ComboBox releaseBox, purchaseValueBox, saleValueBox;
        private ComboBox searchField, titleBox, systemBox, versionBox, publisherBox, developerBox,
            categoryBox, conditionBox, storageBox, purchaseLocationBox, saleLocationBox;
        private DateTimePicker purchaseDateBox, saleDateBox;
        private NumericUpDown quantityBox;
        private ListView partList, imageList;
        private ImageList thumbs;
        private string thumbStamp;       // picture files as they were when thumbnails were made
        private Button saveButton, revertButton, deleteButton;
        private ToolStripStatusLabel status;
        private Button themeButton;

        private static readonly string[] Fields =
            { "All fields", "Title", "System", "Version", "Publisher", "Developer", "Category", "Release Date", "Condition", "Quantity",
              "Storage Location", "Purchase Date", "Purchase Value", "Purchase Location",
              "Sale Date", "Sale Value", "Sale Location", "Notes", "Image Tag" };

        // Fields with drop-down lists that remember what you type.
        private static readonly string[] ChoiceFields =
            { "Title", "System", "Version", "Publisher", "Developer", "Category", "Condition", "Storage Location",
              "Purchase Location", "Sale Location",
              "Release Date", "Purchase Value", "Sale Value", "Image Tag" };

        public MainForm(Collection data)
        {
            inventory = data;
            BuildUi();
            if (Theme.Dark) Theme.Apply(this);
            RememberAll();
            inventory.UpgradeOptions();
            RefreshChoices();
            ShowPart(null);
            RefreshList();
        }

        private static Button MakeButton(string text, EventHandler onClick)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = true;
            b.Click += onClick;
            return b;
        }

        private static FlowLayoutPanel MakeRow(params Control[] controls)
        {
            FlowLayoutPanel p = new FlowLayoutPanel();
            p.AutoSize = true;
            p.Dock = DockStyle.Fill;
            p.Controls.AddRange(controls);
            return p;
        }

        private static Label MakeLabel(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Anchor = AnchorStyles.Left;
            l.Margin = new Padding(3, 8, 3, 3);
            return l;
        }

        private void BuildUi()
        {
            Text = AppName;
            using (Stream s = OpenResource("app.ico"))
                Icon = new Icon(s);
            Font = new Font("Segoe UI", 9f);
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1150, 720);
            WindowState = FormWindowState.Maximized;
            MinimumSize = new Size(1000, 600);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;

            // Search bar
            searchBox = new TextBox();
            searchBox.Width = 220;
            searchBox.Margin = new Padding(3, 5, 3, 3);
            searchBox.TextChanged += delegate { RefreshList(); };
            searchField = new ComboBox();
            searchField.DropDownStyle = ComboBoxStyle.DropDownList;
            searchField.Items.AddRange(Fields);
            searchField.SelectedIndex = 0;
            searchField.Margin = new Padding(3, 5, 3, 3);
            searchField.SelectedIndexChanged += delegate { RefreshList(); };

            FlowLayoutPanel top = MakeRow(
                MakeLabel("Search:"), searchBox, MakeLabel("in"), searchField,
                MakeButton("Clear", delegate { searchBox.Clear(); searchField.SelectedIndex = 0; }),
                MakeButton("New Item", delegate { NewPart(); }),
                MakeButton("Export to CSV...", delegate { ExportCsv(); }),
                MakeButton("Manage Options...", delegate { ManageOptions(); }));
            TableLayoutPanel header = new TableLayoutPanel();
            header.Dock = DockStyle.Top;
            header.AutoSize = true;
            header.Padding = new Padding(4);
            header.ColumnCount = 6;
            header.RowCount = 1;
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            // The button names the mode you will switch to.
            themeButton = MakeButton(Theme.Dark ? "Light Mode" : "Dark Mode", delegate { ToggleTheme(); });
            themeButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            themeButton.Margin = new Padding(3, 6, 3, 3);
            Button folderButton = MakeButton("Open Folder", delegate { OpenProgramFolder(); });
            folderButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            folderButton.Margin = new Padding(3, 6, 3, 3);
            Button dataButton = MakeButton("Backup", delegate
            {
                if (!ConfirmLeave()) return;
                ShowPart(current);
                RefreshList();
                ShowBackupWindow();
            });
            dataButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            dataButton.Margin = new Padding(3, 6, 3, 3);
            Button helpButton = MakeButton("Help", delegate { ShowHelp(); });
            helpButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            helpButton.Margin = new Padding(3, 6, 3, 3);
            Button aboutButton = MakeButton("About", delegate { ShowAbout(); });
            aboutButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            aboutButton.Margin = new Padding(3, 6, 6, 3);
            header.Controls.Add(top, 0, 0);
            header.Controls.Add(themeButton, 1, 0);
            header.Controls.Add(folderButton, 2, 0);
            header.Controls.Add(dataButton, 3, 0);
            header.Controls.Add(helpButton, 4, 0);
            header.Controls.Add(aboutButton, 5, 0);

            // Item list
            partList = new ListView();
            partList.Dock = DockStyle.Fill;
            partList.View = View.Details;
            partList.FullRowSelect = true;
            partList.MultiSelect = false;
            // Windows would show a faint gray bar when you click outside the list,
            // so it is hidden there and PaintRows colors the current row blue instead.
            partList.HideSelection = true;
            partList.Columns.Add("System", 150);
            partList.Columns.Add("Title", 200);
            partList.Columns.Add("Version", 90);
            partList.Columns.Add("Publisher", 120);
            partList.Columns.Add("Developer", 120);
            partList.Columns.Add("Category", 110);
            partList.Columns.Add("Condition", 80);
            partList.Columns.Add("Qty", 50, HorizontalAlignment.Right);
            partList.Columns.Add("Img", 40, HorizontalAlignment.Center);
            partList.Columns.Add("Storage Location", 120);
            partList.Columns.Add("Notes", 250);
            LoadColumnWidths();
            BuildListMenu();
            partList.ColumnClick += delegate(object s, ColumnClickEventArgs e)
            {
                sortAscending = (e.Column != sortColumn) || !sortAscending;
                sortColumn = e.Column;
                RefreshList();
            };
            partList.SelectedIndexChanged += delegate { SelectionChanged(); };
            // Used only in Dark Mode, which draws its own column headings.
            partList.DrawColumnHeader += Theme.DrawHeading;
            partList.DrawItem += delegate(object s, DrawListViewItemEventArgs e) { e.DrawDefault = true; };
            partList.DrawSubItem += delegate(object s, DrawListViewSubItemEventArgs e) { e.DrawDefault = true; };

            // Details editor
            TableLayoutPanel form = new TableLayoutPanel();
            form.Dock = DockStyle.Fill;
            form.Padding = new Padding(6);
            // Two label/field pairs per row: purchase on the left, sale on the right.
            form.ColumnCount = 4;
            for (int i = 0; i < 2; i++)
            {
                form.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            }

            titleBox = new ComboBox();
            systemBox = new ComboBox();
            versionBox = new ComboBox();
            categoryBox = new ComboBox();
            publisherBox = new ComboBox();
            developerBox = new ComboBox();
            releaseBox = new ComboBox();
            conditionBox = new ComboBox();
            storageBox = new ComboBox();
            purchaseDateBox = MakeDatePicker();
            saleDateBox = MakeDatePicker();
            purchaseValueBox = new ComboBox();
            saleValueBox = new ComboBox();
            purchaseLocationBox = new ComboBox();
            saleLocationBox = new ComboBox();
            quantityBox = new NumericUpDown();
            quantityBox.Maximum = 1000000000;
            notesBox = new TextBox();
            notesBox.Multiline = true;
            notesBox.AcceptsReturn = true;
            notesBox.ScrollBars = ScrollBars.Vertical;
            notesBox.MaxLength = 100000;

            AddRow(form, "Title:", titleBox);
            AddRow(form, "System:", systemBox);
            AddRow(form, "Version:", versionBox);
            AddPair(form, "Publisher:", publisherBox, "Developer:", developerBox);
            AddRow(form, "Category:", categoryBox);
            AddPair(form, "Release Date:", releaseBox, "Condition:", conditionBox);
            AddPair(form, "Quantity:", quantityBox, "Storage Location:", storageBox);
            AddPair(form, "Purchase Date:", purchaseDateBox, "Sale Date:", saleDateBox);
            AddPair(form, "Purchase Value:", purchaseValueBox, "Sale Value:", saleValueBox);
            AddPair(form, "Purchase Location:", purchaseLocationBox, "Sale Location:", saleLocationBox);
            AddRow(form, "Notes:", notesBox);
            AddSpellButton(form);
            for (int i = 0; i < 10; i++) form.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 180f));    // Notes

            thumbs = new ImageList();
            thumbs.ImageSize = new Size(96, 96);
            thumbs.ColorDepth = ColorDepth.Depth32Bit;
            imageList = new ListView();
            imageList.Dock = DockStyle.Fill;
            imageList.View = View.LargeIcon;
            imageList.LargeImageList = thumbs;
            imageList.MultiSelect = false;
            imageList.ItemActivate += delegate { OpenImage(); };
            AddRow(form, "Images:", imageList);
            form.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            saveButton = MakeButton("Save (Ctrl+S)", delegate { SavePart(); });
            revertButton = MakeButton("Undo Changes", delegate { DiscardEdits(); ShowPart(current); });
            deleteButton = MakeButton("Delete Item", delegate { DeletePart(); });
            TableLayoutPanel footer = new TableLayoutPanel();
            footer.AutoSize = true;
            footer.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            footer.Dock = DockStyle.Bottom;
            footer.Padding = new Padding(6, 0, 6, 6);
            footer.ColumnCount = 2;
            footer.RowCount = 2;
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.Controls.Add(MakeRow(
                MakeButton("Add Image...", delegate { AddImages(); }),
                MakeButton("View", delegate { OpenImage(); }),
                MakeButton("Quick Edit", delegate { QuickEditPicture(); }),
                MakeButton("External Editor", delegate { OpenInEditor(); }),
                MakeButton("Remove Image", delegate { RemoveImage(); })), 0, 0);
            footer.Controls.Add(MakeRow(saveButton, revertButton, deleteButton), 0, 1);
            PictureBox logo = MakeLogo(72);
            logo.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            footer.Controls.Add(logo, 1, 0);
            footer.SetRowSpan(logo, 2);

            EventHandler changed = delegate { MarkDirty(); };
            foreach (Control c in new Control[] { titleBox, systemBox, versionBox, publisherBox, developerBox, categoryBox, releaseBox,
                    conditionBox, storageBox, purchaseValueBox, saleValueBox, purchaseLocationBox,
                    saleLocationBox })
                c.TextChanged += changed;
            purchaseDateBox.ValueChanged += changed;
            saleDateBox.ValueChanged += changed;
            quantityBox.ValueChanged += changed;
            quantityBox.TextChanged += changed;
            notesBox.TextChanged += changed;

            split = new SplitContainer();
            split.Dock = DockStyle.Fill;
            split.Panel1.Controls.Add(partList);
            // On a short screen the fields scroll, so Notes and Images keep their room.
            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.AutoScroll = true;
            body.AutoScrollMinSize = new Size(0, 650);
            body.Controls.Add(form);
            split.Panel2.Controls.Add(body);
            split.Panel2.Controls.Add(footer);     // added last so it takes the bottom first

            StatusStrip bar = new StatusStrip();
            status = new ToolStripStatusLabel();
            bar.Items.Add(status);

            Controls.Add(split);
            Controls.Add(header);
            Controls.Add(bar);

            Load += delegate { split.SplitterDistance = Math.Min((int)(split.Width * 0.62), split.Width - 560); };
            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!ConfirmLeave()) e.Cancel = true;
            };
            Activated += delegate { RefreshEditedImages(); };
            // Runs only once the program is really closing.
            FormClosed += delegate { SaveColumnWidths(); };
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Control && e.KeyCode == Keys.S) { e.SuppressKeyPress = true; SavePart(); }
                else if (e.Control && e.KeyCode == Keys.N) { e.SuppressKeyPress = true; NewPart(); }
                else if (e.Control && e.KeyCode == Keys.F) { e.SuppressKeyPress = true; searchBox.Focus(); }
                else if (e.KeyCode == Keys.F7) { e.SuppressKeyPress = true; CheckSpelling(); }
            };
        }

        private void ToggleTheme()
        {
            Theme.Dark = !Theme.Dark;
            Theme.Save();
            themeButton.Text = Theme.Dark ? "Light Mode" : "Dark Mode";
            bool wasLoading = loading;
            loading = true;         // changing colors is not an edit to the entry
            SuspendLayout();
            Theme.Apply(this);
            ResumeLayout(true);
            PaintRows();
            RedrawThumbnails();
            loading = wasLoading;
            Invalidate(true);
        }

        // The icon and logo are built into the .exe by Build.bat.
        private static Stream OpenResource(string name)
        {
            return typeof(MainForm).Assembly.GetManifestResourceStream(name);
        }

        private static PictureBox MakeLogo(int size)
        {
            PictureBox box = new PictureBox();
            box.Size = new Size(size, size);
            box.SizeMode = PictureBoxSizeMode.Zoom;
            using (Stream s = OpenResource("logo.png"))
            using (Bitmap image = new Bitmap(s))
                box.Image = new Bitmap(image);
            return box;
        }

        // Lines that begin with "# " are shown as headings.
        private static readonly string[] HelpText =
        {
            "# Getting started",
            "- New Item (Ctrl+N): start a new entry. Fill in the fields, then click Save (Ctrl+S). Only a title is required.",
            "- To view or edit, click an entry in the list on the left.",
            "- Right-click an entry for View (a read-only summary) or Delete.",
            "- Undo Changes discards edits you have not saved. It cannot reverse a save.",
            "- Delete Item removes the entry and its pictures after you confirm. There is no undo.",
            "- If you have unsaved changes, the program asks about them before you move on or close it.",
            "",
            "# Fields",
            "- Title (required): the name of the item or game.",
            "- System: the computer or console it belongs to.",
            "- Version: any version details. It starts blank.",
            "- Publisher: the company that published the game or released the item.",
            "- Developer: the company or person who developed it.",
            "- Category: Computer, Console, Game Cartridge, Game Disk, Game CD or your own.",
            "- Release Date: any text, such as 1982 or 1982-03-15. It is sorted as text.",
            "- Condition: New, Used, Excellent, Very Good, Good, Fair, Poor or your own.",
            "- Quantity: a whole number, 0 or more. New items start at 1. Entering sale details does not change it.",
            "- Storage Location: where you keep the item.",
            "- Purchase Date and Sale Date: tick a box to record that date.",
            "- Purchase Value and Sale Value: any text. Values are not totaled.",
            "- Purchase Location and Sale Location: where you bought or sold it.",
            "- Notes: any other details.",
            "- Each entry holds one set of sale details. Use separate entries for copies sold separately.",
            "",
            "# The list",
            "- The row for the item shown on the right stays blue while you work there, until you select another item or click New Item.",
            "- Img shows Y if the saved entry has at least one picture attached, and N if it has none.",
            "- Click a column heading to sort. Click it again to reverse the order.",
            "- Drag the edge of a column heading to change its width. Widths are remembered when you close the program.",
            "",
            "# Searching",
            "- Type in the Search box. Choose All fields or one field. Capital letters do not matter.",
            "- If you type several words, all of them must be found.",
            "- A search of only Quantity finds that exact number.",
            "- Clear empties the search. Ctrl+F moves to the Search box.",
            "",
            "# Drop-down lists",
            "- Title, System, Version, Publisher, Developer, Category, Condition, Storage Location, Purchase Location, Sale Location, Release Date, Purchase Value and Sale Value remember new entries when you save.",
            "- Manage Options: pick a field, type a choice and click Add (or press Enter). To delete one, select it and click Remove Selected. Changes are saved right away.",
            "- Removing a choice does not change your entries. Saving an entry that still uses it adds it back.",
            "- Quantity, dates picked from the calendar and Notes do not have drop-down lists.",
            "",
            "# Check Spelling",
            "- The Check Spelling button under the Notes label (or the F7 key) checks the Notes of the item you are viewing.",
            "- For each unfamiliar word, choose Change, Change All, Ignore, Ignore All or Add to Dictionary. Ignore All lasts until you close the program. Click Save to keep changed text.",
            "- Web and email addresses, single letters and anything containing a number are skipped. It does not check grammar or catch a correctly spelled word used by mistake.",
            "- Edit Dictionary, in the Check Spelling window, lets you add or remove words. These changes are saved right away in data\\dictionary.txt and included in new backups.",
            "- Dictionary License, in the Edit Dictionary window, shows the notices for the word list.",
            "",
            "# Pictures",
            "- Add Image copies one or more pictures (JPG, PNG, GIF, BMP or TIFF) into the program's data folder. Your originals are not changed.",
            "- Each copy keeps its file name. If that name is already used, you can add it with a number, such as (1), skip that picture, or stop adding. A name already ending in (1) counts up to (2).",
            "- Double-click a thumbnail, or select it and click View. Press Esc to close the picture.",
            "- Remove Image removes the selected picture.",
            "- Quick Edit, described below, is the built-in editor. External Editor uses another program.",
            "- Click Save to keep added or removed pictures.",
            "- External Editor opens the program's copy of the selected picture in the app Windows normally uses for that file type. Save a new picture here first.",
            "- In your editor, save over the same file, with the same name and type. Save As or Save a Copy makes a separate file that this entry will not show.",
            "- Thumbnails update when you return to this program. Outside edits are saved by your editor: Undo Changes cannot reverse them. Your original picture is not changed.",
            "",
            "# Quick Edit",
            "- Select a saved picture and click Quick Edit. It can rotate in quarter turns, crop, resize, tag and rename. Save a new picture in its entry first.",
            "- Crop: drag a box around the part to keep, then click Apply Crop. Resize: move the slider to make the picture smaller, or tick 25%, 50% or 75%. Click a ticked box again for 100%. The shape stays the same.",
            "- After saving shows the size of the file that will be written. Reset undoes everything since Quick Edit was opened. Cancel closes without saving.",
            "- Save Changes writes right away. Undo Changes cannot reverse it, so make a backup first if you may want the earlier picture. Your original picture is not changed.",
            "- Image Tag is a name shown under the thumbnail. It can be searched, and its list can be edited in Manage Options.",
            "- File name shows the current name. Leave it as it is to keep it. Changing it renames the program's copy in the data\\images folder. The file type stays the same. If the new name is already used, you are offered a numbered one.",
            "- Use Quick Edit to rename, so the entry can still find the picture.",
            "- Open Image Folder opens the data\\images folder. Do not rename, move or delete files there, or an entry may not find its picture.",
            "- JPG, PNG and BMP can be edited. GIF and TIFF can only be tagged and renamed. Each time an edited JPG is saved it can lose a little detail, so make all your edits before saving.",
            "- An edited picture does not keep hidden photo details, such as the date taken or location.",
            "",
            "# Quick Notes",
            "- Quick Notes, under Check Spelling, adds your saved phrases to the Notes box. The list starts empty: click Edit List to add phrases.",
            "- Check one or more phrases, then click Insert. They are added to the end of your notes in list order. Click Save to keep them, or Undo Changes to discard all unsaved edits to the entry.",
            "- Edit List can add, change, remove and reorder phrases. List changes are saved right away and do not alter notes you have already written.",
            "- The list is saved with your collection and included in new backups. Restoring a backup also restores the list it holds, which is empty in older backups.",
            "",
            "# Dark Mode",
            "- Click Dark Mode at the top for darker colors. Click Light Mode to switch back. The program remembers your choice in theme.txt beside it.",
            "- A date box turns light while you are using it, so you can see which part you are editing. Click another field to make it dark again.",
            "- Calendars, file windows and some arrows, scrollbars or title bars are drawn by Windows and may stay light. Your pictures are not changed.",
            "",
            "# Open Folder",
            "- Opens the folder that holds the program. Do not rename, move or delete files in the data folder yourself, or the program may not find them. To rename a picture file, use Quick Edit.",
            "",
            "# Export to CSV",
            "- Saves only the entries currently shown. Clear the search to export everything.",
            "- Open the file in a spreadsheet program. It includes Image Tags and a picture count, but not the pictures.",
            "- A CSV file cannot be imported back, so it is not a backup.",
            "",
            "# Your data and backups",
            "- Everything is saved in the data folder beside the program. Your entries are in collection.xml. Nothing is encrypted.",
            "- Backup button, Create Backup: saves your data and pictures in one .zip file. Keep it somewhere safe.",
            "- Large collections with many or large pictures can take longer to back up. A progress bar shows how far along it is. Cancel stops without saving a new backup. The percentage is based on the size of the pictures added so far.",
            "- Backup button, Restore Backup: REPLACES all current data with a backup. It does not merge. Your previous data is kept in a data.before-restore folder beside the program.",
            "- Do not unzip or change backup files. They are not encrypted.",
            "- The program remembers the last folder used for adding pictures, and the last one used for backups. These are saved in folders.txt beside the program.",
            "- To move the whole program, close it and copy the whole program folder.",
            "- collection.backup.xml holds the version from before the latest save. It does not bring back deleted pictures.",
            "- If the program cannot open your data, close it and copy the data folder somewhere safe. Then copy collection.backup.xml and name the copy collection.xml. Recent changes may be missing."
        };

        private void ShowHelp()
        {
            using (Form help = new Form())
            using (Font heading = new Font("Segoe UI", 12f, FontStyle.Bold))
            {
                help.Text = "Help";
                help.Icon = Icon;
                help.Font = Font;
                help.ClientSize = new Size(640, 560);
                help.MinimumSize = new Size(420, 320);
                help.StartPosition = FormStartPosition.CenterParent;
                help.MinimizeBox = false;
                help.ShowInTaskbar = false;

                RichTextBox text = new RichTextBox();
                text.Dock = DockStyle.Fill;
                text.ReadOnly = true;
                text.BackColor = SystemColors.Window;
                text.ScrollBars = RichTextBoxScrollBars.Vertical;
                text.DetectUrls = false;
                text.Font = new Font("Segoe UI", 10f);
                foreach (string line in HelpText)
                {
                    bool isHeading = line.StartsWith("# ");
                    text.SelectionFont = isHeading ? heading : text.Font;
                    text.AppendText((isHeading ? line.Substring(2) : line) + "\n");
                }

                Button close = MakeButton("Close", delegate { help.Close(); });
                FlowLayoutPanel buttons = MakeRow(close);
                buttons.FlowDirection = FlowDirection.RightToLeft;
                buttons.Dock = DockStyle.Bottom;

                help.Controls.Add(text);
                help.Controls.Add(buttons);
                help.CancelButton = close;
                // Start at the top of the page.
                help.Shown += delegate
                {
                    text.Select(0, 0);
                    text.ScrollToCaret();
                    text.Focus();
                };
                if (Theme.Dark) Theme.Apply(help);
                help.ShowDialog(this);
            }
        }

        // Column widths are kept in their own small file, so saving them
        // never touches your data or its backup. Each line is: Column=Width
        private static string WidthsFile
        {
            get { return Path.Combine(Store.DataDir, "columns.txt"); }
        }

        private void LoadColumnWidths()
        {
            // If the file is missing or unreadable, the normal widths are used.
            try
            {
                if (!File.Exists(WidthsFile)) return;
                foreach (string line in File.ReadAllLines(WidthsFile))
                {
                    string[] parts = line.Split('=');
                    int width;
                    if (parts.Length != 2 || !int.TryParse(parts[1], out width)) continue;
                    foreach (ColumnHeader column in partList.Columns)
                        if (column.Text == parts[0])
                            column.Width = Math.Max(20, Math.Min(width, 3000));
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void SaveColumnWidths()
        {
            List<string> lines = new List<string>();
            foreach (ColumnHeader column in partList.Columns)
                lines.Add(column.Text + "=" + column.Width);
            // Failing to save the widths should never stop the program from closing.
            try { File.WriteAllLines(WidthsFile, lines.ToArray()); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void ShowAbout()
        {
            string message =
                AppName + "\n\n" +
                "Track your retro computers, consoles and games.\n\n" +
                "Created by \"The Classic Geek\" using Claude.\n" +
                "Created in 2026.\n\n" +
                "100% freeware for anyone to use.\n" +
                "Source code: MIT License (see LICENSE.txt).\n" +
                "The spelling word list has its own notices.\n\n" +
                "Requirements:\n" +
                "- Microsoft Windows 10 or 11\n" +
                "- Microsoft .NET Framework 4.5 or later (included with Windows 10 and 11)\n\n" +
                "Standalone: no installation is needed. Keep the program in a folder " +
                "you can write to. Your data is saved in a \"data\" folder next to it.";
            using (Form about = new Form())
            {
                about.Text = "About";
                about.Icon = Icon;
                about.Font = Font;
                about.FormBorderStyle = FormBorderStyle.FixedDialog;
                about.MinimizeBox = false;
                about.MaximizeBox = false;
                about.ShowInTaskbar = false;
                about.StartPosition = FormStartPosition.CenterParent;
                about.AutoSize = true;
                about.AutoSizeMode = AutoSizeMode.GrowAndShrink;

                TableLayoutPanel layout = new TableLayoutPanel();
                layout.AutoSize = true;
                layout.Padding = new Padding(12);
                layout.ColumnCount = 2;
                layout.RowCount = 2;

                PictureBox picture = MakeLogo(128);
                picture.Margin = new Padding(3, 3, 15, 3);
                Label info = new Label();
                info.AutoSize = true;
                info.MaximumSize = new Size(360, 0);
                info.Text = message;
                Button ok = MakeButton("OK", delegate { about.Close(); });
                ok.Anchor = AnchorStyles.Right;

                layout.Controls.Add(picture, 0, 0);
                layout.Controls.Add(info, 1, 0);
                layout.Controls.Add(ok, 1, 1);
                about.Controls.Add(layout);
                about.AcceptButton = ok;
                about.CancelButton = ok;
                if (Theme.Dark) Theme.Apply(about);
                about.ShowDialog(this);
                if (picture.Image != null) picture.Image.Dispose();
            }
        }

        // Puts the Check Spelling button under the Notes label, in the same cell.
        private void AddSpellButton(TableLayoutPanel form)
        {
            Control label = form.Controls[form.Controls.Count - 2];
            int row = form.RowCount - 1;
            label.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            FlowLayoutPanel column = new FlowLayoutPanel();
            column.FlowDirection = FlowDirection.TopDown;
            column.WrapContents = false;
            column.AutoSize = true;
            column.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            column.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            column.Margin = new Padding(0);
            form.Controls.Remove(label);
            column.Controls.Add(label);
            Button spellButton = MakeButton("Check Spelling", delegate { CheckSpelling(); });
            Button quickButton = MakeButton("Quick Notes", delegate { ShowQuickNotes(); });
            quickButton.Anchor = AnchorStyles.Left | AnchorStyles.Right;    // same width as the one above
            column.Controls.Add(spellButton);
            column.Controls.Add(quickButton);
            form.Controls.Add(column, 0, row);
        }

        private static DateTimePicker MakeDatePicker()
        {
            DateTimePicker d = new ThemedDateBox();
            d.Format = DateTimePickerFormat.Custom;
            d.CustomFormat = "yyyy-MM-dd";
            d.ShowCheckBox = true;
            return d;
        }

        private static void Place(TableLayoutPanel form, string label, Control c, int column, int row)
        {
            c.Dock = DockStyle.Fill;
            form.Controls.Add(MakeLabel(label), column, row);
            form.Controls.Add(c, column + 1, row);
        }

        // A field that uses the full width.
        private static void AddRow(TableLayoutPanel form, string label, Control c)
        {
            int row = form.RowCount;
            form.RowCount = row + 1;
            Place(form, label, c, 0, row);
            form.SetColumnSpan(c, 3);
        }

        // Two fields side by side.
        private static void AddPair(TableLayoutPanel form, string label1, Control c1, string label2, Control c2)
        {
            int row = form.RowCount;
            form.RowCount = row + 1;
            Place(form, label1, c1, 0, row);
            Place(form, label2, c2, 2, row);
        }

        // ---------- Searching and listing ----------

        private static string FieldText(Item p, string field)
        {
            switch (field)
            {
                case "Title": return p.Title;
                case "System": return p.GameSystem;
                case "Version": return p.Version;
                case "Publisher": return p.Publisher;
                case "Developer": return p.Developer;
                case "Category": return p.Category;
                case "Release Date": return p.ReleaseDate;
                case "Condition": return p.Condition;
                case "Quantity": return p.Quantity.ToString();
                case "Storage Location": return p.StorageLocation;
                case "Purchase Date": return p.PurchaseDate;
                case "Purchase Value": return p.PurchaseValue;
                case "Purchase Location": return p.PurchaseLocation;
                case "Sale Date": return p.SaleDate;
                case "Sale Value": return p.SaleValue;
                case "Sale Location": return p.SaleLocation;
                case "Notes": return p.Notes;
                case "Img": return p.Images.Count > 0 ? "Y" : "N";
                case "Image Tag":
                    List<string> tags = new List<string>();
                    foreach (string f in p.Images)
                        if (p.TagOf(f).Length > 0) tags.Add(p.TagOf(f));
                    return string.Join("; ", tags.ToArray());
                default: return "";
            }
        }

        // Every word typed must be found. A search limited to Quantity must match exactly.
        private bool Matches(Item p)
        {
            string field = (string)searchField.SelectedItem;
            string query = searchBox.Text.Trim();
            if (query.Length == 0) return true;
            if (field == "Quantity") return p.Quantity.ToString() == query;
            string text = FieldText(p, field);
            if (field == "All fields")
                for (int i = 1; i < Fields.Length; i++) text += "\n" + FieldText(p, Fields[i]);
            foreach (string word in query.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (CultureInfo.CurrentCulture.CompareInfo.IndexOf(text, word, CompareOptions.IgnoreCase) < 0)
                    return false;
            return true;
        }

        private List<Item> VisibleParts()
        {
            List<Item> result = inventory.Items.FindAll(Matches);
            result.Sort(delegate(Item a, Item b)
            {
                string column = partList.Columns[sortColumn].Text;
                if (column == "Qty") column = "Quantity";
                int c = column == "Quantity"
                    ? a.Quantity.CompareTo(b.Quantity)
                    : string.Compare(FieldText(a, column), FieldText(b, column),
                                     StringComparison.CurrentCultureIgnoreCase);
                if (c == 0) c = string.Compare(a.Title, b.Title, StringComparison.CurrentCultureIgnoreCase);
                return sortAscending ? c : -c;
            });
            return result;
        }

        private void RefreshList()
        {
            bool wasLoading = loading;
            loading = true;
            partList.BeginUpdate();
            partList.Items.Clear();
            foreach (Item p in VisibleParts())
            {
                ListViewItem item = new ListViewItem(new string[]
                    { p.GameSystem, p.Title, p.Version, p.Publisher, p.Developer, p.Category, p.Condition, p.Quantity.ToString(), FieldText(p, "Img"), p.StorageLocation,
                      p.Notes.Replace("\r", "").Replace("\n", " ") });
                item.Tag = p;
                partList.Items.Add(item);
                if (p == current) item.Selected = true;
            }
            PaintRows();
            partList.EndUpdate();
            loading = wasLoading;
            status.Text = string.Format("Showing {0} of {1} items", partList.Items.Count, inventory.Items.Count);
        }

        private ComboBox ChoiceBox(string field)
        {
            switch (field)
            {
                case "Title": return titleBox;
                case "System": return systemBox;
                case "Version": return versionBox;
                case "Publisher": return publisherBox;
                case "Developer": return developerBox;
                case "Category": return categoryBox;
                case "Condition": return conditionBox;
                case "Storage Location": return storageBox;
                case "Purchase Location": return purchaseLocationBox;
                case "Release Date": return releaseBox;
                case "Purchase Value": return purchaseValueBox;
                case "Sale Value": return saleValueBox;
                default: return saleLocationBox;
            }
        }

        private void Remember(Item p)
        {
            foreach (string field in ChoiceFields)
                RememberValue(inventory.GetOptions(field), p, field);
        }

        private static void RememberValue(OptionList list, Item p, string field)
        {
            // An entry can have several pictures, so each tag is a separate choice.
            if (field == TagField)
                foreach (PictureTag t in p.ImageTags) list.Add(t.Tag);
            else list.Add(FieldText(p, field));
        }

        // The first time a list is created, fill it from the parts already entered.
        private void RememberAll()
        {
            foreach (string field in ChoiceFields)
            {
                if (inventory.Options.Exists(delegate(OptionList o) { return o.Field == field; })) continue;
                OptionList list = inventory.GetOptions(field);
                foreach (Item p in inventory.Items) RememberValue(list, p, field);
            }
        }

        private void RefreshChoices()
        {
            foreach (string field in ChoiceFields)
                if (field != TagField)      // its drop-down is in Quick Edit
                    FillChoices(ChoiceBox(field), inventory.GetOptions(field));
        }

        private void FillChoices(ComboBox box, OptionList list)
        {
            List<string> values = new List<string>(list.Values);
            // These three keep their natural order, with your additions at the end.
            if (list.Field != "System" && list.Field != "Category" && list.Field != "Condition")
                values.Sort(StringComparer.CurrentCultureIgnoreCase);
            bool wasLoading = loading;
            loading = true;
            string text = box.Text;
            box.AutoCompleteMode = AutoCompleteMode.None;
            box.Items.Clear();
            foreach (string v in values) box.Items.Add(v);
            box.Text = text;
            box.AutoCompleteSource = AutoCompleteSource.ListItems;
            box.AutoCompleteMode = AutoCompleteMode.Suggest;
            loading = wasLoading;
        }

        private void ManageOptions()
        {
            using (Form dialog = new Form())
            {
                dialog.Text = "Manage Options";
                dialog.Icon = Icon;
                dialog.Font = Font;
                dialog.ClientSize = new Size(420, 500);
                dialog.MinimumSize = new Size(380, 400);
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.MinimizeBox = false;
                dialog.MaximizeBox = false;

                ComboBox fieldBox = new ComboBox();
                fieldBox.DropDownStyle = ComboBoxStyle.DropDownList;
                fieldBox.Items.AddRange(ChoiceFields);
                fieldBox.Dock = DockStyle.Fill;
                TextBox newBox = new TextBox();
                newBox.Dock = DockStyle.Fill;
                ListBox valueList = new ListBox();
                valueList.Dock = DockStyle.Fill;
                valueList.IntegralHeight = false;

                MethodInvoker fill = delegate
                {
                    OptionList list = inventory.GetOptions((string)fieldBox.SelectedItem);
                    List<string> values = new List<string>(list.Values);
                    if (list.Field != "System" && list.Field != "Category" && list.Field != "Condition")
                        values.Sort(StringComparer.CurrentCultureIgnoreCase);
                    valueList.Items.Clear();
                    foreach (string v in values) valueList.Items.Add(v);
                };
                fieldBox.SelectedIndexChanged += delegate { newBox.Clear(); fill(); };

                Button addButton = MakeButton("Add", delegate
                {
                    string value = Store.Clean(newBox.Text.Trim());
                    if (value.Length == 0) return;
                    OptionList list = inventory.GetOptions((string)fieldBox.SelectedItem);
                    int before = list.Values.Count;
                    list.Add(value);        // does nothing if it is already there
                    if (list.Values.Count == before)
                        ShowError("That choice is already in the list.");
                    else if (!TrySave())
                        list.Values.RemoveAt(before);
                    else
                    {
                        newBox.Clear();
                        fill();
                        valueList.SelectedItem = value;
                    }
                    newBox.Focus();
                });

                Button removeButton = MakeButton("Remove Selected", delegate
                {
                    string value = valueList.SelectedItem as string;
                    if (value == null) return;
                    List<string> values = inventory.GetOptions((string)fieldBox.SelectedItem).Values;
                    int index = values.IndexOf(value);
                    values.RemoveAt(index);
                    if (!TrySave()) values.Insert(index, value);
                    fill();
                });
                Button closeButton = MakeButton("Close", delegate { dialog.Close(); });

                Label note = new Label();
                note.AutoSize = true;
                note.MaximumSize = new Size(360, 0);
                note.Text = "Changes are saved right away. Removing a choice does not change your entries. " +
                    "If you save an entry that still uses it, it is added back.";

                TableLayoutPanel layout = new TableLayoutPanel();
                layout.Dock = DockStyle.Fill;
                layout.Padding = new Padding(8);
                layout.ColumnCount = 2;
                layout.RowCount = 5;
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.Controls.Add(fieldBox, 0, 0);
                layout.SetColumnSpan(fieldBox, 2);
                layout.Controls.Add(newBox, 0, 1);
                layout.Controls.Add(addButton, 1, 1);
                layout.Controls.Add(valueList, 0, 2);
                layout.SetColumnSpan(valueList, 2);
                layout.Controls.Add(note, 0, 3);
                layout.SetColumnSpan(note, 2);
                FlowLayoutPanel buttons = MakeRow(removeButton, closeButton);
                layout.Controls.Add(buttons, 0, 4);
                layout.SetColumnSpan(buttons, 2);

                dialog.Controls.Add(layout);
                dialog.AcceptButton = addButton;      // Enter adds the typed choice
                dialog.CancelButton = closeButton;    // Esc closes
                fieldBox.SelectedIndex = 0;
                if (Theme.Dark) Theme.Apply(dialog);
                dialog.ShowDialog(this);
            }
            // Refilling the lists keeps whatever is currently typed in the boxes.
            RefreshChoices();
        }

        // ---------- Editing ----------

        private void SelectionChanged()
        {
            if (loading || partList.SelectedItems.Count == 0) return;
            Item chosen = (Item)partList.SelectedItems[0].Tag;
            if (chosen == current) return;
            // Wait until the list has finished handling the click before showing any prompt.
            BeginInvoke((MethodInvoker)delegate
            {
                if (chosen == current) return;
                if (ConfirmLeave()) ShowPart(chosen);
                // The list is not rebuilt here, because that interferes with the click.
                HighlightEntry(current);
            });
        }

        // The row for the entry shown on the right stays blue, even while you
        // are working outside the list. Other rows get their normal colors.
        private void PaintRows()
        {
            foreach (ListViewItem row in partList.Items)
            {
                Item p = (Item)row.Tag;
                Color back = partList.BackColor, fore = partList.ForeColor;
                if (p == current)
                {
                    back = SystemColors.Highlight;
                    fore = SystemColors.HighlightText;
                }
                if (row.BackColor != back) row.BackColor = back;
                if (row.ForeColor != fore) row.ForeColor = fore;
            }
        }

        // Makes the highlighted row match the given entry, only if it doesn't already.
        private void HighlightEntry(Item p)
        {
            if (partList.SelectedItems.Count == 1 && partList.SelectedItems[0].Tag == p) return;
            bool wasLoading = loading;
            loading = true;
            partList.SelectedItems.Clear();
            foreach (ListViewItem row in partList.Items)
                if (row.Tag == p)
                {
                    row.Selected = true;
                    row.Focused = true;
                    row.EnsureVisible();
                }
            loading = wasLoading;
        }

        // ---------- Right-click menu ----------

        private void BuildListMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Opening += delegate
            {
                if (Theme.Dark) menu.Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors());
                else menu.RenderMode = ToolStripRenderMode.ManagerRenderMode;
                foreach (ToolStripItem item in menu.Items)
                    item.ForeColor = Theme.Dark ? Theme.Ink : SystemColors.ControlText;
            };
            Item target = null;
            menu.Items.Add("View", null, delegate { ViewEntry(target); });
            menu.Items.Add("Delete...", null, delegate
            {
                if (target == current) DeletePart();
            });
            partList.MouseUp += delegate(object s, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Right) return;
                ListViewItem row = partList.GetItemAt(e.X, e.Y);
                if (row == null) return;
                Item clicked = (Item)row.Tag;
                Point where = e.Location;
                // Runs after the click has selected the row. If the user cancelled an
                // "unsaved changes" prompt, the row was not selected, so no menu appears.
                BeginInvoke((MethodInvoker)delegate
                {
                    if (clicked != current) return;
                    target = clicked;
                    menu.Show(partList, where);
                });
            };
            Disposed += delegate { menu.Dispose(); };
        }

        // A read-only summary of the saved entry.
        private void ViewEntry(Item p)
        {
            if (p == null || p != current) return;
            StringBuilder details = new StringBuilder();
            for (int i = 1; i < Fields.Length; i++)
            {
                if (Fields[i] == "Notes") continue;
                details.Append(Fields[i]).Append(": ").Append(FieldText(p, Fields[i])).Append("\r\n");
            }
            details.Append("Pictures: ").Append(p.Images.Count).Append("\r\n\r\n");
            details.Append("Notes:\r\n").Append(p.Notes);

            using (Form view = new Form())
            {
                view.Text = "View Item";
                view.Icon = Icon;
                view.Font = Font;
                view.ClientSize = new Size(520, 500);
                view.MinimumSize = new Size(360, 300);
                view.StartPosition = FormStartPosition.CenterParent;
                view.MinimizeBox = false;
                view.ShowInTaskbar = false;

                TextBox box = new TextBox();
                box.Multiline = true;
                box.ReadOnly = true;
                box.BackColor = SystemColors.Window;
                box.ScrollBars = ScrollBars.Vertical;
                box.Dock = DockStyle.Fill;
                box.Text = details.ToString();

                Button close = MakeButton("Close", delegate { view.Close(); });
                FlowLayoutPanel buttons = MakeRow(close);
                buttons.FlowDirection = FlowDirection.RightToLeft;
                buttons.Dock = DockStyle.Bottom;
                view.Controls.Add(box);
                view.Controls.Add(buttons);
                view.CancelButton = close;
                view.Shown += delegate { box.Select(0, 0); close.Focus(); };
                if (Theme.Dark) Theme.Apply(view);
                view.ShowDialog(this);
            }
        }

        private void ShowPart(Item p)
        {
            loading = true;
            current = p;
            Item shown = p ?? new Item();
            titleBox.Text = shown.Title;
            systemBox.Text = shown.GameSystem;
            versionBox.Text = shown.Version;
            publisherBox.Text = shown.Publisher;
            developerBox.Text = shown.Developer;
            categoryBox.Text = shown.Category;
            releaseBox.Text = shown.ReleaseDate;
            conditionBox.Text = shown.Condition;
            storageBox.Text = shown.StorageLocation;
            purchaseValueBox.Text = shown.PurchaseValue;
            purchaseLocationBox.Text = shown.PurchaseLocation;
            saleValueBox.Text = shown.SaleValue;
            saleLocationBox.Text = shown.SaleLocation;
            ShowDate(purchaseDateBox, shown.PurchaseDate);
            ShowDate(saleDateBox, shown.SaleDate);
            quantityBox.Value = Math.Max(0, Math.Min(shown.Quantity, 1000000000));
            quantityBox.Text = quantityBox.Value.ToString();
            notesBox.Text = shown.Notes;
            editImages.Clear();
            editImages.AddRange(shown.Images);
            addedImages.Clear();
            RefreshImages();
            loading = false;
            SetDirty(false);
            PaintRows();
        }

        private static bool TryDate(string text, out DateTime date)
        {
            return DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out date);
        }

        private static void ShowDate(DateTimePicker box, string text)
        {
            DateTime date;
            bool hasDate = TryDate(text, out date) && date >= box.MinDate && date <= box.MaxDate;
            // Set the date before the check box: setting a date turns the box on.
            box.Value = hasDate ? date : DateTime.Today;
            box.Checked = hasDate;
        }

        private static string ReadDate(DateTimePicker box, string old)
        {
            if (box.Checked) return box.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            // If a stored date could not be shown, don't silently erase it.
            DateTime ignored;
            return old.Length > 0 && !TryDate(old, out ignored) ? old : "";
        }

        private void MarkDirty()
        {
            if (!loading) SetDirty(true);
        }

        private void SetDirty(bool value)
        {
            dirty = value;
            saveButton.Enabled = value;
            revertButton.Enabled = value;
            deleteButton.Enabled = current != null;
            Text = AppName + (value ? " - unsaved changes" : "");
        }

        // Returns true when it is OK to move away from the item being edited.
        private bool ConfirmLeave()
        {
            if (!dirty) return true;
            DialogResult r = Theme.Show(this, "Save your changes to this item?", "Unsaved changes",
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return false;
            if (r == DialogResult.Yes) return SavePart();
            DiscardEdits();
            SetDirty(false);
            return true;
        }

        private void DiscardEdits()
        {
            foreach (string f in addedImages) Store.DeleteImage(f);
            addedImages.Clear();
        }

        private void NewPart()
        {
            if (!ConfirmLeave()) return;
            ShowPart(null);
            partList.SelectedItems.Clear();
            titleBox.Focus();
        }

        private bool SavePart()
        {
            if (!dirty) return true;
            if (titleBox.Text.Trim().Length == 0)
            {
                ShowError("Please enter a title.");
                titleBox.Focus();
                return false;
            }
            int quantity;
            if (!int.TryParse(quantityBox.Text, NumberStyles.Integer | NumberStyles.AllowThousands,
                    CultureInfo.CurrentCulture, out quantity) || quantity < 0 || quantity > 1000000000)
            {
                ShowError("Quantity must be a whole number of 0 or more.");
                quantityBox.Focus();
                return false;
            }

            Item updated = new Item();
            if (current != null) updated.Id = current.Id;
            updated.Title = Store.Clean(titleBox.Text.Trim());
            updated.GameSystem = Store.Clean(systemBox.Text.Trim());
            updated.Version = Store.Clean(versionBox.Text.Trim());
            updated.Publisher = Store.Clean(publisherBox.Text.Trim());
            updated.Developer = Store.Clean(developerBox.Text.Trim());
            updated.Category = Store.Clean(categoryBox.Text.Trim());
            updated.ReleaseDate = Store.Clean(releaseBox.Text.Trim());
            updated.Condition = Store.Clean(conditionBox.Text.Trim());
            updated.Quantity = quantity;
            updated.StorageLocation = Store.Clean(storageBox.Text.Trim());
            updated.PurchaseDate = ReadDate(purchaseDateBox, current == null ? "" : current.PurchaseDate);
            updated.PurchaseValue = Store.Clean(purchaseValueBox.Text.Trim());
            updated.PurchaseLocation = Store.Clean(purchaseLocationBox.Text.Trim());
            updated.SaleDate = ReadDate(saleDateBox, current == null ? "" : current.SaleDate);
            updated.SaleValue = Store.Clean(saleValueBox.Text.Trim());
            updated.SaleLocation = Store.Clean(saleLocationBox.Text.Trim());
            updated.Notes = Store.Clean(notesBox.Text);
            updated.Images.AddRange(editImages);
            if (current != null)
                foreach (string f in updated.Images) updated.SetTag(f, current.TagOf(f));

            int index = current == null ? -1 : inventory.Items.IndexOf(current);
            if (index < 0) inventory.Items.Add(updated);
            else inventory.Items[index] = updated;

            Remember(updated);

            if (!TrySave())
            {
                if (index < 0) inventory.Items.Remove(updated);
                else inventory.Items[index] = current;
                return false;
            }

            if (current != null)
                foreach (string f in current.Images)
                    if (!updated.Images.Contains(f)) Store.DeleteImage(f);
            addedImages.Clear();
            ShowPart(updated);
            RefreshChoices();
            RefreshList();
            if (!Matches(updated)) status.Text += "  (saved item is hidden by the current search)";
            return true;
        }

        private void DeletePart()
        {
            if (current == null) return;
            if (Theme.Show(this, "Permanently delete \"" + current.Title + "\" and its images?", "Delete item",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            Item doomed = current;
            int index = inventory.Items.IndexOf(doomed);
            inventory.Items.RemoveAt(index);
            if (!TrySave())
            {
                inventory.Items.Insert(index, doomed);
                return;
            }
            DiscardEdits();
            foreach (string f in doomed.Images) Store.DeleteImage(f);
            ShowPart(null);
            RefreshChoices();
            RefreshList();
        }

        private bool TrySave()
        {
            try
            {
                Store.Save(inventory);
                return true;
            }
            catch (Exception ex)
            {
                ShowError("Could not save the collection:\n\n" + ex.Message);
                return false;
            }
        }

        private void ShowError(string message)
        {
            Theme.Show(this, message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        // ---------- Images ----------

        private void AddImages()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "Images|*.jpg;*.jpeg;*.png;*.gif;*.bmp;*.tif;*.tiff";
                d.Multiselect = true;
                Store.UseLastFolder(d, "images");
                if (d.ShowDialog(this) != DialogResult.OK) return;
                Store.RememberFolder("images", d.FileNames[0]);
                foreach (string source in d.FileNames)
                {
                    try
                    {
                        using (Store.LoadImage(source)) { }   // make sure it really is a picture
                        string extension = Path.GetExtension(source).ToLowerInvariant();
                        int room = PictureTools.NameRoom(Store.ImageDir, extension, 0);
                        if (room < 1)
                            throw new PathTooLongException("The program's folder path is too long. " +
                                "Move the program folder somewhere with a shorter path.");
                        // The picture keeps its own name unless that name is already used.
                        string name = PictureTools.SafeName(Path.GetFileNameWithoutExtension(source), room);
                        string fileName = name + extension;
                        if (NameInUse(fileName))
                        {
                            string numbered = NumberedName(name, extension);
                            if (numbered == null) throw new IOException("No free file name could be found.");
                            DialogResult answer = Theme.Show(this, "A picture file named \"" + fileName +
                                "\" already exists.\n\nAdd this one as \"" + numbered + "\"?\n\n" +
                                "Yes: add it with that name\nNo: skip this picture\nCancel: stop adding pictures",
                                "Add Image", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                            if (answer == DialogResult.No) continue;
                            if (answer != DialogResult.Yes) break;
                            fileName = numbered;
                        }
                        CopyPicture(source, fileName);
                        editImages.Add(fileName);
                        addedImages.Add(fileName);
                        SetDirty(true);
                    }
                    catch (Exception ex)
                    {
                        ShowError("Could not add " + Path.GetFileName(source) + ":\n\n" + ex.Message);
                    }
                }
                RefreshImages();
            }
        }

        // Copies a picture into the program's folder. An existing file is never overwritten.
        private static void CopyPicture(string source, string fileName)
        {
            byte[] contents = File.ReadAllBytes(source);
            bool created = false, finished = false;
            try
            {
                using (FileStream copy = new FileStream(Store.ImagePath(fileName), FileMode.CreateNew))
                {
                    created = true;
                    copy.Write(contents, 0, contents.Length);
                }
                finished = true;
            }
            finally
            {
                if (created && !finished) Store.DeleteImage(fileName);
            }
        }

        private void RefreshImages()
        {
            string stamp = ImageStamp();    // taken first, so a later change is still noticed
            bool allLoaded = true;
            imageList.Items.Clear();
            thumbs.Images.Clear();
            for (int i = 0; i < editImages.Count; i++)
            {
                string label = current == null ? "" : current.TagOf(editImages[i]);
                if (label.Length == 0) label = "Image " + (i + 1);
                Bitmap thumb = new Bitmap(96, 96);
                using (Graphics g = Graphics.FromImage(thumb))
                {
                    g.Clear(Theme.Dark ? Theme.Field : Color.White);
                    try
                    {
                        using (Bitmap img = Store.LoadImage(Store.ImagePath(editImages[i])))
                        {
                            float scale = Math.Min(96f / img.Width, 96f / img.Height);
                            int w = Math.Max(1, (int)(img.Width * scale));
                            int h = Math.Max(1, (int)(img.Height * scale));
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.DrawImage(img, (96 - w) / 2, (96 - h) / 2, w, h);
                        }
                    }
                    catch (Exception)
                    {
                        label += " (missing)";
                        allLoaded = false;
                    }
                }
                thumbs.Images.Add(thumb);
                thumb.Dispose();
                ListViewItem item = new ListViewItem(label, i);
                item.Tag = editImages[i];
                imageList.Items.Add(item);
            }
            // If a picture could not be read (an editor may still be saving it), try again later.
            thumbStamp = allLoaded ? stamp : null;
        }

        // Changes whenever one of the shown picture files is changed on disk.
        private string ImageStamp()
        {
            StringBuilder b = new StringBuilder();
            foreach (string fileName in editImages)
            {
                b.Append(fileName);
                try
                {
                    FileInfo file = new FileInfo(Store.ImagePath(fileName));
                    b.Append('|').Append(file.LastWriteTimeUtc.Ticks).Append('|').Append(file.Length);
                }
                catch (Exception) { b.Append("|unreadable"); }
                b.Append(';');
            }
            return b.ToString();
        }

        private void RefreshEditedImages()
        {
            if (ImageStamp() != thumbStamp) RedrawThumbnails();
        }

        // Makes the thumbnails again, keeping the same one selected.
        private void RedrawThumbnails()
        {
            string selected = imageList.SelectedItems.Count > 0 ? (string)imageList.SelectedItems[0].Tag : null;
            RefreshImages();
            foreach (ListViewItem item in imageList.Items)
                if ((string)item.Tag == selected) item.Selected = true;
        }

        // Opens the program's copy of a picture in whatever app Windows uses for that file type.
        private void OpenInEditor()
        {
            string fileName = SelectedImage();
            if (fileName == null)
            {
                Theme.Show(this, editImages.Count == 0 ? "There is no picture to open." : "Select a picture first.",
                    AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            // A newly added picture is deleted if its entry is not saved, along with any edits.
            if (addedImages.Contains(fileName))
            {
                ShowError("This picture is new. Click Save first, then open it in your editor.");
                return;
            }
            try
            {
                string path = Store.ImagePath(fileName);
                // Only ever hand picture files to Windows, even if the data file was altered.
                string extension = Path.GetExtension(path).ToLowerInvariant();
                if (Array.IndexOf(new string[] { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".tif", ".tiff" }, extension) < 0)
                {
                    ShowError("This file is not a supported picture type.");
                    return;
                }
                if (!File.Exists(path))
                {
                    ShowError("The picture file is missing:\n\n" + path);
                    return;
                }
                ProcessStartInfo start = new ProcessStartInfo(path);
                start.UseShellExecute = true;
                Process.Start(start);
            }
            catch (Exception ex)
            {
                ShowError("Windows could not open the picture:\n\n" + ex.Message);
            }
        }

        private void OpenProgramFolder()
        {
            try
            {
                // The ending backslash makes sure Windows treats this as a folder.
                ProcessStartInfo start = new ProcessStartInfo(
                    Application.StartupPath.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar);
                start.UseShellExecute = true;
                Process.Start(start);
            }
            catch (Exception ex)
            {
                ShowError("Could not open the program folder:\n\n" + ex.Message);
            }
        }

        private string SelectedImage()
        {
            if (imageList.SelectedItems.Count > 0) return (string)imageList.SelectedItems[0].Tag;
            return editImages.Count == 1 ? editImages[0] : null;
        }

        private void OpenImage()
        {
            string fileName = SelectedImage();
            if (fileName == null) return;
            try
            {
                using (Bitmap img = Store.LoadImage(Store.ImagePath(fileName)))
                using (Form viewer = new Form())
                using (PictureBox box = new PictureBox())
                {
                    viewer.Text = "Image - press Esc to close";
                    viewer.Icon = Icon;
                    viewer.ClientSize = new Size(900, 700);
                    viewer.StartPosition = FormStartPosition.CenterParent;
                    viewer.KeyPreview = true;
                    viewer.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) viewer.Close(); };
                    box.Dock = DockStyle.Fill;
                    box.SizeMode = PictureBoxSizeMode.Zoom;
                    box.Image = img;
                    viewer.Controls.Add(box);
                    if (Theme.Dark) Theme.Apply(viewer);
                    viewer.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                ShowError("Could not open the image:\n\n" + ex.Message);
            }
        }

        private void RemoveImage()
        {
            string fileName = SelectedImage();
            if (fileName == null) return;
            editImages.Remove(fileName);
            // A picture that was never saved can be deleted now, which frees its file name.
            if (addedImages.Remove(fileName)) Store.DeleteImage(fileName);
            SetDirty(true);
            RefreshImages();
        }

        // ---------- Backup and restore window ----------

        private void ShowBackupWindow()
        {
            using (Form window = new Form())
            {
                window.Text = "Backup and Restore";
                window.Icon = Icon;
                window.Font = Font;
                window.FormBorderStyle = FormBorderStyle.FixedDialog;
                window.MinimizeBox = false;
                window.MaximizeBox = false;
                window.ShowInTaskbar = false;
                window.StartPosition = FormStartPosition.CenterParent;
                window.AutoSize = true;
                window.AutoSizeMode = AutoSizeMode.GrowAndShrink;

                // Two columns: step numbers on the left, so wrapped lines stay lined up.
                TableLayoutPanel info = new TableLayoutPanel();
                info.AutoSize = true;
                info.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                info.ColumnCount = 2;
                // Fixed widths stop the long lines from stretching the number column.
                info.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 34f));
                info.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 456f));
                info.Margin = new Padding(0, 0, 0, 8);
                Font heading = new Font(Font.FontFamily, 10.5f, FontStyle.Bold);
                window.Disposed += delegate { heading.Dispose(); };

                AddInfoHeading(info, "BACKUP", heading, 0);
                AddInfoText(info, "Saves your items, pictures, drop-down choices, Quick Notes and column widths in one .zip file.");
                AddInfoStep(info, "1.", "Click Create Backup.");
                AddInfoStep(info, "2.", "Choose where to save it. A USB drive or another safe place is best.");
                AddInfoText(info, "Large collections with many or large pictures can take longer to back up. " +
                    "A progress bar is shown, and you can cancel.");

                AddInfoHeading(info, "RESTORE", heading, 14);
                AddInfoText(info, "REPLACES all current data with the contents of a backup. It does not merge them.");
                AddInfoStep(info, "1.", "Click Restore Backup and choose a .zip file made by this program.");
                AddInfoStep(info, "2.", "Check the details, then confirm.");
                AddInfoText(info, "Your previous data is kept in a folder beside the program whose name starts " +
                    "with \"data.before-restore\". Delete old ones when you no longer need them.");

                AddInfoHeading(info, "IMPORTANT", heading, 14);
                AddInfoText(info, "Do not unzip or change backup files. They are not encrypted, so anyone who " +
                    "has one can read your data and view your pictures.");

                Button backupButton = MakeButton("Create Backup...", delegate { BackupData(); });
                Button restoreButton = MakeButton("Restore Backup...", delegate
                {
                    if (RestoreData()) window.Close();
                });
                Button closeButton = MakeButton("Close", delegate { window.Close(); });

                FlowLayoutPanel layout = new FlowLayoutPanel();
                layout.FlowDirection = FlowDirection.TopDown;
                layout.WrapContents = false;
                layout.AutoSize = true;
                layout.Padding = new Padding(12);
                FlowLayoutPanel buttons = MakeRow(backupButton, restoreButton, closeButton);
                buttons.Dock = DockStyle.None;
                layout.Controls.Add(info);
                layout.Controls.Add(buttons);
                window.Controls.Add(layout);
                window.CancelButton = closeButton;
                if (Theme.Dark) Theme.Apply(window);
                window.ShowDialog(this);
            }
        }

        // These three lay out the text on the Backup and Restore window.
        private static Label MakeInfoLabel(string text, int width, Padding margin)
        {
            Label label = new Label();
            label.Text = text;
            label.AutoSize = true;
            label.MaximumSize = new Size(width, 0);
            label.Margin = margin;
            return label;
        }

        private static void AddInfoHeading(TableLayoutPanel table, string text, Font font, int spaceAbove)
        {
            Label label = MakeInfoLabel(text, 480, new Padding(3, spaceAbove, 3, 8));
            label.Font = font;
            table.Controls.Add(label);
            table.SetColumnSpan(label, 2);
        }

        private static void AddInfoText(TableLayoutPanel table, string text)
        {
            Label label = MakeInfoLabel(text, 480, new Padding(3, 0, 3, 9));
            table.Controls.Add(label);
            table.SetColumnSpan(label, 2);
        }

        private static void AddInfoStep(TableLayoutPanel table, string number, string text)
        {
            table.Controls.Add(MakeInfoLabel(number, 30, new Padding(14, 0, 2, 7)));
            table.Controls.Add(MakeInfoLabel(text, 450, new Padding(3, 0, 3, 7)));
        }

        private void BackupData()
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Title = "Save backup";
                d.Filter = "Backup file (*.zip)|*.zip";
                d.DefaultExt = "zip";
                d.FileName = "RetroTracker-backup-" +
                    DateTime.Now.ToString("yyyy-MM-dd_HHmm", CultureInfo.InvariantCulture) + ".zip";
                Store.UseLastFolder(d, "backup");
                if (d.ShowDialog(this) != DialogResult.OK) return;
                // A backup inside the data folder would be set aside by a restore.
                if (Path.GetFullPath(d.FileName).StartsWith(Store.DataDir + Path.DirectorySeparatorChar,
                        StringComparison.OrdinalIgnoreCase))
                {
                    ShowError("Please save the backup somewhere outside the program's data folder.");
                    return;
                }
                try
                {
                    int missing;
                    if (!RunBackup(d.FileName, out missing))
                    {
                        Theme.Show(this, "Backup cancelled. No new backup was saved.", AppName,
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    Store.RememberFolder("backup", d.FileName);
                    string result = "Backup created with " + inventory.Items.Count + " items:\n\n" + d.FileName;
                    if (missing > 0)
                        result += "\n\nWARNING: " + missing + " picture(s) were missing and are NOT in this backup.";
                    Theme.Show(this, result, AppName, MessageBoxButtons.OK,
                        missing > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    ShowError("The backup was not completed:\n\n" + ex.Message);
                }
            }
        }

        // Builds the backup in the background while a progress window is shown.
        // Returns false if it was cancelled. Any error is passed on to the caller.
        private bool RunBackup(string destination, out int missing)
        {
            int missingCount = 0;
            bool finished = false;
            Exception failure = null;
            using (Form window = new Form())
            using (BackgroundWorker worker = new BackgroundWorker())
            {
                window.Text = "Creating Backup";
                window.Icon = Icon;
                window.Font = Font;
                window.FormBorderStyle = FormBorderStyle.FixedDialog;
                window.ControlBox = false;
                window.ShowInTaskbar = false;
                window.StartPosition = FormStartPosition.CenterParent;
                window.AutoSize = true;
                window.AutoSizeMode = AutoSizeMode.GrowAndShrink;

                Label message = new Label();
                message.AutoSize = true;
                message.Text = "Creating backup, please wait...  0%";
                ProgressBar bar = new ProgressBar();
                bar.Width = 380;
                bar.Height = 22;
                bar.Margin = new Padding(3, 8, 3, 8);
                Button cancelButton = null;
                cancelButton = MakeButton("Cancel", delegate
                {
                    cancelButton.Enabled = false;
                    message.Text = "Cancelling...";
                    worker.CancelAsync();
                });

                FlowLayoutPanel layout = new FlowLayoutPanel();
                layout.FlowDirection = FlowDirection.TopDown;
                layout.WrapContents = false;
                layout.AutoSize = true;
                layout.Padding = new Padding(12);
                layout.Controls.Add(message);
                layout.Controls.Add(bar);
                layout.Controls.Add(cancelButton);
                window.Controls.Add(layout);

                worker.WorkerReportsProgress = true;
                worker.WorkerSupportsCancellation = true;
                // Runs in the background, so it must not touch anything on screen.
                worker.DoWork += delegate(object s, DoWorkEventArgs e)
                {
                    missingCount = Store.CreateBackup(inventory, destination,
                        delegate(int percent) { worker.ReportProgress(percent); },
                        delegate { return worker.CancellationPending; });
                };
                worker.ProgressChanged += delegate(object s, ProgressChangedEventArgs e)
                {
                    bar.Value = e.ProgressPercentage;
                    if (!worker.CancellationPending)
                        message.Text = "Creating backup, please wait...  " + e.ProgressPercentage + "%";
                };
                worker.RunWorkerCompleted += delegate(object s, RunWorkerCompletedEventArgs e)
                {
                    failure = e.Error;
                    finished = true;
                    window.Close();
                };
                // The window stays until the work has stopped, so nothing can be changed meanwhile.
                window.FormClosing += delegate(object s, FormClosingEventArgs e)
                {
                    if (!finished && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
                };
                window.Shown += delegate { worker.RunWorkerAsync(); };
                if (Theme.Dark) Theme.Apply(window);
                window.ShowDialog();
            }
            missing = missingCount;
            if (failure is OperationCanceledException) return false;
            if (failure != null) throw failure;
            return true;
        }

        // Returns true when the data was replaced.
        private bool RestoreData()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Title = "Choose a backup to restore";
                d.Filter = "Backup file (*.zip)|*.zip";
                Store.UseLastFolder(d, "backup");
                if (d.ShowDialog(this) != DialogResult.OK) return false;
                Store.RememberFolder("backup", d.FileName);
                string previous;
                try
                {
                    string created;
                    int missing;
                    Collection backup = Store.ReadBackup(d.FileName, out created, out missing);
                    string question = "Backup made: " + created + "\n" +
                        "Items in the backup: " + backup.Items.Count + "\n" +
                        "Items you have now: " + inventory.Items.Count + "\n";
                    if (missing > 0) question += "\nWARNING: this backup is missing " + missing + " picture(s).\n";
                    question += "\nReplace ALL current data with this backup?";
                    if (Theme.Show(this, question, "Confirm restore", MessageBoxButtons.YesNo,
                            MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                        return false;
                    Cursor.Current = Cursors.WaitCursor;
                    previous = Store.RestoreBackup(d.FileName);
                }
                catch (Exception ex)
                {
                    ShowError("The backup could not be restored:\n\n" + ex.Message);
                    return false;
                }

                try
                {
                    inventory = Store.Load();
                }
                catch (Exception ex)
                {
                    // Close without saving so nothing gets overwritten.
                    Theme.Show(this, "The restored data could not be opened:\n\n" + ex.Message +
                        "\n\nThe program will close. Your previous data is in:\n" + previous,
                        AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    Environment.Exit(1);
                }
                RememberAll();
                inventory.UpgradeOptions();
                searchBox.Clear();
                searchField.SelectedIndex = 0;
                ShowPart(null);
                RefreshChoices();
                RefreshList();
                LoadColumnWidths();
                Theme.Show(this, "Restore complete.\n\nYour previous data was kept in:\n" + previous,
                    AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return true;
            }
        }

        // ---------- Export ----------

        private static string Csv(string value)
        {
            // Stop spreadsheet programs from running text as a formula.
            if (value.StartsWith("=") || value.StartsWith("@") ||
                ((value.StartsWith("+") || value.StartsWith("-")) && value.IndexOfAny(new char[] { '(', '!', '|' }) >= 0))
                value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        private void ExportCsv()
        {
            if (!ConfirmLeave()) return;
            ShowPart(current);
            RefreshList();
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Title = "Export the items currently shown in the list";
                d.Filter = "CSV spreadsheet|*.csv";
                d.FileName = "collection-" + DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".csv";
                if (d.ShowDialog(this) != DialogResult.OK) return;
                StringBuilder b = new StringBuilder();
                List<string> row = new List<string>();
                for (int i = 1; i < Fields.Length; i++) row.Add(Csv(Fields[i]));
                row.Add(Csv("Image Count"));
                b.Append(string.Join(",", row.ToArray())).Append("\r\n");
                List<Item> parts = VisibleParts();
                foreach (Item p in parts)
                {
                    row.Clear();
                    for (int i = 1; i < Fields.Length; i++)
                        row.Add(Csv(FieldText(p, Fields[i])));
                    row.Add(Csv(p.Images.Count.ToString()));
                    b.Append(string.Join(",", row.ToArray())).Append("\r\n");
                }
                try
                {
                    // The UTF-8 marker lets Excel show symbols such as ohm and micro correctly.
                    File.WriteAllText(d.FileName, b.ToString(), new UTF8Encoding(true));
                    status.Text = "Exported " + parts.Count + " items.";
                }
                catch (Exception ex)
                {
                    ShowError("Could not export:\n\n" + ex.Message);
                }
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Two copies running at once could overwrite each other's changes.
            bool first;
            using (Mutex mutex = new Mutex(true, "RetroTracker_SingleInstance", out first))
            {
                if (!first)
                {
                    MessageBox.Show(MainForm.AppName + " is already running.", MainForm.AppName);
                    return;
                }
                Collection inv;
                try
                {
                    inv = Store.Load();
                }
                catch (Exception ex)
                {
                    // Stop here so a damaged file is never overwritten.
                    MessageBox.Show("Could not open the collection. Nothing has been changed.\n\n" + ex.Message +
                        "\n\nData folder: " + Store.DataDir + "\nSee README.txt for how to restore the backup.",
                        MainForm.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                Theme.Load();
                Application.Run(new MainForm(inv));
            }
        }
    }
}
