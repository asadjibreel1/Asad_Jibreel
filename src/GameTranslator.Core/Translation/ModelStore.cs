using System.Security.Cryptography;

namespace GameTranslator.Core.Translation;

public sealed record ModelFile(string Path, string Sha256, long Size)
{
    public string FileName => System.IO.Path.GetFileName(Path);
}

/// <summary>Downloads the translation model once, checks it, and knows whether it is all there.</summary>
public sealed class ModelStore(string dir, HttpClient http, string baseUrl, IReadOnlyList<ModelFile> files)
{
    private const string DefaultBaseUrl =
        "https://huggingface.co/khabouss/opus-mt-tc-big-en-ar-onnx/resolve/b5a4f26d632c3bfbbd38a007b4c62d193382f156/";

    private static readonly ModelFile[] DefaultFiles =
    [
        new("onnx/decoder_model_merged_quantized.onnx", "33ffda492209bfca9d6d00843529a412f7de42923bec6a426c567076ba3f349c", 228378075),
        new("onnx/encoder_model_quantized.onnx", "d8b018fc4b00f97089c89c2633a05829a4a82ea1d27a9dcd376753633da86dcb", 139725800),
        new("source.spm", "0a9b220e324e29d4fbab530747ab82968a79d5408f1b3210f0f6d812d148b7d2", 806127),
        new("vocab.json", "960481e296cda090df4cd16f1917984ae128c3faded421927c2ad295fdf5dd69", 2205111),
    ];

    public ModelStore(string dir, HttpClient http) : this(dir, http, DefaultBaseUrl, DefaultFiles) { }

    /// <summary>Checks presence and size only. Hashes are checked once, when a file is downloaded.</summary>
    public bool IsReady => files.All(IsPresent);

    /// <summary>Progress goes from 0 to 1 over all files together.</summary>
    public async Task DownloadAsync(IProgress<double> progress, CancellationToken ct)
    {
        Directory.CreateDirectory(dir);
        double total = files.Sum(f => f.Size);
        long done = 0;
        foreach (var file in files)
        {
            if (!IsPresent(file))
            {
                var before = done;
                await DownloadAsync(file, bytes => progress.Report(Math.Min(1, (before + bytes) / total)), ct);
            }
            done += file.Size;
            progress.Report(done / total);
        }
    }

    private bool IsPresent(ModelFile file) => new FileInfo(PathOf(file)) is { Exists: true } info && info.Length == file.Size;

    private string PathOf(ModelFile file) => Path.Combine(dir, file.FileName);

    private async Task DownloadAsync(ModelFile file, Action<long> report, CancellationToken ct)
    {
        var target = PathOf(file);
        var partial = target + ".part";
        try
        {
            string hash;
            await using (var output = File.Create(partial))
                hash = await CopyAndHashAsync(baseUrl + file.Path, output, report, ct);

            if (hash != file.Sha256)
                throw new InvalidDataException($"{file.FileName} is damaged or is not the expected file.");
            File.Move(partial, target, overwrite: true);
        }
        finally { File.Delete(partial); }
    }

    private async Task<string> CopyAndHashAsync(string url, Stream output, Action<long> report, CancellationToken ct)
    {
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        await using var input = await response.Content.ReadAsStreamAsync(ct);

        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[1 << 20];
        long written = 0;
        int read;
        while ((read = await input.ReadAsync(buffer, ct)) > 0)
        {
            sha.AppendData(buffer, 0, read);
            await output.WriteAsync(buffer.AsMemory(0, read), ct);
            report(written += read);
        }
        return Convert.ToHexStringLower(sha.GetHashAndReset());
    }
}
