using System.Drawing;
using ScreenRecorderLib;

namespace LiteRec;

/// <summary>
/// Thin wrapper around ScreenRecorderLib (Windows Graphics Capture + Media Foundation).
/// Frames are captured on the GPU and encoded to H.264/MP4, preferring the hardware encoder.
/// </summary>
public sealed class RecordingEngine : IDisposable
{
    private readonly object _gate = new();
    private Recorder? _recorder;
    private bool _disposed;

    public event Action<RecorderStatus>? StatusChanged;
    public event Action<string>? Completed;
    public event Action<string>? Failed;

    public static bool HasSystemAudioDevice()
    {
        try
        {
            return LoopbackAudioSource.Default != null;
        }
        catch
        {
            return false;
        }
    }

    public static bool HasMicrophone()
    {
        try
        {
            return CaptureAudioSource.Default != null;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Starts a recording. Call from a background thread: initialisation can take ~1 second.</summary>
    public void Start(RecorderConfig config)
    {
        if (string.IsNullOrWhiteSpace(config.OutputPath))
        {
            throw new ArgumentException("Output path is required.", nameof(config));
        }

        RecorderOptions options = BuildOptions(config);
        Recorder recorder = Recorder.CreateRecorder(options);
        lock (_gate)
        {
            if (_disposed)
            {
                recorder.Dispose();
                throw new ObjectDisposedException(nameof(RecordingEngine));
            }
            _recorder = recorder;
        }

        recorder.OnStatusChanged += (_, e) => StatusChanged?.Invoke(e.Status);
        recorder.OnRecordingComplete += (_, e) => Completed?.Invoke(e.FilePath);
        recorder.OnRecordingFailed += (_, e) => Failed?.Invoke(e.Error);

        recorder.Record(config.OutputPath);
    }

    public void Stop()
    {
        Recorder? recorder;
        lock (_gate)
        {
            recorder = _recorder;
        }
        recorder?.Stop();
    }

    public void Dispose()
    {
        Recorder? recorder;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            recorder = _recorder;
            _recorder = null;
        }
        if (recorder != null)
        {
            try
            {
                recorder.Dispose();
            }
            catch
            {
                // Disposal failures after a finished recording are not actionable.
            }
        }
    }

    internal static RecorderOptions BuildOptions(RecorderConfig config)
    {
        var source = new DisplayRecordingSource(config.DisplayDevice)
        {
            RecorderApi = RecorderApi.WindowsGraphicsCapture,
            IsCursorCaptureEnabled = true,
            IsBorderRequired = false,
        };

        if (config.Region is { Width: > 0, Height: > 0 } region)
        {
            source.SourceRect = new ScreenRect
            {
                Left = region.Left,
                Top = region.Top,
                Right = region.Right,
                Bottom = region.Bottom,
            };
        }

        var audio = new AudioOptions
        {
            IsAudioEnabled = false,
            Bitrate = AudioBitrate.bitrate_192kbps,
            Channels = AudioChannels.Stereo,
            AudioSources = new List<AudioSourceBase>(),
        };

        if (config.CaptureSystemAudio)
        {
            LoopbackAudioSource? loopback = LoopbackAudioSource.Default;
            if (loopback != null)
            {
                audio.AudioSources.Add(loopback);
            }
        }
        if (config.CaptureMicrophone)
        {
            CaptureAudioSource? microphone = CaptureAudioSource.Default;
            if (microphone != null)
            {
                audio.AudioSources.Add(microphone);
            }
        }
        audio.IsAudioEnabled = audio.AudioSources.Count > 0;

        var options = new RecorderOptions
        {
            SourceOptions = new SourceOptions
            {
                RecordingSources = new List<RecordingSourceBase> { source },
            },
            AudioOptions = audio,
            OutputOptions = new OutputOptions
            {
                RecorderMode = RecorderMode.Video,
            },
            VideoEncoderOptions = new VideoEncoderOptions
            {
                Encoder = new H264VideoEncoder
                {
                    BitrateMode = H264BitrateControlMode.Quality,
                    EncoderProfile = H264Profile.High,
                },
                Framerate = config.Fps,
                Quality = Math.Clamp(config.VideoQuality, 1, 100),
                Bitrate = 12_000_000, // only used if the encoder ignores Quality mode
                IsFixedFramerate = true,
                IsLowLatencyEnabled = false,
                IsThrottlingDisabled = false,
                IsHardwareEncodingEnabled = true,
                IsMp4FastStartEnabled = true,
                IsFragmentedMp4Enabled = false,
            },
            MouseOptions = new MouseOptions
            {
                MouseClickDetectionMode = MouseDetectionMode.Polling,
            },
        };

        if (config.EnableDebugLog)
        {
            Directory.CreateDirectory(SettingsStore.DataDirectory);
            options.LogOptions = new LogOptions
            {
                IsLogEnabled = true,
                LogFilePath = SettingsStore.DebugLogPath,
                LogSeverityLevel = LogLevel.Debug,
            };
        }

        return options;
    }
}
