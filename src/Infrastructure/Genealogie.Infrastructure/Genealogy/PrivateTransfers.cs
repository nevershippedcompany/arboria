using Genealogie.Application.Common;
using Genealogie.Application.Genealogy;

namespace Genealogie.Infrastructure.Genealogy;

public sealed class PrivateTransfers : ITransferStore, IDisposable
{
    private const int MaximumPerAccount = 16;

    private readonly Dictionary<Guid, Transfer> transfers = [];
    private readonly Lock gate = new();
    private readonly IClock clock;
    private readonly Timer timer;

    public PrivateTransfers(IClock clock)
    {
        this.clock = clock;
        timer = new Timer(_ => Purge(), null, TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(15));
    }

    public bool Create(Transfer transfer)
    {
        lock (gate)
        {
            Purge();
            return transfers.Values.Count(open => open.Actor == transfer.Actor) < MaximumPerAccount
                && transfers.TryAdd(transfer.Id, transfer);
        }
    }

    public Transfer? Find(Guid id)
    {
        lock (gate)
        {
            return transfers.GetValueOrDefault(id) is { } transfer && transfer.ExpiresAt > clock.Now ? transfer : null;
        }
    }

    public bool Remove(Transfer transfer)
    {
        lock (gate)
        {
            return ReferenceEquals(Find(transfer.Id), transfer) && transfers.Remove(transfer.Id);
        }
    }

    private void Purge()
    {
        lock (gate)
        {
            var now = clock.Now;
            foreach (var id in transfers.Values.Where(transfer => transfer.ExpiresAt <= now).Select(transfer => transfer.Id).ToArray())
            {
                transfers.Remove(id);
            }
        }
    }

    public void Dispose() => timer.Dispose();
}
