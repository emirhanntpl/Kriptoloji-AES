
using System.Security.Cryptography;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Utilities;

namespace CryptoKeyExchange;

public sealed class DhKeyExchange
{
    public const int PublicKeySize = 256;
    public const int SaltSize = 32;
    public const int KeySize = 16;

    private static readonly DHParameters Parameters =
        DHStandardGroups.rfc7919_ffdhe2048;

    private readonly DHPrivateKeyParameters privateKey;
    private readonly DHPublicKeyParameters publicKey;

    public DhKeyExchange()
    {
        var generator = new DHKeyPairGenerator();

        generator.Init(
            new DHKeyGenerationParameters(
                new SecureRandom(), Parameters));

        var keyPair = generator.GenerateKeyPair();

        privateKey = (DHPrivateKeyParameters)keyPair.Private;
        publicKey = (DHPublicKeyParameters)keyPair.Public;
    }

   
    public byte[] ExportPublicKey()
    {
        return BigIntegers.AsUnsignedByteArray(
            PublicKeySize, publicKey.Y);
    }

    
    public byte[] DeriveKey(byte[] peerPublicKey, byte[] salt)
    {
        ArgumentNullException.ThrowIfNull(peerPublicKey);
        ArgumentNullException.ThrowIfNull(salt);

        if (peerPublicKey.Length != PublicKeySize)
        {
            throw new ArgumentException(
                "DH açık anahtarı 256 bayt olmalıdır.",
                nameof(peerPublicKey));
        }

        if (salt.Length != SaltSize)
        {
            throw new ArgumentException(
                "Salt 32 bayt olmalıdır.",
                nameof(salt));
        }

      
        var peerKey = new DHPublicKeyParameters(
            new BigInteger(1, peerPublicKey), Parameters);

        var agreement = new DHBasicAgreement();

        agreement.Init(privateKey);

        byte[] sharedSecret = BigIntegers.AsUnsignedByteArray(
            PublicKeySize,
            agreement.CalculateAgreement(peerKey));

        try
        {
            return HKDF.DeriveKey(
                HashAlgorithmName.SHA256,
                sharedSecret,
                KeySize,
                salt,
                "CryptoKeyExchange/DH/ffdhe2048/HKDF-SHA256/AES-128/v1"u8.ToArray());
        }
        finally
        {
            CryptographicOperations.ZeroMemory(sharedSecret);
        }
    }
}
