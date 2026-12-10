using ConsoleKit;
using PIToolKit.Public.Utils;
using System;
using System.Collections.Generic;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CustomTools.Tools
{
    /// <summary>
    /// 作者:   Harling
    /// 时间:   2025/11/10 19:46:53
    /// 备注:   此文件通过PIToolKit模板创建
    /// </summary>
    /// <remarks>清理</remarks>
    [MenuItem("文件夹清理", 2, Catgray.File)]
    public class Clean : ITool
    {
        public void Process(string path)
        {
            var search = Task.Run(() =>
            {
                return FileUtils.SearchFolders(path, int.MaxValue)
                .Reverse()
                .Where(f => FileUtils.SearchFiles(f).IsNullOrEmpty())
                .ToArray();
            });
            Effects.ShowSpinner2Char("Searching", search);

            var folders = search.Result;
            Console.WriteLine($"已搜索到空文件夹:{folders.Length}");
            if (folders.IsNullOrEmpty()) Console.WriteLine("本次运行不处理任何文件夹");
            else ClearEmptyFolders(path, folders);
        }

        private static void ClearEmptyFolders(string path, string[] folders)
        {
            Console.WriteLine("按任意键继续任务");
            Console.ReadKey();
            Ansi.ClearLastLine();

            //隐藏光标
            Ansi.HideCursor();
            //写入初始进度条
            Console.Write($"任务进度:{Effects.ProgressBar(40, 0)}({0}/{folders.Length})");

            #region 由 Codex 添加：统计删除失败的文件夹
            var skippedFolders = 0;
            #endregion

            for (int i = 0; i < folders.Length; i++)
            {
                //清除上一次的进度信息
                Ansi.ClearCurtLine();
                var folder = folders[i];

                Console.WriteLine(folder.Replace(path, "."));
                //更新进度条
                Console.Write($"任务进度:{Effects.ProgressBar(40, (i + 1f) / folders.Length)}({i + 1}/{folders.Length})");

                // 由 Codex 修改：无法访问或无法删除的文件夹不应中断后续清理
                if (!TryDeleteFolder(folder)) skippedFolders++;

            }
            Ansi.ShowCursor();

            #region 由 Codex 添加：提示已跳过的文件夹
            if (skippedFolders > 0)
            {
                Console.WriteLine($"\n已跳过无法访问或无法删除的文件夹:{skippedFolders}");
            }
            #endregion
        }

        #region 由 Codex 添加：安全删除空文件夹
        private static bool TryDeleteFolder(string folder)
        {
            try
            {
                // 目录已由前序步骤清空，非递归删除可避免误删未能枚举的内容
                Directory.Delete(folder, false);
                return true;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is IOException)
            {
                return false;
            }
        }
        #endregion
    }
}
