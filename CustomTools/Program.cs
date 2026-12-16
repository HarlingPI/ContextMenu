using ConsoleKit;
using CustomTools.Tools;
using Microsoft.Win32;
using PIToolKit.Public.Reflection;
using PIToolKit.Public.Utils;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Resources;
using System.Runtime.CompilerServices;
using System.Text;

namespace CustomTools
{
    internal class Program
    {
        public readonly static Dictionary<string, ITool> Tools;
        public readonly static string Version;
        static Program()
        {
            //强制更改工作目录，覆盖右键菜单被重定向的目录
            Directory.SetCurrentDirectory(AppContext.BaseDirectory);

            var interfacetype = typeof(ITool);
            Tools = typeof(ITool).Assembly.GetTypes()
                .Where(t => interfacetype.IsAssignableFrom(t))
                .Where(t => !t.IsInterface)
                .Where(t => !t.IsAbstract)
                .Select(t => ReflectUtils.CreateInstance(t))
                .ToDictionary(t => t.GetType().Name, t => (ITool)t);

            //获取当前程序集
            var assembly = Assembly.GetExecutingAssembly();
            //获取文件版本
            var fileVersionAttr = assembly.GetCustomAttribute<AssemblyFileVersionAttribute>();
            Version = fileVersionAttr?.Version ?? "0.0.0";
        }

        // 由 Codex 修改：WinForms 结果窗口需要 STA 线程
        [STAThread]
        static void Main(string[] args)
        {
            // 由 Codex 修改：仅在真实控制台设置缓冲区高度，兼容输出重定向
            if (!Console.IsOutputRedirected)
            {
                Console.BufferHeight = 30000;
            }
            Console.InputEncoding = Encoding.UTF8;
            Console.OutputEncoding = Encoding.UTF8;
            //注册非Unicode编码
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            VirtualTerminal.Enable();
#if DEBUG
            //args = new[] { @"E:\视频\动漫\3D\[AnimationAkt]", "Classify" };
            args = new[] { "D:/InstallFolder/迅雷下载/新建文件夹/", "Flatten" };
            //args = new[] { @"C:\Users\Harling\Desktop\新建文件夹", "Clean" };
            //args = new[] { @"E:\视频\动漫\2D", "Rename" };
            //args = new[] { @"D:\FFOutput\Temp\短片", "VideoCheck" };
#endif
            // 由 Codex 修改：手动安装或更新后保留按键等待
            if (args.IsNullOrEmpty())
            {
                SystemMenu.CheckInstall();
                Console.ReadKey();
            }
            else
            {
                var path = args[0].Trim();
                using (var scope = new ConsoleScope(foreground: ConsoleColor.Blue))
                {
                    Console.WriteLine($"{path}>{args[1]}");
                }
                Tools[args[1]].Process(path);

                // 由 Codex 修改：所有右键工具完成后统一倒计时关闭
                AutoCloseConsole();
            }
        }

        #region 由 Codex 添加：工具完成后统一退出倒计时

        private static void AutoCloseConsole(int seconds = 10)
        {
            Console.WriteLine();
            for (var remain = seconds; remain > 0; remain--)
            {
                var message = $"{remain} 秒后自动关闭控制台...";
                Console.Write($"\r{message}".PadRight(48));
                Console.Out.Flush();
                Thread.Sleep(1000);
            }
            Console.WriteLine();
        }

        #endregion
    }
}
