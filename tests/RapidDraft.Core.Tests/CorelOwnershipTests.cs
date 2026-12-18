using RapidDraft.Core.Corel;
using Xunit;

namespace RapidDraft.Core.Tests;

public class CorelOwnershipTests
{
    public sealed class FakeApplication
    {
        public bool Visible { get; set; }
        public int Quits { get; private set; }
        public FakeDocument Created { get; } = new();
        public FakeDocument CreateDocument() => Created;
        public Options CreateStructSaveAsOptions() => new();
        public void Quit() => Quits++;
    }

    public sealed class Options
    {
        public int Version { get; set; }
        public bool Overwrite { get; set; }
    }

    public sealed class FakeDocument
    {
        public int Unit { get; set; }
        public FakeDocument ActiveLayer => this;
        public int Closes { get; private set; }
        public void Import(string path) { if (path == "bad") throw new IOException("import"); }
        public void SaveAs(string path, Options options) { if (path == "bad") throw new IOException("save"); }
        public void Close() => Closes++;
    }

    [Theory]
    [InlineData("ok", "ok", true)]
    [InlineData("ok", "ok", false)]
    [InlineData("bad", "ok", true)]
    [InlineData("ok", "bad", true)]
    public void OnlyNewDocumentMayBeClosed(string source, string target, bool close)
    {
        var app = new FakeApplication();
        CorelDrawResult Send() => CorelDrawAutomation.WriteDocument(app, source, target, 20, close);
        if (source == "bad" || target == "bad") Assert.Throws<IOException>(() => Send());
        else Assert.False(Send().ClosedApplication);
        Assert.Equal(0, app.Quits);
        Assert.Equal(close ? 1 : 0, app.Created.Closes);
    }
}
