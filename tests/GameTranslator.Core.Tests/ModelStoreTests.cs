using System.Net;
using System.Security.Cryptography;
using System.Text;
using GameTranslator.Core.Translation;

namespace GameTranslator.Core.Tests;

public class ModelStoreTests
{
    private readonly string _dir = Directory.CreateTempSubdirectory().FullName;

    private sealed class FakeServer(Dictionary<string, byte[]> files) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var name = request.RequestUri!.Segments[^1];
            Requests.Add(name);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(files[name]) });
        }
    }

    private static byte[] Bytes(string s) => Encoding.UTF8.GetBytes(s);
    private static ModelFile Expect(string path, string content) =>
        new(path, Convert.ToHexStringLower(SHA256.HashData(Bytes(content))), content.Length);

    private static readonly ModelFile[] Files = [Expect("onnx/a.onnx", "aaaa"), Expect("b.json", "bb")];
    private static FakeServer Good() => new(new() { ["a.onnx"] = Bytes("aaaa"), ["b.json"] = Bytes("bb") });

    private ModelStore Store(FakeServer server) => new(_dir, new HttpClient(server), "https://models.test/r/", Files);

    private sealed class Reports : IProgress<double>
    {
        public List<double> Values { get; } = [];
        public void Report(double value) => Values.Add(value);
    }

    [Fact]
    public async Task Good_files_become_ready()
    {
        var store = Store(Good());
        var reports = new Reports();
        Assert.False(store.IsReady);
        await store.DownloadAsync(reports, default);
        Assert.True(store.IsReady);
        Assert.Equal("aaaa", File.ReadAllText(Path.Combine(_dir, "a.onnx")));
        Assert.Equal(1.0, reports.Values[^1], 3);
        Assert.Equal(reports.Values.Order(), reports.Values);
    }

    [Fact]
    public async Task Wrong_hash_throws_and_leaves_nothing_ready()
    {
        var store = Store(new(new() { ["a.onnx"] = Bytes("aaXa"), ["b.json"] = Bytes("bb") }));
        await Assert.ThrowsAsync<InvalidDataException>(() => store.DownloadAsync(new Reports(), default));
        Assert.False(store.IsReady);
        Assert.False(File.Exists(Path.Combine(_dir, "a.onnx")));
    }

    [Fact]
    public async Task Cancel_leaves_IsReady_false()
    {
        var store = Store(Good());
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.DownloadAsync(new Reports(), new CancellationToken(true)));
        Assert.False(store.IsReady);
    }

    [Fact]
    public async Task Second_run_skips_files_already_present()
    {
        File.WriteAllText(Path.Combine(_dir, "a.onnx"), "aaaa");
        var server = Good();
        await Store(server).DownloadAsync(new Reports(), default);
        Assert.Equal(["b.json"], server.Requests);
    }

    [Fact]
    public async Task A_cut_off_file_is_downloaded_again()
    {
        File.WriteAllText(Path.Combine(_dir, "a.onnx"), "aa");
        var store = Store(Good());
        await store.DownloadAsync(new Reports(), default);
        Assert.True(store.IsReady);
        Assert.Equal("aaaa", File.ReadAllText(Path.Combine(_dir, "a.onnx")));
    }
}
