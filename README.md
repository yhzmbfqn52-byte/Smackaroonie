# Smackaroonie (SMK)

**Mine the coins. Undermine the hype.** Smackaroonie is a Scottish-flavoured satire of crypto hype, get-rich-quick claims, and pyramid-style promises. Its fictional coin, **SMK**, is a toy for learning, not an investment.

The .NET 8 mini-blockchain and web UI let you explore wallets, signed transactions, proof-of-work mining, block rewards with halving, a capped supply, and chain validation. A valid chain demonstrates that the ledger follows its rules; it does not make a coin valuable or a scheme trustworthy.

> **Experiment only.** SMK has no real-world value. This is a single-node learning project, not a real cryptocurrency. Private keys are stored on the server in plain text, there is no networking between nodes, and there is no authentication on the API. Do not use real money or anything of value.

The generated `chain.json` contains wallet private keys and is excluded from Git. Do not publish or share that file.

## Features

- **Blocks and chain:** SHA-256 hashed blocks, each linked to the previous block's hash.
- **Proof-of-work:** a block hash must start with a configurable number of zeros.
- **Wallets:** ECDSA (NIST P-256) key pairs. The address is `SMK` + the first 32 hex characters of the SHA-256 of the public key.
- **Signed transactions:** every transfer is signed with the sender's private key and verified against the public key and sender address.
- **Mining rewards:** the miner of a block receives a coinbase reward that halves at a fixed interval.
- **Capped supply:** the total minted amount can never exceed `MaxSupply`.
- **Pending pool:** transactions wait there until the next mined block includes them. Pending amounts count against the sender's balance, which prevents double spending.
- **Validation:** hashes, links, proof-of-work, signatures, overspending, coinbase count, and max supply are all checked.
- **Tamper demo:** a button that edits history so you can watch validation fail.
- **Persistence:** state is saved to `chain.json` and reloaded on start.
- **REST API and web UI** on one port.

## Requirements

- [.NET 8 SDK](https://dotnet.microsoft.com/download) or newer (the project targets `net8.0`).

## Run

```powershell
cd "C:\My Projects\Smackaroonie"
dotnet run
```

Open <http://localhost:5100>.

## Using the web UI

1. **Create wallets:** enter a name (for example `Filip`, `Jeroen`) and click "Craft sporran".
2. **Get coins:** no SMK exist at the start. Choose a wallet under "Dig the Quarry" and click "Mine a block". The miner receives the fictional block reward.
3. **Send:** choose sender and recipient, enter an amount, and click "Sign & send". The transaction appears under Pending transactions.
4. **Confirm:** mine another block. It includes the pending transactions, and balances update.
5. **Validate or tamper:** "Check the chain" re-checks everything. "Meddle wi' history" alters a past transaction, after which the header shows the chain as invalid. "Start afresh" wipes everything and creates a new genesis block.

The web UI selects recipients from local wallets. The API also accepts a recipient's wallet name or full address.

## Configuration

Settings live in [appsettings.json](./appsettings.json) under the `Smackaroonie` section:

| Setting | Default | Description |
| --- | --- | --- |
| `Name` | `Smackaroonie` | Coin name |
| `Symbol` | `SMK` | Ticker symbol |
| `MaxSupply` | `1000000` | Hard cap on total minted coins |
| `InitialReward` | `50` | Block reward at height 0 |
| `HalvingInterval` | `10` | Reward halves every N blocks |
| `Difficulty` | `4` | Required leading zeros in a block hash |

The listening URL is set by `Urls` (default `http://localhost:5100`).

Each added leading zero makes mining about 16 times slower on average. Difficulty is not stored in `chain.json`. If you change it for an existing chain, validation will fail, so use Reset after changing it.

### Reward schedule

Reward for a block at height `h` is `InitialReward / 2^(h / HalvingInterval)`, limited to the remaining supply. With the defaults: blocks 1 to 9 pay 50, blocks 10 to 19 pay 25, and so on. Block 0 (genesis) holds no transactions.

## REST API

All endpoints are under `/api` and exchange JSON (property names are camelCase). Domain errors return `400` with `{ "error": "..." }`.

| Method | Path | Body | Description |
| --- | --- | --- | --- |
| GET | `/api/info` | | Chain name, symbol, height, supply, next reward, pending count, validity |
| GET | `/api/chain` | | All blocks, newest first |
| GET | `/api/pending` | | Pending transactions |
| GET | `/api/wallets` | | Wallets with name, address and balance |
| POST | `/api/wallets` | `{ "name": "NameA" }` | Create a wallet |
| POST | `/api/send` | `{ "from": "NameA", "to": "NameB", "amount": 20 }` | Sign and queue a transaction |
| POST | `/api/mine` | `{ "miner": "NameA" }` | Mine a block with pending transactions plus the reward |
| GET | `/api/validate` | | `{ valid, message }` |
| POST | `/api/tamper` | | Demo: modify an old transaction |
| POST | `/api/reset` | | Wipe the chain and wallets |

Example:

```powershell
$h = @{ 'Content-Type' = 'application/json' }
Invoke-RestMethod http://localhost:5100/api/wallets -Method Post -Headers $h -Body '{"name":"NameA"}'
Invoke-RestMethod http://localhost:5100/api/mine -Method Post -Headers $h -Body '{"miner":"NameA"}'
Invoke-RestMethod http://localhost:5100/api/wallets
```

## Project structure

```
Smackaroonie/
├── Program.cs            ASP.NET Core minimal API and static file hosting
├── Smackaroonie.csproj   net8.0 web project
├── appsettings.json      Coin and server settings
├── chain.json            Generated: persisted chain, pending pool, wallets
├── Core/
│   ├── Block.cs          Block hashing and proof-of-work mining
│   ├── Transaction.cs    Transaction hash, ECDSA signing and verification, coinbase
│   ├── Wallet.cs         Key pair generation and address derivation
│   └── Blockchain.cs     Chain state, balances, rewards, send, mine, validate, persistence
└── wwwroot/
    └── index.html        Single-page UI (vanilla HTML, CSS, JS)
```

## How it works

- **Block hash:** SHA-256 over `index | timestamp | previousHash | nonce | transaction hashes`. Mining increments the nonce until the hash starts with the required zeros.
- **Transaction hash:** SHA-256 over `from | to | amount | timestamp`. The sender signs this hash with ECDSA/SHA-256. The public key is included so anyone can verify the signature, and the address must match the hash of that key.
- **Coinbase transaction:** the first transaction in a mined block, sent from `SYSTEM` to the miner. It needs no signature, and only one is allowed per block.
- **Balances:** computed by replaying all confirmed transactions. Pending outgoing amounts are also subtracted when a new transaction is created.
- **Validation:** walks the chain and fails on the first problem: wrong hash, missing proof-of-work, broken link, bad signature, overspend, more than one coinbase, or supply above the cap.
- **Concurrency:** state changes are guarded by a lock. Mining happens outside the lock, and the chain tip is checked again before the block is added.

## Limitations

- Single node: no peer-to-peer networking, consensus, or fork handling.
- Private keys are kept server-side in `chain.json` for demo convenience.
- No transaction fees, no authentication, and no API rate limiting.
- Mining runs inside the HTTP request, so a high difficulty will make requests slow.
- The tamper button changes history in place; validation detects it but does not repair it.

## Ideas for next steps

- Store blocks in SQLite instead of a JSON file.
- Add multiple nodes that sync via SignalR, with longest-chain consensus.
- Keep private keys client-side and sign in the browser.
- Add transaction fees and dynamic difficulty adjustment.
- Add unit tests for validation and reward rules.
