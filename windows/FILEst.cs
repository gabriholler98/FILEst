using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace FILEst
{
    internal sealed class FileListEntry
    {
        public string Directory { get; private set; }
        private string name;
        private bool isFolder;

        public string DisplayName(bool includeExtension)
        {
            return isFolder || includeExtension ? name : FileList.WithoutExtension(name);
        }

        public static FileListEntry FromPath(string path)
        {
            if (System.IO.Directory.Exists(path)) return FromInfo(new DirectoryInfo(path));
            return File.Exists(path) ? FromInfo(new FileInfo(path)) : null;
        }

        public static FileListEntry FromInfo(FileSystemInfo info)
        {
            var folder = info as DirectoryInfo;
            if (folder != null)
            {
                return new FileListEntry {
                    Directory = folder.Parent == null ? folder.FullName : folder.Parent.FullName,
                    name = FileList.FolderName(folder),
                    isFolder = true
                };
            }

            var file = (FileInfo)info;
            return new FileListEntry { Directory = file.DirectoryName, name = file.Name };
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new FileListWindow());
        }
    }

    internal static class FileList
    {
        private static readonly string[] CompoundExtensions = {
            ".tar.gz", ".tar.bz2", ".tar.xz", ".tar.zst", ".tar.lz", ".tar.lz4",
            ".tar.lzma", ".tar.br", ".tar.z", ".nii.gz", ".svg.gz", ".fastq.gz", ".vcf.gz"
        };

        public static string WithoutExtension(string name)
        {
            foreach (string extension in CompoundExtensions)
            {
                if (name.Length > extension.Length && name.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
                    return name.Substring(0, name.Length - extension.Length);
            }

            int dot = name.LastIndexOf('.');
            if (dot <= 0) return name;

            string suffix = name.Substring(dot + 1);
            if (!Regex.IsMatch(suffix, @"\A[a-zA-Z0-9][a-zA-Z0-9_+~\-]*\z") ||
                !Regex.IsMatch(suffix, "[a-zA-Z]")) return name;
            return name.Substring(0, dot);
        }

        public static string CreateInFolder(string directory, string contents)
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(contents + Environment.NewLine);
            string folderName = FolderName(new DirectoryInfo(directory));
            for (int number = 1; ; number++)
            {
                string suffix = number == 1 ? ".txt" : " (" + number + ").txt";
                const string prefix = "FILEst - ";
                int limit = 255 - prefix.Length - suffix.Length;
                if (folderName.Length > limit && Char.IsHighSurrogate(folderName[limit - 1])) limit--;
                string name = prefix + folderName.Substring(0, Math.Min(folderName.Length, limit)) + suffix;
                string path = Path.Combine(directory, name);
                if (Directory.Exists(path)) continue;

                FileStream stream;
                try { stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None); }
                catch (IOException)
                {
                    if (File.Exists(path) || Directory.Exists(path)) continue;
                    throw;
                }

                try
                {
                    using (stream) stream.Write(bytes, 0, bytes.Length);
                    return path;
                }
                catch (IOException)
                {
                    try { File.Delete(path); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    throw;
                }
            }
        }

        public static string FolderName(DirectoryInfo directory)
        {
            return directory.Name.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar, ':');
        }
    }

    internal sealed class FileListWindow : Form
    {
        private static readonly Color Background = Color.FromArgb(243, 247, 244);
        private static readonly Color Green = Color.FromArgb(24, 89, 65);
        private static readonly Color Ink = Color.FromArgb(24, 43, 35);
        private static readonly Color Muted = Color.FromArgb(80, 103, 91);
        private static readonly Color SoftGreen = Color.FromArgb(234, 244, 237);
        private static readonly Color Line = Color.FromArgb(207, 222, 214);

        private readonly TextBox list;
        private readonly Label count;
        private readonly Label status;
        private readonly Button copyButton;
        private readonly Button clearButton;
        private readonly Button dropArea;
        private readonly CheckBox includeExtensions;
        private readonly Button createTxt;
        private readonly Dictionary<string, string> savedLists = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private FileListEntry[] entries = new FileListEntry[0];
        private string lastFolder = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        private string clipboardStatus;

        public FileListWindow()
        {
            Text = "FILEst";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(790, 535);
            MinimumSize = new Size(735, 495);
            BackColor = Background;
            ForeColor = Ink;
            Font = AppTypography.Create(11);
            AutoScaleMode = AutoScaleMode.Font;
            var displayFont = AppTypography.Create(13, FontStyle.Bold);

            var frame = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24, 16, 24, 10), ColumnCount = 1, RowCount = 4 };
            frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            frame.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            frame.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            frame.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            frame.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
            Controls.Add(frame);

            var brand = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0) };
            brand.Controls.Add(new PictureBox { Image = Icon.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(34, 34), Margin = new Padding(0, 1, 9, 0) });
            brand.Controls.Add(new Label { Text = "FILEst", AutoSize = true, ForeColor = Ink, Font = AppTypography.Create(19, FontStyle.Bold), Margin = new Padding(0, 1, 0, 0) });
            frame.Controls.Add(brand, 0, 0);

            var source = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0, 0, 0, 10) };
            source.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            source.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
            source.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var pathLabel = new Label { Text = "Incolla il percorso della cartella", AutoSize = true, Margin = new Padding(0), ForeColor = Muted };
            source.Controls.Add(pathLabel, 0, 0);
            var pathSurface = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(10, 5, 10, 0), BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0) };
            var folderPath = new FolderPathBox { AccessibleName = "Percorso della cartella", Name = "FolderPath", Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, BackColor = Color.White, ForeColor = Ink };
            folderPath.PathSubmitted += delegate { ImportFolderContents(folderPath.Text); };
            pathSurface.Controls.Add(folderPath);
            source.Controls.Add(pathSurface, 0, 1);
            frame.Controls.Add(source, 0, 1);

            var workspace = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
            frame.Controls.Add(workspace, 0, 2);
            dropArea = new Button { Text = "Trascina qui file e cartelle\r\n\r\nSeleziona file e cartelle…", AccessibleName = "Seleziona file e cartelle", AccessibleDescription = "Puoi anche trascinare file e cartelle qui.", BackColor = SoftGreen, ForeColor = Green, Font = displayFont, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, UseVisualStyleBackColor = false };
            dropArea.FlatAppearance.BorderColor = Line;
            dropArea.FlatAppearance.MouseOverBackColor = Color.FromArgb(223, 240, 229);
            dropArea.Click += SelectFiles;
            workspace.Controls.Add(dropArea);

            var output = new TableLayoutPanel { BackColor = Color.White, ColumnCount = 1, RowCount = 4, Padding = new Padding(12), Margin = new Padding(0) };
            output.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            output.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            output.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            output.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
            output.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            workspace.Controls.Add(output);
            EventHandler resizeTiles = delegate {
                const int gap = 12;
                int length = Math.Max(0, Math.Min((workspace.ClientSize.Width - gap) / 2, workspace.ClientSize.Height));
                int left = (workspace.ClientSize.Width - length * 2 - gap) / 2;
                dropArea.SetBounds(left, 0, length, length);
                output.SetBounds(left + length + gap, 0, length, length);
            };
            workspace.Resize += resizeTiles;
            resizeTiles(workspace, EventArgs.Empty);

            var listHeading = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
            count = new Label { Text = "0 elementi", Dock = DockStyle.Right, TextAlign = ContentAlignment.TopRight, ForeColor = Muted, Width = 100 };
            listHeading.Controls.Add(count);
            listHeading.Controls.Add(new Label { Text = "Elenco nomi", Dock = DockStyle.Left, Font = displayFont, Width = 150 });
            output.Controls.Add(listHeading, 0, 0);

            var listSurface = new Panel { Dock = DockStyle.Fill, BackColor = Background, Padding = new Padding(10, 8, 6, 7), Margin = new Padding(0) };
            list = new TextBox { AccessibleName = "Elenco dei nomi di file e cartelle", Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, ForeColor = Ink, BackColor = Background, BorderStyle = BorderStyle.None, Margin = new Padding(0) };
            listSurface.Controls.Add(list);
            output.Controls.Add(listSurface, 0, 1);

            var options = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0), Padding = new Padding(0, 9, 0, 0) };
            includeExtensions = new CheckBox { Text = "Includi le estensioni dei file", AutoSize = true, Margin = new Padding(0, 0, 19, 0) };
            includeExtensions.CheckedChanged += delegate {
                if (entries.Length > 0) RefreshList();
            };
            options.Controls.Add(includeExtensions);

            output.Controls.Add(options, 0, 2);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = new Padding(0) };
            createTxt = CreateButton("Crea file TXT", true);
            createTxt.Click += delegate { SaveTxt(); };
            copyButton = CreateButton("Copia", false);
            clearButton = CreateButton("Svuota", false);
            createTxt.Enabled = copyButton.Enabled = clearButton.Enabled = false;
            copyButton.Click += delegate {
                if (CopyList()) SetStatus("Copiato negli appunti");
                else SetStatus("Gli appunti sono occupati. Riprova oppure seleziona l’elenco e premi Ctrl+C.");
            };
            clearButton.Click += delegate {
                ClearEntries();
                SetStatus(String.Empty);
                folderPath.Focus();
            };
            actions.Controls.Add(createTxt);
            actions.Controls.Add(copyButton);
            actions.Controls.Add(clearButton);
            output.Controls.Add(actions, 0, 3);

            status = new Label { Dock = DockStyle.Fill, ForeColor = Muted, Margin = new Padding(0, 8, 0, 0), AutoEllipsis = true };
            frame.Controls.Add(status, 0, 3);
            RegisterDrop(this);
            ActiveControl = folderPath;
        }

        private static Button CreateButton(string text, bool primary)
        {
            var button = new Button { Text = text, AutoSize = true, MinimumSize = new Size(68, 35), Padding = new Padding(8, 0, 8, 0), Margin = new Padding(0, 0, 6, 4), FlatStyle = FlatStyle.Flat, ForeColor = primary ? Color.White : Green, BackColor = primary ? Green : Color.White, Cursor = Cursors.Hand, UseVisualStyleBackColor = false };
            button.FlatAppearance.BorderColor = primary ? Green : Line;
            button.EnabledChanged += delegate {
                button.ForeColor = button.Enabled && primary ? Color.White : Green;
                button.BackColor = !button.Enabled ? Background : primary ? Green : Color.White;
                button.FlatAppearance.BorderColor = button.Enabled && primary ? Green : Line;
            };
            return button;
        }

        private void SelectFiles(object sender, EventArgs eventArgs)
        {
            using (var picker = new EntryPicker(lastFolder, Icon, Font))
            {
                if (picker.ShowDialog(this) == DialogResult.OK) ImportFiles(picker.SelectedPaths);
            }
        }

        private void RegisterDrop(Control control)
        {
            control.AllowDrop = true;
            control.DragEnter += delegate(object sender, DragEventArgs drag) {
                if (!drag.Data.GetDataPresent(DataFormats.FileDrop)) return;
                drag.Effect = DragDropEffects.Copy;
                dropArea.BackColor = Color.FromArgb(214, 235, 215);
            };
            control.DragLeave += delegate { dropArea.BackColor = SoftGreen; };
            control.DragDrop += delegate(object sender, DragEventArgs drag) {
                dropArea.BackColor = SoftGreen;
                var paths = drag.Data.GetData(DataFormats.FileDrop) as string[];
                if (paths != null) ImportFiles(paths);
            };
            foreach (Control child in control.Controls) RegisterDrop(child);
        }

        private void ImportFiles(IEnumerable<string> paths)
        {
            var imported = paths.Distinct(StringComparer.OrdinalIgnoreCase).Select(FileListEntry.FromPath)
                .Where(entry => entry != null).ToArray();
            if (imported.Length == 0)
            {
                SetStatus("Trascina o seleziona i file e le cartelle da elencare.");
                return;
            }

            SetEntries(imported);
        }

        private void ImportFolderContents(string path)
        {
            try
            {
                string folderPath = path.Trim().Trim('"');
                if (folderPath.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
                {
                    Uri uri;
                    if (Uri.TryCreate(folderPath, UriKind.Absolute, out uri) && uri.IsFile) folderPath = uri.LocalPath;
                }
                if (folderPath.Length < 3 || !Path.IsPathRooted(folderPath) ||
                    !(folderPath.StartsWith("\\\\", StringComparison.Ordinal) || folderPath[1] == ':' &&
                      (folderPath[2] == Path.DirectorySeparatorChar || folderPath[2] == Path.AltDirectorySeparatorChar)))
                {
                    SetStatus("Incolla il percorso completo di una cartella.");
                    return;
                }

                var folder = new DirectoryInfo(folderPath);
                var imported = folder.EnumerateFileSystemInfos().OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(FileListEntry.FromInfo).ToArray();
                if (imported.Length == 0)
                {
                    ClearEntries();
                    SetStatus("La cartella è vuota.");
                    return;
                }
                SetEntries(imported);
            }
            catch (IOException error) { SetStatus("Impossibile leggere la cartella. " + error.Message); }
            catch (UnauthorizedAccessException error) { SetStatus("Impossibile leggere la cartella. " + error.Message); }
            catch (ArgumentException error) { SetStatus("Percorso non valido. " + error.Message); }
            catch (NotSupportedException error) { SetStatus("Percorso non valido. " + error.Message); }
        }

        private void SetEntries(FileListEntry[] imported)
        {
            createTxt.Enabled = true;
            entries = imported;
            lastFolder = entries[0].Directory;
            savedLists.Clear();
            count.Text = entries.Length + (entries.Length == 1 ? " elemento" : " elementi");
            copyButton.Enabled = clearButton.Enabled = true;
            RefreshList();
        }

        private string FormatList(IEnumerable<FileListEntry> items)
        {
            return String.Join(Environment.NewLine, items.Select(entry => entry.DisplayName(includeExtensions.Checked)));
        }

        private void RefreshList()
        {
            list.Text = FormatList(entries);
            clipboardStatus = CopyList() ? "Copiato negli appunti" : "Premi Copia per copiare i nomi negli appunti.";
            SetStatus(clipboardStatus);
        }

        private void ClearEntries()
        {
            list.Clear();
            count.Text = "0 elementi";
            entries = new FileListEntry[0];
            savedLists.Clear();
            copyButton.Enabled = clearButton.Enabled = false;
            createTxt.Enabled = false;
        }

        private void SaveTxt()
        {
            var results = new List<string>();
            foreach (var group in entries.GroupBy(entry => entry.Directory, StringComparer.OrdinalIgnoreCase))
            {
                string contents = FormatList(group);
                string savedContents;
                if (savedLists.TryGetValue(group.Key, out savedContents) && savedContents == contents) continue;
                try
                {
                    string path = FileList.CreateInFolder(group.Key, contents);
                    savedLists[group.Key] = contents;
                    results.Add("Salvato " + Path.GetFileName(path) + ".");
                }
                catch (IOException error)
                {
                    results.Add("Impossibile scrivere in «" + group.Key + "». " + error.Message);
                }
                catch (UnauthorizedAccessException error)
                {
                    results.Add("Impossibile scrivere in «" + group.Key + "». " + error.Message);
                }
            }
            if (results.Count == 0)
            {
                if (entries.Length > 0) SetStatus("TXT già creato per questo elenco.");
                return;
            }
            results.Add(clipboardStatus);
            SetStatus(String.Join(Environment.NewLine, results));
        }

        private bool CopyList()
        {
            try
            {
                Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText, list.Text), true, 6, 75);
                return true;
            }
            catch (System.Runtime.InteropServices.ExternalException) { return false; }
        }

        private void SetStatus(string message)
        {
            status.Text = message;
            status.AccessibleDescription = message;
        }
    }
}
