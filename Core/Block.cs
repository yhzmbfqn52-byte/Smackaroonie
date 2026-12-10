using System.Security.Cryptography;
using System.Text;

namespace Smackaroonie.Core;

public class Block
{
    public int Index { get; set; }
    public long Timestamp { get; set; }
    public List<Transaction> Transactions { get; set; } = new();
    public string PreviousHash { get; set; } = "";
    public long Nonce { get; set; }
    public string Hash { get; set; } = "";

    public string CalculateHash()
    {
        var txs = string.Join(",", Transactions.Select(t => t.Hash));
        var data = $"{Index}|{Timestamp}|{PreviousHash}|{Nonce}|{txs}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(data)));
    }

    public void Mine(int difficulty)
    {
        var target = new string('0', difficulty);
        Hash = CalculateHash();
        while (!Hash.StartsWith(target, StringComparison.Ordinal))
        {
            Nonce++;
            Hash = CalculateHash();
        }
    }
}
