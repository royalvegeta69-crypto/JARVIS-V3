namespace JARVIS.Audio;

public sealed record AudioDevice(int Number, string Name);

public static class AudioDevices
{
    public static IReadOnlyList<AudioDevice> GetMicrophones()
    {
        var result = new List<AudioDevice>();
        for (var i = 0; i < NAudio.Wave.WaveIn.DeviceCount; i++)
        {
            try { result.Add(new AudioDevice(i, NAudio.Wave.WaveIn.GetCapabilities(i).ProductName)); }
            catch (Exception) { result.Add(new AudioDevice(i, $"Microphone {i + 1}")); }
        }
        return result;
    }

    public static IReadOnlyList<AudioDevice> GetSpeakers()
    {
        var result = new List<AudioDevice>();
        for (var i = 0; i < NAudio.Wave.WaveOut.DeviceCount; i++)
        {
            try { result.Add(new AudioDevice(i, NAudio.Wave.WaveOut.GetCapabilities(i).ProductName)); }
            catch (Exception) { result.Add(new AudioDevice(i, $"Speaker {i + 1}")); }
        }
        return result;
    }
}
