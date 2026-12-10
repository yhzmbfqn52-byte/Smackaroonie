using System.Security.Cryptography;
using System.Text;

namespace Smackaroonie.Core;

public class Transaction
{
    public const string SystemAddress = "SYSTEM";

    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public decimal Amount { get; set; }
    public long Timestamp { get; set; }
    public string PublicKey { get; set; } = "";
    public string Signature { get; set; } = "";

    public bool IsCoinbase => From == SystemAddress;

    public string Hash => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{From}|{To}|{Amount}|{Timestamp}")));

    public static Transaction Coinbase(string to, decimal amount) => new()
    {
        From = SystemAddress,
        To = to,
        Amount = amount,
        Timestamp = DateTime.UtcNow.Ticks
    };

    public void Sign(Wallet wallet)
    {
        PublicKey = wallet.PublicKey;
        using var ecdsa = wallet.LoadKey();
        Signature = Convert.ToBase64String(ecdsa.SignData(Encoding.UTF8.GetBytes(Hash), HashAlgorithmName.SHA256));
    }

    public bool VerifySignature()
    {
        if (IsCoinbase) return true;
        if (string.IsNullOrEmpty(PublicKey) || string.IsNullOrEmpty(Signature)) return false;
        try
        {
            if (Wallet.AddressFromPublicKey(PublicKey) != From) return false;
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(PublicKey), out _);
            return ecdsa.VerifyData(Encoding.UTF8.GetBytes(Hash), Convert.FromBase64String(Signature), HashAlgorithmName.SHA256);
        }
        catch (Exception)
        {
            return false;
        }
    }
}
