using System.Globalization;

namespace RapidDraft.Core.Corel;

/// <summary>CorelDRAW 保存文件格式版本（由主版本号映射）。</summary>
public readonly record struct CorelFileFormat(int Version, string Label)
{
    public static CorelFileFormat ForInstallation(CorelDrawInstallation installation)
    {
        int version = Math.Min(18, installation.MajorVersion);
        if (version < 5)
        {
            throw new InvalidOperationException(installation.DisplayName + " 不支持当前 CDR 保存流程");
        }
        string label = version is >= 13 and <= 18 ? $"X{version - 10}" : version.ToString(CultureInfo.InvariantCulture);
        return new CorelFileFormat(version, label);
    }
}
