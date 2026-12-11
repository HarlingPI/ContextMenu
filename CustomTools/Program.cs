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
            Console.BufferHeight = 30000;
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
            // 由 Codex 修改：右键工具执行完成后直接退出并关闭控制台窗口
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
            }
        }
    }
}
