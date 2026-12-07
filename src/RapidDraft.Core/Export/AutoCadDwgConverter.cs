using System.Diagnostics;
using System.Text;
using Microsoft.Win32;
using RapidDraft.Core.Settings;

namespace RapidDraft.Core.Export;

/// <summary>
/// 把 DXF 中间文件用 AutoCAD Core Console（accoreconsole.exe）另存为可编辑 DWG 2018。
/// 移植自原版 AutoCadDwgConverter（去掉进度回调）。未装 AutoCAD 时返回 Failed。
/// </summary>
public static class AutoCadDwgConverter
{
    private const int ConsoleTimeoutMilliseconds = 30000;

    public static AutoCadDwgConversionResult Convert(string dxfPath, string dwgPath)
    {
        if (!File.Exists(dxfPath))
        {
            return AutoCadDwgConversionResult.Failed("DWG 中间 DXF 不存在。");
        }
        IReadOnlyList<string> consoles = FindCoreConsoles();
        if (consoles.Count == 0)
        {
            return AutoCadDwgConversionResult.Failed("未找到可用的 AutoCAD Core Console（accoreconsole.exe）。");
        }

        var errors = new List<string>();
        foreach (string console in consoles)
        {
            string label = Path.GetFileName(Path.GetDirectoryName(console)) ?? "AutoCAD";
            string script = Path.Combine(Path.GetTempPath(), "RapidDraft_DWG_" + Guid.NewGuid().ToString("N") + ".scr");
            try
            {
                string? dir = Path.GetDirectoryName(Path.GetFullPath(dwgPath));
                if (!string.IsNullOrWhiteSpace(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                if (File.Exists(dwgPath))
                {
                    File.Delete(dwgPath);
                }
                File.WriteAllText(script, BuildSaveScript(dwgPath), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

                using var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = console,
                        Arguments = $"/i \"{dxfPath}\" /s \"{script}\" /l en-US",
                        WorkingDirectory = dir ?? Path.GetTempPath(),
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        WindowStyle = ProcessWindowStyle.Hidden
                    }
                };
                if (!process.Start())
                {
                    throw new InvalidOperationException("进程未能启动。");
                }
                if (!process.WaitForExit(ConsoleTimeoutMilliseconds))
                {
                    try { process.Kill(); } catch { }
                    throw new TimeoutException(label + " 转换超时。");
                }
                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException($"{label} 返回错误代码 {process.ExitCode}。");
                }
                if (!IsValidDwg(dwgPath))
                {
                    throw new InvalidDataException(label + " 未生成有效的 DWG 文件。");
                }

                try { AppConfiguration.WriteAllText("dwg-core-console.txt", console); } catch { }
                return new AutoCadDwgConversionResult(true, console, null);
            }
            catch (Exception ex)
            {
                errors.Add(label + "：" + ex.Message);
                try { if (File.Exists(dwgPath)) File.Delete(dwgPath); } catch { }
            }
            finally
            {
                try { if (File.Exists(script)) File.Delete(script); } catch { }
            }
        }
        return AutoCadDwgConversionResult.Failed(string.Join("；", errors));
    }

    public static string BuildSaveScript(string dwgPath)
    {
        string path = Path.GetFullPath(dwgPath).Replace('\\', '/').Replace("\"", "\"\"");
        return "_.DIMREGEN\r\n_.REGENALL\r\n_.SAVEAS\r\n2018\r\n\"" + path + "\"\r\n_.QUIT\r\n";
    }

    public static bool IsValidDwg(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length < 100)
            {
                return false;
            }
            using FileStream fs = File.OpenRead(path);
            var header = new byte[6];
            return fs.Read(header, 0, header.Length) == header.Length
                && Encoding.ASCII.GetString(header).StartsWith("AC10", StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    public static IReadOnlyList<string> FindCoreConsoles()
    {
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string? configured = Environment.GetEnvironmentVariable("RAPIDDRAFT_ACCORECONSOLE");
        string? cached = null;
        try
        {
            string path = AppConfiguration.ReadPath("dwg-core-console.txt");
            if (File.Exists(path))
            {
                cached = File.ReadAllText(path).Trim();
            }
        }
        catch { }

        Add(configured);
        Add(cached);

        try
        {
            foreach (Process process in Process.GetProcessesByName("acad"))
            {
                try
                {
                    Add(Path.Combine(Path.GetDirectoryName(process.MainModule?.FileName) ?? "", "accoreconsole.exe"));
                }
                catch { }
                finally { process.Dispose(); }
            }
        }
        catch { }

        foreach (RegistryView view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            try
            {
                using RegistryKey? key = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view).OpenSubKey("SOFTWARE\\Autodesk\\AutoCAD");
                CollectRegistryInstallations(key, found, 0);
            }
            catch { }
        }

        foreach (DriveInfo drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
        {
            for (int year = 2030; year >= 2015; year--)
            {
                Add(Path.Combine(drive.RootDirectory.FullName, "Program Files", "Autodesk", "AutoCAD " + year, "accoreconsole.exe"));
            }
        }

        return found
            .OrderByDescending(x => string.Equals(x, configured, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(x => string.Equals(x, cached, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(IsRunningAutoCadConsole)
            .ThenByDescending(InstallationYear)
            .ThenBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();

        void Add(string? path)
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                found.Add(Path.GetFullPath(path));
            }
        }
    }

    private static void CollectRegistryInstallations(RegistryKey? key, HashSet<string> found, int depth)
    {
        if (key == null || depth > 3)
        {
            return;
        }
        foreach (string name in new[] { "InstallLocation", "Location", "AcadLocation" })
        {
            try
            {
                string? value = key.GetValue(name) as string;
                if (!string.IsNullOrWhiteSpace(value))
                {
                    string path = Path.Combine(value, "accoreconsole.exe");
                    if (File.Exists(path))
                    {
                        found.Add(Path.GetFullPath(path));
                    }
                }
            }
            catch { }
        }
        foreach (string name in key.GetSubKeyNames())
        {
            try
            {
                using RegistryKey? sub = key.OpenSubKey(name);
                CollectRegistryInstallations(sub, found, depth + 1);
            }
            catch { }
        }
    }

    private static bool IsRunningAutoCadConsole(string consolePath)
    {
        try
        {
            string? dir = Path.GetDirectoryName(consolePath);
            foreach (Process process in Process.GetProcessesByName("acad"))
            {
                try
                {
                    if (string.Equals(Path.GetDirectoryName(process.MainModule?.FileName), dir, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
                catch { }
                finally { process.Dispose(); }
            }
        }
        catch { }
        return false;
    }

    private static int InstallationYear(string path)
    {
        string? dir = Path.GetFileName(Path.GetDirectoryName(path));
        if (dir == null)
        {
            return 0;
        }
        for (int year = 2030; year >= 2015; year--)
        {
            if (dir.Contains(year.ToString(), StringComparison.Ordinal))
            {
                return year;
            }
        }
        return 0;
    }
}
