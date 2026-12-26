using System.Text.Json;
using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Domain;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Results;
using Genealogie.Infrastructure.PersonalData;
using Microsoft.Extensions.Options;

namespace Genealogie.Infrastructure.EventStore;

/// <summary>
/// An event store kept in a JSON Lines file and loaded in memory on first use. It serialises every access, so it
/// suits a single instance of the application.
/// </summary>
public sealed class FileEventStore(
    IOptions<FileEventStoreOptions> options,
    IPersonalDataProtector protector,
    IClock clock,
    IIdentifierGenerator identifiers) : IEventStore, IDisposable
{
    private readonly string filePath = options.Value.FilePath;
    private readonly SemaphoreSlim gate = new(1, 1);
    private List<StoredEvent>? log;

    public async Task<EventHistory> Read(EventQuery query, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var matching = (await Log(cancellationToken)).Where(stored => Matches(query, stored));
            return new EventHistory([.. matching.Select(Restore)]);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<Result> Append(
        IReadOnlyCollection<TaggedEvent> events,
        AppendCondition condition,
        CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            var current = await Log(cancellationToken);
            if (current.Any(stored => stored.Position > (condition.After ?? 0) && Matches(condition.FailIfEventsMatch, stored)))
            {
                return EventStoreErrors.ConcurrentChange;
            }

            var lastPosition = current.LastOrDefault()?.Position ?? 0;
            List<StoredEvent> appended = [.. events.Select((tagged, index) => Store(tagged, lastPosition + index + 1))];

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
            await AppendFrame(appended, cancellationToken);
            current.AddRange(appended);
            return Result.Ok();
        }
        finally
        {
            gate.Release();
        }
    }

    public void Dispose() => gate.Dispose();

    private async Task<List<StoredEvent>> Log(CancellationToken cancellationToken)
    {
        if (log is not null)
        {
            return log;
        }

        var lines = File.Exists(filePath) ? await ReadFrames(cancellationToken) : [];
        var reconstructed = new List<StoredEvent>();
        foreach (var line in lines.Where(line => !string.IsNullOrWhiteSpace(line)))
        {
            if (line.StartsWith('['))
            {
                reconstructed.AddRange(JsonSerializer.Deserialize<StoredEvent[]>(line, EventSerializer.LogOptions)
                    ?? throw new JsonException("The event log contains an empty batch."));
            }
            else
            {
                reconstructed.Add(JsonSerializer.Deserialize<StoredEvent>(line, EventSerializer.LogOptions)
                    ?? throw new JsonException("The event log contains an empty event."));
            }
        }
        log = [.. reconstructed.Select(WithTree)];
        return log;
    }

    private async Task AppendFrame(List<StoredEvent> appended, CancellationToken cancellationToken)
    {
        if (appended.Count == 0)
        {
            return;
        }

        // Several events appended together share one line, so a crash never leaves half of them in the log.
        var payload = appended.Count == 1
            ? JsonSerializer.SerializeToUtf8Bytes(appended[0], EventSerializer.LogOptions)
            : JsonSerializer.SerializeToUtf8Bytes(appended, EventSerializer.LogOptions);
        using var stream = new FileStream(filePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
        var previous = stream.Length == 0 ? '\n' : ReadLastByte(stream);
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            if (previous != '\n')
            {
                stream.WriteByte((byte)'\n');
            }
            await stream.WriteAsync(payload, CancellationToken.None);
            stream.WriteByte((byte)'\n');
            stream.Flush(flushToDisk: true);
        }
        catch (IOException)
        {
            log = null;
            throw;
        }
    }

    private async Task<string[]> ReadFrames(CancellationToken cancellationToken)
    {
        var bytes = await File.ReadAllBytesAsync(filePath, cancellationToken);
        var end = Array.LastIndexOf(bytes, (byte)'\n') + 1;
        if (end < bytes.Length && IsLegacyObject(bytes.AsMemory(end)))
        {
            return System.Text.Encoding.UTF8.GetString(bytes).Split('\n');
        }

        if (end < bytes.Length)
        {
            // An unterminated batch frame was never committed.
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Write, FileShare.Read);
            stream.SetLength(end);
            stream.Flush(flushToDisk: true);
        }
        return System.Text.Encoding.UTF8.GetString(bytes, 0, end).Split('\n');
    }

    private static int ReadLastByte(FileStream stream)
    {
        stream.Seek(-1, SeekOrigin.End);
        return stream.ReadByte();
    }

    private static bool IsLegacyObject(ReadOnlyMemory<byte> tail)
    {
        try
        {
            using var json = JsonDocument.Parse(tail);
            return json.RootElement.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    // Events recorded before each account had its own tree name none, and the log is never rewritten: they belong to the
    // tree of whoever recorded them.
    private StoredEvent WithTree(StoredEvent stored) =>
        stored.Tags.Count == 0 && EventSerializer.TypeOf(stored.Type).IsAssignableTo(typeof(IGenealogyEvent))
            ? stored with { Tags = [GenealogyTags.TreeOf(((IGenealogyEvent)Restore(stored).Event).InitiatedBy)] }
            : stored;

    private static bool Matches(EventQuery query, StoredEvent stored) => query.Matches(EventSerializer.TypeOf(stored.Type), stored.Tags);

    private StoredEvent Store(TaggedEvent tagged, long position)
    {
        var payload = EventSerializer.Serialize(tagged.Event);
        var dataSubject = (tagged.Event as IPersonalDataEvent)?.DataSubject;

        return new StoredEvent(
            identifiers.NewIdentifier(),
            position,
            EventSerializer.NameOf(tagged.Event.GetType()),
            [.. tagged.Tags],
            clock.Now,
            dataSubject?.Value,
            dataSubject is null ? payload : protector.Protect(dataSubject, payload));
    }

    private SequencedEvent Restore(StoredEvent stored)
    {
        var payload = stored.DataSubject is { } dataSubject
            ? protector.Unprotect(new AccountId(dataSubject), stored.Payload)
            : stored.Payload;

        return new SequencedEvent(
            IdOf(stored),
            stored.Position,
            EventSerializer.Deserialize(stored.Type, payload),
            stored.Tags,
            stored.RecordedAt);
    }

    // Events appended before identifiers existed have none, and the log is never rewritten: they get one derived
    // from their position, stable across restarts and distinct from any random identifier.
    private static Guid IdOf(StoredEvent stored) =>
        stored.Id != Guid.Empty ? stored.Id : new Guid(0, 0, 0, BitConverter.GetBytes(stored.Position));
}
