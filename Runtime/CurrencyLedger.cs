using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Mwm.Persistence;

namespace Mwm.Economy
{
    /// <summary>Own one active ledger per save address.</summary>
    public sealed class CurrencyLedger
    {
        private readonly ISaveStore store;
        private readonly SaveAddress address;
        private readonly SemaphoreSlim writes = new SemaphoreSlim(1);
        private volatile LedgerState state;

        private CurrencyLedger(ISaveStore store, SaveAddress address, LedgerState state)
        {
            this.store = store;
            this.address = address;
            this.state = state;
        }

        public event Action<string, int> BalanceChanged;

        public static async Task<CurrencyLedger> OpenAsync(ISaveStore store, SaveAddress address,
            CancellationToken cancellationToken = default)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            var saved = await store.LoadAsync<LedgerState>(address, cancellationToken);
            if (saved.Found && (saved.Value?.Balances == null || saved.Value.GrantIds == null))
                throw new InvalidOperationException("The saved ledger is incomplete.");
            return new CurrencyLedger(store, address, saved.Found ? saved.Value : new LedgerState());
        }

        public int GetBalance(string currencyId)
        {
            ValidateId(currencyId, nameof(currencyId));
            return state.Balances.TryGetValue(currencyId, out var balance) ? balance : 0;
        }

        public Task CreditAsync(string currencyId, int amount, CancellationToken cancellationToken = default)
        {
            ValidateAmount(currencyId, amount);
            return ApplyAsync(null, new[] { (currencyId, amount) }, cancellationToken);
        }

        public Task<bool> TrySpendAsync(string currencyId, int amount, CancellationToken cancellationToken = default)
        {
            ValidateAmount(currencyId, amount);
            return ApplyAsync(null, new[] { (currencyId, -amount) }, cancellationToken);
        }

        /// <summary>Returns true on the first committed delivery and false on a repeat.</summary>
        public Task<bool> GrantOnceAsync(string grantId, params (string CurrencyId, int Amount)[] rewards) =>
            GrantOnceAsync(grantId, CancellationToken.None, rewards);

        public Task<bool> GrantOnceAsync(string grantId, CancellationToken cancellationToken,
            params (string CurrencyId, int Amount)[] rewards)
        {
            ValidateId(grantId, nameof(grantId));
            if (rewards == null || rewards.Length == 0) throw new ArgumentException("Supply at least one reward.", nameof(rewards));
            var entries = ((string CurrencyId, int Amount)[])rewards.Clone();
            foreach (var (currencyId, amount) in entries) ValidateAmount(currencyId, amount);
            return ApplyAsync(grantId, entries, cancellationToken);
        }

        private async Task<bool> ApplyAsync(string grantId, (string CurrencyId, int Amount)[] entries,
            CancellationToken cancellationToken)
        {
            var changes = new HashSet<string>(StringComparer.Ordinal);
            await writes.WaitAsync(cancellationToken);
            try
            {
                if (grantId != null && state.GrantIds.Contains(grantId)) return false;

                var next = new LedgerState
                {
                    Balances = new Dictionary<string, int>(state.Balances, StringComparer.Ordinal),
                    GrantIds = new HashSet<string>(state.GrantIds, StringComparer.Ordinal)
                };
                foreach (var (currencyId, amount) in entries)
                {
                    next.Balances.TryGetValue(currencyId, out var previous);
                    var balance = checked(previous + amount);
                    if (balance < 0) return false;
                    next.Balances[currencyId] = balance;
                    changes.Add(currencyId);
                }
                if (grantId != null) next.GrantIds.Add(grantId);

                await store.SaveAsync(address, next, cancellationToken);
                state = next;
            }
            finally
            {
                writes.Release();
            }

            foreach (var currency in changes) BalanceChanged?.Invoke(currency, GetBalance(currency));
            return true;
        }

        private static void ValidateAmount(string currencyId, int amount)
        {
            ValidateId(currencyId, nameof(currencyId));
            if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
        }

        private static void ValidateId(string id, string parameter)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("An ID is required.", parameter);
        }

        private sealed class LedgerState
        {
            public LedgerState() { }

            public Dictionary<string, int> Balances { get; set; } = new Dictionary<string, int>(StringComparer.Ordinal);
            public HashSet<string> GrantIds { get; set; } = new HashSet<string>(StringComparer.Ordinal);
        }
    }
}
