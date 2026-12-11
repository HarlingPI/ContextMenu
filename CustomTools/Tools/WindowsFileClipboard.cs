// 本文件由 Codex 新增：Windows 文件剪贴板读写

#region 由 Codex 添加
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ComIDataObject = System.Runtime.InteropServices.ComTypes.IDataObject;

namespace CustomTools.Tools
{
    internal static class WindowsFileClipboard
    {
        private const string PreferredDropEffectFormat = "Preferred DropEffect";
        private const string FileNameWFormat = "FileNameW";
        private const string FileNameFormat = "FileName";
        private const int CopyEffect = 1;
        private const int MoveEffect = 2;

        public static bool SetFiles(
            IEnumerable<string> paths,
            bool move,
            string? shellRootPath = null)
        {
            var files = GetExistingFiles(paths);
            if (files.Length == 0)
            {
                return false;
            }

            // 由 Codex 修改：复制和剪切都优先使用 Windows Shell 数据对象
            if (!string.IsNullOrWhiteSpace(shellRootPath) &&
                TrySetShellFilesClipboard(files, shellRootPath, move))
            {
                return true;
            }

            var dataObject = CreateDataObject(paths, move);
            if (dataObject == null)
            {
                return false;
            }

            Clipboard.SetDataObject(dataObject, true);
            return true;
        }

        // 由 Codex 修改：单独创建数据对象，便于不依赖系统剪贴板进行验证
        internal static DataObject? CreateDataObject(IEnumerable<string> paths, bool move)
        {
            var files = GetExistingFiles(paths);
            if (files.Length == 0)
            {
                return null;
            }

            var dataObject = new DataObject();
            dataObject.SetData(DataFormats.FileDrop, files);

            // 由 Codex 修改：补齐手机 MTP 粘贴需要的资源管理器文件格式
            dataObject.SetData(FileNameWFormat, files);
            dataObject.SetData(FileNameFormat, files);

            var effect = new MemoryStream(BitConverter.GetBytes(move ? MoveEffect : CopyEffect));
            dataObject.SetData(PreferredDropEffectFormat, effect);
            return dataObject;
        }

        public static bool TryGetFiles(out string[] files, out bool move)
        {
            return TryGetFiles(Clipboard.GetDataObject(), out files, out move);
        }

        internal static bool TryGetFiles(IDataObject? dataObject, out string[] files, out bool move)
        {
            files = Array.Empty<string>();
            move = false;

            if (dataObject == null ||
                !dataObject.GetDataPresent(DataFormats.FileDrop, true) ||
                dataObject.GetData(DataFormats.FileDrop, true) is not string[] clipboardFiles)
            {
                return false;
            }

            files = clipboardFiles
                .Where(path => File.Exists(path) || Directory.Exists(path))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (files.Length == 0)
            {
                return false;
            }

            move = ReadMoveEffect(dataObject);
            return true;
        }

        private static string[] GetExistingFiles(IEnumerable<string> paths)
        {
            return paths
                .Where(path => File.Exists(path) || Directory.Exists(path))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        private static bool TrySetShellFilesClipboard(
            string[] files,
            string shellRootPath,
            bool move)
        {
            var rootPidl = IntPtr.Zero;
            var fullPidls = new List<IntPtr>();
            var childPidls = new List<IntPtr>();
            ComIDataObject? dataObject = null;
            try
            {
                Application.OleRequired();
                ThrowIfFailed(
                    SHParseDisplayName(
                        Path.GetFullPath(shellRootPath),
                        IntPtr.Zero,
                        out rootPidl,
                        0,
                        out _));

                var rootSize = checked((int)ILGetSize(rootPidl));
                var prefixLength = Math.Max(0, rootSize - sizeof(ushort));
                foreach (var file in files)
                {
                    ThrowIfFailed(
                        SHParseDisplayName(
                            Path.GetFullPath(file),
                            IntPtr.Zero,
                            out var fullPidl,
                            0,
                            out _));
                    fullPidls.Add(fullPidl);

                    var fullSize = checked((int)ILGetSize(fullPidl));
                    if (fullSize <= rootSize ||
                        !HasPidlPrefix(rootPidl, fullPidl, prefixLength))
                    {
                        continue;
                    }

                    var childSize = fullSize - rootSize + sizeof(ushort);
                    var childPidl = Marshal.AllocHGlobal(childSize);
                    CopyMemory(
                        childPidl,
                        IntPtr.Add(fullPidl, prefixLength),
                        (nuint)childSize);
                    childPidls.Add(childPidl);
                }

                if (childPidls.Count == 0)
                {
                    return false;
                }

                var innerDataObject = new DataObject();
                innerDataObject.SetData(
                    PreferredDropEffectFormat,
                    new MemoryStream(BitConverter.GetBytes(move ? MoveEffect : CopyEffect)));
                var innerDataObjectPointer = Marshal.GetComInterfaceForObject(
                    innerDataObject,
                    typeof(ComIDataObject));
                try
                {
                    var dataObjectId = new Guid("0000010E-0000-0000-C000-000000000046");
                    ThrowIfFailed(
                        SHCreateDataObject(
                            rootPidl,
                            (uint)childPidls.Count,
                            childPidls.ToArray(),
                            innerDataObjectPointer,
                            ref dataObjectId,
                            out var dataObjectPointer));
                    dataObject = (ComIDataObject)Marshal.GetObjectForIUnknown(
                        dataObjectPointer);
                    Marshal.Release(dataObjectPointer);
                }
                finally
                {
                    Marshal.Release(innerDataObjectPointer);
                }

                ThrowIfFailed(OleSetClipboard(dataObject));
                ThrowIfFailed(OleFlushClipboard());
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (dataObject != null)
                {
                    Marshal.FinalReleaseComObject(dataObject);
                }
                foreach (var childPidl in childPidls)
                {
                    Marshal.FreeHGlobal(childPidl);
                }
                foreach (var fullPidl in fullPidls)
                {
                    ILFree(fullPidl);
                }
                if (rootPidl != IntPtr.Zero)
                {
                    ILFree(rootPidl);
                }
            }
        }

        private static bool HasPidlPrefix(
            IntPtr rootPidl,
            IntPtr fullPidl,
            int length)
        {
            if (length == 0)
            {
                return true;
            }

            var rootBytes = new byte[length];
            var fullBytes = new byte[length];
            Marshal.Copy(rootPidl, rootBytes, 0, length);
            Marshal.Copy(fullPidl, fullBytes, 0, length);
            return rootBytes.SequenceEqual(fullBytes);
        }

        private static void ThrowIfFailed(int result)
        {
            if (result < 0)
            {
                Marshal.ThrowExceptionForHR(result);
            }
        }

        private static bool ReadMoveEffect(IDataObject dataObject)
        {
            if (!dataObject.GetDataPresent(PreferredDropEffectFormat, true))
            {
                return false;
            }

            var effectData = dataObject.GetData(PreferredDropEffectFormat, true);
            var bytes = effectData switch
            {
                MemoryStream stream => stream.ToArray(),
                byte[] data => data,
                int value => BitConverter.GetBytes(value),
                _ => null
            };
            return bytes != null &&
                   bytes.Length >= sizeof(int) &&
                   (BitConverter.ToInt32(bytes, 0) & MoveEffect) != 0;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
        private static extern int SHParseDisplayName(
            string name,
            IntPtr bindContext,
            out IntPtr pidl,
            uint attributesIn,
            out uint attributesOut);

        [DllImport("shell32.dll", PreserveSig = true)]
        private static extern uint ILGetSize(IntPtr pidl);

        [DllImport("shell32.dll")]
        private static extern void ILFree(IntPtr pidl);

        [DllImport("shell32.dll", PreserveSig = true)]
        private static extern int SHCreateDataObject(
            IntPtr folderPidl,
            uint childCount,
            IntPtr[] childPidls,
            IntPtr innerDataObject,
            ref Guid interfaceId,
            out IntPtr dataObject);

        [DllImport("ole32.dll", PreserveSig = true)]
        private static extern int OleSetClipboard(
            [MarshalAs(UnmanagedType.Interface)] ComIDataObject dataObject);

        [DllImport("ole32.dll", PreserveSig = true)]
        private static extern int OleFlushClipboard();

        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")]
        private static extern void CopyMemory(
            IntPtr destination,
            IntPtr source,
            nuint length);
    }
}
#endregion
