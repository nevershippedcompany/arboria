using System.Globalization;
using Genealogie.Application.Accounts;
using Genealogie.Application.Common;
using Genealogie.Application.EventSourcing;
using Genealogie.Application.Genealogy;
using Genealogie.Domain.Genealogy;
using Genealogie.Domain.Identification;
using Genealogie.Domain.Results;

namespace Genealogie.Application.Identification.StartTree;

/// <summary>
/// An account holder starts their empty tree with their own record. The record, their birth and the fact that it is
/// theirs are recorded together: a tree is never left half started.
/// </summary>
public sealed class StartTree(GenealogyJournal journal, IIdentifierGenerator identifiers, IClock clock)
{
    private const int OldestAge = 130;

    public Task<Result<Guid>> Execute(StartTreeCommand command, CancellationToken cancellationToken) =>
        journal.Write<Guid>(command.Actor, GenealogyJournal.All, (state, _) =>
            state.People.Count > 0
                ? IdentificationErrors.TreeAlreadyStarted
                : CheckBirthDate(command.BirthDate)
                    .Bind(() => new Beginning(state, command, identifiers, clock.Now).Decide()), cancellationToken);

    private Result CheckBirthDate(DateOnly? birthDate)
    {
        var today = DateOnly.FromDateTime(clock.Now.Date);
        return birthDate is null || (birthDate <= today && birthDate >= today.AddYears(-OldestAge))
            ? Result.Ok()
            : IdentificationErrors.InvalidBirthDate;
    }

    private sealed class Beginning(GenealogyState state, StartTreeCommand command, IIdentifierGenerator identifiers, DateTimeOffset now)
    {
        private readonly List<IGenealogyEvent> events = [];

        public Result<GenealogyDecision<Guid>> Decide()
        {
            var person = Holder();
            return GenealogyState.CheckPerson(person)
                .Bind(() =>
                {
                    Record(new PersonRecorded(person, command.Actor, now));
                    return RecordBirthOf(person);
                })
                .Map(() => new GenealogyDecision<Guid>(person.Id, events)
                {
                    Alongside = [new TaggedEvent(new AccountIdentified(person.Id, command.Actor, now), [AccountTags.Account(command.Actor)])],
                });
        }

        // The surname of a record is the one at birth: without it, the name in use is kept whole rather than passed for it.
        private Person Holder()
        {
            var person = new Person(identifiers.NewIdentifier(), command.Name.ToString(), GenealogyVocabulary.PersonKind,
                GenealogyVocabulary.PrivateOnly, OtherGivenNames: Person.SeparateGivenNames(command.OtherGivenNames));
            return string.IsNullOrWhiteSpace(command.SurnameAtBirth)
                ? person
                : (person with { GivenName = command.Name.GivenName, Surname = command.SurnameAtBirth }).WithNameFromParts();
        }

        private Result RecordBirthOf(Person person)
        {
            if (command is { BirthDate: null, Birthplace: null })
            {
                return Result.Ok();
            }

            RecordCertainty();
            return RecordBirthplace().Bind(location =>
            {
                var birth = new LifeEvent(GenealogyVocabulary.Birth, new LifeEventDetails(
                    identifiers.NewIdentifier(), person.Id, BirthDate(), location, GenealogyVocabulary.SelfDeclared));
                return state.CheckLifeEvent(birth).Map(() =>
                {
                    Record(birth.Recorded(command.Actor, now));
                    return birth;
                });
            }).ToResult();
        }

        private void RecordCertainty()
        {
            if (state.Certainties.ContainsKey(GenealogyVocabulary.SelfDeclared))
            {
                return;
            }

            var order = state.Certainties.Values.Select(certainty => certainty.Order).DefaultIfEmpty().Max() + 1;
            Record(new CertaintyRecorded(new Certainty(identifiers.NewIdentifier(), GenealogyVocabulary.SelfDeclared,
                "Déclaré par l’intéressé", "Ce que le titulaire de l’arbre dit de lui-même, sans document à l’appui.", order),
                command.Actor, now));
        }

        private Result<Location?> RecordBirthplace()
        {
            if (command.Birthplace is not { Commune: { } commune })
            {
                return Result.Ok(command.Birthplace is { } typed ? new Location(null, typed.Wording) : null);
            }

            var place = commune.ToPlace(identifiers.NewIdentifier());
            return state.FindSamePlace(place) is { } recorded
                ? Result.Ok<Location?>(new Location(recorded.Id))
                : state.CheckPlace(place).Map<Location?>(() =>
                {
                    Record(new PlaceRecorded(place, command.Actor, now));
                    return new Location(place.Id);
                });
        }

        private HistoricalDate? BirthDate() => command.BirthDate is { } date
            ? new HistoricalDate("", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), "day")
            : null;

        // What follows is decided as if this event were already in the journal.
        private void Record(IGenealogyEvent @event)
        {
            @event.Apply(state);
            events.Add(@event);
        }
    }
}
