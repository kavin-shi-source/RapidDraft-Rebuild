using System.IO.Pipes;
using System.Text;

namespace RapidDraft.Core.Bridge;

/// <summary>命名管道客户端（跑在 WPF 宿主侧）：连接、握手、发请求收响应。</summary>
public sealed class BridgeClient : IDisposable
{
    private readonly string _pipeName;
    private NamedPipeClientStream? _stream;
    private StreamReader? _reader;
    private StreamWriter? _writer;

    public BridgeClient(string pipeName)
    {
        _pipeName = pipeName;
    }

    public async Task ConnectAsync(int timeoutMs = 5000, CancellationToken token = default)
    {
        var stream = new NamedPipeClientStream(".", _pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await stream.ConnectAsync(timeoutMs, token);
        _stream = stream;
        _reader = new StreamReader(stream, new UTF8Encoding(false));
        _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };

        string handshake = await _reader.ReadLineAsync(token)
            ?? throw new InvalidDataException("桥接握手失败。");
        if (!handshake.StartsWith("READY\t", StringComparison.Ordinal))
        {
            throw new InvalidDataException("桥接握手失败。");
        }
    }

    public async Task<string> RequestAsync(string command, string[]? arguments = null, int timeoutMs = 30000, CancellationToken token = default)
    {
        if (_writer == null || _reader == null)
        {
            throw new InvalidOperationException("桥接未连接。");
        }
        string id = Guid.NewGuid().ToString("N");
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
        cts.CancelAfter(timeoutMs);

        await _writer.WriteLineAsync(PipeProtocol.EncodeRequest(id, command, arguments ?? Array.Empty<string>()));
        string line = await _reader.ReadLineAsync(cts.Token)
            ?? throw new InvalidDataException("桥接已断开。");

        var (rid, ok, payload) = PipeProtocol.DecodeResponse(line);
        if (!string.Equals(rid, id, StringComparison.Ordinal))
        {
            throw new InvalidDataException("桥接响应不匹配。");
        }
        if (!ok)
        {
            throw new InvalidDataException(payload);
        }
        return payload;
    }

    public void Dispose()
    {
        _writer?.Dispose();
        _reader?.Dispose();
        _stream?.Dispose();
    }
}
