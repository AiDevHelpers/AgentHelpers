using System.Security.Cryptography;

namespace AiDevHelpers.Helpers.LocalizationHelper;

/// <summary>SHA-256 of a file as upper-case hex, the form the plan pins are stored in.</summary>
internal static class Sha256File
{
    public static string OfFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
