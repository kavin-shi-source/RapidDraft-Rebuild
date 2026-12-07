using System.Text.Json;

namespace RapidDraft.Core.Settings;

/// <summary>
/// 三级配置读取：%LocalAppData%\RapidDraft\Settings → 程序目录\配置文件\ → %LocalAppData%\MaxToCAD。
/// 写入用临时文件 + File.Replace 原子替换。
/// </summary>
public static class AppConfiguration
{
    public static string DirectoryPath { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RapidDraft", "Settings");

    private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { WriteIndented = true };

    /// <summary>读取 JSON 配置；不存在或损坏时回退默认值。</summary>
    public static T ReadJson<T>(string fileName) where T : new()
    {
        string? path = ResolveReadPath(fileName);
        if (path != null)
        {
            try
            {
                T? value = JsonSerializer.Deserialize<T>(File.ReadAllText(path));
                if (value != null)
                {
                    return value;
                }
            }
            catch
            {
                // 损坏的配置按缺失处理，回退默认值。
            }
        }
        return new T();
    }

    /// <summary>原子写 JSON 配置到用户配置目录。</summary>
    public static void WriteJson<T>(string fileName, T value)
    {
        Directory.CreateDirectory(DirectoryPath);
        string target = Path.Combine(DirectoryPath, fileName);
        string tmp = target + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, Json));
        if (File.Exists(target))
        {
            File.Replace(tmp, target, destinationBackupFileName: null);
        }
        else
        {
            File.Move(tmp, target);
        }
    }

    private static string? ResolveReadPath(string fileName)
    {
        string user = Path.Combine(DirectoryPath, fileName);
        if (File.Exists(user))
        {
            return user;
        }

        string app = Path.Combine(AppContext.BaseDirectory, "配置文件", fileName);
        if (File.Exists(app))
        {
            return app;
        }

        string legacy = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MaxToCAD", fileName);
        if (File.Exists(legacy))
        {
            return legacy;
        }

        return null;
    }
}
