// 本文件由 Codex 新增：随机选择文件工具入口

#region 由 Codex 添加
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;

namespace CustomTools.Tools
{
    /// <summary>
    /// 在右键目录中随机选择总大小不超过指定上限的文件。
    /// </summary>
    [MenuItem("随机选择文件", 8, Catgray.File)]
    public class RandomSelect : ITool
    {
        public void Process(string path)
        {
            var rootPath = Path.GetFullPath(path);
            if (!Directory.Exists(rootPath))
            {
                MessageBox.Show(
                    "当前路径不是有效目录。",
                    "随机选择文件",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            long targetBytes;
            IReadOnlyList<string> ignorePatterns;
            IReadOnlyList<string> requiredKeywords;
            using (var sizeDialog = new RandomSelectSizeDialog())
            {
                if (sizeDialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }
                targetBytes = sizeDialog.TargetBytes;
                ignorePatterns = sizeDialog.IgnorePatterns;
                requiredKeywords = sizeDialog.RequiredKeywords;
            }

            using var resultWindow = new RandomSelectResultWindow(
                rootPath,
                targetBytes,
                ignorePatterns,
                requiredKeywords);
            resultWindow.ShowDialog();
            Console.WriteLine(
                $"随机选择完成：{resultWindow.SelectedFiles.Count} 个文件，" +
                $"合计 {RandomFileSizeFormatter.Format(resultWindow.SelectedBytes)}");
        }
    }
}
#endregion
