using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;

namespace FILEst
{
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    internal sealed class ExplorerSelection : IExplorerBrowserEvents, IShellServiceProvider, ISelectionHost, IDisposable
    {
        public const uint Up = 0x2000;
        public const uint Back = 0x4000;
        public const uint Forward = 0x8000;

        private const uint ShowFrames = 0x2;
        private const uint NoPersistViewState = 0x80;
        private const uint DetailsView = 4;
        private const uint FullRowSelect = 0x200000;
        private const uint SelectedItems = 1;
        private const uint FileSystemPath = 0x80058000;
        private const uint DesktopParsingName = 0x80028000;
        private const uint SelectionChange = 2;
        private const int NoInterface = unchecked((int)0x80004002);
        private static readonly Guid ExplorerClass = new Guid("71F96385-DDD6-48D3-A0C1-AE06E8B055FB");

        private IExplorerBrowser browser;
        private uint subscription;
        private bool initialized;

        public event Action<string> LocationChanged;
        public event Action<string[]> FilesActivated;
        public event Action SelectionChanged;
        public event Action NavigationFailed;

        public ExplorerSelection(IntPtr parent, Rectangle bounds)
        {
            try
            {
                browser = (IExplorerBrowser)Activator.CreateInstance(Type.GetTypeFromCLSID(ExplorerClass, true));
                Marshal.ThrowExceptionForHR(((IObjectWithSite)browser).SetSite(this));
                Marshal.ThrowExceptionForHR(browser.SetOptions(ShowFrames | NoPersistViewState));
                var rectangle = new NativeRectangle(bounds);
                var settings = new FolderSettings { ViewMode = DetailsView, Flags = FullRowSelect };
                Marshal.ThrowExceptionForHR(browser.Initialize(parent, ref rectangle, ref settings));
                initialized = true;
                Marshal.ThrowExceptionForHR(browser.Advise(this, out subscription));
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public bool Navigate(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) return false;
            IntPtr item;
            uint attributes;
            if (SHParseDisplayName(path, IntPtr.Zero, out item, 0, out attributes) < 0) return false;
            try { return browser.BrowseToIDList(item, 0) >= 0; }
            finally { Marshal.FreeCoTaskMem(item); }
        }

        public void Navigate(uint direction)
        {
            browser.BrowseToIDList(IntPtr.Zero, direction);
        }

        public void Resize(Rectangle bounds)
        {
            browser.SetRect(IntPtr.Zero, new NativeRectangle(bounds));
        }

        public bool HasSelection
        {
            get
            {
                var view = GetFolderView();
                if (view == null) return false;
                try
                {
                    int count;
                    return view.ItemCount(SelectedItems, out count) >= 0 && count > 0;
                }
                finally { Marshal.ReleaseComObject(view); }
            }
        }

        public string[] GetSelectedPaths()
        {
            var view = GetFolderView();
            if (view == null) return new string[0];
            try
            {
                var interfaceId = typeof(IShellItemArray).GUID;
                IShellItemArray selection;
                if (view.Items(SelectedItems, ref interfaceId, out selection) < 0 || selection == null) return new string[0];
                try
                {
                    var paths = new List<string>();
                    uint count;
                    if (selection.GetCount(out count) < 0) return paths.ToArray();
                    for (uint index = 0; index < count; index++)
                    {
                        IShellItem item;
                        if (selection.GetItemAt(index, out item) < 0 || item == null) continue;
                        try
                        {
                            string path;
                            if (item.GetDisplayName(FileSystemPath, out path) >= 0 && !String.IsNullOrEmpty(path)) paths.Add(path);
                        }
                        finally { Marshal.ReleaseComObject(item); }
                    }
                    return paths.ToArray();
                }
                finally { Marshal.ReleaseComObject(selection); }
            }
            finally { Marshal.ReleaseComObject(view); }
        }

        private IFolderView GetFolderView()
        {
            if (browser == null) return null;
            var interfaceId = typeof(IFolderView).GUID;
            IFolderView view;
            return browser.GetCurrentView(ref interfaceId, out view) >= 0 ? view : null;
        }

        public void Dispose()
        {
            if (browser == null) return;
            var instance = browser;
            browser = null;
            if (subscription != 0) instance.Unadvise(subscription);
            if (initialized) instance.Destroy();
            var site = instance as IObjectWithSite;
            if (site != null) site.SetSite(null);
            Marshal.ReleaseComObject(instance);
        }

        int IExplorerBrowserEvents.OnNavigationPending(IntPtr pidl) { return 0; }

        int IExplorerBrowserEvents.OnViewCreated(IntPtr view) { return 0; }

        int IExplorerBrowserEvents.OnNavigationComplete(IntPtr pidl)
        {
            string location;
            if (SHGetNameFromIDList(pidl, FileSystemPath, out location) < 0)
                SHGetNameFromIDList(pidl, DesktopParsingName, out location);
            if (LocationChanged != null) LocationChanged(location ?? String.Empty);
            return 0;
        }

        int IExplorerBrowserEvents.OnNavigationFailed(IntPtr pidl)
        {
            if (NavigationFailed != null) NavigationFailed();
            return 0;
        }

        int IShellServiceProvider.QueryService(ref Guid serviceId, ref Guid interfaceId, out IntPtr result)
        {
            result = IntPtr.Zero;
            var selectionHost = typeof(ISelectionHost);
            if (serviceId != selectionHost.GUID || interfaceId != selectionHost.GUID) return NoInterface;
            result = Marshal.GetComInterfaceForObject(this, selectionHost);
            return 0;
        }

        int ISelectionHost.OnDefaultCommand(IntPtr view)
        {
            var paths = GetSelectedPaths();
            if (paths.Length == 0 || (paths.Length == 1 && Directory.Exists(paths[0]))) return 1;
            if (FilesActivated != null) FilesActivated(paths);
            return 0;
        }

        int ISelectionHost.OnStateChange(IntPtr view, uint change)
        {
            if (change == SelectionChange && SelectionChanged != null) SelectionChanged();
            return 0;
        }

        int ISelectionHost.IncludeObject(IntPtr view, IntPtr item) { return 0; }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int SHParseDisplayName(string path, IntPtr bindContext, out IntPtr item, uint attributesIn, out uint attributesOut);

        [DllImport("shell32.dll", ExactSpelling = true)]
        private static extern int SHGetNameFromIDList(IntPtr item, uint nameType, [MarshalAs(UnmanagedType.LPWStr)] out string name);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct NativeRectangle
    {
        public int Left, Top, Right, Bottom;

        public NativeRectangle(Rectangle bounds)
        {
            Left = bounds.Left;
            Top = bounds.Top;
            Right = bounds.Right;
            Bottom = bounds.Bottom;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct FolderSettings
    {
        public uint ViewMode, Flags;
    }

    [ComImport, Guid("DFD3B6B5-C10C-4BE9-85F6-A66969F402F6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IExplorerBrowser
    {
        [PreserveSig] int Initialize(IntPtr parent, ref NativeRectangle bounds, ref FolderSettings settings);
        [PreserveSig] int Destroy();
        [PreserveSig] int SetRect(IntPtr deferredWindowPosition, NativeRectangle bounds);
        [PreserveSig] int SetPropertyBag([MarshalAs(UnmanagedType.LPWStr)] string name);
        [PreserveSig] int SetEmptyText([MarshalAs(UnmanagedType.LPWStr)] string text);
        [PreserveSig] int SetFolderSettings(ref FolderSettings settings);
        [PreserveSig] int Advise(IExplorerBrowserEvents events, out uint cookie);
        [PreserveSig] int Unadvise(uint cookie);
        [PreserveSig] int SetOptions(uint options);
        [PreserveSig] int GetOptions(out uint options);
        [PreserveSig] int BrowseToIDList(IntPtr pidl, uint flags);
        [PreserveSig] int BrowseToObject(IntPtr site, uint flags);
        [PreserveSig] int FillFromObject(IntPtr site, uint flags);
        [PreserveSig] int RemoveAll();
        [PreserveSig] int GetCurrentView(ref Guid interfaceId, [MarshalAs(UnmanagedType.Interface)] out IFolderView view);
    }

    [ComImport, Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IFolderView
    {
        [PreserveSig] int GetCurrentViewMode(out uint mode);
        [PreserveSig] int SetCurrentViewMode(uint mode);
        [PreserveSig] int GetFolder(ref Guid interfaceId, out IntPtr folder);
        [PreserveSig] int Item(int index, out IntPtr item);
        [PreserveSig] int ItemCount(uint flags, out int count);
        [PreserveSig] int Items(uint flags, ref Guid interfaceId, [MarshalAs(UnmanagedType.Interface)] out IShellItemArray items);
    }

    [ComImport, Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellItemArray
    {
        [PreserveSig] int BindToHandler(IntPtr context, ref Guid handler, ref Guid interfaceId, out IntPtr result);
        [PreserveSig] int GetPropertyStore(uint flags, ref Guid interfaceId, out IntPtr result);
        [PreserveSig] int GetPropertyDescriptionList(IntPtr key, ref Guid interfaceId, out IntPtr result);
        [PreserveSig] int GetAttributes(uint flags, uint mask, out uint attributes);
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetItemAt(uint index, out IShellItem item);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellItem
    {
        [PreserveSig] int BindToHandler(IntPtr context, ref Guid handler, ref Guid interfaceId, out IntPtr result);
        [PreserveSig] int GetParent(out IShellItem parent);
        [PreserveSig] int GetDisplayName(uint type, [MarshalAs(UnmanagedType.LPWStr)] out string name);
    }

    [ComImport, Guid("FC4801A3-2BA9-11CF-A229-00AA003D7352"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IObjectWithSite
    {
        [PreserveSig] int SetSite([MarshalAs(UnmanagedType.IUnknown)] object site);
        [PreserveSig] int GetSite(ref Guid interfaceId, out IntPtr site);
    }

    [ComVisible(true), Guid("361BBDC7-E6EE-4E13-BE58-58E2240C810F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IExplorerBrowserEvents
    {
        [PreserveSig] int OnNavigationPending(IntPtr pidl);
        [PreserveSig] int OnViewCreated(IntPtr view);
        [PreserveSig] int OnNavigationComplete(IntPtr pidl);
        [PreserveSig] int OnNavigationFailed(IntPtr pidl);
    }

    [ComVisible(true), Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellServiceProvider
    {
        [PreserveSig] int QueryService(ref Guid serviceId, ref Guid interfaceId, out IntPtr result);
    }

    [ComVisible(true), Guid("000214F1-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ISelectionHost
    {
        [PreserveSig] int OnDefaultCommand(IntPtr view);
        [PreserveSig] int OnStateChange(IntPtr view, uint change);
        [PreserveSig] int IncludeObject(IntPtr view, IntPtr item);
    }
}
