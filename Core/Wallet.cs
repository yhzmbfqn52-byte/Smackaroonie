using System.Security.Cryptography;
using System.Text;

namespace Smackaroonie.Core;

// Experiment only: private keys are stored server-side so the demo UI can sign for you.
public class Wallet
{
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string PublicKey { get; set; } = "";
    public string PrivateKey { get; set; } = "";

    public static Wallet Create(string name)
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var publicKey = Convert.ToBase64String(ecdsa.ExportSubjectPublicKeyInfo());
        return new Wallet
        {
            Name = name,
            PublicKey = publicKey,
            PrivateKey = Convert.ToBase64String(ecdsa.ExportPkcs8PrivateKey()),
            Address = AddressFromPublicKey(publicKey)
        };
    }

    public ECDsa LoadKey()
    {
        var ecdsa = ECDsa.Create();
        ecdsa.ImportPkcs8PrivateKey(Convert.FromBase64String(PrivateKey), out _);
        return ecdsa;
    }

    public static string AddressFromPublicKey(string publicKey) =>
        "SMK" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(publicKey)))[..32];
}
