#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Runtime.InteropServices;

namespace Keiwando.NFSO {

    // Native Win32 open/save dialogs (comdlg32.dll) via P/Invoke.
    // Replaces Ookii.Dialogs + System.Windows.Forms, which IL2CPP cannot link.
    internal static class Win32FileDialog {

        // Mirror of the C struct OPENFILENAMEW. Field order and types must match Windows exactly,
        // because the struct is passed to native code as raw memory.
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OPENFILENAME {
            public int    lStructSize;
            public IntPtr hwndOwner;          // parent window, so the dialog is modal to Tasker
            public IntPtr hInstance;
            public IntPtr lpstrFilter;        // IntPtr, not string: the filter contains embedded \0 characters
            public string lpstrCustomFilter;
            public int    nMaxCustFilter;
            public int    nFilterIndex;
            public IntPtr lpstrFile;          // in/out buffer: initial name in, chosen path out
            public int    nMaxFile;
            public string lpstrFileTitle;
            public int    nMaxFileTitle;
            public string lpstrInitialDir;
            public string lpstrTitle;
            public int    Flags;
            public short  nFileOffset;
            public short  nFileExtension;
            public string lpstrDefExt;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            public string lpTemplateName;
            public IntPtr pvReserved;
            public int    dwReserved;
            public int    FlagsEx;
        }

        const int OFN_OVERWRITEPROMPT = 0x00000002; // save: ask before overwriting
        const int OFN_NOCHANGEDIR     = 0x00000008; // don't change the app's working directory
        const int OFN_PATHMUSTEXIST   = 0x00000800;
        const int OFN_FILEMUSTEXIST   = 0x00001000; // open: file must exist
        const int OFN_EXPLORER        = 0x00080000; // modern Explorer-style dialog
        const int MaxPathChars        = 4096;

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetOpenFileNameW(ref OPENFILENAME ofn);

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetSaveFileNameW(ref OPENFILENAME ofn);

        // filter uses the WinForms format "Name (*.ext)|*.ext" (what EncodeFilters already produces)
        public static string Open(IntPtr owner, string filter, string title, string initialDir) {
            return Show(false, owner, filter, title, initialDir, null, null);
        }

        public static string Save(IntPtr owner, string filter, string title, string fileName, string defaultExt) {
            return Show(true, owner, filter, title, null, fileName, defaultExt);
        }

        private static string Show(bool save, IntPtr owner, string filter, string title,
                                   string initialDir, string fileName, string defaultExt) {
            // Unmanaged memory: native code writes the chosen path into this buffer
            IntPtr fileBuf   = Marshal.AllocHGlobal(MaxPathChars * 2);   // 2 bytes per UTF-16 char
            IntPtr filterBuf = IntPtr.Zero;
            try {
                var initial = (fileName ?? "") + "\0";
                if (initial.Length > MaxPathChars) initial = "\0";
                Marshal.Copy(initial.ToCharArray(), 0, fileBuf, initial.Length);

                // Win32 wants "Name\0*.ext\0\0" instead of "Name|*.ext"
                if (!string.IsNullOrEmpty(filter))
                    filterBuf = Marshal.StringToHGlobalUni(filter.Replace('|', '\0') + "\0");

                var ofn = new OPENFILENAME {
                    lStructSize     = Marshal.SizeOf(typeof(OPENFILENAME)),
                    hwndOwner       = owner,
                    lpstrFilter     = filterBuf,
                    nFilterIndex    = 1,
                    lpstrFile       = fileBuf,
                    nMaxFile        = MaxPathChars,
                    lpstrInitialDir = string.IsNullOrEmpty(initialDir) ? null : initialDir,
                    lpstrTitle      = string.IsNullOrEmpty(title) ? null : title,
                    lpstrDefExt     = string.IsNullOrEmpty(defaultExt) ? null : defaultExt.TrimStart('.'),
                    Flags = OFN_EXPLORER | OFN_NOCHANGEDIR | OFN_PATHMUSTEXIST
                          | (save ? OFN_OVERWRITEPROMPT : OFN_FILEMUSTEXIST)
                };

                bool ok = save ? GetSaveFileNameW(ref ofn) : GetOpenFileNameW(ref ofn);
                return ok ? Marshal.PtrToStringUni(fileBuf) : null;   // null = user cancelled
            } finally {
                Marshal.FreeHGlobal(fileBuf);                        // always free unmanaged memory
                if (filterBuf != IntPtr.Zero) Marshal.FreeHGlobal(filterBuf);
            }
        }
    }
}
#endif