using Microsoft.ML.OnnxRuntime;

namespace GameTranslator.Core;

internal static class CpuSession
{
    /// <summary>CPU only, on half the cores, so the game keeps the rest and the whole graphics card.</summary>
    public static SessionOptions Options() => new()
    {
        IntraOpNumThreads = Math.Max(2, Environment.ProcessorCount / 2),
        InterOpNumThreads = 1,
    };
}
