using System.Security.Cryptography;

namespace QuietOnTheSetUI;

internal sealed record PasswordVerifier(string Salt, string Hash)
{
    private const int Iterations = 600_000;

    public static PasswordVerifier? Create(string password)
    {
        if (password.Length == 0)
        {
            return null;
        }

        byte[] salt = RandomNumberGenerator.GetBytes(16);
        return new PasswordVerifier(Convert.ToBase64String(salt), Convert.ToBase64String(Derive(password, salt)));
    }

    public bool Matches(string password)
    {
        try
        {
            byte[] salt = Convert.FromBase64String(Salt);
            byte[] hash = Convert.FromBase64String(Hash);
            return CryptographicOperations.FixedTimeEquals(Derive(password, salt), hash);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static byte[] Derive(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
}
