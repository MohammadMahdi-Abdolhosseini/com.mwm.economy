using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mwm.Economy;
using Mwm.Persistence;

var store = new TestStore();
var address = new SaveAddress("profile", "economy");
var ledger = await CurrencyLedger.OpenAsync(store, address);
store.Fail = true;
try
{
    await ledger.GrantOnceAsync("order", ("coin", 5));
    throw new Exception("Save failure was swallowed.");
}
catch (IOException) { }
Check(ledger.GetBalance("coin") == 0);
store.Fail = false;
var grants = await Task.WhenAll(ledger.GrantOnceAsync("order", ("coin", 5)),
    ledger.GrantOnceAsync("order", ("coin", 5)));
Check(grants[0] != grants[1] && ledger.GetBalance("coin") == 5);
Check(!await ledger.TrySpendAsync("coin", 6));
Check(await ledger.TrySpendAsync("coin", 2));
ledger = await CurrencyLedger.OpenAsync(store, address);
Check(!await ledger.GrantOnceAsync("order", ("coin", 5)));
Check(ledger.GetBalance("coin") == 3);
Console.WriteLine("Economy checks passed.");

static void Check(bool success)
{
    if (!success) throw new Exception("Economy assertion failed.");
}

sealed class TestStore : ISaveStore
{
    private object snapshot;
    public bool Fail { get; set; }
    public async Task SaveAsync<T>(SaveAddress address, T value, CancellationToken token = default)
    {
        await Task.Yield();
        if (Fail) throw new IOException("Injected failure.");
        snapshot = value;
    }
    public Task<SaveReadResult<T>> LoadAsync<T>(SaveAddress address, CancellationToken token = default) =>
        Task.FromResult(snapshot is T value ? new SaveReadResult<T>(value) : default);
    public Task<bool> DeleteAsync(SaveAddress address, CancellationToken token = default) =>
        throw new NotSupportedException();
}
