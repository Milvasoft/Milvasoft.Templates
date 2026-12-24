using System.Security.Cryptography;
using System.Text;

namespace Milvonion.Domain;

/// <summary>
/// How the tokens of a <see cref="UserSession"/> are stored: never the token, only the lowercase hex SHA-256 of its UTF-8
/// bytes, so a read of the database (a backup, a replica) gives nothing that signs anyone in. A presented token is hashed
/// and compared with the stored value. The tokens are random (refresh: 32 random bytes, access: a signed JWT), so an
/// unsalted fast hash is enough.
/// </summary>
public static class SessionTokenHash
{
    /// <summary>
    /// Length of a stored hash (64 lowercase hex characters).
    /// </summary>
    public const int Length = 64;

    /// <summary>
    /// The value stored for <paramref name="token"/>; null for a null or empty token.
    /// </summary>
    /// <param name="token"></param>
    /// <returns></returns>
    public static string Of(string token) => string.IsNullOrEmpty(token) ? null : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>
    /// Whether the presented <paramref name="token"/> belongs to the <paramref name="stored"/> hash, in constant time.
    /// </summary>
    /// <param name="stored"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    public static bool Matches(string stored, string token)
    {
        if (string.IsNullOrEmpty(stored) || string.IsNullOrEmpty(token))
            return false;

        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(stored), Encoding.UTF8.GetBytes(Of(token)));
    }
}
