// 本文件由 Codex 新增

#region 由 Codex 添加：随机选择忽略规则配置
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

#endregion

namespace CustomTools.Tools
{
    /// <summary>
    /// 所有工具统一配置文件路径
    /// </summary>
    public sealed partial class ToolsConfig
    {
        // 由Codex修改：配置文件切换为扁平格式
        public const string ConfigPath = "Configs/config.cfg";

        #region 由 Codex 添加：随机选择忽略规则读取与保存

        private const string RandomSelectIgnoreKey = "randomSelect.ignore";

        public static string LoadRandomSelectIgnorePatterns()
        {
            return LoadRandomSelectIgnorePatterns(ConfigPath);
        }

        internal static string LoadRandomSelectIgnorePatterns(string configPath)
        {
            var path = ResolveConfigPath(configPath);
            if (!File.Exists(path))
            {
                return string.Empty;
            }

            var value = string.Empty;
            foreach (var line in File.ReadLines(path, Encoding.UTF8))
            {
                var separator = line.IndexOf(" = ", StringComparison.Ordinal);
                if (separator < 0 ||
                    !line[..separator].Trim().Equals(
                        RandomSelectIgnoreKey,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                value = line[(separator + 3)..];
            }
            return value;
        }

        public static void SaveRandomSelectIgnorePatterns(string patterns)
        {
            SaveRandomSelectIgnorePatterns(ConfigPath, patterns);
        }

        internal static void SaveRandomSelectIgnorePatterns(string configPath, string patterns)
        {
            var path = ResolveConfigPath(configPath);
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var lines = File.Exists(path)
                ? File.ReadAllLines(path, Encoding.UTF8)
                : Array.Empty<string>();
            var output = new List<string>(lines.Length + 1);
            foreach (var line in lines)
            {
                var separator = line.IndexOf(" = ", StringComparison.Ordinal);
                if (separator >= 0 &&
                    line[..separator].Trim().Equals(
                        RandomSelectIgnoreKey,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                output.Add(line);
            }

            var value = patterns
                .Replace('\r', ' ')
                .Replace('\n', ' ')
                .Trim();
            output.Add($"{RandomSelectIgnoreKey} = {value}");
            File.WriteAllLines(path, output, new UTF8Encoding(false));
        }

        private static string ResolveConfigPath(string configPath)
        {
            return Path.IsPathRooted(configPath)
                ? Path.GetFullPath(configPath)
                : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, configPath));
        }

        #endregion
    }
}
