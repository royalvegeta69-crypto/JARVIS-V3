using NAudio.Wave;

namespace JARVIS.Audio;

/// <summary>Captures audio only after the UI explicitly starts push-to-talk.</summary>
public sealed class MicrophoneCapture : IDisposable
{
    private WaveInEvent? _waveIn;
    private bool _disposed;
    public event Action<byte[]>? AudioCaptured;
    public bool IsCapturing => _waveIn is not null;

    public void Start(int deviceNumber = -1)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_waveIn is not null) return;
        if (WaveIn.DeviceCount == 0) throw new InvalidOperationException("No microphone is available. Connect a microphone or check Windows privacy settings.");
        if (deviceNumber < 0) deviceNumber = 0;
        if (deviceNumber >= WaveIn.DeviceCount) throw new InvalidOperationException("The selected microphone is no longer available. Choose another microphone in Settings.");

        var input = new WaveInEvent
        {
            DeviceNumber = deviceNumber,
            WaveFormat = new WaveFormat(24000, 16, 1),
            BufferMilliseconds = 50,
            NumberOfBuffers = 3
        };
        input.DataAvailable += OnDataAvailable;
        input.RecordingStopped += OnRecordingStopped;
        try
        {
            input.StartRecording();
            _waveIn = input;
        }
        catch
        {
            input.DataAvailable -= OnDataAvailable;
            input.RecordingStopped -= OnRecordingStopped;
            input.Dispose();
            throw;
        }
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (e.BytesRecorded <= 0) return;
        var copy = new byte[e.BytesRecorded];
        Buffer.BlockCopy(e.Buffer, 0, copy, 0, e.BytesRecorded);
        AudioCaptured?.Invoke(copy);
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception is not null) AudioCapturedError?.Invoke(e.Exception.Message);
    }

    public event Action<string>? AudioCapturedError;

    public async Task StopAsync(Func<ReadOnlyMemory<byte>, Task> sendSilence, CancellationToken cancellationToken = default)
    {
        Stop();

        // Continue feeding silence briefly so server VAD can close the final user turn.
        // 24 kHz / 16-bit / mono: 2,400 bytes = 50 ms.
        var silence = new byte[2400];
        for (var i = 0; i < 16; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await sendSilence(silence);
            await Task.Delay(50, cancellationToken);
        }
    }

    public void Stop()
    {
        var input = Interlocked.Exchange(ref _waveIn, null);
        if (input is null) return;
        input.DataAvailable -= OnDataAvailable;
        input.RecordingStopped -= OnRecordingStopped;
        try { input.StopRecording(); } catch (InvalidOperationException) { }
        input.Dispose();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
    }
}
