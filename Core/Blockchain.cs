using System.Text.Json;

namespace Smackaroonie.Core;

public class ChainSettings
{
    public string Name { get; set; } = "Smackaroonie";
    public string Symbol { get; set; } = "SMK";
    public decimal MaxSupply { get; set; } = 1_000_000m;
    public decimal InitialReward { get; set; } = 50m;
    public int HalvingInterval { get; set; } = 10;
    public int Difficulty { get; set; } = 4;
}

public class ChainState
{
    public List<Block> Chain { get; set; } = new();
    public List<Transaction> Pending { get; set; } = new();
    public List<Wallet> Wallets { get; set; } = new();
}

public class Blockchain
{
    private readonly object _lock = new();
    private readonly string _path;
    private ChainState _state;

    public ChainSettings Settings { get; }

    public Blockchain(ChainSettings settings, string path)
    {
        Settings = settings;
        _path = path;
        _state = File.Exists(path)
            ? JsonSerializer.Deserialize<ChainState>(File.ReadAllText(path)) ?? new ChainState()
            : new ChainState();
        if (_state.Chain.Count == 0)
        {
            var genesis = new Block { Index = 0, Timestamp = DateTime.UtcNow.Ticks, PreviousHash = "0" };
            genesis.Mine(Settings.Difficulty);
            _state.Chain.Add(genesis);
            Save();
        }
    }

    public List<Block> GetChain() { lock (_lock) return _state.Chain.ToList(); }
    public List<Transaction> GetPending() { lock (_lock) return _state.Pending.ToList(); }
    public List<Wallet> GetWallets() { lock (_lock) return _state.Wallets.ToList(); }
    public Wallet? FindWallet(string addressOrName)
    {
        lock (_lock)
            return _state.Wallets.FirstOrDefault(w =>
                w.Address == addressOrName || w.Name.Equals(addressOrName, StringComparison.OrdinalIgnoreCase));
    }

    public Wallet CreateWallet(string name)
    {
        lock (_lock)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("Name is required.");
            if (_state.Wallets.Any(w => w.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("A wallet with that name already exists.");
            var wallet = Wallet.Create(name.Trim());
            _state.Wallets.Add(wallet);
            Save();
            return wallet;
        }
    }

    public decimal RewardForHeight(int height)
    {
        var halvings = height / Settings.HalvingInterval;
        if (halvings >= 64) return 0;
        var reward = Settings.InitialReward / (decimal)Math.Pow(2, halvings);
        var remaining = Settings.MaxSupply - TotalSupplyUnlocked();
        return Math.Max(0, Math.Min(reward, remaining));
    }

    private decimal TotalSupplyUnlocked() =>
        _state.Chain.SelectMany(b => b.Transactions).Where(t => t.IsCoinbase).Sum(t => t.Amount);

    public decimal TotalSupply() { lock (_lock) return TotalSupplyUnlocked(); }

    public decimal GetBalance(string address) { lock (_lock) return Balance(address, includePending: false); }

    private decimal Balance(string address, bool includePending)
    {
        decimal balance = 0;
        foreach (var t in _state.Chain.SelectMany(b => b.Transactions))
        {
            if (t.To == address) balance += t.Amount;
            if (t.From == address) balance -= t.Amount;
        }
        if (includePending)
            foreach (var t in _state.Pending)
                if (t.From == address) balance -= t.Amount;
        return balance;
    }

    public Transaction Send(string fromWallet, string to, decimal amount)
    {
        lock (_lock)
        {
            var wallet = FindWallet(fromWallet) ?? throw new InvalidOperationException("Unknown sender wallet.");
            var recipient = FindWallet(to)?.Address ?? to;
            if (amount <= 0) throw new InvalidOperationException("Amount must be positive.");
            if (recipient == wallet.Address) throw new InvalidOperationException("Cannot send to yourself.");
            if (Balance(wallet.Address, includePending: true) < amount)
                throw new InvalidOperationException("Insufficient balance (including pending transactions).");

            var tx = new Transaction
            {
                From = wallet.Address,
                To = recipient,
                Amount = amount,
                Timestamp = DateTime.UtcNow.Ticks
            };
            tx.Sign(wallet);
            _state.Pending.Add(tx);
            Save();
            return tx;
        }
    }

    public Block Mine(string minerWallet)
    {
        List<Transaction> txs;
        int index;
        string previousHash;
        var miner = FindWallet(minerWallet) ?? throw new InvalidOperationException("Unknown miner wallet.");

        lock (_lock)
        {
            var last = _state.Chain[^1];
            index = last.Index + 1;
            previousHash = last.Hash;
            txs = new List<Transaction>();
            var reward = RewardForHeight(index);
            if (reward > 0) txs.Add(Transaction.Coinbase(miner.Address, reward));
            txs.AddRange(_state.Pending);
        }

        var block = new Block
        {
            Index = index,
            Timestamp = DateTime.UtcNow.Ticks,
            PreviousHash = previousHash,
            Transactions = txs
        };
        block.Mine(Settings.Difficulty);

        lock (_lock)
        {
            if (_state.Chain[^1].Hash != previousHash)
                throw new InvalidOperationException("Chain changed while mining; try again.");
            _state.Chain.Add(block);
            _state.Pending.RemoveAll(p => txs.Contains(p));
            Save();
        }
        return block;
    }

    public (bool Valid, string Message) Validate()
    {
        lock (_lock)
        {
            var balances = new Dictionary<string, decimal>();
            decimal minted = 0;
            var target = new string('0', Settings.Difficulty);

            for (var i = 0; i < _state.Chain.Count; i++)
            {
                var b = _state.Chain[i];
                if (b.Hash != b.CalculateHash()) return (false, $"Block {i}: hash does not match contents (tampered).");
                if (!b.Hash.StartsWith(target, StringComparison.Ordinal)) return (false, $"Block {i}: proof-of-work missing.");
                if (i > 0 && b.PreviousHash != _state.Chain[i - 1].Hash) return (false, $"Block {i}: previous-hash link broken.");

                foreach (var t in b.Transactions)
                {
                    if (!t.VerifySignature()) return (false, $"Block {i}: invalid signature on transaction {t.Hash[..8]}.");
                    if (t.IsCoinbase) { minted += t.Amount; }
                    else
                    {
                        balances.TryGetValue(t.From, out var bal);
                        if (bal < t.Amount) return (false, $"Block {i}: overspend by {t.From[..8]}…");
                        balances[t.From] = bal - t.Amount;
                    }
                    balances.TryGetValue(t.To, out var to);
                    balances[t.To] = to + t.Amount;
                }
                if (b.Transactions.Count(t => t.IsCoinbase) > 1) return (false, $"Block {i}: more than one coinbase.");
            }
            if (minted > Settings.MaxSupply) return (false, "Max supply exceeded.");
            return (true, $"Chain of {_state.Chain.Count} blocks is valid.");
        }
    }

    // Demo helper: edits history so you can watch validation fail.
    public void Tamper()
    {
        lock (_lock)
        {
            var block = _state.Chain.Skip(1).FirstOrDefault(b => b.Transactions.Count > 0)
                ?? throw new InvalidOperationException("Mine a block first.");
            block.Transactions[0].Amount += 1000;
            Save();
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            _state = new ChainState();
            var genesis = new Block { Index = 0, Timestamp = DateTime.UtcNow.Ticks, PreviousHash = "0" };
            genesis.Mine(Settings.Difficulty);
            _state.Chain.Add(genesis);
            Save();
        }
    }

    private void Save() => File.WriteAllText(_path, JsonSerializer.Serialize(_state, new JsonSerializerOptions { WriteIndented = true }));
}
