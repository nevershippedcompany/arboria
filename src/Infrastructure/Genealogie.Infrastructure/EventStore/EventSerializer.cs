using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Genealogie.Domain;
using Genealogie.Domain.Accounts;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Identification;
using Genealogie.Domain.Invitations;
using Genealogie.Domain.Results;
using Genealogie.Domain.Sharing;

namespace Genealogie.Infrastructure.EventStore;

/// <summary>Converts events to and from their stored JSON form.</summary>
public static class EventSerializer
{
    // Stored names are a contract with the existing log: renaming a class must not change them.
    private static readonly Dictionary<string, Type> TypesByName = new()
    {
        ["AccountRegistered"] = typeof(AccountRegistered),
        ["PersonRecorded"] = typeof(PersonRecorded),
        ["PersonWithdrawn"] = typeof(PersonWithdrawn),
        ["PeopleMerged"] = typeof(PeopleMerged),
        ["CremationRecorded"] = typeof(CremationRecorded),
        ["BurialTransferred"] = typeof(BurialTransferred),
        ["ParentageRecorded"] = typeof(ParentageRecorded),
        ["SourceRecorded"] = typeof(SourceRecorded),
        ["EvidenceAttached"] = typeof(EvidenceAttached),
        ["CertaintyRecorded"] = typeof(CertaintyRecorded),
        ["DocumentaryRecordPreserved"] = typeof(DocumentaryRecordPreserved),
        ["DocumentAttached"] = typeof(DocumentAttached),
        ["DocumentWithdrawn"] = typeof(DocumentWithdrawn),
        ["BirthRecorded"] = typeof(BirthRecorded),
        ["BaptismRecorded"] = typeof(BaptismRecorded),
        ["DeathRecorded"] = typeof(DeathRecorded),
        ["BurialRecorded"] = typeof(BurialRecorded),
        ["AdoptionRecorded"] = typeof(AdoptionRecorded),
        ["SiblingRecorded"] = typeof(SiblingRecorded),
        ["UnionRecorded"] = typeof(UnionRecorded),
        ["UnionEnded"] = typeof(UnionEnded),
        ["MoveRecorded"] = typeof(MoveRecorded),
        ["ResidenceRecorded"] = typeof(ResidenceRecorded),
        ["OccupationRecorded"] = typeof(OccupationRecorded),
        ["NameVariantRecorded"] = typeof(NameVariantRecorded),
        ["OtherLifeEventRecorded"] = typeof(OtherLifeEventRecorded),
        ["LifeEventPreferred"] = typeof(LifeEventPreferred),
        ["LifeEventRuledOut"] = typeof(LifeEventRuledOut),
        ["LifeEventReopened"] = typeof(LifeEventReopened),
        ["LifeEventWithdrawn"] = typeof(LifeEventWithdrawn),
        ["PlaceRecorded"] = typeof(PlaceRecorded),
        ["ParticipantRecorded"] = typeof(ParticipantRecorded),
        ["ParticipantWithdrawn"] = typeof(ParticipantWithdrawn),
        ["EvidenceWithdrawn"] = typeof(EvidenceWithdrawn),
        ["ShareLinkCreated"] = typeof(ShareLinkCreated),
        ["ShareLinkRevoked"] = typeof(ShareLinkRevoked),
        ["AccountIdentified"] = typeof(AccountIdentified),
        ["AccountIdentificationWithdrawn"] = typeof(AccountIdentificationWithdrawn),
        ["RelativeInvited"] = typeof(RelativeInvited),
        ["InvitationEmailRequested"] = typeof(InvitationEmailRequested),
        ["InvitationAccepted"] = typeof(InvitationAccepted),
        ["InvitationWithdrawn"] = typeof(InvitationWithdrawn),
    };

    // Fields replaced since events were first stored, by stored event name: old logs are read under the new fields.
    private static readonly Dictionary<string, FieldUpgrade[]> ReplacedFields = new()
    {
        ["AccountRegistered"] = [FieldUpgrade.Rename("registeredAt", "occurredAt")],
    };

    private static readonly Dictionary<Type, string> NamesByType = TypesByName.ToDictionary(pair => pair.Value, pair => pair.Key);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new ValueConverter<AccountId>(value => new AccountId(Guid.Parse(value)), id => id.ToString()),
            new ValueConverter<EmailAddress>(EmailAddress.Create, email => email.Value),
            new AccountNameConverter(),
            new ValueConverter<ShareLinkId>(value => new ShareLinkId(Guid.Parse(value)), id => id.ToString()),
            new ValueConverter<ShareLinkLabel>(ShareLinkLabel.Create, label => label.Value),
            new ValueConverter<InvitationId>(value => new InvitationId(Guid.Parse(value)), id => id.ToString()),
        },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { IgnoreDerivedProperties } },
    };

    public static JsonSerializerOptions LogOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        // Keeps clear payloads readable in the log file; the file is never rendered as HTML.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string NameOf(Type eventType) =>
        NamesByType.TryGetValue(eventType, out var name)
            ? name
            : throw new InvalidOperationException($"{eventType.Name} has no stored name. Register it in {nameof(EventSerializer)}.");

    public static Type TypeOf(string name) =>
        TypesByName.TryGetValue(name, out var type)
            ? type
            : throw new InvalidOperationException($"The event log contains an unknown event type '{name}'.");

    public static string Serialize(IDomainEvent domainEvent) => JsonSerializer.Serialize(domainEvent, domainEvent.GetType(), Options);

    public static IDomainEvent Deserialize(string name, string payload) =>
        (IDomainEvent)(JsonSerializer.Deserialize(Upcast(name, payload), TypeOf(name), Options)
            ?? throw new JsonException($"The payload of a '{name}' event is empty."));

    private static string Upcast(string name, string payload)
    {
        if (!ReplacedFields.TryGetValue(name, out var upgrades))
        {
            return payload;
        }

        var fields = JsonNode.Parse(payload)?.AsObject() ?? throw new JsonException($"The payload of a '{name}' event is empty.");
        foreach (var upgrade in upgrades.Where(upgrade => fields.ContainsKey(upgrade.Old)))
        {
            var value = fields[upgrade.Old];
            fields.Remove(upgrade.Old);
            fields[upgrade.New] = upgrade.Convert(value);
        }

        return fields.ToJsonString();
    }

    // A property without setter, such as the data subject, is derived from the event's own
    // fields: storing it in the payload would only duplicate them.
    private static void IgnoreDerivedProperties(JsonTypeInfo typeInfo)
    {
        if (!typeInfo.Type.IsAssignableTo(typeof(IDomainEvent)))
        {
            return;
        }

        foreach (var derived in typeInfo.Properties.Where(property => property.Set is null).ToList())
        {
            typeInfo.Properties.Remove(derived);
        }
    }

    private sealed record FieldUpgrade(string Old, string New, Func<JsonNode?, JsonNode?> Convert)
    {
        public static FieldUpgrade Rename(string old, string @new) => new(old, @new, value => value);
    }

    // A name is stored in its parts, or as a single text when only the whole name is known.
    private sealed class AccountNameConverter : JsonConverter<AccountName>
    {
        private sealed record Stored(string? GivenName, string? Surname);

        public override AccountName Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            ReadName(ref reader, options).Match(
                name => name,
                error => throw new JsonException($"A stored {nameof(AccountName)} is invalid: {error.Message}"));

        public override void Write(Utf8JsonWriter writer, AccountName value, JsonSerializerOptions options)
        {
            if (value.Parts is { } parts)
            {
                JsonSerializer.Serialize(writer, new Stored(parts.GivenName, parts.Surname), options);
                return;
            }

            writer.WriteStringValue(value.Value);
        }

        private static Result<AccountName> ReadName(ref Utf8JsonReader reader, JsonSerializerOptions options)
        {
            if (reader.TokenType is JsonTokenType.String)
            {
                return AccountName.Create(reader.GetString());
            }

            var stored = JsonSerializer.Deserialize<Stored>(ref reader, options);
            return AccountName.Create(stored?.GivenName, stored?.Surname);
        }
    }

    private sealed class ValueConverter<T>(Func<string, Result<T>> parse, Func<T, string> format) : JsonConverter<T>
    {
        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            parse(reader.GetString() ?? string.Empty).Match(
                value => value,
                error => throw new JsonException($"A stored {typeof(T).Name} is invalid: {error.Message}"));

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            writer.WriteStringValue(format(value));
    }
}
