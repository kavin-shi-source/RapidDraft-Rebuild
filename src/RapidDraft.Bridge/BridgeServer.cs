using System.IO.Pipes;
using System.Text;

namespace RapidDraft.Bridge;

/// <summary>
/// 命名管道服务端（同步、回调式，供测试与简单场景）：握手 READY、处理 REQ、回 RES。
/// 每个命令交给 <paramref name="onRequest"/> 处理（command, args → payload，抛异常回 ERR）。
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

    public void ServeOne()
    {
        using var server = new NamedPipeServerStream(
            _pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        server.WaitForConnection();

        using var reader = new StreamReader(server, new UTF8Encoding(false));
        var writer = new StreamWriter(server, new UTF8Encoding(false), 1024, leaveOpen: true) { AutoFlush = true };
        try
        {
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
        finally
        {
            // All response frames have already been flushed. A peer can close before
            // StreamWriter.Dispose performs its redundant final flush on Windows.
            try { writer.Dispose(); }
            catch (IOException) when (!server.IsConnected) { }
        }
    }
}
