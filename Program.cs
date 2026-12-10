using Smackaroonie.Core;

var builder = WebApplication.CreateBuilder(args);
var settings = builder.Configuration.GetSection("Smackaroonie").Get<ChainSettings>() ?? new ChainSettings();
builder.Services.AddSingleton(new Blockchain(settings, Path.Combine(builder.Environment.ContentRootPath, "chain.json")));

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();

var api = app.MapGroup("/api");

// Wrap domain errors as 400 responses.
IResult Run(Func<object> action)
{
    try { return Results.Ok(action()); }
    catch (InvalidOperationException ex) { return Results.BadRequest(new { error = ex.Message }); }
}

api.MapGet("/info", (Blockchain bc) =>
{
    var (valid, message) = bc.Validate();
    var height = bc.GetChain().Count;
    return new
    {
        bc.Settings.Name, bc.Settings.Symbol, bc.Settings.MaxSupply, bc.Settings.Difficulty,
        bc.Settings.InitialReward, bc.Settings.HalvingInterval,
        height, supply = bc.TotalSupply(), nextReward = bc.RewardForHeight(height),
        pending = bc.GetPending().Count, valid, message
    };
});

api.MapGet("/chain", (Blockchain bc) => bc.GetChain().AsEnumerable().Reverse());
api.MapGet("/pending", (Blockchain bc) => bc.GetPending());
api.MapGet("/wallets", (Blockchain bc) =>
    bc.GetWallets().Select(w => new { w.Name, w.Address, balance = bc.GetBalance(w.Address) }));
api.MapPost("/wallets", (Blockchain bc, WalletRequest r) =>
    Run(() => { var w = bc.CreateWallet(r.Name); return new { w.Name, w.Address }; }));
api.MapPost("/send", (Blockchain bc, SendRequest r) => Run(() => bc.Send(r.From, r.To, r.Amount)));
api.MapPost("/mine", (Blockchain bc, MineRequest r) => Run(() => bc.Mine(r.Miner)));
api.MapGet("/validate", (Blockchain bc) => { var (valid, message) = bc.Validate(); return new { valid, message }; });
api.MapPost("/tamper", (Blockchain bc) => Run(() => { bc.Tamper(); return new { ok = true }; }));
api.MapPost("/reset", (Blockchain bc) => { bc.Reset(); return Results.Ok(); });

app.Run();

record WalletRequest(string Name);
record SendRequest(string From, string To, decimal Amount);
record MineRequest(string Miner);
