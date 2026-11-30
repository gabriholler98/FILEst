using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace FILEst
{
    internal sealed class EntryPicker : Form
    {
        private const string SelectionHint = "Usa Ctrl o Maiusc per selezionare più elementi. Fai doppio clic su una cartella per aprirla.";

        private readonly TextBox address;
        private readonly ListView items;
        private readonly Button up;
        private readonly Button add;
        private readonly Label hint;
        private DirectoryInfo currentFolder;

        public string[] SelectedPaths { get; private set; }

        public EntryPicker(string initialFolder, Icon icon)
        {
            Text = "Seleziona file e cartelle";
            Icon = icon;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(710, 456);
            MinimumSize = new Size(585, 385);
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Font;
            ShowInTaskbar = false;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 4 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            Controls.Add(layout);

            var navigation = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = new Padding(0) };
            navigation.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 52));
            navigation.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 135));
            navigation.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            navigation.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 53));
            layout.Controls.Add(navigation, 0, 0);

            up = new Button { Text = "Su", Dock = DockStyle.Fill, AccessibleName = "Cartella superiore", Enabled = false };
            up.Click += delegate { if (currentFolder != null && currentFolder.Parent != null) LoadFolder(currentFolder.Parent.FullName); };
            navigation.Controls.Add(up, 0, 0);

            var locations = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Posizioni" };
            locations.Items.Add("Posizioni…");
            locations.Items.Add(new PickerLocation("Desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)));
            locations.Items.Add(new PickerLocation("Documenti", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)));
            foreach (string drive in Environment.GetLogicalDrives()) locations.Items.Add(new PickerLocation(drive, drive));
            locations.SelectedIndex = 0;
            locations.SelectionChangeCommitted += delegate {
                var destination = locations.SelectedItem as PickerLocation;
                if (destination != null) LoadFolder(destination.Path);
                locations.SelectedIndex = 0;
            };
            navigation.Controls.Add(locations, 1, 0);

            address = new TextBox { Dock = DockStyle.Fill, AccessibleName = "Percorso della cartella" };
            navigation.Controls.Add(address, 2, 0);
            var go = new Button { Text = "Vai", Dock = DockStyle.Fill };
            go.Click += delegate { LoadFolder(address.Text); };
            navigation.Controls.Add(go, 3, 0);

            hint = new Label { Text = SelectionHint, Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
            layout.Controls.Add(hint, 0, 1);

            items = new ListView { Dock = DockStyle.Fill, View = View.Details, MultiSelect = true, FullRowSelect = true, HideSelection = false, AccessibleName = "File e cartelle" };
            items.Columns.Add("Nome", 465);
            items.Columns.Add("Tipo", 123);
            items.SelectedIndexChanged += delegate { add.Enabled = items.SelectedItems.Count > 0; };
            items.ItemActivate += delegate {
                if (items.SelectedItems.Count != 1) return;
                var folder = items.SelectedItems[0].Tag as DirectoryInfo;
                if (folder != null) LoadFolder(folder.FullName);
                else ConfirmSelection();
            };
            layout.Controls.Add(items, 0, 2);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 7, 0, 0) };
            add = new Button { Text = "Aggiungi all’elenco", AutoSize = true, Enabled = false, Height = 32 };
            add.Click += delegate { ConfirmSelection(); };
            var cancel = new Button { Text = "Annulla", AutoSize = true, Height = 32, DialogResult = DialogResult.Cancel };
            actions.Controls.Add(add);
            actions.Controls.Add(cancel);
            layout.Controls.Add(actions, 0, 3);
            CancelButton = cancel;
            ActiveControl = items;
            LoadFolder(initialFolder);
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Enter && address.Focused)
            {
                LoadFolder(address.Text);
                return true;
            }
            return base.ProcessDialogKey(keyData);
        }

        private void ConfirmSelection()
        {
            if (items.SelectedItems.Count == 0) return;
            SelectedPaths = items.SelectedItems.Cast<ListViewItem>().Select(item => ((FileSystemInfo)item.Tag).FullName).ToArray();
            DialogResult = DialogResult.OK;
        }

        private void LoadFolder(string path)
        {
            try
            {
                var folder = new DirectoryInfo(path.Trim().Trim('"'));
                var rows = folder.EnumerateFileSystemInfos().OrderBy(item => item is DirectoryInfo ? 0 : 1)
                    .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(item => new ListViewItem(new[] { item.Name, item is DirectoryInfo ? "Cartella" : "File" }) { Tag = item }).ToArray();
                items.BeginUpdate();
                try
                {
                    items.Items.Clear();
                    items.Items.AddRange(rows);
                }
                finally { items.EndUpdate(); }

                currentFolder = folder;
                address.Text = folder.FullName;
                up.Enabled = folder.Parent != null;
                add.Enabled = false;
                hint.Text = SelectionHint;
            }
            catch (IOException error) { ShowFolderError(error); }
            catch (UnauthorizedAccessException error) { ShowFolderError(error); }
            catch (ArgumentException error) { ShowFolderError(error); }
            catch (NotSupportedException error) { ShowFolderError(error); }
        }

        private void ShowFolderError(Exception error)
        {
            hint.Text = "Impossibile aprire la cartella. " + error.Message;
        }

        private sealed class PickerLocation
        {
            private readonly string label;
            public string Path { get; private set; }

            public PickerLocation(string label, string path)
            {
                this.label = label;
                Path = path;
            }

            public override string ToString() { return label; }
        }
    }
}
