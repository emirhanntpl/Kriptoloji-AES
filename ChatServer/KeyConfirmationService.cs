using System.Security.Cryptography;
using System.Text;

namespace ChatServer.Services;

public sealed class KeyConfirmationService
{
    public string CreateProof(
        byte[] aesKey,
        byte[] salt,
        string method,
        string role)
    {
        using var hmac = new HMACSHA256(aesKey);

        string message =
            $"key-confirmation/v1:{method}:{role}:{Convert.ToBase64String(salt)}";

        byte[] data = Encoding.UTF8.GetBytes(message);

        byte[] proof = hmac.ComputeHash(data);

        return Convert.ToBase64String(proof);
    }

    public bool VerifyProof(
        byte[] aesKey,
        byte[] salt,
        string method,
        string role,
        string receivedProof)
    {
        byte[] expectedProof = Convert.FromBase64String(
            CreateProof(aesKey, salt, method, role));

        byte[] actualProof;

        try
        {
            actualProof = Convert.FromBase64String(receivedProof);
        }
        catch (FormatException)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            expectedProof, actualProof);
    }
}