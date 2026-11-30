using System;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace FILEst
{
    internal static class AppTypography
    {
        private static readonly PrivateFontCollection Fonts = new PrivateFontCollection();
        private static readonly FontFamily Hind = LoadFonts();

        public static Font Create(float size, FontStyle style = FontStyle.Regular)
        {
            return Hind != null && Hind.IsStyleAvailable(style) ? new Font(Hind, size, style) : new Font("Segoe UI", size, style);
        }

        private static FontFamily LoadFonts()
        {
            try
            {
                foreach (string name in new[] { "FILEst.Hind.Regular.ttf", "FILEst.Hind.Bold.ttf" })
                {
                    using (Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                    using (var buffer = new MemoryStream())
                    {
                        if (resource == null) return null;
                        resource.CopyTo(buffer);
                        byte[] data = buffer.ToArray();
                        IntPtr memory = Marshal.AllocHGlobal(data.Length);
                        Marshal.Copy(data, 0, memory, data.Length);
                        uint installed = 0;
                        if (AddFontMemResourceEx(memory, (uint)data.Length, IntPtr.Zero, ref installed) == IntPtr.Zero)
                        {
                            Marshal.FreeHGlobal(memory);
                            return null;
                        }
                        // GDI+ keeps these font buffers for the lifetime of the application.
                        Fonts.AddMemoryFont(memory, data.Length);
                    }
                }
                foreach (FontFamily family in Fonts.Families)
                    if (String.Equals(family.Name, "Hind", StringComparison.OrdinalIgnoreCase)) return family;
            }
            catch (ArgumentException) { }
            catch (ExternalException) { }
            return null;
        }

        [DllImport("gdi32.dll", ExactSpelling = true)]
        private static extern IntPtr AddFontMemResourceEx(IntPtr data, uint size, IntPtr reserved, ref uint installed);
    }
}
