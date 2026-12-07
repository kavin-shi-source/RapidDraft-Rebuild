using System.IO.Pipes;
using System.Text;

namespace RapidDraft.Core.Bridge;

/// <summary>
/// 命名管道服务端（跑在 3ds Max 侧）：握手 READY、处理 REQ 请求、回 RES。
/// 每个命令交给 <paramref name="onRequest"/> 处理（command, args → payload，抛异常则回 ERR）。
/// </summary>
public sealed class BridgeServer
{
    private readonly string _pipeName;
    private readonly Func<string, string[], string> _onRequest;

    public BridgeServer(string pipeName, Func<string, string[], string> onRequest)
    {
        _pipeName = pipeName;
        _onRequest = onRequest;
    }

    /// <summary>服务一个连接直到客户端断开。</summary>
    public void ServeOne()
    {
        using var server = new NamedPipeServerStream(
            _pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        server.WaitForConnection();

        using var reader = new StreamReader(server, new UTF8Encoding(false));
        using var writer = new StreamWriter(server, new UTF8Encoding(false)) { AutoFlush = true };
        writer.WriteLine("READY\t1");

        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (line == "PING")
            {
                writer.WriteLine("PONG\t1");
                continue;
            }
            if (line.StartsWith("REQ\t", StringComparison.Ordinal))
            {
                var (id, cmd, args) = PipeProtocol.DecodeRequest(line);
                try
                {
                    writer.WriteLine(PipeProtocol.EncodeResponse(id, true, _onRequest(cmd, args)));
                }
                catch (Exception ex)
                {
                    writer.WriteLine(PipeProtocol.EncodeResponse(id, false, ex.Message));
                }
            }
        }
    }
}
