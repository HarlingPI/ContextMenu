// 本文件由 Codex 新增

#region 由 Codex 添加：随机选择筛选配置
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

        #region 由 Codex 添加：随机选择筛选条件读取与保存

        private const string RandomSelectIgnoreKey = "randomSelect.ignore";
        private const string RandomSelectIncludeKey = "randomSelect.include";

        public static string LoadRandomSelectIgnorePatterns()
        {
            return LoadRandomSelectIgnorePatterns(ConfigPath);
        }

        internal static string LoadRandomSelectIgnorePatterns(string configPath)
        {
            return LoadRandomSelectValue(configPath, RandomSelectIgnoreKey);
        }

        public static void SaveRandomSelectIgnorePatterns(string patterns)
        {
            SaveRandomSelectIgnorePatterns(ConfigPath, patterns);
        }

        internal static void SaveRandomSelectIgnorePatterns(string configPath, string patterns)
        {
            SaveRandomSelectValue(configPath, RandomSelectIgnoreKey, patterns);
        }

        public static string LoadRandomSelectRequiredKeywords()
        {
            return LoadRandomSelectRequiredKeywords(ConfigPath);
        }

        internal static string LoadRandomSelectRequiredKeywords(string configPath)
        {
            return LoadRandomSelectValue(configPath, RandomSelectIncludeKey);
        }

        public static void SaveRandomSelectRequiredKeywords(string keywords)
        {
            SaveRandomSelectRequiredKeywords(ConfigPath, keywords);
        }

        internal static void SaveRandomSelectRequiredKeywords(
            string configPath,
            string keywords)
        {
            SaveRandomSelectValue(configPath, RandomSelectIncludeKey, keywords);
        }

        private static string LoadRandomSelectValue(string configPath, string key)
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
                        key,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                value = line[(separator + 3)..];
            }
            return value;
        }

        private static void SaveRandomSelectValue(
            string configPath,
            string key,
            string value)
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
                        key,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                output.Add(line);
            }

            var sanitizedValue = value
                .Replace('\r', ' ')
                .Replace('\n', ' ')
                .Trim();
            output.Add($"{key} = {sanitizedValue}");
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
