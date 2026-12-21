using Hms.Application.Abstractions;
using Microsoft.AspNetCore.DataProtection;

namespace Hms.Infrastructure.Security;

/// <summary>
/// Encrypts national identity numbers with ASP.NET Core Data Protection (AES-256-CBC plus
/// HMAC, keys kept in the database and rotated every 90 days; old keys still decrypt).
/// A database dump alone does not reveal the numbers, because the key ring is itself
/// encrypted when a key-encryption certificate is configured in hosting.
/// </summary>
internal sealed class NationalIdProtector(IDataProtectionProvider provider) : INationalIdProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("Hms.Patients.NationalId.v1");

    public string Protect(string plain) => _protector.Protect(plain);

    public string Unprotect(string encrypted) => _protector.Unprotect(encrypted);
}

/// <summary>
/// Temporary passwords such as <c>tiger-4821-river</c>: easy to read out at a desk or over
/// the phone, about 40 bits of randomness, and only valid until the first login (the
/// user must change it).
/// </summary>
internal sealed class TemporaryPasswordGenerator : ITemporaryPasswordGenerator
{
    private static readonly string[] Words =
    [
        "amber", "apple", "breeze", "cedar", "cloud", "coral", "delta", "eagle", "ember", "falcon",
        "forest", "garden", "harbor", "island", "jasmine", "lemon", "lotus", "maple", "meadow", "mango",
        "ocean", "olive", "orchid", "pearl", "pepper", "pine", "planet", "quartz", "rainbow", "river",
        "saffron", "silver", "spring", "stone", "summer", "sunset", "thunder", "tiger", "valley", "willow",
    ];

    public string Generate()
    {
        var first = Words[System.Security.Cryptography.RandomNumberGenerator.GetInt32(Words.Length)];
        string second;
        do
        {
            second = Words[System.Security.Cryptography.RandomNumberGenerator.GetInt32(Words.Length)];
        }
        while (second == first);
        var number = System.Security.Cryptography.RandomNumberGenerator.GetInt32(1000, 10000);
        return $"{first}-{number}-{second}";
    }
}
