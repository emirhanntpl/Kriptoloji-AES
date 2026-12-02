using System.Security.Cryptography;
using CryptoKeyExchange;

namespace ChatServer.Services;

public class KeyExchangeService
{
    private readonly RsaKeyExchange _rsaKeyExchange = new();

    // RSA
    public RSA GenerateRsaKeys()
    {
        return _rsaKeyExchange.GenerateKeys();
    }

    public string GetRsaPublicKey(RSA rsa)
    {
        return _rsaKeyExchange.ExportPublicKey(rsa);
    }

    public byte[] DecryptRsaKey(byte[] encryptedKey, RSA rsa)
    {
        return _rsaKeyExchange.DecryptKey(encryptedKey, rsa);
    }

    // Diffie-Hellman
    public DhKeyExchange GenerateDhKeys()
    {
        return new DhKeyExchange();
    }

    public byte[] GetDhPublicKey(DhKeyExchange dh)
    {
        return dh.ExportPublicKey();
    }

    public byte[] DeriveDhKey(
        DhKeyExchange dh,
        byte[] peerPublicKey,
        byte[] salt)
    {
        return dh.DeriveKey(peerPublicKey, salt);
    }
    
// ECC
    public EcdhKeyExchange GenerateEcdhKeys()
    {
        return new EcdhKeyExchange();
    }

    public byte[] GetEcdhPublicKey(EcdhKeyExchange ecdh)
    {
        return ecdh.ExportPublicKey();
    }

    public byte[] DeriveEcdhKey(
        EcdhKeyExchange ecdh,
        byte[] peerPublicKey,
        byte[] salt)
    {
        byte[] sharedSecret = ecdh.DeriveSharedSecret(peerPublicKey);

        try
        {
            return new KeyDerivationService().DeriveKey(
                sharedSecret, salt);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(sharedSecret);
        }
    }
    
// Kyber
    public KyberKeyExchange GenerateKyberKeys()
    {
        return KyberKeyExchange.KeyGen();
    }

    public byte[] GetKyberPublicKey(KyberKeyExchange kyber)
    {
        return kyber.ExportPublicKey();
    }

    public byte[] DeriveKyberKey(
        KyberKeyExchange kyber,
        byte[] ciphertext,
        byte[] salt)
    {
        byte[] sharedSecret = kyber.Decapsulate(ciphertext);

        try
        {
            return new KeyDerivationService().DeriveKey(
                sharedSecret, salt);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(sharedSecret);
        }
    }


}