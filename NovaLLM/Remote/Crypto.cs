using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Nova.Remote;

/// <summary>
/// Encryption of the remote connection. The web page (Web/index.html) computes exactly the same.
///  1. PBKDF2 turns the code into the "room" name and an authentication key.
///  2. Both sides exchange throwaway ECDH keys, authenticated with the code: this gives the device's long-term key.
///  3. Every session gets new AES-256-GCM keys, and messages are numbered (they can't be replayed).
/// So the relay only sees encrypted data.
/// </summary>
public static class Crypto
{
    public const string Alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ"; // nincs benne 0, O, 1, I

    public static string NewCode() => RandomNumberGenerator.GetString(Alphabet, 8);

    public static (string Room, byte[] Auth) FromCode(string code)
    {
        var d = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(code), "NovaLLM pairing v1"u8, 210_000, HashAlgorithmName.SHA256, 48);
        return (Convert.ToHexStringLower(d[..16]), d[16..]);
    }

    public static byte[] Expand(byte[] key, string info, int length, byte[]? salt = null) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, key, length, salt ?? [], Encoding.UTF8.GetBytes(info));

    public static string RoomOf(byte[] deviceKey) => Convert.ToHexStringLower(Expand(deviceKey, "room", 16));

    public static byte[] Mac(byte[] key, string label, params byte[][] parts)
    {
        using var h = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, key);
        h.AppendData(Encoding.UTF8.GetBytes(label));
        foreach (var p in parts) h.AppendData(p);
        return h.GetHashAndReset();
    }

    public static bool Same(byte[] a, byte[] b) => CryptographicOperations.FixedTimeEquals(a, b);

    /// <summary>P-256 public key in 65 bytes (04 | X | Y), as the browser gives it too.</summary>
    public static byte[] PublicKey(ECDiffieHellman ecdh)
    {
        var q = ecdh.ExportParameters(false).Q;
        return [4, .. q.X!, .. q.Y!];
    }

    public static byte[] Agree(ECDiffieHellman mine, byte[] theirs)
    {
        if (theirs.Length != 65 || theirs[0] != 4) throw new CryptographicException("Bad public key.");
        using var other = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = theirs[1..33], Y = theirs[33..] }
        });
        return mine.DeriveRawSecretAgreement(other.PublicKey);
    }

    public static byte[] Seal(byte[] key, long number, ReadOnlySpan<byte> plain)
    {
        var box = new byte[plain.Length + 16];
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(Nonce(number), plain, box.AsSpan(0, plain.Length), box.AsSpan(plain.Length));
        return box;
    }

    public static byte[] Open(byte[] key, long number, byte[] box)
    {
        if (box.Length < 17) throw new CryptographicException("Too short.");
        var plain = new byte[box.Length - 16];
        using var aes = new AesGcm(key, 16);
        aes.Decrypt(Nonce(number), box.AsSpan(0, plain.Length), box.AsSpan(plain.Length), plain);
        return plain;
    }

    private static byte[] Nonce(long number)
    {
        var n = new byte[12];
        BinaryPrimitives.WriteInt64BigEndian(n.AsSpan(4), number);
        return n;
    }
}
