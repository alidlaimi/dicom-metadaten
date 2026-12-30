using System.Security.Cryptography;
using System.Text;

namespace Dicom.Core;

/// <summary>Turns a PatientID into a stable pseudonym with HMAC-SHA256. The salt is the secret key.</summary>
public sealed class Pseudonymizer
{
    public const int MinimumSaltLength = 32;

    private readonly byte[] _key;

    public Pseudonymizer(string? salt)
    {
        // The message must not contain the salt itself.
        if (string.IsNullOrWhiteSpace(salt) || salt.Length < MinimumSaltLength)
        {
            throw new ArgumentException(
                $"The pseudonym salt is missing or shorter than {MinimumSaltLength} characters.", nameof(salt));
        }

        _key = Encoding.UTF8.GetBytes(salt);
    }

    /// <summary>Returns 64 hexadecimal characters.</summary>
    public string CreatePseudonym(string patientId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(patientId);

        // DICOM pads values with spaces, so they do not belong to the ID.
        var hash = HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(patientId.Trim()));
        return Convert.ToHexStringLower(hash);
    }
}
