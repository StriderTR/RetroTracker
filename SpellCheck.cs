// Copyright (c) 2026 The Classic Geek. Created using Claude.
// SPDX-License-Identifier: MIT  (see LICENSE.txt)
//
// Spell check for Notes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace RetroTracker
{
    // The built-in word list (words.txt, inside the .exe) plus your own
    // changes, which are kept in data\dictionary.txt.
    public class SpellDictionary
    {
        // Word -> true if it may be offered as a suggestion.
        private static Dictionary<string, bool> builtIn;
        private static HashSet<string> builtInAnyCase;

        private readonly List<string> added = new List<string>();
        private readonly List<string> removed = new List<string>();
        private HashSet<string> addedExact, addedAnyCase, removedAnyCase;

        // Very common words are listed first among equally good suggestions.
        private static readonly HashSet<string> Common = new HashSet<string>((
            "the and for with from this that these those have has had was were are not but you your " +
            "all any can will would should could been being there their they them then than when what " +
            "which where who how about into over under after before only also more most some such " +
            "each other new old use used using need needs one two set box game games disk disks case " +
            "manual cart cartridge console computer system works working tested condition original " +
            "controller joystick power cable adapter monitor drive bought sold shelf separate " +
            "receive received definitely excellent missing included collection necessary until").Split(' '),
            StringComparer.OrdinalIgnoreCase);

        public static string CustomFile
        {
            get { return Path.Combine(Store.DataDir, "dictionary.txt"); }
        }

        public List<string> Added { get { return added; } }
        public List<string> Removed { get { return removed; } }

        public static string Normalize(string word)
        {
            return word.Replace('\u2019', '\'');
        }

        // Read each time, so hand edits to dictionary.txt are picked up.
        public static SpellDictionary Load()
        {
            LoadBuiltIn();
            SpellDictionary d = new SpellDictionary();
            if (File.Exists(CustomFile))
            {
                foreach (string raw in File.ReadAllLines(CustomFile, Encoding.UTF8))
                {
                    string line = Normalize(raw.Trim());
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    if (line.StartsWith("-"))
                    {
                        if (line.Length > 1) d.removed.Add(line.Substring(1).Trim());
                    }
                    else d.added.Add(line);
                }
            }
            d.Index();
            return d;
        }

        private static void LoadBuiltIn()
        {
            if (builtIn != null) return;
            Dictionary<string, bool> words = new Dictionary<string, bool>(StringComparer.Ordinal);
            HashSet<string> anyCase = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (Stream s = typeof(SpellDictionary).Assembly.GetManifestResourceStream("words.txt"))
            using (StreamReader reader = new StreamReader(s, Encoding.UTF8))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.Length == 0) continue;
                    // A leading "!" means: accept the word, but never suggest it.
                    bool suggest = line[0] != '!';
                    string word = suggest ? line : line.Substring(1);
                    words[word] = suggest;
                    anyCase.Add(word);
                }
            }
            builtInAnyCase = anyCase;
            builtIn = words;
        }

        private void Index()
        {
            addedExact = new HashSet<string>(added, StringComparer.Ordinal);
            addedAnyCase = new HashSet<string>(added, StringComparer.OrdinalIgnoreCase);
            removedAnyCase = new HashSet<string>(removed, StringComparer.OrdinalIgnoreCase);
        }

        private bool Listed(string word)
        {
            return builtIn.ContainsKey(word) || addedExact.Contains(word);
        }

        // "resistor" also allows "Resistor" and "RESISTOR", but "Texas" does not allow "texas".
        private bool Accepts(string word)
        {
            if (Listed(word)) return true;
            string lower = word.ToLowerInvariant();
            if (word.Length > 0 && char.IsUpper(word[0]) && word.Substring(1) == lower.Substring(1) &&
                Listed(lower)) return true;
            bool allCapitals = word == word.ToUpperInvariant();
            return allCapitals && (builtInAnyCase.Contains(word) || addedAnyCase.Contains(word));
        }

        public bool IsCorrect(string word)
        {
            word = Normalize(word);
            if (removedAnyCase.Contains(word)) return false;
            if (Accepts(word)) return true;
            // Possessives, such as Sega's.
            if (word.Length > 2 && word.EndsWith("'s", StringComparison.OrdinalIgnoreCase))
                return IsCorrect(word.Substring(0, word.Length - 2));
            return false;
        }

        public void Add(string word)
        {
            word = Normalize(word);
            removed.RemoveAll(delegate(string w) { return string.Equals(w, word, StringComparison.OrdinalIgnoreCase); });
            Index();
            if (!Accepts(word)) added.Add(word);
            Index();
            Save();
        }

        // Returns false if the word was not in the dictionary.
        public bool Remove(string word)
        {
            word = Normalize(word);
            int count = added.RemoveAll(delegate(string w) { return string.Equals(w, word, StringComparison.OrdinalIgnoreCase); });
            Index();
            bool found = count > 0;
            if (builtInAnyCase.Contains(word) && !removedAnyCase.Contains(word))
            {
                removed.Add(word);
                found = true;
            }
            Index();
            if (found) Save();
            return found;
        }

        private void Save()
        {
            List<string> lines = new List<string>();
            lines.Add("# Your spelling dictionary changes, one word per line.");
            lines.Add("# A plain line is a word you added.");
            lines.Add("# A line starting with - is a word to be marked as misspelled.");
            lines.AddRange(added);
            foreach (string w in removed) lines.Add("-" + w);
            Directory.CreateDirectory(Store.DataDir);
            string temp = CustomFile + ".tmp";
            File.WriteAllLines(temp, lines.ToArray(), new UTF8Encoding(true));
            File.Copy(temp, CustomFile, true);
            File.Delete(temp);
        }

        // ---------- Suggestions ----------

        private const double Limit = 2.0;

        public List<string> Suggest(string word)
        {
            word = Normalize(word);
            string lower = word.ToLowerInvariant();
            Dictionary<string, double> scores = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, bool> entry in builtIn)
                if (entry.Value) Consider(scores, lower, entry.Key);
            foreach (string w in added) Consider(scores, lower, w);

            // Two words run together, such as "alot".
            for (int i = 1; i < word.Length; i++)
            {
                string first = word.Substring(0, i), second = word.Substring(i);
                if ((first.Length > 2 || first == "a" || first == "A" || first == "I") && second.Length > 2 &&
                    IsCorrect(first) && IsCorrect(second))
                    scores[first + " " + second] = 1.05;
            }

            List<KeyValuePair<string, double>> ranked = new List<KeyValuePair<string, double>>(scores);
            ranked.Sort(delegate(KeyValuePair<string, double> a, KeyValuePair<string, double> b)
            {
                int c = a.Value.CompareTo(b.Value);
                return c != 0 ? c : string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase);
            });

            List<string> result = new List<string>();
            bool allCapitals = word.Length > 1 && word == word.ToUpperInvariant();
            bool capitalized = word.Length > 0 && char.IsUpper(word[0]);
            foreach (KeyValuePair<string, double> pair in ranked)
            {
                string s = pair.Key;
                if (allCapitals) s = s.ToUpperInvariant();
                else if (capitalized && s == s.ToLowerInvariant())
                    s = char.ToUpperInvariant(s[0]) + s.Substring(1);
                if (s != word && !result.Contains(s)) result.Add(s);
                if (result.Count == 8) break;
            }
            return result;
        }

        private void Consider(Dictionary<string, double> scores, string lower, string candidate)
        {
            if (Math.Abs(candidate.Length - lower.Length) > 2 || removedAnyCase.Contains(candidate)) return;
            string other = candidate.ToLowerInvariant();
            double score = Distance(lower, other);
            if (score > Limit) return;
            if (lower.Length > 0 && other.Length > 0 && lower[0] != other[0]) score += 0.5;
            if (Common.Contains(candidate)) score -= 0.25;
            // Names and abbreviations come after ordinary words of equal closeness.
            if (candidate != other) score += 0.05;
            double old;
            if (!scores.TryGetValue(candidate, out old) || score < old) scores[candidate] = score;
        }

        private static bool IsVowel(char c)
        {
            return "aeiouy".IndexOf(c) >= 0;
        }

        // The cost of adding or leaving out one letter. Doubled letters and
        // apostrophes are common slips, so they cost less.
        private static double GapCost(string s, int i)
        {
            if (s[i] == '\'') return 0.4;
            if ((i > 0 && s[i - 1] == s[i]) || (i + 1 < s.Length && s[i + 1] == s[i])) return 0.6;
            return 1.0;
        }

        // How different two words are, counting swapped neighboring letters.
        private static double Distance(string a, string b)
        {
            double[] before = null;
            double[] previous = new double[b.Length + 1];
            for (int j = 1; j <= b.Length; j++) previous[j] = previous[j - 1] + GapCost(b, j - 1);
            double previousBest = 0;
            for (int i = 1; i <= a.Length; i++)
            {
                double[] row = new double[b.Length + 1];
                row[0] = previous[0] + GapCost(a, i - 1);
                double best = row[0];
                for (int j = 1; j <= b.Length; j++)
                {
                    char x = a[i - 1], y = b[j - 1];
                    double change = x == y ? 0 : (IsVowel(x) && IsVowel(y) ? 0.8 : 1.0);
                    double cost = Math.Min(previous[j - 1] + change,
                        Math.Min(previous[j] + GapCost(a, i - 1), row[j - 1] + GapCost(b, j - 1)));
                    if (i > 1 && j > 1 && x == b[j - 2] && a[i - 2] == y && x != y)
                        cost = Math.Min(cost, before[j - 2] + 0.7);
                    row[j] = cost;
                    if (cost < best) best = cost;
                }
                // Stop early once the words are clearly too different.
                if (best > Limit && previousBest > Limit) return Limit + 1;
                previousBest = best;
                before = previous;
                previous = row;
            }
            return previous[b.Length];
        }

        // ---------- Finding words in text ----------

        private static readonly Regex Addresses = new Regex(
            @"(https?://|www\.)\S+|\S+@\S+|\b[\w\-]+(\.[\w\-]+)*\.(com|net|org|edu|gov|io|co|us|uk|de)\b\S*",
            RegexOptions.IgnoreCase);
        private static readonly Regex Runs = new Regex(@"[\p{L}\p{M}\p{N}_'\u2019\-./]+");
        private static readonly Regex Words = new Regex(@"[\p{L}\p{M}'\u2019]+");

        // Skips web and email addresses, single letters, and anything with a
        // number in it, such as model numbers (CX2600) and sizes (64K).
        public static List<Capture> FindWords(string text)
        {
            string masked = Addresses.Replace(text, delegate(Match m) { return new string(' ', m.Length); });
            List<Capture> found = new List<Capture>();
            foreach (Match run in Runs.Matches(masked))
            {
                if (Regex.IsMatch(run.Value, @"[\p{N}_]")) continue;
                // Search within this run only; positions stay relative to the whole text.
                Match m = Words.Match(masked, run.Index, run.Length);
                while (m.Success && m.Index < run.Index + run.Length)
                {
                    int start = m.Index, end = m.Index + m.Length;
                    // Leave off quote marks around a word.
                    while (start < end && (masked[start] == '\'' || masked[start] == '\u2019')) start++;
                    while (end > start && (masked[end - 1] == '\'' || masked[end - 1] == '\u2019')) end--;
                    if (end - start > 1) found.Add(Words.Match(masked, start, end - start));
                    int next = m.Index + m.Length;
                    int left = run.Index + run.Length - next;
                    if (left <= 0) break;
                    m = Words.Match(masked, next, left);
                }
            }
            return found;
        }
    }

    public partial class MainForm
    {
        // Words chosen with Ignore All are skipped until the program closes.
        private readonly HashSet<string> ignoredWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private void CheckSpelling()
        {
            SpellDictionary dictionary;
            try
            {
                Cursor.Current = Cursors.WaitCursor;
                dictionary = SpellDictionary.Load();
            }
            catch (Exception ex)
            {
                ShowError("Could not open the spelling dictionary:\n\n" + ex.Message);
                return;
            }
            finally { Cursor.Current = Cursors.Default; }

            using (Form window = MakeDialog("Check Spelling", new Size(560, 470), new Size(480, 420)))
            {
                string[] titles = { "Notes" };
                Control[] boxes = { notesBox };
                int field = 0, position = 0;
                Capture word = null;
                bool changed = false;

                Label heading = MakeTextLine();
                TextBox context = new TextBox();
                context.Multiline = true;
                context.ReadOnly = true;
                context.HideSelection = false;      // keeps the word highlighted
                context.ScrollBars = ScrollBars.Vertical;
                context.BackColor = SystemColors.Window;
                context.Dock = DockStyle.Fill;
                Label problem = MakeTextLine();
                TextBox replacement = new TextBox();
                replacement.Dock = DockStyle.Fill;
                ListBox suggestions = new ListBox();
                suggestions.Dock = DockStyle.Fill;
                suggestions.IntegralHeight = false;

                Button change = new Button(), changeAll = new Button(), ignore = new Button(),
                       ignoreAll = new Button(), add = new Button();
                Button[] wordButtons = { change, changeAll, ignore, ignoreAll, add };
                string[] captions = { "Change", "Change All", "Ignore", "Ignore All", "Add to Dictionary" };
                FlowLayoutPanel side = new FlowLayoutPanel();
                side.FlowDirection = FlowDirection.TopDown;
                side.WrapContents = false;
                side.AutoSize = true;
                for (int i = 0; i < wordButtons.Length; i++)
                {
                    wordButtons[i].Text = captions[i];
                    wordButtons[i].Size = new Size(130, 28);
                    side.Controls.Add(wordButtons[i]);
                }

                // Moves to the next word that is not in the dictionary.
                MethodInvoker showNext = delegate
                {
                    word = null;
                    while (field < boxes.Length && word == null)
                    {
                        foreach (Capture c in SpellDictionary.FindWords(boxes[field].Text))
                        {
                            if (c.Index < position || ignoredWords.Contains(c.Value) ||
                                dictionary.IsCorrect(c.Value)) continue;
                            word = c;
                            break;
                        }
                        if (word == null) { field++; position = 0; }
                    }

                    suggestions.Items.Clear();
                    foreach (Button b in wordButtons) b.Enabled = word != null;
                    replacement.Enabled = word != null;
                    if (word == null)
                    {
                        heading.Text = "Spelling check complete.";
                        problem.Text = changed ? "Remember to click Save to keep your changes."
                                               : "No other words to check.";
                        context.Clear();
                        replacement.Clear();
                        return;
                    }
                    heading.Text = "In " + titles[field] + ":";
                    problem.Text = "Not in dictionary:  " + word.Value;
                    context.Text = boxes[field].Text;
                    context.Select(word.Index, word.Length);
                    context.ScrollToCaret();
                    replacement.Text = word.Value;
                    Cursor.Current = Cursors.WaitCursor;
                    foreach (string s in dictionary.Suggest(word.Value)) suggestions.Items.Add(s);
                    Cursor.Current = Cursors.Default;
                    if (suggestions.Items.Count > 0) suggestions.SelectedIndex = 0;
                };

                suggestions.SelectedIndexChanged += delegate
                {
                    if (suggestions.SelectedItem != null) replacement.Text = (string)suggestions.SelectedItem;
                };
                change.Click += delegate
                {
                    string text = Store.Clean(replacement.Text);
                    if (text.Trim().Length == 0) return;
                    string whole = boxes[field].Text;
                    boxes[field].Text = whole.Substring(0, word.Index) + text +
                                        whole.Substring(word.Index + word.Length);
                    position = word.Index + text.Length;
                    changed = true;
                    showNext();
                };
                suggestions.DoubleClick += delegate { if (word != null) change.PerformClick(); };
                changeAll.Click += delegate
                {
                    string text = Store.Clean(replacement.Text);
                    if (text.Trim().Length == 0) return;
                    // This word and every later copy spelled exactly the same way.
                    for (int f = field; f < boxes.Length; f++)
                    {
                        string whole = boxes[f].Text;
                        List<Capture> all = SpellDictionary.FindWords(whole);
                        // Work backwards so earlier positions do not move.
                        for (int i = all.Count - 1; i >= 0; i--)
                        {
                            if (all[i].Value != word.Value || (f == field && all[i].Index < word.Index)) continue;
                            whole = whole.Substring(0, all[i].Index) + text +
                                    whole.Substring(all[i].Index + all[i].Length);
                        }
                        boxes[f].Text = whole;
                    }
                    position = word.Index + text.Length;
                    changed = true;
                    showNext();
                };
                ignore.Click += delegate { position = word.Index + word.Length; showNext(); };
                ignoreAll.Click += delegate { ignoredWords.Add(word.Value); showNext(); };
                add.Click += delegate
                {
                    try { dictionary.Add(word.Value); }
                    catch (Exception ex)
                    {
                        ShowError("Could not save the dictionary:\n\n" + ex.Message);
                        return;
                    }
                    showNext();
                };

                Button edit = MakeButton("Edit Dictionary...", delegate
                {
                    EditDictionary(window, dictionary, word == null ? "" : word.Value);
                    if (word != null) position = word.Index;
                    showNext();
                });
                Button close = MakeButton("Close", delegate { window.Close(); });

                TableLayoutPanel layout = new TableLayoutPanel();
                layout.Dock = DockStyle.Fill;
                layout.Padding = new Padding(8);
                layout.ColumnCount = 2;
                layout.RowCount = 6;
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 45f));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 55f));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.Controls.Add(heading, 0, 0);
                layout.Controls.Add(context, 0, 1);
                layout.SetColumnSpan(context, 2);
                layout.Controls.Add(problem, 0, 2);
                layout.SetColumnSpan(problem, 2);
                layout.Controls.Add(replacement, 0, 3);
                layout.Controls.Add(suggestions, 0, 4);
                layout.Controls.Add(side, 1, 3);
                layout.SetRowSpan(side, 2);
                FlowLayoutPanel bottom = MakeRow(edit, close);
                layout.Controls.Add(bottom, 0, 5);
                layout.SetColumnSpan(bottom, 2);

                window.Controls.Add(layout);
                window.AcceptButton = change;
                window.CancelButton = close;
                window.Shown += delegate { showNext(); };
                if (Theme.Dark) Theme.Apply(window);
                window.ShowDialog(this);
            }
        }

        private void EditDictionary(Form owner, SpellDictionary dictionary, string startWord)
        {
            using (Form window = MakeDialog("Edit Dictionary", new Size(520, 470), new Size(440, 380)))
            {
                TextBox wordBox = new TextBox();
                wordBox.Dock = DockStyle.Fill;
                wordBox.MaxLength = 60;
                Label state = MakeTextLine();
                ListBox addedList = new ListBox(), removedList = new ListBox();
                foreach (ListBox list in new ListBox[] { addedList, removedList })
                {
                    list.Dock = DockStyle.Fill;
                    list.IntegralHeight = false;
                    list.Sorted = true;
                }

                MethodInvoker showState = delegate
                {
                    string w = wordBox.Text.Trim();
                    if (w.Length == 0) state.Text = "Type a word to check, add or remove it.";
                    else state.Text = dictionary.IsCorrect(w)
                        ? "This word is accepted as spelled correctly."
                        : "This word is marked as misspelled.";
                };
                MethodInvoker fill = delegate
                {
                    addedList.Items.Clear();
                    foreach (string w in dictionary.Added) addedList.Items.Add(w);
                    removedList.Items.Clear();
                    foreach (string w in dictionary.Removed) removedList.Items.Add(w);
                    showState();
                };
                wordBox.TextChanged += delegate { showState(); };
                addedList.SelectedIndexChanged += delegate
                {
                    if (addedList.SelectedItem != null) wordBox.Text = (string)addedList.SelectedItem;
                };
                removedList.SelectedIndexChanged += delegate
                {
                    if (removedList.SelectedItem != null) wordBox.Text = (string)removedList.SelectedItem;
                };

                Button addWord = MakeButton("Add Word", delegate
                {
                    string w = wordBox.Text.Trim();
                    if (w.Length < 2 || !Regex.IsMatch(w, @"^[\p{L}\p{M}'\u2019]+$"))
                    {
                        Theme.Show(window, "Enter one word of 2 or more letters.\n\nSpaces, hyphens and numbers " +
                            "are not needed: hyphenated words are checked one part at a time, and anything " +
                            "with a number is skipped.", "Edit Dictionary");
                        return;
                    }
                    if (dictionary.IsCorrect(w))
                    {
                        Theme.Show(window, "That word is already accepted.", "Edit Dictionary");
                        return;
                    }
                    try { dictionary.Add(w); }
                    catch (Exception ex) { ShowError("Could not save the dictionary:\n\n" + ex.Message); }
                    fill();
                });
                Button removeWord = MakeButton("Remove Word", delegate
                {
                    string w = wordBox.Text.Trim();
                    if (w.Length == 0) return;
                    try
                    {
                        if (!dictionary.Remove(w))
                            Theme.Show(window, "That word is not in the dictionary, or has already been removed.",
                                "Edit Dictionary");
                    }
                    catch (Exception ex) { ShowError("Could not save the dictionary:\n\n" + ex.Message); }
                    fill();
                });
                Button license = MakeButton("Dictionary License...", delegate { ShowDictionaryLicense(window); });
                Button close = MakeButton("Close", delegate { window.Close(); });

                TableLayoutPanel layout = new TableLayoutPanel();
                layout.Dock = DockStyle.Fill;
                layout.Padding = new Padding(8);
                layout.ColumnCount = 2;
                layout.RowCount = 6;
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
                for (int i = 0; i < 4; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.Controls.Add(wordBox, 0, 0);
                FlowLayoutPanel actions = MakeRow(addWord, removeWord);
                layout.Controls.Add(actions, 1, 0);
                layout.Controls.Add(state, 0, 1);
                layout.SetColumnSpan(state, 2);
                Label note = MakeTextLine();
                note.Text = "To undo a change, click the word in a list below, then:";
                layout.Controls.Add(note, 0, 2);
                layout.SetColumnSpan(note, 2);
                layout.Controls.Add(MakeLabel("Words you added (Remove Word)"), 0, 3);
                layout.Controls.Add(MakeLabel("Words you removed (Add Word)"), 1, 3);
                layout.Controls.Add(addedList, 0, 4);
                layout.Controls.Add(removedList, 1, 4);
                FlowLayoutPanel bottom = MakeRow(license, close);
                layout.Controls.Add(bottom, 0, 5);
                layout.SetColumnSpan(bottom, 2);

                window.Controls.Add(layout);
                window.AcceptButton = addWord;
                window.CancelButton = close;
                wordBox.Text = startWord;
                fill();
                if (Theme.Dark) Theme.Apply(window);
                window.ShowDialog(owner);
            }
        }

        private void ShowDictionaryLicense(Form owner)
        {
            using (Form window = MakeDialog("Dictionary License", new Size(640, 520), new Size(420, 320)))
            {
                TextBox text = new TextBox();
                text.Multiline = true;
                text.ReadOnly = true;
                text.ScrollBars = ScrollBars.Vertical;
                text.BackColor = SystemColors.Window;
                text.Dock = DockStyle.Fill;
                using (StreamReader reader = new StreamReader(OpenResource("DICTIONARY-LICENSE.txt"), Encoding.UTF8))
                    text.Text = reader.ReadToEnd();
                text.Select(0, 0);
                Button close = MakeButton("Close", delegate { window.Close(); });
                FlowLayoutPanel buttons = MakeRow(close);
                buttons.FlowDirection = FlowDirection.RightToLeft;
                buttons.Dock = DockStyle.Bottom;
                window.Controls.Add(text);
                window.Controls.Add(buttons);
                window.CancelButton = close;
                window.Shown += delegate { close.Focus(); };
                if (Theme.Dark) Theme.Apply(window);
                window.ShowDialog(owner);
            }
        }

        private Form MakeDialog(string title, Size size, Size minimum)
        {
            Form window = new Form();
            window.Text = title;
            window.Icon = Icon;
            window.Font = Font;
            window.ClientSize = size;
            window.MinimumSize = minimum;
            window.StartPosition = FormStartPosition.CenterParent;
            window.MinimizeBox = false;
            window.MaximizeBox = false;
            window.ShowInTaskbar = false;
            return window;
        }

        // A single line of text that stretches across its space.
        private static Label MakeTextLine()
        {
            Label label = new Label();
            label.Dock = DockStyle.Fill;
            label.Height = 22;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.AutoEllipsis = true;
            label.UseMnemonic = false;
            return label;
        }
    }
}
