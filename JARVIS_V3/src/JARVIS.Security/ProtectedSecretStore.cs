using System.Security.Cryptography;
using System.Text;

namespace JARVIS.Security;

/// <summary>Protects the API key for the current Windows user with DPAPI.</summary>
public sealed class ProtectedSecretStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("JARVIS-V3-OPENAI-KEY-2026");
    private readonly string _secretPath;

    public ProtectedSecretStore(string? directory = null)
    {
        var root = directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JARVIS", "V3");
        Directory.CreateDirectory(root);
        _secretPath = Path.Combine(root, "api-key.dpapi");
    }

    public bool HasSecret => File.Exists(_secretPath);

    public void Save(string apiKey)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows DPAPI is required for secure API-key storage.");
        if (string.IsNullOrWhiteSpace(apiKey)) throw new ArgumentException("API key cannot be empty.", nameof(apiKey));
        var bytes = Encoding.UTF8.GetBytes(apiKey.Trim());
        byte[]? encrypted = null;
        var tempPath = _secretPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            encrypted = ProtectedData.Protect(bytes, Entropy, DataProtectionScope.CurrentUser);
            File.WriteAllBytes(tempPath, encrypted);
            File.Move(tempPath, _secretPath, true);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
            if (encrypted is not null) CryptographicOperations.ZeroMemory(encrypted);
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch (IOException) { }
        }
    }

    public string? Read()
    {
        if (!File.Exists(_secretPath)) return null;
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows DPAPI is required for secure API-key storage.");
        var encrypted = File.ReadAllBytes(_secretPath);
        try
        {
            var bytes = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
            try { return Encoding.UTF8.GetString(bytes); }
            finally { CryptographicOperations.ZeroMemory(bytes); }
        }
        finally { CryptographicOperations.ZeroMemory(encrypted); }
    }

    public void Remove()
    {
        if (File.Exists(_secretPath)) File.Delete(_secretPath);
    }
}
