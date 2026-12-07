using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Text;

namespace RapidDraft.Bridge;

/// <summary>
/// 跑在 3ds Max 侧的管道主机（对应原版 PipeHost）。
/// 服务端线程负责管道 I/O：收到 REQ 入队并等待；MAXScript 线程轮询 <see cref="TryTakeRequest"/>、
/// 处理（重新提取场景）后调用 <see cref="SendResponse"/> 回写结果。
/// </summary>
public sealed class PipeHost : IDisposable
{
    private readonly ConcurrentQueue<string> _requests = new();
    private readonly ConcurrentDictionary<string, ResponseSlot> _slots = new();
    private Thread? _thread;
    private volatile bool _disposed;

    private sealed class ResponseSlot
    {
        public string? Payload;
        public string? Error;
        public readonly ManualResetEventSlim Done = new(false);
    }

    /// <summary>在后台线程启动服务，接受一个连接直到客户端断开。</summary>
    public void Start(string pipeName)
    {
        _thread = new Thread(() => Run(pipeName)) { IsBackground = true, Name = "RapidDraft.PipeHost" };
        _thread.Start();
    }

    /// <summary>取出一个待处理请求 Id（由 MAXScript 轮询）；无请求返回 null。</summary>
    public string? TakeRequest() => _requests.TryDequeue(out string? id) ? id : null;

    /// <summary>回写请求结果（由 MAXScript 调用）；error 非空则回 ERR。</summary>
    public void SendResponse(string requestId, string payload, string? error = null)
    {
        if (_slots.TryGetValue(requestId, out ResponseSlot? slot))
        {
            slot.Payload = payload;
            slot.Error = error;
            slot.Done.Set();
        }
    }

    private void Run(string pipeName)
    {
        try
        {
            using var server = new NamedPipeServerStream(
                pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
            server.WaitForConnection();

            using var reader = new StreamReader(server, new UTF8Encoding(false));
            using var writer = new StreamWriter(server, new UTF8Encoding(false)) { AutoFlush = true };
            writer.WriteLine("READY\t1");

            string? line;
            while (!_disposed && (line = reader.ReadLine()) != null)
            {
                if (line == "PING")
                {
                    writer.WriteLine("PONG\t1");
                    continue;
                }
                if (line.StartsWith("REQ\t", StringComparison.Ordinal))
                {
                    var (id, _, _) = PipeProtocol.DecodeRequest(line);
                    var slot = new ResponseSlot();
                    _slots[id] = slot;
                    _requests.Enqueue(id);
                    slot.Done.Wait();
                    _slots.TryRemove(id, out _);
                    writer.WriteLine(PipeProtocol.EncodeResponse(id, slot.Error == null, slot.Error ?? slot.Payload ?? ""));
                }
            }
        }
        catch
        {
            // 管道关闭/异常时静默退出。
        }
    }

    public void Dispose()
    {
        _disposed = true;
        foreach (ResponseSlot slot in _slots.Values)
        {
            slot.Done.Set();
        }
    }
}
