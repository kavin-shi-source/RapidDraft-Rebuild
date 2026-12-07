using RapidDraft.Bridge;
using Xunit;

namespace RapidDraft.Core.Tests;

public class BridgeTests
{
    [Fact]
    public void Protocol_RoundTripsFrames()
    {
        string req = PipeProtocol.EncodeRequest("abc", "APPEND", "arg1", "arg2");
        var (id, cmd, args) = PipeProtocol.DecodeRequest(req);
        Assert.Equal("abc", id);
        Assert.Equal("APPEND", cmd);
        Assert.Equal(new[] { "arg1", "arg2" }, args);

        string res = PipeProtocol.EncodeResponse("abc", true, "{\"payload\":1}");
        var (rid, ok, payload) = PipeProtocol.DecodeResponse(res);
        Assert.Equal("abc", rid);
        Assert.True(ok);
        Assert.Equal("{\"payload\":1}", payload);
    }

    [Fact]
    public async Task RoundTrip_AppendAndError()
    {
        string pipe = "rd-test-" + Guid.NewGuid().ToString("N");
        var server = new BridgeServer(pipe, (cmd, args) =>
        {
            if (cmd == "APPEND")
            {
                return "{\"source\":\"3ds Max\"}";
            }
            throw new InvalidDataException("未知命令：" + cmd);
        });
        var serverTask = Task.Run(() => server.ServeOne());

        string result;
        using (var client = new BridgeClient(pipe))
        {
            await client.ConnectAsync();
            result = await client.RequestAsync("APPEND");
            await Assert.ThrowsAsync<InvalidDataException>(() => client.RequestAsync("NOPE"));
        }

        Assert.Contains("3ds Max", result);
        await serverTask.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task PipeHost_PollingRoundTrip()
    {
        string pipe = "rd-host-" + Guid.NewGuid().ToString("N");
        using var host = new PipeHost();
        host.Start(pipe);

        var cts = new CancellationTokenSource();
        var poller = Task.Run(async () =>
        {
            while (!cts.IsCancellationRequested)
            {
                string? id = host.TakeRequest();
                if (id != null)
                {
                    host.SendResponse(id, "{\"source\":\"3ds Max\"}");
                }
                else
                {
                    await Task.Delay(5);
                }
            }
        });

        string result;
        using (var client = new BridgeClient(pipe))
        {
            await client.ConnectAsync();
            result = await client.RequestAsync("APPEND");
        }

        cts.Cancel();
        await poller;
        Assert.Contains("3ds Max", result);
    }
}
