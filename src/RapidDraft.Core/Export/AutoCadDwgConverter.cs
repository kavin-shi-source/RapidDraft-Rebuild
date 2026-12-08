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
    private const int ConsoleTimeoutMilliseconds = 120000;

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
        string target = Path.GetFullPath(dwgPath);
        string directory = Path.GetDirectoryName(target) ?? Path.GetTempPath();
        Directory.CreateDirectory(directory);
        foreach (string console in consoles)
        {
            string label = Path.GetFileName(Path.GetDirectoryName(console)) ?? "AutoCAD";
            string job = Path.Combine(Path.GetTempPath(), "RapidDraft_DWG_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(job);
            string input = Path.Combine(job, "input.dxf");
            string script = Path.Combine(job, "convert.scr");
            string stage = Path.Combine(directory, ".RapidDraft_" + Guid.NewGuid().ToString("N") + ".dwg");
            string converted = Path.Combine(job, "output.dwg");
            try
            {
                File.Copy(dxfPath, input);
                // The script uses an ASCII basename, avoiding locale-dependent encoding of the user-selected path.
                File.WriteAllText(script, BuildSaveScript("output.dwg"), new UTF8Encoding(false));
                var startInfo = new ProcessStartInfo
                {
                    FileName = console,
                    WorkingDirectory = job,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                startInfo.ArgumentList.Add("/i"); startInfo.ArgumentList.Add(input);
                startInfo.ArgumentList.Add("/s"); startInfo.ArgumentList.Add(script);
                startInfo.ArgumentList.Add("/l"); startInfo.ArgumentList.Add("en-US");
                File.WriteAllText(Path.Combine(job, "command.txt"), console + Environment.NewLine + string.Join(Environment.NewLine, startInfo.ArgumentList));
                using (var process = new Process { StartInfo = startInfo })
                using (var stdout = File.Create(Path.Combine(job, "stdout.log")))
                using (var stderr = File.Create(Path.Combine(job, "stderr.log")))
                {
                    if (!process.Start()) throw new InvalidOperationException("进程未能启动。");
                    Task output = process.StandardOutput.BaseStream.CopyToAsync(stdout);
                    Task error = process.StandardError.BaseStream.CopyToAsync(stderr);
                    if (!process.WaitForExit(ConsoleTimeoutMilliseconds))
                    {
                        try { process.Kill(entireProcessTree: true); process.WaitForExit(5000); } catch { }
                        throw new TimeoutException(label + " 转换超时。");
                    }
                    Task.WhenAll(output, error).WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
                    if (process.ExitCode != 0)
                        throw new InvalidOperationException($"{label} 返回错误代码 {process.ExitCode}。");
                }
                if (!IsValidDwg(converted)) throw new InvalidDataException(label + " 未在诊断目录生成有效的 DWG 文件头。");
                File.Copy(converted, stage);

                // Publish only after conversion succeeds. Never delete the previous drawing on failure.
                if (File.Exists(target)) File.Replace(stage, target, null);
                else File.Move(stage, target);
                try { AppConfiguration.WriteAllText("dwg-core-console.txt", console); } catch { }
                try { Directory.Delete(job, recursive: true); } catch { }
                return new AutoCadDwgConversionResult(true, console, null);
            }
            catch (Exception ex)
            {
                errors.Add(label + "：" + ex.Message + "；诊断文件：" + job);
                try { File.WriteAllText(Path.Combine(job, "error.txt"), ex.ToString()); } catch { }
                try { if (File.Exists(stage)) File.Move(stage, Path.Combine(job, "partial.dwg")); } catch { }
            }
        }
        return AutoCadDwgConversionResult.Failed(string.Join("；", errors));
    }

    public static string BuildSaveScript(string dwgPath)
    {
        string path = (Path.IsPathRooted(dwgPath) ? Path.GetFullPath(dwgPath) : dwgPath).Replace('\\', '/').Replace("\"", "\"\"");
        return "_.SAVEAS\r\n2018\r\n\"" + path + "\"\r\n_.QUIT\r\n";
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
