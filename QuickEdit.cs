// Copyright (c) 2026 The Classic Geek. Created using Claude.
// SPDX-License-Identifier: MIT  (see LICENSE.txt)
//
// Quick Edit: a small built-in picture editor (rotate, crop, resize),
// plus Image Tags and renaming of the program's picture files.
// Written for the C# compiler that ships with the .NET Framework (C# 5).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace RetroTracker
{
    // The picture work itself, with no windows involved.
    public static class PictureTools
    {
        public const long JpegQuality = 90;     // used whenever an edited JPG is saved

        // A resized copy. The caller disposes it.
        public static Bitmap Resize(Bitmap source, int width, int height)
        {
            Bitmap result = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(result))
            using (ImageAttributes edges = new ImageAttributes())
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingMode = CompositingMode.SourceCopy;     // keeps transparency as it is
                edges.SetWrapMode(WrapMode.TileFlipXY);             // stops a faint line at the edges
                g.DrawImage(source, new Rectangle(0, 0, width, height),
                    0, 0, source.Width, source.Height, GraphicsUnit.Pixel, edges);
            }
            return result;
        }

        // A copy of one part of a picture. The caller disposes it.
        public static Bitmap Cut(Bitmap source, Rectangle keep)
        {
            Bitmap result = new Bitmap(keep.Width, keep.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(result))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(source, new Rectangle(0, 0, keep.Width, keep.Height), keep, GraphicsUnit.Pixel);
            }
            return result;
        }

        public static int Scaled(int length, int percent)
        {
            return Math.Max(1, (int)Math.Round(length * percent / 100.0));
        }

        // True if the picture file can hold see-through areas.
        public static bool MayBeTransparent(string path)
        {
            using (MemoryStream ms = new MemoryStream(File.ReadAllBytes(path)))
            using (Image img = Image.FromStream(ms))
                return Image.IsAlphaPixelFormat(img.PixelFormat) ||
                    (img.PixelFormat & PixelFormat.Indexed) != 0;
        }

        // The exact bytes that would be written to a file of this type.
        public static byte[] Encode(Bitmap picture, string extension, bool keepTransparency)
        {
            bool png = extension == ".png";
            PixelFormat format = png && keepTransparency ? PixelFormat.Format32bppArgb : PixelFormat.Format24bppRgb;
            using (Bitmap output = new Bitmap(picture.Width, picture.Height, format))
            using (MemoryStream ms = new MemoryStream())
            {
                output.SetResolution(96f, 96f);
                using (Graphics g = Graphics.FromImage(output))
                {
                    if (format == PixelFormat.Format24bppRgb) g.Clear(Color.White);
                    g.DrawImage(picture, new Rectangle(0, 0, picture.Width, picture.Height),
                        0, 0, picture.Width, picture.Height, GraphicsUnit.Pixel);
                }
                if (png) output.Save(ms, ImageFormat.Png);
                else if (extension == ".bmp") output.Save(ms, ImageFormat.Bmp);
                else
                {
                    ImageCodecInfo jpeg = Array.Find(ImageCodecInfo.GetImageEncoders(),
                        delegate(ImageCodecInfo c) { return c.FormatID == ImageFormat.Jpeg.Guid; });
                    using (EncoderParameters settings = new EncoderParameters(1))
                    {
                        settings.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, JpegQuality);
                        output.Save(ms, jpeg, settings);
                    }
                }
                return ms.ToArray();
            }
        }

        public static string SizeText(long bytes)
        {
            if (bytes >= 1024 * 1024)
                return (bytes / (1024.0 * 1024.0)).ToString("0.00", CultureInfo.CurrentCulture) + " MB";
            return Math.Max(1, (bytes + 512) / 1024).ToString(CultureInfo.CurrentCulture) + " KB";
        }

        public const int NameLength = 80;       // longest file name, not counting the extension
        public const int PathLength = 250;      // longest full path

        // The longest name that fits in a folder, leaving "taken" characters for other things.
        public static int NameRoom(string folder, string extension, int taken)
        {
            return Math.Min(NameLength, PathLength - folder.Length - 1 - extension.Length) - taken;
        }

        // Shortens a name without splitting a two-part character such as an emoji.
        public static string Shorten(string name, int length)
        {
            if (name.Length <= length) return name;
            if (length > 0 && char.IsHighSurrogate(name[length - 1])) length--;
            return name.Substring(0, Math.Max(0, length)).TrimEnd(' ', '.');
        }

        // Turns the name of a file being added into one this program accepts.
        // Ordinary names come through unchanged.
        public static string SafeName(string name, int room)
        {
            name = Store.Clean(name);
            foreach (char bad in Path.GetInvalidFileNameChars())
                name = name.Replace(bad.ToString(), "");
            string before;
            do
            {
                before = name;
                name = name.Trim().Trim('.');
            } while (name != before);
            name = Shorten(name, room);
            if (name.Length == 0) name = "Picture";
            if (NameProblem(name) != null) name = Shorten("Picture " + name, room);
            return name;
        }

        // Returns what is wrong with a file name (without its extension), or null if it is fine.
        public static string NameProblem(string name)
        {
            if (name.Length == 0) return "Please enter a file name.";
            if (name.Length > NameLength) return "Please use a file name of 80 characters or fewer.";
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || Store.Clean(name) != name)
                return "A file name cannot contain any of these:  \\ / : * ? \" < > |";
            if (name.StartsWith(".") || name.EndsWith(".") || name != name.Trim())
                return "A file name cannot start or end with a period or a space.";
            string first = name.Split('.')[0].Trim().ToUpperInvariant();
            bool reserved = first == "CON" || first == "PRN" || first == "AUX" || first == "NUL" ||
                (first.Length == 4 && (first.StartsWith("COM") || first.StartsWith("LPT")) &&
                 char.IsDigit(first[3]));
            if (reserved) return "Windows reserves that name. Please choose another.";
            return null;
        }
    }

    // Shows the picture and lets you drag a box around the part to keep.
    public class CropView : Control
    {
        private Bitmap preview;                 // a smaller copy, so drawing stays quick
        private Size full;                      // size of the real picture
        private Rectangle selection;            // in the real picture's pixels
        private Point anchor, pressed;
        private bool dragging;

        public bool AllowCrop = true;          // false for picture types that cannot be cropped
        public event EventHandler SelectionMade;

        public CropView()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        public Rectangle Selection { get { return selection; } }
        public bool HasSelection { get { return selection.Width > 0 && selection.Height > 0; } }

        public void SetPicture(Bitmap picture)
        {
            double scale = Math.Min(1.0, 1600.0 / Math.Max(picture.Width, picture.Height));
            Bitmap small = PictureTools.Resize(picture,
                Math.Max(1, (int)(picture.Width * scale)), Math.Max(1, (int)(picture.Height * scale)));
            if (preview != null) preview.Dispose();
            preview = small;
            full = picture.Size;
            ClearSelection();
        }

        public void ClearSelection()
        {
            selection = Rectangle.Empty;
            dragging = false;
            Invalidate();
            if (SelectionMade != null) SelectionMade(this, EventArgs.Empty);
        }

        // Where the picture is drawn inside this control.
        private RectangleF Shown()
        {
            if (preview == null || full.Width == 0) return RectangleF.Empty;
            float scale = Math.Min((Width - 12f) / full.Width, (Height - 12f) / full.Height);
            if (scale <= 0) return RectangleF.Empty;
            scale = Math.Min(scale, 4f);        // very small pictures are not blown up too far
            float w = full.Width * scale, h = full.Height * scale;
            return new RectangleF((Width - w) / 2f, (Height - h) / 2f, w, h);
        }

        private Point ToPicture(Point p)
        {
            RectangleF area = Shown();
            if (area.Width <= 0) return Point.Empty;
            int x = (int)Math.Round((p.X - area.X) * full.Width / area.Width);
            int y = (int)Math.Round((p.Y - area.Y) * full.Height / area.Height);
            return new Point(Math.Max(0, Math.Min(full.Width, x)), Math.Max(0, Math.Min(full.Height, y)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            RectangleF area = Shown();
            if (area.Width <= 0) return;
            e.Graphics.InterpolationMode = InterpolationMode.Bilinear;
            e.Graphics.DrawImage(preview, area);
            if (!HasSelection) return;

            float sx = area.Width / full.Width, sy = area.Height / full.Height;
            RectangleF box = new RectangleF(area.X + selection.X * sx, area.Y + selection.Y * sy,
                selection.Width * sx, selection.Height * sy);
            // Dim everything that will be cut away.
            using (SolidBrush shade = new SolidBrush(Color.FromArgb(140, 0, 0, 0)))
            {
                e.Graphics.FillRectangle(shade, area.X, area.Y, area.Width, box.Y - area.Y);
                e.Graphics.FillRectangle(shade, area.X, box.Bottom, area.Width, area.Bottom - box.Bottom);
                e.Graphics.FillRectangle(shade, area.X, box.Y, box.X - area.X, box.Height);
                e.Graphics.FillRectangle(shade, box.Right, box.Y, area.Right - box.Right, box.Height);
            }
            // A white line with black dashes shows up on light and dark pictures.
            using (Pen white = new Pen(Color.White, 2f))
                e.Graphics.DrawRectangle(white, box.X, box.Y, box.Width, box.Height);
            using (Pen dashes = new Pen(Color.Black, 2f))
            {
                dashes.DashStyle = DashStyle.Dash;
                e.Graphics.DrawRectangle(dashes, box.X, box.Y, box.Width, box.Height);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!AllowCrop || e.Button != MouseButtons.Left || !Shown().Contains(e.Location)) return;
            ClearSelection();
            pressed = e.Location;
            anchor = ToPicture(e.Location);
            dragging = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = AllowCrop && Shown().Contains(e.Location) ? Cursors.Cross : Cursors.Default;
            if (!dragging) return;
            Point now = ToPicture(e.Location);
            selection = Rectangle.FromLTRB(Math.Min(anchor.X, now.X), Math.Min(anchor.Y, now.Y),
                Math.Max(anchor.X, now.X), Math.Max(anchor.Y, now.Y));
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!dragging) return;
            dragging = false;
            // A click or a tiny twitch is not a crop box.
            if (Math.Abs(e.X - pressed.X) < 5 || Math.Abs(e.Y - pressed.Y) < 5) selection = Rectangle.Empty;
            Invalidate();
            if (SelectionMade != null) SelectionMade(this, EventArgs.Empty);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && preview != null)
            {
                preview.Dispose();
                preview = null;
            }
            base.Dispose(disposing);
        }
    }

    public partial class MainForm
    {
        private const string TagField = "Image Tag";
        private const int TagLength = 60;

        private void QuickEditPicture()
        {
            string fileName = SelectedImage();
            if (fileName == null)
            {
                Theme.Show(this, editImages.Count == 0 ? "There is no picture to edit." : "Select a picture first.",
                    AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (addedImages.Contains(fileName) || current == null || !current.Images.Contains(fileName))
            {
                ShowError("This picture is new. Click Save first, then use Quick Edit.");
                return;
            }

            string path = Store.ImagePath(fileName);
            string extension = Path.GetExtension(path).ToLowerInvariant();
            bool canChangePicture = extension == ".jpg" || extension == ".jpeg" ||
                extension == ".png" || extension == ".bmp";
            if (!canChangePicture && extension != ".gif" && extension != ".tif" && extension != ".tiff")
            {
                ShowError("This file is not a supported picture type.");
                return;
            }

            Bitmap original = null;
            long fileSize;
            DateTime fileTime;
            bool transparent;
            try
            {
                Cursor.Current = Cursors.WaitCursor;
                FileInfo info = new FileInfo(path);
                fileSize = info.Length;
                fileTime = info.LastWriteTimeUtc;
                transparent = PictureTools.MayBeTransparent(path);
                original = Store.LoadImage(path);
            }
            catch (Exception ex)
            {
                ShowError("Could not open the picture:\n\n" + ex.Message);
                return;
            }
            finally { Cursor.Current = Cursors.Default; }

            try
            {
                QuickEditWindow(fileName, original, extension, canChangePicture, transparent, fileSize, fileTime);
            }
            catch (Exception ex)
            {
                ShowError("Quick Edit had a problem:\n\n" + ex.Message);
            }
            finally { original.Dispose(); }
        }

        private void QuickEditWindow(string fileName, Bitmap original, string extension,
            bool canChangePicture, bool transparent, long fileSize, DateTime fileTime)
        {
            Bitmap working = new Bitmap(original);   // rotated and cropped, at full size
            int turns = 0;                           // quarter turns to the right
            bool cropped = false;
            byte[] result = null;                    // the edited file, once worked out
            string oldTag = current.TagOf(fileName);
            string oldName = Path.GetFileNameWithoutExtension(fileName);

            try
            {
                using (Form window = MakeDialog("Quick Edit", new Size(1060, 680), new Size(780, 520)))
                using (CropView view = new CropView())
                using (System.Windows.Forms.Timer wait = new System.Windows.Forms.Timer())
                {
                    Rectangle screen = Screen.FromControl(this).WorkingArea;
                    window.ClientSize = new Size(Math.Min(1060, screen.Width - 40), Math.Min(680, screen.Height - 60));
                    window.MaximizeBox = true;
                    wait.Interval = 400;    // sizes are worked out once you pause

                    view.Dock = DockStyle.Fill;
                    view.AllowCrop = canChangePicture;

                    Button left = MakeButton("Rotate Left", delegate { });
                    Button right = MakeButton("Rotate Right", delegate { });
                    Button applyCrop = MakeButton("Apply Crop", delegate { });
                    Button clearCrop = MakeButton("Clear Selection", delegate { });

                    TrackBar slider = new TrackBar();
                    slider.Minimum = 10;
                    slider.Maximum = 100;
                    slider.Value = 100;
                    slider.TickFrequency = 10;
                    slider.LargeChange = 10;
                    slider.Width = 260;
                    Label dimensions = MakeSideText("");

                    // Quick picks. They follow the slider, so no more than one is ever ticked.
                    int[] sizes = new int[] { 25, 50, 75 };
                    CheckBox[] picks = new CheckBox[sizes.Length];
                    for (int i = 0; i < sizes.Length; i++)
                    {
                        CheckBox pick = new CheckBox();
                        pick.Text = sizes[i] + "%";
                        pick.AutoSize = true;
                        pick.AutoCheck = false;             // ticked by the code below
                        pick.Margin = new Padding(3, 3, 18, 3);
                        int size = sizes[i];
                        pick.Click += delegate
                        {
                            // Clicking the ticked box again goes back to full size.
                            slider.Value = slider.Value == size ? 100 : size;
                        };
                        picks[i] = pick;
                    }

                    ComboBox tagBox = new ComboBox();
                    tagBox.Width = 260;
                    tagBox.MaxLength = TagLength;
                    List<string> tags = new List<string>(inventory.GetOptions(TagField).Values);
                    tags.Sort(StringComparer.CurrentCultureIgnoreCase);
                    tagBox.Items.AddRange(tags.ToArray());
                    tagBox.Text = oldTag;
                    tagBox.AutoCompleteSource = AutoCompleteSource.ListItems;
                    tagBox.AutoCompleteMode = AutoCompleteMode.Suggest;

                    TextBox nameBox = new TextBox();
                    nameBox.Width = 215;
                    nameBox.Text = oldName;
                    Label extensionLabel = MakeLabel(Path.GetExtension(fileName));
                    FlowLayoutPanel nameRow = new FlowLayoutPanel();
                    nameRow.AutoSize = true;
                    nameRow.WrapContents = false;
                    nameRow.Margin = new Padding(0);
                    nameRow.Controls.Add(nameBox);
                    nameRow.Controls.Add(extensionLabel);

                    Button folderButton = MakeButton("Open Image Folder", delegate { OpenImageFolder(window); });

                    Label currentSize = MakeSideText("Current file: " + PictureTools.SizeText(fileSize) +
                        "  (" + original.Width + " x " + original.Height + ")");
                    Label newSize = MakeSideText("");

                    Func<bool> pictureChanged = delegate
                    {
                        return canChangePicture && (turns % 4 != 0 || cropped || slider.Value < 100);
                    };

                    // Builds the edited file in memory, so its size is known exactly.
                    Func<bool> prepare = delegate
                    {
                        wait.Stop();
                        if (!pictureChanged() || result != null) return true;
                        try
                        {
                            Cursor.Current = Cursors.WaitCursor;
                            int w = PictureTools.Scaled(working.Width, slider.Value);
                            int h = PictureTools.Scaled(working.Height, slider.Value);
                            if (slider.Value == 100)
                                result = PictureTools.Encode(working, extension, transparent);
                            else
                                using (Bitmap smaller = PictureTools.Resize(working, w, h))
                                    result = PictureTools.Encode(smaller, extension, transparent);
                            newSize.Text = "After saving: " + PictureTools.SizeText(result.Length) +
                                "  (" + w + " x " + h + ")";
                            return true;
                        }
                        catch (Exception ex)
                        {
                            newSize.Text = "After saving: could not be worked out";
                            Theme.Show(window, "Could not prepare the picture:\n\n" + ex.Message, "Quick Edit");
                            return false;
                        }
                        finally { Cursor.Current = Cursors.Default; }
                    };
                    wait.Tick += delegate { prepare(); };

                    // Call after any change that affects the saved picture.
                    MethodInvoker changed = delegate
                    {
                        result = null;
                        wait.Stop();
                        for (int i = 0; i < sizes.Length; i++)
                            picks[i].Checked = slider.Value == sizes[i];
                        if (!canChangePicture)
                        {
                            dimensions.Text = "";
                            newSize.Text = "After saving: picture file is not changed";
                            return;
                        }
                        dimensions.Text = slider.Value + "%  -  " + PictureTools.Scaled(working.Width, slider.Value) +
                            " x " + PictureTools.Scaled(working.Height, slider.Value) + " pixels";
                        if (!pictureChanged())
                            newSize.Text = "After saving: " + PictureTools.SizeText(fileSize) + "  (picture not changed)";
                        else
                        {
                            newSize.Text = "After saving: calculating...";
                            wait.Start();
                        }
                    };
                    slider.ValueChanged += delegate { changed(); };

                    view.SelectionMade += delegate
                    {
                        applyCrop.Enabled = clearCrop.Enabled = view.HasSelection;
                    };

                    Action<int> rotate = delegate(int quarter)
                    {
                        try
                        {
                            Cursor.Current = Cursors.WaitCursor;
                            working.RotateFlip(quarter == 1 ? RotateFlipType.Rotate90FlipNone
                                                            : RotateFlipType.Rotate270FlipNone);
                            turns = (turns + (quarter == 1 ? 1 : 3)) % 4;
                            view.SetPicture(working);
                            changed();
                        }
                        catch (Exception ex)
                        {
                            Theme.Show(window, "Could not rotate the picture:\n\n" + ex.Message, "Quick Edit");
                        }
                        finally { Cursor.Current = Cursors.Default; }
                    };
                    left.Click += delegate { rotate(-1); };
                    right.Click += delegate { rotate(1); };

                    applyCrop.Click += delegate
                    {
                        if (!view.HasSelection) return;
                        Rectangle keep = Rectangle.Intersect(view.Selection,
                            new Rectangle(0, 0, working.Width, working.Height));
                        if (keep.Width < 1 || keep.Height < 1) return;
                        try
                        {
                            Cursor.Current = Cursors.WaitCursor;
                            // A box around the whole picture cuts nothing away.
                            if (keep.Size == working.Size)
                            {
                                view.ClearSelection();
                                return;
                            }
                            Bitmap part = PictureTools.Cut(working, keep);
                            working.Dispose();
                            working = part;
                            cropped = true;
                            view.SetPicture(working);
                            changed();
                        }
                        catch (Exception ex)
                        {
                            Theme.Show(window, "Could not crop the picture:\n\n" + ex.Message, "Quick Edit");
                        }
                        finally { Cursor.Current = Cursors.Default; }
                    };
                    clearCrop.Click += delegate { view.ClearSelection(); };

                    Button reset = MakeButton("Reset", delegate
                    {
                        working.Dispose();
                        working = new Bitmap(original);
                        turns = 0;
                        cropped = false;
                        slider.Value = 100;
                        tagBox.Text = oldTag;
                        nameBox.Text = oldName;
                        view.SetPicture(working);
                        changed();
                    });
                    Button cancel = MakeButton("Cancel", delegate { window.Close(); });
                    Button save = MakeButton("Save Changes", delegate
                    {
                        if (view.HasSelection)
                        {
                            Theme.Show(window, "You have drawn a crop box but not applied it.\n\n" +
                                "Click Apply Crop or Clear Selection, then save.", "Quick Edit");
                            return;
                        }
                        string tag = Store.Clean(tagBox.Text.Trim());
                        string name = nameBox.Text.Trim();
                        string newFileName = fileName;
                        if (name != oldName)
                        {
                            string problem = PictureTools.NameProblem(name);
                            if (problem == null)
                            {
                                newFileName = name + Path.GetExtension(fileName);
                                bool onlyCapitals = string.Equals(fileName, newFileName,
                                    StringComparison.OrdinalIgnoreCase);      // still the same file
                                if (Store.ImagePath(newFileName).Length > PictureTools.PathLength)
                                    problem = "That name makes the folder path too long for Windows. " +
                                        "Please use a shorter name.";
                                else if (!onlyCapitals && NameInUse(newFileName))
                                {
                                    string numbered = NumberedName(name, Path.GetExtension(fileName));
                                    if (numbered == null)
                                        problem = "That file name is already used. Please choose another.";
                                    else if (Theme.Show(window, "A picture file named \"" + newFileName +
                                            "\" already exists.\n\nUse \"" + numbered + "\" instead?", "Quick Edit",
                                            MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                                    {
                                        newFileName = numbered;
                                        name = Path.GetFileNameWithoutExtension(numbered);
                                        nameBox.Text = name;
                                    }
                                    else
                                    {
                                        nameBox.Focus();
                                        return;
                                    }
                                }
                            }
                            if (problem != null)
                            {
                                Theme.Show(window, problem, "Quick Edit");
                                nameBox.Focus();
                                return;
                            }
                        }
                        bool pixels = pictureChanged();
                        if (!pixels && tag == oldTag && newFileName == fileName)
                        {
                            window.Close();
                            return;
                        }
                        if (pixels)
                        {
                            if (!prepare()) return;
                            FileInfo now = new FileInfo(Store.ImagePath(fileName));
                            if (!now.Exists || now.Length != fileSize || now.LastWriteTimeUtc != fileTime)
                            {
                                Theme.Show(window, "The picture file was changed by another program while " +
                                    "Quick Edit was open. Nothing was saved.\n\nClick Cancel, then open " +
                                    "Quick Edit again.", "Quick Edit");
                                return;
                            }
                            if (Theme.Show(window, "This replaces the tracker's copy of the picture. " +
                                    "Undo Changes cannot reverse it.\n\nSave the edited picture?", "Quick Edit",
                                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                                    MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                                return;
                        }
                        if (SavePicture(fileName, newFileName, pixels ? result : null, tag))
                            window.Close();
                    });

                    FlowLayoutPanel side = new FlowLayoutPanel();
                    side.Dock = DockStyle.Fill;
                    side.FlowDirection = FlowDirection.TopDown;
                    side.WrapContents = false;
                    side.AutoScroll = true;
                    side.Controls.Add(MakeSideHeading("Rotate"));
                    side.Controls.Add(MakeSideRow(left, right));
                    side.Controls.Add(MakeSideHeading("Crop"));
                    side.Controls.Add(MakeSideText("Drag on the picture to draw a box around the part to keep."));
                    side.Controls.Add(MakeSideRow(applyCrop, clearCrop));
                    side.Controls.Add(MakeSideHeading("Resize (keeps the same shape)"));
                    side.Controls.Add(slider);
                    side.Controls.Add(MakeSideRow(picks));
                    side.Controls.Add(dimensions);
                    side.Controls.Add(MakeSideHeading("Image Tag"));
                    side.Controls.Add(tagBox);
                    side.Controls.Add(MakeSideHeading("File name"));
                    side.Controls.Add(nameRow);
                    side.Controls.Add(folderButton);
                    side.Controls.Add(MakeSideHeading("File size"));
                    side.Controls.Add(currentSize);
                    side.Controls.Add(newSize);
                    if (!canChangePicture)
                        side.Controls.Add(MakeSideText("GIF and TIFF pictures can only be tagged and renamed here."));

                    FlowLayoutPanel buttons = MakeRow(reset, save, cancel);
                    buttons.Dock = DockStyle.Bottom;
                    Panel panel = new Panel();
                    panel.Dock = DockStyle.Fill;
                    panel.Controls.Add(side);
                    panel.Controls.Add(buttons);        // added last so it takes the bottom first

                    TableLayoutPanel layout = new TableLayoutPanel();
                    layout.Dock = DockStyle.Fill;
                    layout.Padding = new Padding(8);
                    layout.ColumnCount = 2;
                    layout.RowCount = 1;
                    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                    layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 305f));
                    layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
                    layout.Controls.Add(view, 0, 0);
                    layout.Controls.Add(panel, 1, 0);
                    window.Controls.Add(layout);
                    window.CancelButton = cancel;

                    left.Enabled = right.Enabled = slider.Enabled = canChangePicture;
                    foreach (CheckBox pick in picks) pick.Enabled = canChangePicture;
                    applyCrop.Enabled = clearCrop.Enabled = false;
                    view.SetPicture(working);
                    changed();

                    if (Theme.Dark) Theme.Apply(window);
                    view.BackColor = Theme.Dark ? Theme.Field : SystemColors.ControlDark;
                    slider.BackColor = Theme.Dark ? Theme.Back : SystemColors.Control;
                    window.ShowDialog(this);
                    wait.Stop();
                }
            }
            finally { working.Dispose(); }
        }

        private static Label MakeSideHeading(string text)
        {
            Label label = MakeSideText(text);
            label.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            label.Margin = new Padding(3, 10, 3, 3);
            return label;
        }

        private static Label MakeSideText(string text)
        {
            Label label = new Label();
            label.AutoSize = true;
            label.MaximumSize = new Size(270, 0);
            label.UseMnemonic = false;
            label.Text = text;
            return label;
        }

        private static FlowLayoutPanel MakeSideRow(params Control[] controls)
        {
            FlowLayoutPanel row = new FlowLayoutPanel();
            row.AutoSize = true;
            row.WrapContents = false;
            row.Margin = new Padding(0);
            row.Controls.AddRange(controls);
            return row;
        }

        private static void OpenImageFolder(IWin32Window owner)
        {
            try
            {
                // The ending backslash makes sure Windows treats this as a folder.
                ProcessStartInfo start = new ProcessStartInfo(
                    Store.ImageDir.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar);
                start.UseShellExecute = true;
                Process.Start(start);
            }
            catch (Exception ex)
            {
                Theme.Show(owner, "Could not open the image folder:\n\n" + ex.Message, "Quick Edit");
            }
        }

        // True if a picture file name is already spoken for. Capital letters do not matter.
        private bool NameInUse(string fileName)
        {
            string path = Store.ImagePath(fileName);
            if (File.Exists(path) || Directory.Exists(path)) return true;
            // Also check pictures whose files are missing, and ones added but not yet saved.
            Predicate<string> same = delegate(string other)
            {
                return string.Equals(other, fileName, StringComparison.OrdinalIgnoreCase);
            };
            return editImages.Exists(same) ||
                inventory.Items.Exists(delegate(Item p) { return p.Images.Exists(same); });
        }

        // The first free name of the form "name (1).jpg", or null if none will fit.
        // A name that already ends in a number, such as "name (1)", counts up from it.
        // Longer numbers, such as the year in "name (1983)", are left as part of the name.
        private string NumberedName(string name, string extension)
        {
            int first = 1;
            Match counted = Regex.Match(name, @"^(.*\S) \(([1-9][0-9]{0,2})\)\z");
            if (counted.Success)
            {
                name = counted.Groups[1].Value;
                first = int.Parse(counted.Groups[2].Value, CultureInfo.InvariantCulture) + 1;
            }
            for (int number = first; number < first + 10000; number++)
            {
                string ending = " (" + number + ")";
                int room = PictureTools.NameRoom(Store.ImageDir, extension, ending.Length);
                if (room < 1) return null;
                string candidate = PictureTools.Shorten(name, room) + ending + extension;
                if (!NameInUse(candidate)) return candidate;
            }
            return null;
        }

        // Saves an edited picture, a new tag, a new file name, or any mix of them.
        // "contents" is null when the picture itself has not changed. The old file
        // is removed only after the saved collection points to the new one.
        private bool SavePicture(string oldFile, string newFile, byte[] contents, string tag)
        {
            string oldPath = Store.ImagePath(oldFile), newPath = Store.ImagePath(newFile);
            bool renaming = oldFile != newFile;
            bool lettersOnly = renaming && string.Equals(oldFile, newFile, StringComparison.OrdinalIgnoreCase);
            bool makesNewFile = renaming && !lettersOnly;
            string temp = oldPath + ".tmp";
            bool createdNew = false;

            Item item = current;
            int position = item.Images.IndexOf(oldFile);
            if (position < 0) return false;
            string oldTag = item.TagOf(oldFile);
            OptionList choices = inventory.GetOptions(TagField);
            int choiceCount = choices.Values.Count;

            try
            {
                // Step 1: write the new file completely before changing anything else.
                if (contents != null) File.WriteAllBytes(temp, contents);
                if (makesNewFile)
                {
                    if (contents != null) File.Move(temp, newPath);
                    else File.Copy(oldPath, newPath);      // never overwrites an existing file
                    createdNew = true;
                }

                // Step 2: save the collection with the new name and tag.
                if (renaming || tag != oldTag)
                {
                    item.Images[position] = newFile;
                    item.SetTag(oldFile, "");
                    item.SetTag(newFile, tag);
                    choices.Add(tag);
                    if (!TrySave())
                    {
                        UndoPictureRecord(item, position, oldFile, newFile, oldTag, choices, choiceCount);
                        if (createdNew) Store.DeleteImage(newFile);
                        File.Delete(temp);
                        return false;
                    }
                }

                // Step 3: finish the file work.
                if (makesNewFile) Store.DeleteImage(oldFile);
                else
                {
                    if (contents != null)
                    {
                        try { File.Replace(temp, oldPath, null); }
                        catch (Exception)
                        {
                            // The picture could not be replaced, so put the old details back.
                            UndoPictureRecord(item, position, oldFile, newFile, oldTag, choices, choiceCount);
                            TrySave();
                            throw;
                        }
                    }
                    if (lettersOnly)
                    {
                        // Windows needs a step in between to change only capital letters. If this
                        // fails, the picture is still found, because capitals do not matter to Windows.
                        string between = oldPath + ".renaming";
                        try
                        {
                            File.Move(oldPath, between);
                            File.Move(between, newPath);
                        }
                        catch (IOException)
                        {
                            if (File.Exists(between) && !File.Exists(oldPath)) File.Move(between, oldPath);
                        }
                        catch (UnauthorizedAccessException) { }
                    }
                }
            }
            catch (Exception ex)
            {
                if (createdNew && !item.Images.Contains(newFile)) Store.DeleteImage(newFile);
                try { File.Delete(temp); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                ShowError("The picture changes were not saved:\n\n" + ex.Message);
                return false;
            }

            // Bring the screen up to date. Other unsaved edits to the entry are left alone.
            int shown = editImages.IndexOf(oldFile);
            if (shown >= 0) editImages[shown] = newFile;
            RefreshList();
            RefreshImages();
            foreach (ListViewItem row in imageList.Items)
                if ((string)row.Tag == newFile) row.Selected = true;
            status.Text = "Picture changes saved.";
            return true;
        }

        private static void UndoPictureRecord(Item item, int position, string oldFile, string newFile,
            string oldTag, OptionList choices, int choiceCount)
        {
            item.Images[position] = oldFile;
            item.SetTag(newFile, "");
            item.SetTag(oldFile, oldTag);
            if (choices.Values.Count > choiceCount)
                choices.Values.RemoveRange(choiceCount, choices.Values.Count - choiceCount);
        }
    }
}
