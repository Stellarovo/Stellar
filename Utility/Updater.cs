using SharpCompress.Archives;
using SharpCompress.Archives.Zip;
using SharpCompress.Readers;
using SharpCompress.Readers.Zip;
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Input;
using ZipArchive = SharpCompress.Archives.Zip.ZipArchive;



// 文件职责：更新辅助组件：读取远端版本清单、检查本地程序校验值、下载更新压缩包并启动外部补丁程序。
// 说明范围：本文件的类型、字段和方法均围绕上述软件子系统展开；下方注释按实际代码行为说明。
namespace StellarWatch.Utility
{
    
    // 类型说明：版本更新控制器；读取 Manifest 版本信息、校验当前可执行文件并启动补丁流程。
    public static class Updater
    {
        public const int Version = 35;
        public const string VersionString = "Stellar 1.0";
        private const string ManifestUrl = "";
        private static Manifest manifest;

        
        
        // 代码作用：首次调用时下载并解密远端版本清单；比较清单版本与当前版本号，下载失败或清单不可用时按当前实现返回最新。
        // 软件位置：该成员归属「更新辅助组件：读取远端版本清单、检查本地程序校验值、下载更新压缩包并启动外部补丁程序。」组件，是该组件在软件运行流程中的具体实现。
        public static bool IsLatest()
        {
            if (manifest == null)
            {
                try
                {
                    using var wc = new WebClient();
                    var response = wc.DownloadString(ManifestUrl);

                    if (response.Length < 10)
                        return true;

                    var crypt = new Crypto();
                    manifest = crypt.Decrypt(response.Trim().ToBytes()).Deserialize<Manifest>();
                }
                catch (Exception e)
                {
                    return true;
                }
            }

            return manifest.Version <= Version;
        }

        
        
        // 代码作用：确保已尝试读取版本清单，再计算当前可执行文件 MD5 并与清单值比较，判断文件是否与清单匹配。
        // 软件位置：该成员归属「更新辅助组件：读取远端版本清单、检查本地程序校验值、下载更新压缩包并启动外部补丁程序。」组件，是该组件在软件运行流程中的具体实现。
        public static bool IsProtected()
        {
            IsLatest();
            if (manifest is null)
                return true;
            return MD5.HashData(File.ReadAllBytes(Process.GetCurrentProcess().MainModule.FileName)).ToHexString() != manifest.MD5;
        }

        
        
        // 代码作用：下载清单指定的更新 ZIP，优先使用系统 ZipFile 解压，遇到加密包时使用 SharpCompress 密码方式解压，随后启动补丁程序。
        // 软件位置：该成员归属「更新辅助组件：读取远端版本清单、检查本地程序校验值、下载更新压缩包并启动外部补丁程序。」组件，是该组件在软件运行流程中的具体实现。
        public static bool Update()
        {
            var name = "sw_update.zip";
            using var wc = new WebClient();
            wc.DownloadFile(manifest.DownloadUrl, name);

            var dir = Path.Combine(App.ExeDirectory, "temp");
            Directory.CreateDirectory(dir);
            try
            {
                ZipFile.ExtractToDirectory(name, dir, true);
            }
            catch (InvalidDataException)
            {
                using var fs = File.OpenRead(name);
                using var zip = ArchiveFactory.OpenArchive(fs, new ReaderOptions() { Password = "1234" });
                zip.WriteToDirectory(dir, new SharpCompress.Common.ExtractionOptions() { Overwrite = true, ExtractFullPath = true });
            }

            RunPatcher("update");

            return true;
        }

        
        
        // 代码作用：在程序目录启动 patcher.exe，并把调用方提供的参数传递给补丁进程。
        // 软件位置：该成员归属「更新辅助组件：读取远端版本清单、检查本地程序校验值、下载更新压缩包并启动外部补丁程序。」组件，是该组件在软件运行流程中的具体实现。
        public static void RunPatcher(string args = null)
        {
            ProcessStartInfo startInfo = new ProcessStartInfo
            {
                FileName = "patcher.exe",
                WorkingDirectory = App.ExeDirectory,
                UseShellExecute = false,
                Arguments = args ?? string.Empty
            };

            Process.Start(startInfo);
        }
    }

    
    // 类型说明：远端版本清单模型；保存最新版本号、更新下载地址和本地程序校验用 MD5 字符串。
    public class Manifest
    {
        // 成员说明：远端版本号：来自更新清单，用于与 Updater.Version 比较是否存在新版本。
        public int Version { get; set; }
        // 成员说明：更新包下载地址：由远端清单提供，供更新流程下载对应版本的压缩包。
        public string DownloadUrl { get; set; }
        // 成员说明：程序校验摘要：保存清单中对应可执行文件的 MD5 值，供 IsProtected 检查文件完整性。
        public string MD5 { get; set; }
    }
}
