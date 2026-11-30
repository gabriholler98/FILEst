using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FILEst
{
    internal sealed class FolderPathBox : TextBox
    {
        private const int PasteMessage = 0x0302;

        public event EventHandler PathSubmitted;

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.V) || keyData == (Keys.Shift | Keys.Insert))
            {
                PastePath();
                return true;
            }
            if (keyData == Keys.Enter)
            {
                SubmitPath();
                return true;
            }
            return base.ProcessCmdKey(ref message, keyData);
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == PasteMessage)
            {
                PastePath();
                message.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref message);
        }

        private void PastePath()
        {
            string path;
            try { path = Clipboard.GetText().Trim(); }
            catch (ExternalException) { return; }
            if (path.Length == 0) return;
            Text = path;
            SelectionStart = TextLength;
            SubmitPath();
        }

        private void SubmitPath()
        {
            if (!String.IsNullOrWhiteSpace(Text) && PathSubmitted != null) PathSubmitted(this, EventArgs.Empty);
        }
    }
}
