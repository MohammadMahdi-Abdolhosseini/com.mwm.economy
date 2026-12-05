# MWM Economy

Install MWM Persistence 0.1.3 and this package through Unity Package Manager. Open one ledger per profile and save address at game startup. The initial balance is zero. To apply a starting balance once, use the same grant ID whenever opening that profile.

```csharp
var ledger = await CurrencyLedger.OpenAsync(store, new SaveAddress("profile", profileId));
await ledger.GrantOnceAsync("starting-balance", ("coin", 100));
bool spent = await ledger.TrySpendAsync("coin", 10);
```

Supply a JSON file or PlayerPrefs store from MWM Persistence. The game supplies reward amounts and stable, unique grant IDs. A false grant result means the ID was already applied. Register balance observers on the thread where you consume the ledger and keep handlers non-throwing. Use the same ledger instance in your purchase fulfillment adapter. A save error propagates to the caller for retry.

Run the economy checks with `dotnet run --project Tests~/Economy.Tests.csproj`.

The regression harness passed on Windows with .NET SDK 10.0.301. Unity Editor and Player testing are pending.
