using NAudio.Wave;

namespace JARVIS.Audio;

/// <summary>Queues 24 kHz, signed 16-bit mono Realtime audio deltas for the selected output device.</summary>
public sealed class AudioPlayback : IDisposable
{
    private WaveOutEvent? _output;
    private BufferedWaveProvider? _buffer;
    private readonly object _sync = new();
    private bool _disposed;

    public bool IsAvailable => _output is not null;

    public AudioPlayback(int deviceNumber = -1) => Initialize(deviceNumber);

    public void Initialize(int deviceNumber)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        lock (_sync)
        {
            DisposeOutput();
            if (WaveOut.DeviceCount == 0) return;
            if (deviceNumber < 0) deviceNumber = -1;
            else if (deviceNumber >= WaveOut.DeviceCount) deviceNumber = -1;
            try
            {
                var buffer = new BufferedWaveProvider(new WaveFormat(24000, 16, 1))
                {
                    BufferDuration = TimeSpan.FromSeconds(8),
                    DiscardOnBufferOverflow = true,
                    ReadFully = true
                };
                var output = new WaveOutEvent { DeviceNumber = deviceNumber, DesiredLatency = 100, NumberOfBuffers = 3 };
                output.Init(buffer);
                _buffer = buffer;
                _output = output;
            }
            catch
            {
                DisposeOutput();
                throw;
            }
        }
    }

    public void AddAudio(byte[] pcm16)
    {
        if (pcm16.Length == 0) return;
        lock (_sync)
        {
            if (_buffer is null || _output is null) throw new InvalidOperationException("No speaker is available. Select an output device in Settings.");
            _buffer.AddSamples(pcm16, 0, pcm16.Length);
            if (_output.PlaybackState != PlaybackState.Playing) _output.Play();
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            _buffer?.ClearBuffer();
            if (_output?.PlaybackState == PlaybackState.Playing) _output.Stop();
        }
    }

    private void DisposeOutput()
    {
        _output?.Stop();
        _output?.Dispose();
        _output = null;
        _buffer = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        lock (_sync) DisposeOutput();
    }
}
