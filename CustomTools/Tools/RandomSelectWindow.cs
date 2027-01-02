// 本文件由 Codex 新增：随机文件选择大小输入框和结果窗口

#region 由 Codex 添加
using Microsoft.VisualBasic.FileIO;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CustomTools.Tools
{
    internal sealed class RandomSizeUnitOption
    {
        public string Name { get; }
        public decimal Multiplier { get; }

        public RandomSizeUnitOption(string name, decimal multiplier)
        {
            Name = name;
            Multiplier = multiplier;
        }

        public bool TryToBytes(decimal value, out long bytes)
        {
            var rawBytes = decimal.Truncate(value * Multiplier);
            if (rawBytes <= 0 || rawBytes > long.MaxValue)
            {
                bytes = 0;
                return false;
            }

            bytes = decimal.ToInt64(rawBytes);
            return true;
        }
    }

    internal static class RandomFileSizeFormatter
    {
        private const long Kilobyte = 1024L;
        private const long Megabyte = Kilobyte * 1024;
        private const long Gigabyte = Megabyte * 1024;
        private const long Terabyte = Gigabyte * 1024;

        public static string Format(long bytes)
        {
            if (bytes >= Terabyte)
            {
                return $"{bytes / (double)Terabyte:F2} TB";
            }
            if (bytes >= Gigabyte)
            {
                return $"{bytes / (double)Gigabyte:F2} GB";
            }
            if (bytes >= Megabyte)
            {
                return $"{bytes / (double)Megabyte:F2} MB";
            }
            if (bytes >= Kilobyte)
            {
                return $"{bytes / (double)Kilobyte:F2} KB";
            }
            return $"{bytes} B";
        }
    }

    internal sealed class RandomSelectSizeDialog : Form
    {
        private readonly NumericUpDown sizeInput = new NumericUpDown();
        private readonly ComboBox unitInput = new ComboBox();
        private readonly TextBox ignoreInput = new TextBox();
        private readonly TextBox includeInput = new TextBox();
        private readonly Button startButton = new Button();
        private readonly Button cancelButton = new Button();

        public long TargetBytes { get; private set; }
        public IReadOnlyList<string> IgnorePatterns { get; private set; } = Array.Empty<string>();
        public IReadOnlyList<string> RequiredKeywords { get; private set; } = Array.Empty<string>();

        public RandomSelectSizeDialog()
        {
            Text = "随机选择文件";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(460, 400);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ShowIcon = false;
            Font = new Font("Microsoft YaHei UI", 9F);
            BackColor = Color.FromArgb(32, 32, 32);
            ForeColor = Color.FromArgb(230, 230, 230);
            HandleCreated += (_, _) => ApplyDarkTitleBar();

            var titleLabel = new Label
            {
                AutoSize = false,
                Location = new Point(24, 18),
                Size = new Size(412, 24),
                Text = "设置随机文件的总大小上限",
                Font = new Font(Font.FontFamily, 11F, FontStyle.Bold)
            };

            var targetLabel = new Label
            {
                AutoSize = false,
                Location = new Point(24, 66),
                Size = new Size(86, 22),
                Text = "目标大小",
                TextAlign = ContentAlignment.MiddleLeft
            };

            sizeInput.Location = new Point(116, 62);
            sizeInput.Size = new Size(190, 28);
            sizeInput.Minimum = 0.01M;
            sizeInput.Maximum = 1_000_000_000M;
            sizeInput.DecimalPlaces = 2;
            sizeInput.Increment = 1M;
            sizeInput.ThousandsSeparator = true;
            sizeInput.Value = 100M;
            sizeInput.BackColor = Color.FromArgb(52, 52, 52);
            sizeInput.ForeColor = Color.FromArgb(235, 235, 235);
            sizeInput.BorderStyle = BorderStyle.FixedSingle;

            var unitLabel = new Label
            {
                AutoSize = false,
                Location = new Point(326, 66),
                Size = new Size(36, 22),
                Text = "单位",
                TextAlign = ContentAlignment.MiddleLeft
            };

            unitInput.Location = new Point(366, 62);
            unitInput.Size = new Size(70, 28);
            unitInput.DropDownStyle = ComboBoxStyle.DropDownList;
            unitInput.FlatStyle = FlatStyle.Flat;
            unitInput.BackColor = Color.FromArgb(52, 52, 52);
            unitInput.ForeColor = Color.FromArgb(235, 235, 235);
            unitInput.Items.AddRange(
                new object[]
                {
                    new RandomSizeUnitOption("B", 1M),
                    new RandomSizeUnitOption("KB", 1024M),
                    new RandomSizeUnitOption("MB", 1024M * 1024M),
                    new RandomSizeUnitOption("GB", 1024M * 1024M * 1024M),
                    new RandomSizeUnitOption("TB", 1024M * 1024M * 1024M * 1024M)
                });
            unitInput.DisplayMember = nameof(RandomSizeUnitOption.Name);
            unitInput.SelectedIndex = 2;
            RestoreSavedParameters();

            var noteLabel = new Label
            {
                AutoSize = false,
                Location = new Point(24, 108),
                Size = new Size(412, 28),
                Text = "将从当前目录及其子目录中随机抽取文件；空文件、超大文件、目录链接和无权限内容会被跳过。",
                ForeColor = Color.FromArgb(180, 180, 180)
            };

            var ignoreLabel = new Label
            {
                AutoSize = false,
                Location = new Point(24, 142),
                Size = new Size(412, 22),
                Text = "忽略规则（可选）",
                TextAlign = ContentAlignment.MiddleLeft
            };

            ignoreInput.Location = new Point(24, 166);
            ignoreInput.Size = new Size(412, 28);
            ignoreInput.BackColor = Color.FromArgb(52, 52, 52);
            ignoreInput.ForeColor = Color.FromArgb(235, 235, 235);
            ignoreInput.BorderStyle = BorderStyle.FixedSingle;
            try
            {
                ignoreInput.Text = ToolsConfig.LoadRandomSelectIgnorePatterns();
            }
            catch
            {
                ignoreInput.Text = string.Empty;
            }
            try
            {
                includeInput.Text = ToolsConfig.LoadRandomSelectRequiredKeywords();
            }
            catch
            {
                includeInput.Text = string.Empty;
            }

            var ignoreNoteLabel = new Label
            {
                AutoSize = false,
                Location = new Point(24, 200),
                Size = new Size(412, 36),
                Text = "支持扩展名（.tmp）、通配符（*.log）和相对路径（cache/*）；多个规则用分号分隔，规则会自动记录。",
                ForeColor = Color.FromArgb(180, 180, 180)
            };

            var includeLabel = new Label
            {
                AutoSize = false,
                Location = new Point(24, 248),
                Size = new Size(412, 22),
                Text = "必须包含的关键字（可选）",
                TextAlign = ContentAlignment.MiddleLeft
            };

            includeInput.Location = new Point(24, 272);
            includeInput.Size = new Size(412, 28);
            includeInput.BackColor = Color.FromArgb(52, 52, 52);
            includeInput.ForeColor = Color.FromArgb(235, 235, 235);
            includeInput.BorderStyle = BorderStyle.FixedSingle;

            var includeNoteLabel = new Label
            {
                AutoSize = false,
                Location = new Point(24, 306),
                Size = new Size(412, 40),
                Text = "在文件名或相对路径中查找，多个关键字用分号分隔；任一命中即可，留空不限制。",
                ForeColor = Color.FromArgb(180, 180, 180)
            };

            startButton.Text = "开始选择";
            startButton.Location = new Point(248, 356);
            startButton.Size = new Size(88, 32);
            ConfigureButton(startButton);
            startButton.Click += StartButton_Click;

            cancelButton.Text = "取消";
            cancelButton.Location = new Point(344, 356);
            cancelButton.Size = new Size(92, 32);
            ConfigureButton(cancelButton);
            cancelButton.DialogResult = DialogResult.Cancel;

            AcceptButton = startButton;
            CancelButton = cancelButton;
            Controls.Add(titleLabel);
            Controls.Add(targetLabel);
            Controls.Add(sizeInput);
            Controls.Add(unitLabel);
            Controls.Add(unitInput);
            Controls.Add(noteLabel);
            Controls.Add(ignoreLabel);
            Controls.Add(ignoreInput);
            Controls.Add(ignoreNoteLabel);
            Controls.Add(includeLabel);
            Controls.Add(includeInput);
            Controls.Add(includeNoteLabel);
            Controls.Add(startButton);
            Controls.Add(cancelButton);
        }

        private void StartButton_Click(object? sender, EventArgs e)
        {
            if (unitInput.SelectedItem is not RandomSizeUnitOption unit ||
                !unit.TryToBytes(sizeInput.Value, out var targetBytes))
            {
                MessageBox.Show(
                    "目标大小超出支持范围，请重新输入。",
                    "随机选择文件",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                sizeInput.Focus();
                return;
            }

            TargetBytes = targetBytes;
            IgnorePatterns = ignoreInput.Text
                .Split(
                    new[] { ';', '|', '\r', '\n' },
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            RequiredKeywords = includeInput.Text
                .Split(
                    new[] { ';', '|', '\r', '\n' },
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            try
            {
                ToolsConfig.SaveRandomSelectSize(
                    sizeInput.Value.ToString(CultureInfo.InvariantCulture));
                ToolsConfig.SaveRandomSelectUnit(unit.Name);
                ToolsConfig.SaveRandomSelectIgnorePatterns(ignoreInput.Text);
                ToolsConfig.SaveRandomSelectRequiredKeywords(includeInput.Text);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"筛选条件保存失败，但本次选择仍会继续：{ex.Message}",
                    "随机选择文件",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            DialogResult = DialogResult.OK;
        }

        private void RestoreSavedParameters()
        {
            try
            {
                var savedSize = ToolsConfig.LoadRandomSelectSize();
                if (decimal.TryParse(
                        savedSize,
                        NumberStyles.Number,
                        CultureInfo.InvariantCulture,
                        out var size) &&
                    size >= sizeInput.Minimum &&
                    size <= sizeInput.Maximum)
                {
                    sizeInput.Value = size;
                }

                var savedUnit = ToolsConfig.LoadRandomSelectUnit();
                foreach (var option in unitInput.Items.OfType<RandomSizeUnitOption>())
                {
                    if (option.Name.Equals(savedUnit, StringComparison.OrdinalIgnoreCase))
                    {
                        unitInput.SelectedItem = option;
                        break;
                    }
                }
            }
            catch
            {
                // 配置不可用时保留默认值
            }
        }

        private static void ConfigureButton(Button button)
        {
            button.BackColor = Color.FromArgb(70, 70, 70);
            button.ForeColor = Color.FromArgb(230, 230, 230);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Color.FromArgb(110, 110, 110);
        }

        private void ApplyDarkTitleBar()
        {
            var enabled = 1;
            DwmSetWindowAttribute(Handle, 20, ref enabled, sizeof(int));
            DwmSetWindowAttribute(Handle, 19, ref enabled, sizeof(int));
        }

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    }

    internal sealed class RandomSelectResultWindow : Form
    {
        private readonly string rootPath;
        private readonly long targetBytes;
        private readonly IReadOnlyList<string> ignorePatterns;
        private readonly IReadOnlyList<string> requiredKeywords;
        private readonly ListView fileList = new ListView();
        private readonly Label summaryLabel = new Label();
        private readonly Label statusLabel = new Label();
        private readonly ProgressBar progressBar = new ProgressBar();
        private readonly Button copyAllButton = new Button();
        private readonly Button reselectButton = new Button();
        private readonly Button closeButton = new Button();
        private readonly ContextMenuStrip resultContextMenu = new ContextMenuStrip();
        private readonly ToolStripMenuItem openFileMenuItem = new ToolStripMenuItem("打开文件");
        private readonly ToolStripMenuItem openFolderMenuItem = new ToolStripMenuItem("打开所在文件夹");
        private readonly ToolStripMenuItem copyPathMenuItem = new ToolStripMenuItem("复制完整路径");
        private readonly ToolStripMenuItem copyFilesMenuItem = new ToolStripMenuItem("复制文件");
        private readonly ToolStripMenuItem cutFilesMenuItem = new ToolStripMenuItem("剪切文件");
        private readonly ToolStripMenuItem pasteFilesMenuItem = new ToolStripMenuItem("粘贴文件");
        private readonly ToolStripMenuItem deleteFilesMenuItem = new ToolStripMenuItem("删除文件");
        private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        private readonly List<RandomFileCandidate> selectedFiles = new List<RandomFileCandidate>();
        private readonly HashSet<string> pendingCutFiles =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool selectionReady;
        private bool selectionLoading;
        private bool fileOperationInProgress;

        public IReadOnlyList<RandomFileCandidate> SelectedFiles => selectedFiles;
        public long SelectedBytes { get; private set; }

        public RandomSelectResultWindow(
            string rootPath,
            long targetBytes,
            IReadOnlyList<string>? ignorePatterns = null,
            IReadOnlyList<string>? requiredKeywords = null)
        {
            this.rootPath = rootPath;
            this.targetBytes = targetBytes;
            this.ignorePatterns = ignorePatterns ?? Array.Empty<string>();
            this.requiredKeywords = requiredKeywords ?? Array.Empty<string>();

            Text = "随机选择文件";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(920, 620);
            MinimumSize = new Size(720, 440);
            Font = new Font("Microsoft YaHei UI", 9F);
            BackColor = Color.FromArgb(32, 32, 32);
            ForeColor = Color.FromArgb(230, 230, 230);
            HandleCreated += (_, _) => ApplyDarkTitleBar();

            fileList.Dock = DockStyle.Fill;
            fileList.View = View.Details;
            fileList.FullRowSelect = true;
            fileList.HideSelection = false;
            fileList.ShowItemToolTips = true;
            fileList.MultiSelect = true;
            fileList.BackColor = Color.FromArgb(32, 32, 32);
            fileList.ForeColor = Color.FromArgb(230, 230, 230);
            fileList.Columns.Add("文件名", 250);
            fileList.Columns.Add("大小", 100, HorizontalAlignment.Right);
            fileList.Columns.Add("相对路径", 520);
            fileList.DoubleClick += (_, _) => OpenSelectedFile();
            ConfigureResultContextMenu();

            // 由 Codex 修改：使用布局容器避免固定坐标在缩放时裁切按钮
            var bottomPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 94,
                Padding = new Padding(10),
                ColumnCount = 2,
                RowCount = 3,
                BackColor = Color.FromArgb(44, 44, 44)
            };
            bottomPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            bottomPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 334F));
            bottomPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            bottomPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            bottomPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            summaryLabel.Dock = DockStyle.Fill;
            summaryLabel.TextAlign = ContentAlignment.MiddleLeft;
            summaryLabel.ForeColor = Color.FromArgb(225, 225, 225);
            summaryLabel.Text = $"目标上限：{RandomFileSizeFormatter.Format(targetBytes)}";
            summaryLabel.Margin = Padding.Empty;

            statusLabel.AutoEllipsis = true;
            statusLabel.Dock = DockStyle.Fill;
            statusLabel.ForeColor = Color.FromArgb(190, 190, 190);
            statusLabel.Text = "正在扫描文件...";
            statusLabel.Margin = new Padding(0, 2, 8, 0);

            progressBar.Dock = DockStyle.Fill;
            progressBar.Style = ProgressBarStyle.Marquee;
            progressBar.MarqueeAnimationSpeed = 30;
            progressBar.Margin = new Padding(0, 5, 8, 0);

            var buttonPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Margin = Padding.Empty
            };

            copyAllButton.Text = "复制全部文件";
            copyAllButton.AutoSize = true;
            copyAllButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            copyAllButton.MinimumSize = new Size(120, 30);
            copyAllButton.Margin = new Padding(6, 7, 0, 0);
            copyAllButton.Enabled = false;
            ConfigureButton(copyAllButton);
            copyAllButton.Click += (_, _) => CopyAllFilesToClipboard();

            reselectButton.Text = "重新选择";
            reselectButton.AutoSize = true;
            reselectButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            reselectButton.MinimumSize = new Size(92, 30);
            reselectButton.Margin = new Padding(6, 7, 0, 0);
            reselectButton.Enabled = false;
            ConfigureButton(reselectButton);
            reselectButton.Click += (_, _) => _ = LoadSelectionAsync(replaceSelection: true);

            closeButton.Text = "关闭";
            closeButton.AutoSize = true;
            closeButton.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            closeButton.MinimumSize = new Size(92, 30);
            closeButton.Margin = new Padding(6, 7, 0, 0);
            closeButton.DialogResult = DialogResult.OK;
            ConfigureButton(closeButton);

            buttonPanel.Controls.Add(closeButton);
            buttonPanel.Controls.Add(reselectButton);
            buttonPanel.Controls.Add(copyAllButton);
            bottomPanel.Controls.Add(summaryLabel, 0, 0);
            bottomPanel.SetColumnSpan(summaryLabel, 2);
            bottomPanel.Controls.Add(statusLabel, 0, 1);
            bottomPanel.Controls.Add(progressBar, 0, 2);
            bottomPanel.Controls.Add(buttonPanel, 1, 1);
            bottomPanel.SetRowSpan(buttonPanel, 2);
            Controls.Add(fileList);
            Controls.Add(bottomPanel);

            Shown += async (_, _) => await LoadSelectionAsync();

            // 由 Codex 修改：关闭前确认手机剪切文件是否已成功粘贴
            FormClosing += RandomSelectResultWindow_FormClosing;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (selectionReady && !selectionLoading && !fileOperationInProgress)
            {
                if (keyData == (Keys.Control | Keys.C))
                {
                    CopySelectedFilesToClipboard(move: false);
                    return true;
                }
                if (keyData == (Keys.Control | Keys.X))
                {
                    CopySelectedFilesToClipboard(move: true);
                    return true;
                }
                if (keyData == (Keys.Control | Keys.V))
                {
                    _ = PasteClipboardFilesAsync();
                    return true;
                }
                if (keyData == (Keys.Control | Keys.A))
                {
                    SelectAllFiles();
                    return true;
                }
                if (keyData == Keys.Delete)
                {
                    _ = DeleteSelectedFilesAsync(permanent: false);
                    return true;
                }
                if (keyData == (Keys.Shift | Keys.Delete))
                {
                    _ = DeleteSelectedFilesAsync(permanent: true);
                    return true;
                }
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void RandomSelectResultWindow_FormClosing(
            object? sender,
            FormClosingEventArgs e)
        {
            if (fileOperationInProgress)
            {
                e.Cancel = true;
                statusLabel.Text = "文件操作完成前无法关闭窗口";
                return;
            }

            if (!ConfirmPendingCutFiles())
            {
                e.Cancel = true;
                return;
            }

            cancellation.Cancel();
        }

        private bool ConfirmPendingCutFiles()
        {
            pendingCutFiles.RemoveWhere(path => !File.Exists(path));
            if (pendingCutFiles.Count == 0)
            {
                return true;
            }

            var answer = MessageBox.Show(
                $"检测到 {pendingCutFiles.Count} 个剪切源文件仍在本机。\n\n" +
                "如果已经确认文件完整粘贴到手机，请选择“是”，将这些源文件移入回收站。\n" +
                "如果尚未粘贴或无法确定结果，请选择“否”，保留源文件。\n" +
                "选择“取消”可返回结果窗口。",
                "完成手机剪切",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Warning);
            if (answer == DialogResult.Cancel)
            {
                return false;
            }
            if (answer == DialogResult.No)
            {
                pendingCutFiles.Clear();
                return true;
            }

            var result = DeleteFiles(pendingCutFiles.ToArray(), permanent: false);
            pendingCutFiles.ExceptWith(result.DeletedPaths);
            if (result.Failures.Count > 0)
            {
                ShowOperationFailures("部分剪切源文件移入回收站失败", result.Failures);
                return false;
            }
            return true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                cancellation.Dispose();
                resultContextMenu.Dispose();
            }
            base.Dispose(disposing);
        }

        private async Task LoadSelectionAsync(bool replaceSelection = false)
        {
            if (selectionLoading || fileOperationInProgress)
            {
                return;
            }

            var previousSelectionReady = selectionReady;
            selectionLoading = true;
            selectionReady = false;
            SetSelectionLoadingState(
                active: true,
                replaceSelection ? "正在重新选择文件..." : "正在扫描文件...");
            try
            {
                var scanResult = await Task.Run(
                    () => RandomFileSelector.Scan(
                        rootPath,
                        targetBytes,
                        cancellation.Token,
                        ignorePatterns,
                        requiredKeywords),
                    cancellation.Token);
                if (IsDisposed || cancellation.IsCancellationRequested)
                {
                    selectionReady = previousSelectionReady;
                    return;
                }

                var newSelection = RandomFileSelector.PickRandomFiles(
                    scanResult.Candidates,
                    targetBytes);
                selectedFiles.Clear();
                selectedFiles.AddRange(newSelection);
                SelectedBytes = selectedFiles.Sum(file => file.Length);
                selectionReady = true;
                PopulateFileList();

                var skippedDescription = scanResult.SkippedFileCount > 0
                    ? $"，跳过 {scanResult.SkippedFileCount} 个空文件、超大文件或链接"
                    : string.Empty;
                var inaccessibleDescription = scanResult.InaccessibleDirectoryCount > 0
                    ? $"，{scanResult.InaccessibleDirectoryCount} 个目录无法访问"
                    : string.Empty;
                var ignoredDescription = scanResult.IgnoredFileCount > 0
                    ? $"，忽略 {scanResult.IgnoredFileCount} 个匹配规则的文件"
                    : string.Empty;
                var keywordDescription = scanResult.KeywordFilteredFileCount > 0
                    ? $"；{scanResult.KeywordFilteredFileCount} 个文件未包含关键字"
                    : string.Empty;
                statusLabel.Text =
                    $"{(replaceSelection ? "已重新选择；" : string.Empty)}" +
                    $"扫描 {scanResult.ScannedFileCount} 个文件" +
                    $"{ignoredDescription}{skippedDescription}" +
                    $"{inaccessibleDescription}{keywordDescription}";
                if (selectedFiles.Count == 0)
                {
                    statusLabel.Text += "；没有找到可选择的文件";
                }
            }
            catch (OperationCanceledException)
            {
                selectionReady = previousSelectionReady;
            }
            catch (Exception ex)
            {
                selectionReady = previousSelectionReady;
                statusLabel.Text = "扫描失败";
                MessageBox.Show(
                    $"无法扫描当前目录：{ex.Message}",
                    "随机选择文件",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                if (!IsDisposed)
                {
                    selectionLoading = false;
                    SetSelectionLoadingState(active: false);
                }
            }
        }

        private void PopulateFileList()
        {
            fileList.BeginUpdate();
            try
            {
                fileList.Items.Clear();
                foreach (var file in selectedFiles)
                {
                    var item = new ListViewItem(Path.GetFileName(file.FilePath))
                    {
                        Tag = file,
                        ToolTipText = file.FilePath
                    };
                    item.SubItems.Add(RandomFileSizeFormatter.Format(file.Length));
                    item.SubItems.Add(file.RelativePath);
                    fileList.Items.Add(item);
                }
            }
            finally
            {
                fileList.EndUpdate();
            }

            summaryLabel.Text =
                $"目标上限：{RandomFileSizeFormatter.Format(targetBytes)}    " +
                $"已选择：{selectedFiles.Count} 个    " +
                $"合计：{RandomFileSizeFormatter.Format(SelectedBytes)}";
            copyAllButton.Enabled = !selectionLoading && selectedFiles.Count > 0;
            reselectButton.Enabled = !selectionLoading && selectionReady;
        }

        private void ConfigureResultContextMenu()
        {
            resultContextMenu.ShowImageMargin = false;
            resultContextMenu.BackColor = Color.FromArgb(44, 44, 44);
            resultContextMenu.ForeColor = Color.FromArgb(230, 230, 230);
            resultContextMenu.Renderer = new ToolStripProfessionalRenderer(new DarkMenuColorTable());
            openFileMenuItem.ForeColor = Color.FromArgb(230, 230, 230);
            openFolderMenuItem.ForeColor = Color.FromArgb(230, 230, 230);
            copyPathMenuItem.ForeColor = Color.FromArgb(230, 230, 230);
            copyFilesMenuItem.ForeColor = Color.FromArgb(230, 230, 230);
            cutFilesMenuItem.ForeColor = Color.FromArgb(230, 230, 230);
            pasteFilesMenuItem.ForeColor = Color.FromArgb(230, 230, 230);
            deleteFilesMenuItem.ForeColor = Color.FromArgb(230, 230, 230);
            openFileMenuItem.Click += (_, _) => OpenSelectedFile();
            openFolderMenuItem.Click += (_, _) => OpenSelectedFolder();
            copyPathMenuItem.Click += (_, _) => CopySelectedPath();
            copyFilesMenuItem.ShortcutKeys = Keys.Control | Keys.C;
            copyFilesMenuItem.Click += (_, _) => CopySelectedFilesToClipboard(move: false);
            cutFilesMenuItem.ShortcutKeys = Keys.Control | Keys.X;
            cutFilesMenuItem.Click += (_, _) => CopySelectedFilesToClipboard(move: true);
            pasteFilesMenuItem.ShortcutKeys = Keys.Control | Keys.V;
            pasteFilesMenuItem.Click += (_, _) => _ = PasteClipboardFilesAsync();
            deleteFilesMenuItem.ShortcutKeys = Keys.Delete;
            deleteFilesMenuItem.Click += (_, _) => _ = DeleteSelectedFilesAsync(permanent: false);
            resultContextMenu.Items.Add(openFileMenuItem);
            resultContextMenu.Items.Add(openFolderMenuItem);
            resultContextMenu.Items.Add(copyPathMenuItem);
            resultContextMenu.Items.Add(new ToolStripSeparator());
            resultContextMenu.Items.Add(copyFilesMenuItem);
            resultContextMenu.Items.Add(cutFilesMenuItem);
            resultContextMenu.Items.Add(pasteFilesMenuItem);
            resultContextMenu.Items.Add(new ToolStripSeparator());
            resultContextMenu.Items.Add(deleteFilesMenuItem);
            resultContextMenu.Opening += ResultContextMenu_Opening;
            fileList.ContextMenuStrip = resultContextMenu;
        }

        private void ResultContextMenu_Opening(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (fileList.Items.Count == 0)
            {
                e.Cancel = true;
                return;
            }

            // 由 Codex 修改：ListView 命中测试需要分别传入坐标
            var point = fileList.PointToClient(Cursor.Position);
            var item = fileList.GetItemAt(point.X, point.Y);

            if (item != null)
            {
                item.Selected = true;
                item.Focused = true;
            }

            var hasSelection = fileList.SelectedItems.Count > 0;
            var canModify = selectionReady && !fileOperationInProgress;
            copyFilesMenuItem.Enabled = hasSelection && canModify;
            cutFilesMenuItem.Enabled = hasSelection && canModify;
            deleteFilesMenuItem.Enabled = hasSelection && canModify;
            try
            {
                pasteFilesMenuItem.Enabled = canModify && Clipboard.ContainsFileDropList();
            }
            catch
            {
                pasteFilesMenuItem.Enabled = false;
            }
        }

        private RandomFileCandidate? GetSelectedFile()
        {
            return fileList.SelectedItems.Count > 0
                ? fileList.SelectedItems[0].Tag as RandomFileCandidate
                : null;
        }

        private List<RandomFileCandidate> GetSelectedFiles()
        {
            return fileList.SelectedItems
                .Cast<ListViewItem>()
                .Select(item => item.Tag as RandomFileCandidate)
                .OfType<RandomFileCandidate>()
                .ToList();
        }

        private void SelectAllFiles()
        {
            foreach (ListViewItem item in fileList.Items)
            {
                item.Selected = true;
            }
            fileList.Focus();
        }

        private void CopySelectedFilesToClipboard(bool move)
        {
            var files = GetSelectedFiles();
            if (files.Count == 0)
            {
                statusLabel.Text = "请先选择要操作的文件";
                return;
            }

            try
            {
                if (WindowsFileClipboard.SetFiles(
                    files.Select(file => file.FilePath),
                    move,
                    rootPath))
                {
                    pendingCutFiles.Clear();
                    if (move)
                    {
                        pendingCutFiles.UnionWith(files.Select(file => file.FilePath));
                    }
                    statusLabel.Text = move
                        ? $"已剪切 {files.Count} 个文件；粘贴完成后关闭窗口可删除源文件"
                        : $"已复制 {files.Count} 个文件，可在目标目录粘贴";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"无法写入文件剪贴板：{ex.Message}",
                    "随机选择文件",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void CopyAllFilesToClipboard()
        {
            if (selectedFiles.Count == 0)
            {
                statusLabel.Text = "当前没有可复制的文件";
                return;
            }

            try
            {
                if (WindowsFileClipboard.SetFiles(
                    selectedFiles.Select(file => file.FilePath),
                    move: false,
                    shellRootPath: rootPath))
                {
                    pendingCutFiles.Clear();
                    statusLabel.Text =
                        $"已复制 {selectedFiles.Count} 个文件，可在资源管理器或手机中粘贴";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"无法写入文件剪贴板：{ex.Message}",
                    "随机选择文件",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void OpenSelectedFile()
        {
            var file = GetSelectedFile();
            if (file == null)
            {
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(file.FilePath)
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"无法打开文件：{ex.Message}",
                    "随机选择文件",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void OpenSelectedFolder()
        {
            var file = GetSelectedFile();
            if (file == null)
            {
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{file.FilePath}\"")
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"无法打开所在文件夹：{ex.Message}",
                    "随机选择文件",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void CopySelectedPath()
        {
            var file = GetSelectedFile();
            if (file != null)
            {
                CopyPaths(new[] { file.FilePath });
            }
        }

        private void CopyPaths(IEnumerable<string> paths)
        {
            try
            {
                Clipboard.SetText(string.Join(Environment.NewLine, paths));
                pendingCutFiles.Clear();
                statusLabel.Text = "已复制文件路径";
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"无法复制文件路径：{ex.Message}",
                    "随机选择文件",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private async Task PasteClipboardFilesAsync()
        {
            if (!selectionReady || fileOperationInProgress)
            {
                return;
            }

            string[] clipboardFiles;
            bool move;
            try
            {
                if (!WindowsFileClipboard.TryGetFiles(out clipboardFiles, out move))
                {
                    statusLabel.Text = "剪贴板中没有可粘贴的文件";
                    return;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"无法读取文件剪贴板：{ex.Message}",
                    "随机选择文件",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            var operations = new List<(string Source, string Target)>();
            var skippedCount = 0;
            foreach (var source in clipboardFiles)
            {
                if (!File.Exists(source))
                {
                    skippedCount++;
                    continue;
                }

                var target = Path.Combine(rootPath, Path.GetFileName(source));
                var samePath = string.Equals(
                    Path.GetFullPath(source),
                    Path.GetFullPath(target),
                    StringComparison.OrdinalIgnoreCase);
                if (samePath)
                {
                    if (move)
                    {
                        skippedCount++;
                        continue;
                    }
                    target = GetUniqueCopyPath(target);
                }
                else if (!move && File.Exists(target))
                {
                    target = GetUniqueCopyPath(target);
                }

                operations.Add((source, target));
            }

            var overwrite = false;
            if (move)
            {
                var conflicts = operations
                    .Where(operation => File.Exists(operation.Target))
                    .ToList();
                if (conflicts.Count > 0)
                {
                    var answer = MessageBox.Show(
                        $"当前目录已有 {conflicts.Count} 个同名文件。\n" +
                        "选择“是”覆盖，选择“否”跳过同名文件。",
                        "粘贴文件",
                        MessageBoxButtons.YesNoCancel,
                        MessageBoxIcon.Warning);
                    if (answer == DialogResult.Cancel)
                    {
                        return;
                    }
                    if (answer == DialogResult.No)
                    {
                        var conflictTargets = conflicts
                            .Select(operation => operation.Target)
                            .ToHashSet(StringComparer.OrdinalIgnoreCase);
                        operations.RemoveAll(operation => conflictTargets.Contains(operation.Target));
                        skippedCount += conflicts.Count;
                    }
                    else
                    {
                        overwrite = true;
                    }
                }
            }

            if (operations.Count == 0)
            {
                statusLabel.Text = "没有可粘贴的文件";
                return;
            }

            SetFileOperationState(
                active: true,
                move ? "正在移动文件..." : "正在复制文件...");
            try
            {
                var result = await Task.Run(
                    () => ExecutePasteOperations(operations, move, overwrite));
                if (move)
                {
                    pendingCutFiles.Clear();
                }
                statusLabel.Text =
                    $"已{(move ? "移动" : "复制")} {result.SuccessCount} 个文件到当前目录";
                if (skippedCount > 0)
                {
                    statusLabel.Text += $"，跳过 {skippedCount} 个文件";
                }
                if (result.Failures.Count > 0)
                {
                    ShowOperationFailures("部分文件粘贴失败", result.Failures);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"粘贴文件失败：{ex.Message}",
                    "随机选择文件",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                SetFileOperationState(active: false);
            }
        }

        private async Task DeleteSelectedFilesAsync(bool permanent)
        {
            if (!selectionReady || fileOperationInProgress)
            {
                return;
            }

            var files = GetSelectedFiles();
            if (files.Count == 0)
            {
                statusLabel.Text = "请先选择要删除的文件";
                return;
            }

            var message = permanent
                ? $"确定永久删除选中的 {files.Count} 个文件吗？此操作无法恢复。"
                : $"确定将选中的 {files.Count} 个文件移入回收站吗？";
            var answer = MessageBox.Show(
                message,
                permanent ? "永久删除文件" : "删除文件",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes)
            {
                return;
            }

            SetFileOperationState(
                active: true,
                permanent ? "正在永久删除文件..." : "正在移入回收站...");
            try
            {
                var result = await Task.Run(
                    () => DeleteFiles(files.Select(file => file.FilePath), permanent));
                var deletedPaths = result.DeletedPaths.ToHashSet(StringComparer.OrdinalIgnoreCase);
                selectedFiles.RemoveAll(file => deletedPaths.Contains(file.FilePath));
                SelectedBytes = selectedFiles.Sum(file => file.Length);
                PopulateFileList();
                statusLabel.Text = permanent
                    ? $"已永久删除 {result.DeletedPaths.Count} 个文件"
                    : $"已将 {result.DeletedPaths.Count} 个文件移入回收站";
                if (result.Failures.Count > 0)
                {
                    ShowOperationFailures("部分文件删除失败", result.Failures);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"删除文件失败：{ex.Message}",
                    "随机选择文件",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                SetFileOperationState(active: false);
            }
        }

        private void SetSelectionLoadingState(bool active, string status = "")
        {
            fileList.Enabled = !active;
            reselectButton.Enabled = !active && selectionReady;
            copyAllButton.Enabled = !active && selectedFiles.Count > 0;
            progressBar.Visible = active;
            progressBar.Style = ProgressBarStyle.Marquee;
            if (active)
            {
                statusLabel.Text = status;
            }
        }

        private void SetFileOperationState(bool active, string status = "")
        {
            fileOperationInProgress = active;
            fileList.Enabled = !active;
            closeButton.Enabled = !active;
            reselectButton.Enabled = !active && selectionReady;
            progressBar.Visible = active;
            progressBar.Style = ProgressBarStyle.Marquee;
            if (active)
            {
                statusLabel.Text = status;
            }
            copyAllButton.Enabled = !active && selectedFiles.Count > 0;
        }

        private static (int SuccessCount, List<string> Failures) ExecutePasteOperations(
            List<(string Source, string Target)> operations,
            bool move,
            bool overwrite)
        {
            var failures = new List<string>();
            var successCount = 0;
            foreach (var operation in operations)
            {
                try
                {
                    if (move)
                    {
                        File.Move(operation.Source, operation.Target, overwrite);
                    }
                    else
                    {
                        File.Copy(operation.Source, operation.Target, overwrite: false);
                    }
                    successCount++;
                }
                catch (Exception ex)
                {
                    failures.Add($"{operation.Source}：{ex.Message}");
                }
            }
            return (successCount, failures);
        }

        private static (List<string> DeletedPaths, List<string> Failures) DeleteFiles(
            IEnumerable<string> paths,
            bool permanent)
        {
            var deletedPaths = new List<string>();
            var failures = new List<string>();
            foreach (var path in paths)
            {
                try
                {
                    if (!File.Exists(path))
                    {
                        deletedPaths.Add(path);
                        continue;
                    }

                    if (permanent)
                    {
                        File.Delete(path);
                    }
                    else
                    {
                        FileSystem.DeleteFile(
                            path,
                            UIOption.OnlyErrorDialogs,
                            RecycleOption.SendToRecycleBin,
                            UICancelOption.ThrowException);
                    }

                    if (File.Exists(path))
                    {
                        throw new IOException("文件仍然存在");
                    }
                    deletedPaths.Add(path);
                }
                catch (Exception ex)
                {
                    failures.Add($"{path}：{ex.Message}");
                }
            }
            return (deletedPaths, failures);
        }

        private static string GetUniqueCopyPath(string targetPath)
        {
            var directory = Path.GetDirectoryName(targetPath) ?? ".";
            var fileName = Path.GetFileNameWithoutExtension(targetPath);
            var extension = Path.GetExtension(targetPath);
            var candidate = Path.Combine(directory, $"{fileName} - 副本{extension}");
            var index = 2;
            while (File.Exists(candidate) || Directory.Exists(candidate))
            {
                candidate = Path.Combine(directory, $"{fileName} - 副本 ({index}){extension}");
                index++;
            }
            return candidate;
        }

        private void ShowOperationFailures(string title, IReadOnlyCollection<string> failures)
        {
            var details = string.Join(
                Environment.NewLine,
                failures.Take(5));
            if (failures.Count > 5)
            {
                details += $"{Environment.NewLine}另有 {failures.Count - 5} 个失败项未显示";
            }
            MessageBox.Show(
                $"{title}：{failures.Count} 个。{Environment.NewLine}{details}",
                "随机选择文件",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        private static void ConfigureButton(Button button)
        {
            button.BackColor = Color.FromArgb(70, 70, 70);
            button.ForeColor = Color.FromArgb(230, 230, 230);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Color.FromArgb(110, 110, 110);
        }

        private void ApplyDarkTitleBar()
        {
            var enabled = 1;
            DwmSetWindowAttribute(Handle, 20, ref enabled, sizeof(int));
            DwmSetWindowAttribute(Handle, 19, ref enabled, sizeof(int));
        }

        private sealed class DarkMenuColorTable : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Color.FromArgb(44, 44, 44);
            public override Color MenuItemSelected => Color.FromArgb(70, 70, 70);
            public override Color MenuItemBorder => Color.FromArgb(110, 110, 110);
            public override Color MenuBorder => Color.FromArgb(110, 110, 110);
            public override Color ImageMarginGradientBegin => Color.FromArgb(44, 44, 44);
            public override Color ImageMarginGradientMiddle => Color.FromArgb(44, 44, 44);
            public override Color ImageMarginGradientEnd => Color.FromArgb(44, 44, 44);
        }

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    }
}
#endregion
