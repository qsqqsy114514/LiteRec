using System.Drawing;
using ScreenRecorderLib;

namespace LiteRec;

/// <summary>Fixed choices exposed in the UI. Kept deliberately small.</summary>
public static class RecordingChoices
{
    public static readonly int[] Fps = { 30, 60, 90, 120, 144 };
    public static readonly int[] QualityLevels = { 65, 80, 90 };
    public static readonly string[] QualityNames = { "标准", "高清", "极致" };
    public static readonly string[] QualityHints = { "体积更小", "均衡（推荐）", "保留最多细节" };

    public const int DefaultFps = 60;
    public const int DefaultQualityPreset = 1;

    public static int NormalizeFps(int fps) => Array.IndexOf(Fps, fps) >= 0 ? fps : DefaultFps;
    public static int NormalizeQualityPreset(int preset) => preset is >= 0 and < 3 ? preset : DefaultQualityPreset;
}

/// <summary>Everything the recorder needs for one recording session.</summary>
public sealed class RecorderConfig
{
    /// <summary>DXGI device name, e.g. \\.\DISPLAY1.</summary>
    public string DisplayDevice { get; init; } = "";

    /// <summary>Optional capture region, in pixels relative to the selected display's top-left corner.</summary>
    public Rectangle? Region { get; init; }

    public int Fps { get; init; } = 60;

    /// <summary>Encoder quality in the range 1-100 (MF CODECAPI_AVEncCommonQuality).</summary>
    public int VideoQuality { get; init; } = 80;

    public bool CaptureSystemAudio { get; init; } = true;
    public bool CaptureMicrophone { get; init; } = true;
    public string OutputPath { get; init; } = "";
    public bool EnableDebugLog { get; init; }
}
