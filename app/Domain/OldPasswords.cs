using System.Security.Cryptography;
using System.Text;

namespace WebFormsUpgrade.Domain;

// checks a password against a hash from the old ASP.NET membership provider, which let each site choose the method
public static class OldPasswords
{
    public static bool Matches(string password, string hash, string salt)
    {
        try
        {
            byte[] expected = Convert.FromBase64String(hash);
            byte[] key = Convert.FromBase64String(salt);
            byte[] text = Encoding.Unicode.GetBytes(password);
            byte[][] candidates = expected.Length switch
            {
                20 => [SHA1.HashData([.. key, .. text]), HMACSHA1.HashData(FillKey(key, 64), text)],
                32 => [SHA256.HashData([.. key, .. text]), HMACSHA256.HashData(FillKey(key, 64), text)],
                64 => [SHA512.HashData([.. key, .. text]), HMACSHA512.HashData(FillKey(key, 128), text)],
                _ => [],
            };
            return candidates.Aggregate(false, (found, candidate) => found | CryptographicOperations.FixedTimeEquals(candidate, expected));
        }
        catch (FormatException)
        {
            return false;
        }
    }

    // the old provider repeats the salt until it fills the key
    private static byte[] FillKey(byte[] salt, int length) => salt.Length == 0 ? [] : [.. Enumerable.Range(0, length).Select(i => salt[i % salt.Length])];
}
