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
        private static readonly Color Background = Color.FromArgb(245, 246, 241);
        private static readonly Color Green = Color.FromArgb(22, 89, 64);
        private static readonly Color Ink = Color.FromArgb(21, 39, 32);
        private static readonly Color Muted = Color.FromArgb(77, 99, 87);
        private static readonly Color SoftGreen = Color.FromArgb(232, 242, 230);

        private readonly TextBox list;
        private readonly Label count;
        private readonly Label status;
        private readonly Button copyButton;
        private readonly Button clearButton;
        private readonly Panel dropArea;
        private readonly CheckBox includeExtensions;
        private readonly CheckBox createTxt;
        private readonly Dictionary<string, string> savedLists = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private FileListEntry[] entries = new FileListEntry[0];
        private string lastFolder = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        private string clipboardStatus;

        public FileListWindow()
        {
            Text = "FILEst";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(830, 610);
            MinimumSize = new Size(670, 570);
            BackColor = Background;
            ForeColor = Ink;
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Font;

            var frame = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(25, 15, 25, 15), ColumnCount = 1, RowCount = 5 };
            frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            frame.RowStyles.Add(new RowStyle(SizeType.Absolute, 47));
            frame.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
            frame.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            frame.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            frame.RowStyles.Add(new RowStyle(SizeType.Absolute, 65));
            Controls.Add(frame);

            var brand = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0) };
            brand.Controls.Add(new PictureBox { Image = Icon.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(34, 34), Margin = new Padding(0, 5, 8, 0) });
            brand.Controls.Add(new Label { Text = "FILEst", AutoSize = true, ForeColor = Green, Font = new Font("Segoe UI", 16, FontStyle.Bold), Margin = new Padding(0, 8, 0, 0) });
            frame.Controls.Add(brand, 0, 0);

            var intro = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
            intro.Controls.Add(new Label { Text = "Dai file all’elenco.", Font = new Font("Georgia", 29), ForeColor = Green, AutoSize = true, Location = new Point(-3, 0) });
            intro.Controls.Add(new Label { Text = "Seleziona o trascina file e cartelle per copiare i nomi.", ForeColor = Muted, AutoSize = true, Location = new Point(0, 57) });
            frame.Controls.Add(intro, 0, 1);

            var pathRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = new Padding(0, 0, 0, 10) };
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 148));
            pathRow.RowStyles.Add(new RowStyle(SizeType.Absolute, 21));
            pathRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var pathLabel = new Label { Text = "Percorso della cartella", AutoSize = true, Margin = new Padding(0), Font = new Font(Font, FontStyle.Bold) };
            pathRow.Controls.Add(pathLabel, 0, 0);
            var folderPath = new TextBox { AccessibleName = "Percorso della cartella", Dock = DockStyle.Fill, Margin = new Padding(0, 4, 8, 0) };
            pathRow.Controls.Add(folderPath, 0, 1);
            var listFolder = CreateButton("Elenca contenuto", false);
            listFolder.Dock = DockStyle.Fill;
            listFolder.Margin = new Padding(0);
            listFolder.Click += delegate { ImportFolderContents(folderPath.Text); };
            folderPath.KeyDown += delegate(object sender, KeyEventArgs key) {
                if (key.KeyCode != Keys.Enter) return;
                key.SuppressKeyPress = true;
                ImportFolderContents(folderPath.Text);
            };
            pathRow.Controls.Add(listFolder, 1, 1);
            frame.Controls.Add(pathRow, 0, 2);

            var columns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            frame.Controls.Add(columns, 0, 3);

            var source = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White, ColumnCount = 1, RowCount = 2, Padding = new Padding(14), Margin = new Padding(0, 0, 8, 0) };
            source.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            source.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            source.Controls.Add(new Label { Text = "Aggiungi file e cartelle", Dock = DockStyle.Fill, Font = new Font(Font, FontStyle.Bold) }, 0, 0);
            columns.Controls.Add(source, 0, 0);

            dropArea = new Panel { Dock = DockStyle.Fill, BackColor = SoftGreen };
            var dropLabel = new Label { Text = "Trascina file e cartelle", AutoSize = true, ForeColor = Green, Font = new Font("Segoe UI", 12, FontStyle.Bold) };
            var picker = CreateButton("Seleziona file e cartelle", true);
            picker.Click += SelectFiles;
            dropArea.Controls.Add(dropLabel);
            dropArea.Controls.Add(picker);
            dropArea.Resize += delegate {
                int top = (dropArea.ClientSize.Height - dropLabel.Height - picker.Height - 13) / 2;
                dropLabel.Location = new Point((dropArea.ClientSize.Width - dropLabel.Width) / 2, top);
                picker.Location = new Point((dropArea.ClientSize.Width - picker.Width) / 2, top + dropLabel.Height + 13);
            };
            source.Controls.Add(dropArea, 0, 1);

            var output = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White, ColumnCount = 1, RowCount = 5, Padding = new Padding(14), Margin = new Padding(8, 0, 0, 0) };
            output.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            output.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            output.RowStyles.Add(new RowStyle(SizeType.Absolute, 31));
            output.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
            output.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            columns.Controls.Add(output, 1, 0);

            var listHeading = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0) };
            count = new Label { Text = "0 elementi", Dock = DockStyle.Right, TextAlign = ContentAlignment.TopRight, ForeColor = Muted, Width = 100 };
            listHeading.Controls.Add(count);
            listHeading.Controls.Add(new Label { Text = "Elenco nomi", Dock = DockStyle.Left, Font = new Font(Font, FontStyle.Bold), Width = 160 });
            output.Controls.Add(listHeading, 0, 0);

            list = new TextBox { AccessibleName = "Elenco dei nomi di file e cartelle", Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 10), ForeColor = Ink, BackColor = Color.FromArgb(248, 250, 247), BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0) };
            output.Controls.Add(list, 0, 1);

            includeExtensions = new CheckBox { Text = "Includi le estensioni dei file", AutoSize = true, Margin = new Padding(0, 8, 0, 0) };
            includeExtensions.CheckedChanged += delegate {
                if (entries.Length > 0) RefreshList();
            };
            output.Controls.Add(includeExtensions, 0, 2);

            createTxt = new CheckBox { Text = "Crea anche il file TXT", AutoSize = true, Margin = new Padding(0, 3, 0, 0) };
            createTxt.CheckedChanged += delegate {
                if (createTxt.Checked && entries.Length > 0) SaveTxt();
            };
            output.Controls.Add(createTxt, 0, 3);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0, 8, 0, 0) };
            copyButton = CreateButton("Copia", true);
            clearButton = CreateButton("Svuota", false);
            copyButton.Enabled = clearButton.Enabled = false;
            copyButton.Click += delegate {
                if (CopyList()) SetStatus("Nomi copiati negli appunti. Puoi incollarli con Ctrl+V.");
                else SetStatus("Gli appunti sono occupati. Riprova oppure seleziona l’elenco e premi Ctrl+C.");
            };
            clearButton.Click += delegate {
                ClearEntries();
                SetStatus("Elenco svuotato.");
                picker.Focus();
            };
            actions.Controls.Add(copyButton);
            actions.Controls.Add(clearButton);
            output.Controls.Add(actions, 0, 4);

            status = new Label { Dock = DockStyle.Fill, ForeColor = Muted, Margin = new Padding(0, 10, 0, 0), AutoEllipsis = true, Text = "I nomi verranno copiati negli appunti." };
            frame.Controls.Add(status, 0, 4);
            RegisterDrop(this);
            ActiveControl = picker;
        }

        private static Button CreateButton(string text, bool primary)
        {
            var button = new Button { Text = text, AutoSize = true, Height = 34, MinimumSize = new Size(83, 34), Padding = new Padding(9, 0, 9, 0), Margin = new Padding(0, 0, 8, 0), FlatStyle = FlatStyle.Flat, ForeColor = primary ? Color.White : Green, BackColor = primary ? Green : Color.White, Cursor = Cursors.Hand, UseVisualStyleBackColor = false };
            button.FlatAppearance.BorderColor = Green;
            return button;
        }

        private void SelectFiles(object sender, EventArgs eventArgs)
        {
            using (var picker = new EntryPicker(lastFolder, Icon))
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
            clipboardStatus = CopyList() ? "Nomi copiati. Puoi incollarli con Ctrl+V." : "Premi Copia per copiare i nomi negli appunti.";
            SetStatus(clipboardStatus);
            if (createTxt.Checked) SaveTxt();
        }

        private void ClearEntries()
        {
            list.Clear();
            count.Text = "0 elementi";
            entries = new FileListEntry[0];
            savedLists.Clear();
            copyButton.Enabled = clearButton.Enabled = false;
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
            if (results.Count == 0) return;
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
