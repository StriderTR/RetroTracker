// Copyright (c) 2026 The Classic Geek. Created using Claude.
// SPDX-License-Identifier: MIT  (see LICENSE.txt)
//
// The optional Dark Mode. All of its colors are listed at the top of this file.
// Written for the C# compiler that ships with the .NET Framework (C# 5).
using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace RetroTracker
{
    public static class Theme
    {
        // ---------- Dark colors ----------
        public static readonly Color Back = Color.FromArgb(32, 34, 37);          // window background
        public static readonly Color Field = Color.FromArgb(46, 49, 54);         // boxes and lists
        public static readonly Color Surface = Color.FromArgb(58, 62, 68);       // buttons and headings
        public static readonly Color Hover = Color.FromArgb(72, 77, 84);
        public static readonly Color Pressed = Color.FromArgb(86, 92, 100);
        public static readonly Color Border = Color.FromArgb(100, 105, 114);
        public static readonly Color Ink = Color.FromArgb(220, 221, 222);        // text
        public static readonly Color DimInk = Color.FromArgb(135, 140, 148);     // unavailable text

        public static bool Dark;

        // Kept beside the program, so restoring a backup leaves your choice alone.
        private static string SettingFile
        {
            get { return Path.Combine(Application.StartupPath, "theme.txt"); }
        }

        public static void Load()
        {
            try
            {
                Dark = File.Exists(SettingFile) &&
                    File.ReadAllText(SettingFile).Trim().Equals("dark", StringComparison.OrdinalIgnoreCase);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public static void Save()
        {
            // If this cannot be saved, the program still works; only the choice is forgotten.
            try { File.WriteAllText(SettingFile, Dark ? "dark" : "light"); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // ---------- Applying colors ----------

        // Colors a window and everything in it. In light mode, only call this
        // for a window that is being switched back from dark.
        public static void Apply(Control c)
        {
            if (c is Form || c is Panel || c is SplitContainer)    // includes the layout panels
            {
                if (Dark)
                {
                    c.BackColor = c is SplitContainer ? Surface : Back;
                    c.ForeColor = Ink;
                }
                else
                {
                    c.ResetBackColor();
                    c.ResetForeColor();
                }
            }

            Button button = c as Button;
            if (button != null) StyleButton(button);

            TextBox textBox = c as TextBox;
            if (textBox != null)
            {
                textBox.BorderStyle = Dark ? BorderStyle.FixedSingle : BorderStyle.Fixed3D;
                SetInputColors(textBox);
            }

            RichTextBox richText = c as RichTextBox;
            if (richText != null) SetInputColors(richText);

            ComboBox combo = c as ComboBox;
            if (combo != null)
            {
                combo.FlatStyle = Dark ? FlatStyle.Flat : FlatStyle.Standard;
                SetInputColors(combo);
            }

            ListBox listBox = c as ListBox;
            if (listBox != null)
            {
                listBox.BorderStyle = Dark ? BorderStyle.FixedSingle : BorderStyle.Fixed3D;
                SetInputColors(listBox);
            }

            ListView listView = c as ListView;
            if (listView != null)
            {
                listView.BorderStyle = Dark ? BorderStyle.FixedSingle : BorderStyle.Fixed3D;
                SetInputColors(listView);
                // Column headings have to be drawn by the program to be dark.
                if (listView.View == View.Details) listView.OwnerDraw = Dark;
            }

            NumericUpDown number = c as NumericUpDown;
            if (number != null)
            {
                number.BorderStyle = Dark ? BorderStyle.FixedSingle : BorderStyle.Fixed3D;
                SetInputColors(number);
            }

            StatusStrip strip = c as StatusStrip;
            if (strip != null)
            {
                strip.BackColor = Dark ? Back : SystemColors.Control;
                strip.ForeColor = Dark ? Ink : SystemColors.ControlText;
                foreach (ToolStripItem item in strip.Items) item.ForeColor = strip.ForeColor;
            }

            if (c is DateTimePicker) c.Invalidate();

            // Title bars and scrollbars belong to Windows and need the control to exist first.
            c.HandleCreated -= OnHandleCreated;
            c.HandleCreated += OnHandleCreated;
            if (c.IsHandleCreated) ApplyWindowsParts(c);

            // The number box looks after its own inner parts.
            if (number == null)
                foreach (Control child in c.Controls) Apply(child);

        }

        private static void SetInputColors(Control c)
        {
            c.BackColor = Dark ? Field : SystemColors.Window;
            c.ForeColor = Dark ? Ink : SystemColors.WindowText;
        }

        private static void StyleButton(Button b)
        {
            b.Paint -= PaintUnavailableButton;
            if (Dark)
            {
                b.FlatStyle = FlatStyle.Flat;
                b.BackColor = Surface;
                b.ForeColor = Ink;
                b.FlatAppearance.BorderColor = Border;
                b.FlatAppearance.MouseOverBackColor = Hover;
                b.FlatAppearance.MouseDownBackColor = Pressed;
                b.Paint += PaintUnavailableButton;
            }
            else
            {
                b.FlatStyle = FlatStyle.Standard;
                b.ResetForeColor();
                b.ResetBackColor();
                b.UseVisualStyleBackColor = true;
            }
        }

        // Windows draws unavailable button text too faintly to see on a dark background.
        private static void PaintUnavailableButton(object sender, PaintEventArgs e)
        {
            Button b = (Button)sender;
            if (b.Enabled || !Dark) return;
            Rectangle area = b.ClientRectangle;
            using (SolidBrush fill = new SolidBrush(Back))
                e.Graphics.FillRectangle(fill, area);
            using (Pen edge = new Pen(Surface))
                e.Graphics.DrawRectangle(edge, 0, 0, area.Width - 1, area.Height - 1);
            TextRenderer.DrawText(e.Graphics, b.Text, b.Font, area, DimInk,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        // ---------- Column headings ----------

        // Used by a list only while its OwnerDraw setting is on (Dark Mode).
        public static void DrawHeading(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            using (SolidBrush fill = new SolidBrush(Surface))
                e.Graphics.FillRectangle(fill, e.Bounds);
            using (Pen edge = new Pen(Border))
            {
                e.Graphics.DrawLine(edge, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom - 1);
                e.Graphics.DrawLine(edge, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right - 1, e.Bounds.Bottom - 1);
            }
            Rectangle text = e.Bounds;
            text.Inflate(-5, 0);
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            if (e.Header.TextAlign == HorizontalAlignment.Right) flags |= TextFormatFlags.Right;
            else if (e.Header.TextAlign == HorizontalAlignment.Center) flags |= TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(e.Graphics, e.Header.Text, e.Font, text, Ink, flags);
        }

        // Colors the empty heading space to the right of the last column.
        private class HeadingFiller : NativeWindow
        {
            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg != WM_PAINT || !Dark) return;
                RECT area;
                if (!GetClientRect(Handle, out area)) return;
                int count = SendMessage(Handle, HDM_GETITEMCOUNT, IntPtr.Zero, IntPtr.Zero).ToInt32();
                int used = 0;
                for (int i = 0; i < count; i++)
                {
                    RECT item = new RECT();
                    SendMessage(Handle, HDM_GETITEMRECT, new IntPtr(i), ref item);
                    used = Math.Max(used, item.Right);
                }
                if (used >= area.Right) return;
                using (Graphics g = Graphics.FromHwnd(Handle))
                using (SolidBrush fill = new SolidBrush(Surface))
                    g.FillRectangle(fill, used, 0, area.Right - used, area.Bottom);
            }
        }

        private static HeadingFiller headingFiller;     // the main list is the only one with headings

        // ---------- Parts drawn by Windows ----------

        private const int WM_PAINT = 0x000F;
        private const int LVM_GETHEADER = 0x101F;
        private const int HDM_GETITEMCOUNT = 0x1200;
        private const int HDM_GETITEMRECT = 0x1207;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, IntPtr l);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, ref RECT l);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr window, out RECT area);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int cx, int cy, uint flags);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr window, string appName, string idList);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        private static void OnHandleCreated(object sender, EventArgs e)
        {
            ApplyWindowsParts((Control)sender);
        }

        // These are extras. A version of Windows that lacks one simply keeps its normal look.
        private static void ApplyWindowsParts(Control c)
        {
            try
            {
                if (c is Form)
                {
                    int on = Dark ? 1 : 0;
                    // 20 is the current setting number; some Windows 10 versions used 19.
                    if (DwmSetWindowAttribute(c.Handle, 20, ref on, 4) != 0)
                        DwmSetWindowAttribute(c.Handle, 19, ref on, 4);
                    // Redraw the frame: no moving, resizing or reordering.
                    SetWindowPos(c.Handle, IntPtr.Zero, 0, 0, 0, 0, 0x37);
                }
                else if (c is ListView || c is ListBox || c is TextBox || c is RichTextBox || c is Panel)
                {
                    // Dark scrollbars where Windows supports them.
                    SetWindowTheme(c.Handle, Dark ? "DarkMode_Explorer" : null, null);
                }

                ListView list = c as ListView;
                if (list != null && list.View == View.Details)
                {
                    IntPtr heading = SendMessage(list.Handle, LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);
                    if (heading != IntPtr.Zero)
                    {
                        if (headingFiller == null || headingFiller.Handle != heading)
                        {
                            headingFiller = new HeadingFiller();
                            headingFiller.AssignHandle(heading);
                        }
                        list.Invalidate(true);
                    }
                }
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }

        // ---------- Pop-up messages ----------

        // These work like MessageBox.Show. Light mode uses the normal Windows box.
        public static DialogResult Show(IWin32Window owner, string text, string caption)
        {
            return Show(owner, text, caption, MessageBoxButtons.OK, MessageBoxIcon.None);
        }

        public static DialogResult Show(IWin32Window owner, string text, string caption,
            MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            return Show(owner, text, caption, buttons, icon, MessageBoxDefaultButton.Button1);
        }

        // The dark box handles OK, Yes/No and Yes/No/Cancel, which are all this program uses.
        public static DialogResult Show(IWin32Window owner, string text, string caption,
            MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton defaultButton)
        {
            if (!Dark) return MessageBox.Show(owner, text, caption, buttons, icon, defaultButton);

            string[] captions;
            DialogResult[] results;
            if (buttons == MessageBoxButtons.YesNo)
            {
                captions = new string[] { "Yes", "No" };
                results = new DialogResult[] { DialogResult.Yes, DialogResult.No };
            }
            else if (buttons == MessageBoxButtons.YesNoCancel)
            {
                captions = new string[] { "Yes", "No", "Cancel" };
                results = new DialogResult[] { DialogResult.Yes, DialogResult.No, DialogResult.Cancel };
            }
            else
            {
                captions = new string[] { "OK" };
                results = new DialogResult[] { DialogResult.OK };
            }

            Form front = Form.ActiveForm;
            using (Form window = new Form())
            using (Font font = new Font("Segoe UI", 9f))
            {
                window.Text = caption;
                window.Font = font;
                window.FormBorderStyle = FormBorderStyle.FixedDialog;
                window.MinimizeBox = false;
                window.MaximizeBox = false;
                window.ShowIcon = false;
                window.ShowInTaskbar = false;
                window.StartPosition = FormStartPosition.CenterParent;
                window.AutoSize = true;
                window.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                // As in Windows, a Yes/No question must be answered with one of its buttons.
                window.ControlBox = buttons != MessageBoxButtons.YesNo;

                TableLayoutPanel layout = new TableLayoutPanel();
                layout.AutoSize = true;
                layout.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                layout.Padding = new Padding(14);
                layout.ColumnCount = 2;
                layout.RowCount = 2;

                PictureBox picture = null;
                Icon symbol = icon == MessageBoxIcon.Warning ? SystemIcons.Warning
                    : icon == MessageBoxIcon.Error ? SystemIcons.Error
                    : icon == MessageBoxIcon.Question ? SystemIcons.Question
                    : icon == MessageBoxIcon.Information ? SystemIcons.Information : null;
                if (symbol != null)
                {
                    picture = new PictureBox();
                    picture.Image = symbol.ToBitmap();
                    picture.SizeMode = PictureBoxSizeMode.AutoSize;
                    picture.Margin = new Padding(3, 3, 14, 3);
                    layout.Controls.Add(picture, 0, 0);
                }

                Label message = new Label();
                message.UseCompatibleTextRendering = true;      // also wraps long folder names
                message.UseMnemonic = false;
                message.AutoSize = true;
                message.MaximumSize = new Size(430, 0);
                message.MinimumSize = new Size(260, 0);
                message.Margin = new Padding(3, 6, 3, 16);
                message.Text = text;
                layout.Controls.Add(message, 1, 0);

                FlowLayoutPanel row = new FlowLayoutPanel();
                row.AutoSize = true;
                row.WrapContents = false;
                row.Anchor = AnchorStyles.Right;
                Button[] made = new Button[captions.Length];
                for (int i = 0; i < captions.Length; i++)
                {
                    made[i] = new Button();
                    made[i].Text = captions[i];
                    made[i].Size = new Size(84, 28);
                    made[i].DialogResult = results[i];
                    row.Controls.Add(made[i]);
                }
                layout.Controls.Add(row, 0, 1);
                layout.SetColumnSpan(row, 2);
                window.Controls.Add(layout);

                int chosen = defaultButton == MessageBoxDefaultButton.Button2 && made.Length > 1 ? 1 : 0;
                window.AcceptButton = made[chosen];
                if (buttons == MessageBoxButtons.OK) window.CancelButton = made[0];
                else if (buttons == MessageBoxButtons.YesNoCancel) window.CancelButton = made[2];
                window.Shown += delegate { made[chosen].Focus(); };

                // Ctrl+C copies the message, as it does in a Windows message box.
                window.KeyPreview = true;
                window.KeyDown += delegate(object s, KeyEventArgs e)
                {
                    if (e.Control && e.KeyCode == Keys.C)
                        try { Clipboard.SetText(text); }
                        catch (ExternalException) { }
                };

                Apply(window);
                DialogResult result = window.ShowDialog(front ?? owner);
                if (picture != null) picture.Image.Dispose();
                if (buttons == MessageBoxButtons.OK) return DialogResult.OK;
                return result;
            }
        }
    }

    // A normal Windows date box that can also be drawn dark. While you are using it,
    // Windows draws it in its usual light colors, so you can see which part you are editing.
    public class ThemedDateBox : DateTimePicker
    {
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x000F && Theme.Dark && !Focused) PaintDark();     // WM_PAINT
        }

        private void PaintDark()
        {
            using (Graphics g = Graphics.FromHwnd(Handle))
            {
                Rectangle area = ClientRectangle;
                using (SolidBrush fill = new SolidBrush(Theme.Field))
                    g.FillRectangle(fill, area);
                using (Pen edge = new Pen(Theme.Border))
                    g.DrawRectangle(edge, 0, 0, area.Width - 1, area.Height - 1);

                int unit = Math.Max(11, area.Height * 3 / 5);       // grows with larger text
                Rectangle check = new Rectangle(4, (area.Height - unit) / 2, unit, unit);
                using (Pen edge = new Pen(Theme.DimInk))
                    g.DrawRectangle(edge, check);
                if (Checked)
                    using (Pen tick = new Pen(Theme.Ink, 2f))
                        g.DrawLines(tick, new Point[]
                        {
                            new Point(check.Left + 3, check.Top + unit / 2),
                            new Point(check.Left + unit * 2 / 5, check.Bottom - 3),
                            new Point(check.Right - 2, check.Top + 3)
                        });

                Rectangle text = new Rectangle(check.Right + 6, 0, Math.Max(0, area.Width - check.Right - 30), area.Height);
                string date = Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                TextRenderer.DrawText(g, date, Font, text, Checked ? Theme.Ink : Theme.DimInk,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);

                // The arrow that opens the calendar.
                int x = area.Width - 14, y = area.Height / 2 - 2;
                using (SolidBrush arrow = new SolidBrush(Theme.Ink))
                    g.FillPolygon(arrow, new Point[] { new Point(x - 4, y), new Point(x + 5, y), new Point(x, y + 5) });
            }
        }

        // Windows can repaint parts of the box as the mouse moves over it, so redraw it all.
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Theme.Dark && !Focused) Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (Theme.Dark) Invalidate();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        protected override void OnValueChanged(EventArgs e)
        {
            base.OnValueChanged(e);
            Invalidate();
        }
    }

    // Colors for the right-click menu in Dark Mode.
    public class DarkMenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Field; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Field; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Field; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Field; } }
        public override Color MenuBorder { get { return Theme.Border; } }
        public override Color MenuItemBorder { get { return Theme.Border; } }
        public override Color MenuItemSelected { get { return Theme.Hover; } }
    }
}
