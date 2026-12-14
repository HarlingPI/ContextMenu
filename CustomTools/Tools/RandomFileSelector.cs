// 本文件由 Codex 新增：随机文件选择扫描与抽取逻辑

#region 由 Codex 添加
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace CustomTools.Tools
{
    internal sealed class RandomFileCandidate
    {
        public string FilePath { get; }
        public string RelativePath { get; }
        public long Length { get; }

        public RandomFileCandidate(string filePath, string relativePath, long length)
        {
            FilePath = filePath;
            RelativePath = relativePath;
            Length = length;
        }
    }

    internal sealed class RandomSelectionScanResult
    {
        public List<RandomFileCandidate> Candidates { get; } = new List<RandomFileCandidate>();
        public int ScannedFileCount { get; set; }
        public int SkippedFileCount { get; set; }
        public int IgnoredFileCount { get; set; }
        public int KeywordFilteredFileCount { get; set; }
        public int InaccessibleDirectoryCount { get; set; }
    }

    internal static class RandomFileSelector
    {
        public static RandomSelectionScanResult Scan(
            string rootPath,
            long maxFileSize,
            System.Threading.CancellationToken cancellationToken,
            IReadOnlyList<string>? ignorePatterns = null,
            IReadOnlyList<string>? requiredKeywords = null)
        {
            if (!Directory.Exists(rootPath))
            {
                throw new DirectoryNotFoundException($"目录不存在：{rootPath}");
            }

            var result = new RandomSelectionScanResult();
            var root = Path.GetFullPath(rootPath);
            var ignoreRules = CreateIgnoreRules(ignorePatterns);
            var keywords = CreateRequiredKeywords(requiredKeywords);
            var pendingDirectories = new Stack<string>();
            pendingDirectories.Push(root);

            while (pendingDirectories.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var directory = pendingDirectories.Pop();

                try
                {
                    var attributes = File.GetAttributes(directory);
                    if (!string.Equals(directory, root, StringComparison.OrdinalIgnoreCase) &&
                        (attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        continue;
                    }
                }
                catch (Exception ex) when (IsFileSystemException(ex))
                {
                    result.InaccessibleDirectoryCount++;
                    continue;
                }

                try
                {
                    foreach (var filePath in Directory.EnumerateFiles(directory))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        result.ScannedFileCount++;

                        try
                        {
                            var relativePath = Path.GetRelativePath(root, filePath);
                            if (IsIgnored(filePath, relativePath, ignoreRules))
                            {
                                result.IgnoredFileCount++;
                                continue;
                            }
                            if (!ContainsRequiredKeyword(filePath, relativePath, keywords))
                            {
                                result.KeywordFilteredFileCount++;
                                continue;
                            }

                            var attributes = File.GetAttributes(filePath);
                            if ((attributes & FileAttributes.ReparsePoint) != 0)
                            {
                                result.SkippedFileCount++;
                                continue;
                            }

                            var length = new FileInfo(filePath).Length;
                            if (length <= 0 || length > maxFileSize)
                            {
                                result.SkippedFileCount++;
                                continue;
                            }

                            result.Candidates.Add(
                                new RandomFileCandidate(
                                    filePath,
                                    relativePath,
                                    length));
                        }
                        catch (Exception ex) when (IsFileSystemException(ex))
                        {
                            result.SkippedFileCount++;
                        }
                    }
                }
                catch (Exception ex) when (IsFileSystemException(ex))
                {
                    result.InaccessibleDirectoryCount++;
                }

                try
                {
                    foreach (var subdirectory in Directory.EnumerateDirectories(directory))
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        try
                        {
                            var attributes = File.GetAttributes(subdirectory);
                            if ((attributes & FileAttributes.ReparsePoint) == 0)
                            {
                                pendingDirectories.Push(subdirectory);
                            }
                        }
                        catch (Exception ex) when (IsFileSystemException(ex))
                        {
                            result.InaccessibleDirectoryCount++;
                        }
                    }
                }
                catch (Exception ex) when (IsFileSystemException(ex))
                {
                    result.InaccessibleDirectoryCount++;
                }
            }

            return result;
        }

        private static List<IgnoreRule> CreateIgnoreRules(IReadOnlyList<string>? patterns)
        {
            var rules = new List<IgnoreRule>();
            if (patterns == null)
            {
                return rules;
            }

            foreach (var rawPattern in patterns)
            {
                var pattern = rawPattern.Trim().Replace('\\', '/');
                if (pattern.Length == 0)
                {
                    continue;
                }

                if (pattern.StartsWith('.') &&
                    !pattern.Contains('*') &&
                    !pattern.Contains('?') &&
                    !pattern.Contains('/'))
                {
                    rules.Add(IgnoreRule.ForExtension(pattern));
                }
                else
                {
                    rules.Add(IgnoreRule.ForPattern(pattern, pattern.Contains('/')));
                }
            }
            return rules;
        }

        private static List<string> CreateRequiredKeywords(
            IReadOnlyList<string>? keywords)
        {
            var result = new List<string>();
            if (keywords == null)
            {
                return result;
            }

            foreach (var rawKeyword in keywords)
            {
                var keyword = rawKeyword.Trim().Replace('\\', '/');
                if (keyword.Length == 0 ||
                    result.Contains(keyword, StringComparer.OrdinalIgnoreCase))
                {
                    continue;
                }
                result.Add(keyword);
            }
            return result;
        }

        private static bool ContainsRequiredKeyword(
            string filePath,
            string relativePath,
            IReadOnlyList<string> keywords)
        {
            if (keywords.Count == 0)
            {
                return true;
            }

            var fileName = Path.GetFileName(filePath);
            var normalizedRelativePath = relativePath.Replace('\\', '/');
            foreach (var keyword in keywords)
            {
                if (fileName.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    normalizedRelativePath.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsIgnored(
            string filePath,
            string relativePath,
            IReadOnlyList<IgnoreRule> rules)
        {
            var fileName = Path.GetFileName(filePath);
            var normalizedRelativePath = relativePath.Replace('\\', '/');
            foreach (var rule in rules)
            {
                if (rule.Matches(fileName, normalizedRelativePath))
                {
                    return true;
                }
            }
            return false;
        }

        public static List<RandomFileCandidate> PickRandomFiles(
            List<RandomFileCandidate> candidates,
            long maxTotalBytes)
        {
            var selected = new List<RandomFileCandidate>();
            if (candidates.Count == 0 || maxTotalBytes <= 0)
            {
                return selected;
            }

            for (var index = candidates.Count - 1; index > 0; index--)
            {
                var swapIndex = Random.Shared.Next(index + 1);
                (candidates[index], candidates[swapIndex]) = (candidates[swapIndex], candidates[index]);
            }

            long totalBytes = 0;
            foreach (var candidate in candidates)
            {
                if (candidate.Length > maxTotalBytes - totalBytes)
                {
                    continue;
                }

                selected.Add(candidate);
                totalBytes += candidate.Length;
                if (totalBytes == maxTotalBytes)
                {
                    break;
                }
            }

            return selected;
        }

        private static bool IsFileSystemException(Exception exception)
        {
            return exception is UnauthorizedAccessException || exception is IOException;
        }

        private sealed class IgnoreRule
        {
            private readonly string? extension;
            private readonly Regex? pattern;
            private readonly bool matchRelativePath;

            private IgnoreRule(string? extension, Regex? pattern, bool matchRelativePath)
            {
                this.extension = extension;
                this.pattern = pattern;
                this.matchRelativePath = matchRelativePath;
            }

            public static IgnoreRule ForExtension(string value)
            {
                return new IgnoreRule(value, null, false);
            }

            public static IgnoreRule ForPattern(string value, bool matchRelativePath)
            {
                var expression = Regex.Escape(value)
                    .Replace(@"\*", ".*")
                    .Replace(@"\?", ".");
                return new IgnoreRule(
                    null,
                    new Regex(
                        $"^{expression}$",
                        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
                    matchRelativePath);
            }

            public bool Matches(string fileName, string relativePath)
            {
                if (extension != null)
                {
                    return fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase);
                }

                return pattern?.IsMatch(matchRelativePath ? relativePath : fileName) == true;
            }
        }
    }
}
#endregion
