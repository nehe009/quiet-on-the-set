using System.Security.Cryptography;

namespace QuietOnTheSetUI;

internal sealed record PasswordVerifier(string? Salt, string? Hash)
{
    private const int Iterations = 600_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    public static PasswordVerifier? Create(string password)
    {
        if (password.Length == 0)
        {
            return null;
        }

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);
        return new PasswordVerifier(Convert.ToBase64String(salt), Convert.ToBase64String(Derive(password, salt)));
    }

    // Null denotes a damaged verifier, including a missing field in persisted settings.
    public bool? Verify(string password)
    {
        Span<byte> salt = stackalloc byte[SaltSize];
        Span<byte> hash = stackalloc byte[HashSize];
        if (Salt is null || Hash is null ||
            !Convert.TryFromBase64String(Salt, salt, out int saltLength) || saltLength != salt.Length ||
            !Convert.TryFromBase64String(Hash, hash, out int hashLength) || hashLength != hash.Length)
        {
            return null;
        }

        return CryptographicOperations.FixedTimeEquals(Derive(password, salt), hash);
    }

    private static byte[] Derive(string password, ReadOnlySpan<byte> salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
}
