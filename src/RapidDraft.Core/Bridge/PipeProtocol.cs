using System.Text;

namespace RapidDraft.Core.Bridge;

/// <summary>
/// 命名管道桥协议（tab 分隔 + base64，UTF-8 无 BOM）。
/// 请求：REQ\t&lt;id&gt;\t&lt;cmd&gt;[\t&lt;base64 arg&gt;…]
/// 响应：RES\t&lt;id&gt;\tOK|ERR\t&lt;base64 payload&gt;
/// 握手：READY\t1；保活：PING → PONG\t1
/// </summary>
public static class PipeProtocol
{
    public static string EncodeRequest(string requestId, string command, params string[] arguments)
    {
        var sb = new StringBuilder();
        sb.Append("REQ\t").Append(requestId).Append('\t').Append(command);
        foreach (string a in arguments)
        {
            sb.Append('\t').Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(a ?? "")));
        }
        return sb.ToString();
    }

    public static string EncodeResponse(string requestId, bool ok, string payload)
    {
        return $"RES\t{requestId}\t{(ok ? "OK" : "ERR")}\t{Convert.ToBase64String(Encoding.UTF8.GetBytes(payload ?? ""))}";
    }

    public static (string RequestId, string Command, string[] Arguments) DecodeRequest(string line)
    {
        string[] parts = line.Split('\t');
        if (parts.Length < 3 || parts[0] != "REQ")
        {
            throw new InvalidDataException("无效请求帧。");
        }
        var args = parts.Skip(3)
            .Select(a => Encoding.UTF8.GetString(Convert.FromBase64String(a)))
            .ToArray();
        return (parts[1], parts[2], args);
    }

    public static (string RequestId, bool Ok, string Payload) DecodeResponse(string line)
    {
        string[] parts = line.Split('\t');
        if (parts.Length < 4 || parts[0] != "RES")
        {
            throw new InvalidDataException("无效响应帧。");
        }
        return (parts[1], parts[2] == "OK", Encoding.UTF8.GetString(Convert.FromBase64String(parts[3])));
    }
}
