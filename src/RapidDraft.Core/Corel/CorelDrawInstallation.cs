namespace RapidDraft.Core.Corel;

/// <summary>检测到的 CorelDRAW 安装。</summary>
public sealed record CorelDrawInstallation(
    string ProgId, int MajorVersion, string DisplayName, string ProductVersion, string ExecutablePath);
