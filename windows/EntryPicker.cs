using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FILEst
{
    internal sealed class EntryPicker : Form
    {
        private readonly string initialFolder;
        private readonly TextBox address;
        private readonly Panel view;
        private readonly Button add;
        private readonly Label status;
        private ExplorerSelection explorer;

        public string[] SelectedPaths { get; private set; }

        public EntryPicker(string initialFolder, Icon icon, Font font)
        {
            this.initialFolder = initialFolder;
            Text = "Seleziona file e cartelle";
            Icon = icon;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(770, 490);
            MinimumSize = new Size(590, 390);
            Font = font;
            AutoScaleMode = AutoScaleMode.Font;
            ShowInTaskbar = false;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 1, RowCount = 3 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 37));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            Controls.Add(layout);

            var navigation = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 1, Margin = new Padding(0) };
            navigation.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 39));
            navigation.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 39));
            navigation.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 39));
            navigation.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            navigation.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 54));
            layout.Controls.Add(navigation, 0, 0);

            var back = new Button { Text = "←", Dock = DockStyle.Fill, AccessibleName = "Indietro" };
            var forward = new Button { Text = "→", Dock = DockStyle.Fill, AccessibleName = "Avanti" };
            var up = new Button { Text = "↑", Dock = DockStyle.Fill, AccessibleName = "Cartella superiore" };
            back.Click += delegate { if (explorer != null) explorer.Navigate(ExplorerSelection.Back); };
            forward.Click += delegate { if (explorer != null) explorer.Navigate(ExplorerSelection.Forward); };
            up.Click += delegate { if (explorer != null) explorer.Navigate(ExplorerSelection.Up); };
            navigation.Controls.Add(back, 0, 0);
            navigation.Controls.Add(forward, 1, 0);
            navigation.Controls.Add(up, 2, 0);
            address = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(4, 6, 4, 3), AccessibleName = "Percorso della cartella" };
            var go = new Button { Text = "Vai", Dock = DockStyle.Fill };
            go.Click += delegate { NavigateToAddress(); };
            navigation.Controls.Add(address, 3, 0);
            navigation.Controls.Add(go, 4, 0);

            view = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0), BackColor = Color.White, AccessibleName = "Esplora file" };
            view.Resize += delegate { if (explorer != null) explorer.Resize(view.ClientRectangle); };
            layout.Controls.Add(view, 0, 1);

            var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, 8, 0, 0) };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            status = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            add = new Button { Text = "Aggiungi all’elenco", AutoSize = true, Dock = DockStyle.Fill, Enabled = false };
            add.Click += delegate { ConfirmSelection(explorer.GetSelectedPaths()); };
            var cancel = new Button { Text = "Annulla", AutoSize = true, Dock = DockStyle.Fill, DialogResult = DialogResult.Cancel };
            footer.Controls.Add(status, 0, 0);
            footer.Controls.Add(add, 1, 0);
            footer.Controls.Add(cancel, 2, 0);
            layout.Controls.Add(footer, 0, 2);
            CancelButton = cancel;
        }

        protected override void OnShown(EventArgs eventArgs)
        {
            base.OnShown(eventArgs);
            try
            {
                explorer = new ExplorerSelection(view.Handle, view.ClientRectangle);
                explorer.LocationChanged += location => { address.Text = location; status.Text = String.Empty; add.Enabled = false; };
                explorer.SelectionChanged += () => { if (explorer != null) add.Enabled = explorer.HasSelection; };
                explorer.FilesActivated += paths => BeginInvoke((Action)(() => ConfirmSelection(paths)));
                explorer.NavigationFailed += () => status.Text = "Impossibile aprire la cartella.";
                if (!explorer.Navigate(initialFolder) && !explorer.Navigate(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)))
                    status.Text = "Impossibile aprire la cartella.";
            }
            catch (COMException)
            {
                status.Text = "Impossibile aprire Esplora file.";
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ReleaseExplorer();
            base.Dispose(disposing);
        }

        protected override void OnFormClosing(FormClosingEventArgs eventArgs)
        {
            base.OnFormClosing(eventArgs);
            if (!eventArgs.Cancel) ReleaseExplorer();
        }

        private void ReleaseExplorer()
        {
            if (explorer == null) return;
            var browser = explorer;
            explorer = null;
            browser.Dispose();
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Enter && address.Focused)
            {
                NavigateToAddress();
                return true;
            }
            return base.ProcessDialogKey(keyData);
        }

        private void NavigateToAddress()
        {
            if (explorer != null && !explorer.Navigate(address.Text.Trim().Trim('"'))) status.Text = "Impossibile aprire la cartella.";
        }

        private void ConfirmSelection(string[] paths)
        {
            if (paths.Length == 0)
            {
                status.Text = "Seleziona almeno un file o una cartella.";
                return;
            }
            SelectedPaths = paths;
            DialogResult = DialogResult.OK;
        }
    }
}
