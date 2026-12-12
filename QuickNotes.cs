// Copyright (c) 2026 The Classic Geek. Created using Claude.
// SPDX-License-Identifier: MIT  (see LICENSE.txt)
//
// Quick Notes: your own saved phrases, added to the Notes box with a few clicks.
// Written for the C# compiler that ships with the .NET Framework (C# 5).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace RetroTracker
{
    public partial class MainForm
    {
        private const int QuickNoteLength = 200;    // longest phrase that can be typed

        // Pick one or more phrases and add them to the end of the notes.
        private void ShowQuickNotes()
        {
            using (Form window = MakeDialog("Quick Notes", new Size(440, 420), new Size(380, 300)))
            {
                Label hint = new Label();
                hint.AutoSize = true;
                hint.MaximumSize = new Size(400, 0);
                hint.Margin = new Padding(3, 3, 3, 8);

                CheckedListBox choices = new CheckedListBox();
                choices.Dock = DockStyle.Fill;
                choices.CheckOnClick = true;        // one click checks or unchecks
                choices.IntegralHeight = false;
                choices.HorizontalScrollbar = true;

                Button insert = MakeButton("Insert", delegate { });
                Button edit = MakeButton("Edit List...", delegate { });
                Button close = MakeButton("Close", delegate { window.Close(); });

                // Shows the saved list, keeping any check marks.
                MethodInvoker fill = delegate
                {
                    List<string> marked = new List<string>();
                    foreach (object phrase in choices.CheckedItems) marked.Add((string)phrase);
                    choices.Items.Clear();
                    foreach (string phrase in inventory.QuickNotes)
                        choices.Items.Add(phrase, marked.Contains(phrase));
                    insert.Enabled = choices.Items.Count > 0;
                    hint.Text = choices.Items.Count > 0
                        ? "Check the phrases you want, then click Insert. They are added to the end of your notes."
                        : "Your list is empty. Click Edit List to add your first phrase.";
                };

                edit.Click += delegate { EditQuickNotes(window); fill(); };
                insert.Click += delegate
                {
                    List<string> picked = new List<string>();
                    foreach (object phrase in choices.CheckedItems) picked.Add((string)phrase);   // in list order
                    if (picked.Count == 0)
                    {
                        Theme.Show(window, "Check at least one phrase first.", "Quick Notes");
                        return;
                    }
                    if (InsertIntoNotes(string.Join(" ", picked.ToArray()))) window.Close();
                };

                TableLayoutPanel layout = new TableLayoutPanel();
                layout.Dock = DockStyle.Fill;
                layout.Padding = new Padding(8);
                layout.ColumnCount = 1;
                layout.RowCount = 3;
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.Controls.Add(hint, 0, 0);
                layout.Controls.Add(choices, 0, 1);
                layout.Controls.Add(MakeRow(insert, edit, close), 0, 2);

                window.Controls.Add(layout);
                window.AcceptButton = insert;
                window.CancelButton = close;
                fill();
                if (Theme.Dark) Theme.Apply(window);
                window.ShowDialog(this);
            }
        }

        // Adds text after what is already in the notes, without changing any of it.
        private bool InsertIntoNotes(string addition)
        {
            string notes = notesBox.Text;
            if (notes.Length > 0 && !char.IsWhiteSpace(notes[notes.Length - 1])) notes += " ";
            notes += addition;
            if (notes.Length > notesBox.MaxLength)
            {
                ShowError("There is not enough room left in the notes for these phrases.");
                return false;
            }
            notesBox.Text = notes;      // marks the entry as changed, like typing
            notesBox.Select(notes.Length, 0);
            notesBox.ScrollToCaret();
            return true;
        }

        // Changes to the list are saved right away.
        private void EditQuickNotes(Form owner)
        {
            using (Form window = MakeDialog("Edit Quick Notes", new Size(500, 450), new Size(440, 360)))
            {
                List<string> phrases = inventory.QuickNotes;

                TextBox phraseBox = new TextBox();
                phraseBox.Dock = DockStyle.Fill;
                phraseBox.MaxLength = QuickNoteLength;
                ListBox list = new ListBox();
                list.Dock = DockStyle.Fill;
                list.IntegralHeight = false;
                list.HorizontalScrollbar = true;

                Label note = new Label();
                note.AutoSize = true;
                note.MaximumSize = new Size(460, 0);
                note.Margin = new Padding(3, 3, 3, 8);
                note.Text = "Type a phrase and click Add. To change one, click it, edit the text, " +
                    "then click Change. Changes are saved right away and do not alter notes you have already written.";

                Button add = MakeButton("Add", delegate { });
                Button change = MakeButton("Change", delegate { });
                Button remove = MakeButton("Remove", delegate { });
                Button up = MakeButton("Move Up", delegate { });
                Button down = MakeButton("Move Down", delegate { });
                Button close = MakeButton("Close", delegate { window.Close(); });

                MethodInvoker setButtons = delegate
                {
                    int i = list.SelectedIndex;
                    change.Enabled = remove.Enabled = i >= 0;
                    up.Enabled = i > 0;
                    down.Enabled = i >= 0 && i < list.Items.Count - 1;
                };
                Action<int> fill = delegate(int selected)
                {
                    list.Items.Clear();
                    foreach (string phrase in phrases) list.Items.Add(phrase);
                    if (selected >= 0 && selected < list.Items.Count) list.SelectedIndex = selected;
                    setButtons();
                };
                list.SelectedIndexChanged += delegate
                {
                    if (list.SelectedItem != null) phraseBox.Text = (string)list.SelectedItem;
                    setButtons();
                };

                // Returns the typed phrase, or null if it cannot be used.
                // "replacing" is the position being changed, or -1 for a new phrase.
                Func<int, string> typed = delegate(int replacing)
                {
                    string text = Store.Clean(phraseBox.Text.Trim());
                    if (text.Length == 0) return null;
                    for (int i = 0; i < phrases.Count; i++)
                        if (i != replacing && string.Equals(phrases[i], text, StringComparison.CurrentCultureIgnoreCase))
                        {
                            Theme.Show(window, "That phrase is already in the list.", "Edit Quick Notes");
                            return null;
                        }
                    return text;
                };

                add.Click += delegate
                {
                    string text = typed(-1);
                    if (text != null)
                    {
                        phrases.Add(text);
                        if (!TrySave()) phrases.RemoveAt(phrases.Count - 1);
                        else
                        {
                            fill(-1);
                            list.TopIndex = list.Items.Count - 1;     // show the new phrase
                            phraseBox.Clear();
                        }
                    }
                    phraseBox.Focus();
                };
                change.Click += delegate
                {
                    int i = list.SelectedIndex;
                    if (i < 0) return;
                    string text = typed(i);
                    if (text == null) return;
                    string old = phrases[i];
                    phrases[i] = text;
                    if (!TrySave()) phrases[i] = old;
                    fill(i);
                };
                remove.Click += delegate
                {
                    int i = list.SelectedIndex;
                    if (i < 0) return;
                    string old = phrases[i];
                    phrases.RemoveAt(i);
                    if (!TrySave()) phrases.Insert(i, old);
                    else phraseBox.Clear();
                    fill(-1);
                };
                Action<int> move = delegate(int step)
                {
                    int i = list.SelectedIndex, j = i + step;
                    if (i < 0 || j < 0 || j >= phrases.Count) return;
                    string first = phrases[i], second = phrases[j];
                    phrases[i] = second;
                    phrases[j] = first;
                    if (!TrySave())
                    {
                        phrases[i] = first;
                        phrases[j] = second;
                        fill(i);
                    }
                    else fill(j);
                };
                up.Click += delegate { move(-1); };
                down.Click += delegate { move(1); };

                TableLayoutPanel layout = new TableLayoutPanel();
                layout.Dock = DockStyle.Fill;
                layout.Padding = new Padding(8);
                layout.ColumnCount = 2;
                layout.RowCount = 4;
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.Controls.Add(note, 0, 0);
                layout.SetColumnSpan(note, 2);
                layout.Controls.Add(phraseBox, 0, 1);
                layout.Controls.Add(add, 1, 1);
                layout.Controls.Add(list, 0, 2);
                FlowLayoutPanel side = new FlowLayoutPanel();
                side.FlowDirection = FlowDirection.TopDown;
                side.WrapContents = false;
                side.AutoSize = true;
                side.Margin = new Padding(0);
                side.Controls.AddRange(new Control[] { change, remove, up, down });
                layout.Controls.Add(side, 1, 2);
                FlowLayoutPanel bottom = MakeRow(close);
                bottom.FlowDirection = FlowDirection.RightToLeft;
                layout.Controls.Add(bottom, 0, 3);
                layout.SetColumnSpan(bottom, 2);

                window.Controls.Add(layout);
                window.AcceptButton = add;          // Enter adds the typed phrase
                window.CancelButton = close;
                window.Shown += delegate { phraseBox.Focus(); };
                fill(-1);
                if (Theme.Dark) Theme.Apply(window);
                window.ShowDialog(owner);
            }
        }
    }
}
