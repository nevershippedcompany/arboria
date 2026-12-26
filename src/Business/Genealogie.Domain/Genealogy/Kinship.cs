using static Genealogie.Domain.Genealogy.GenealogyVocabulary;

namespace Genealogie.Domain.Genealogy;

/// <summary>Who is related to whom in a tree. Links that were ruled out relate nobody.</summary>
public sealed class Kinship
{
    /// <summary>
    /// How far up the ancestors are followed back down to their other descendants: the great-grandparents. Further up,
    /// it would reach living people who do not know each other.
    /// </summary>
    private const int CollateralGenerations = 3;

    private const string FullAdoption = "full";

    private readonly ILookup<Guid, Guid> parents;
    private readonly ILookup<Guid, Guid> children;
    private readonly ILookup<Guid, Guid> partners;
    private readonly ILookup<Guid, Guid> siblings;

    public Kinship(GenealogyState state)
    {
        var facts = state.LifeEvents.Values.Where(fact => !state.RuledOutLifeEvents.ContainsKey(fact.Details.Id)).ToArray();
        partners = BothWays(facts, Union);
        siblings = BothWays(facts, Sibling);

        var adoptions = facts.Where(fact => fact.Kind == Adoption).ToArray();
        var fullAdopters = adoptions.Where(fact => fact.Details.Type == FullAdoption)
            .SelectMany(fact => fact.Details.Related(), (fact, adopter) => (Child: fact.Details.PersonId, Adopter: adopter))
            .ToLookup(link => link.Child, link => link.Adopter);
        var filiations = facts.Where(fact => fact.Kind == Parentage)
            .Select(fact => (Parent: fact.Details.PersonId, Child: fact.Details.Related()[0]))
            .Where(link => !IsReplaced(link.Parent, fullAdopters[link.Child]))
            .Concat(adoptions.SelectMany(fact => fact.Details.Related(), (fact, adopter) => (Parent: adopter, Child: fact.Details.PersonId)))
            .Distinct()
            .ToArray();
        parents = filiations.ToLookup(link => link.Child, link => link.Parent);
        children = filiations.ToLookup(link => link.Parent, link => link.Child);
    }

    /// <summary>
    /// The family of someone: all their ancestors, the descendants of the nearest ones, and the partners of all of
    /// them, but not the family of these partners.
    /// </summary>
    public IReadOnlySet<Guid> FamilyOf(Guid personId)
    {
        var generations = AncestorsOf(personId);
        var nearest = generations.Where(ancestor => ancestor.Value <= CollateralGenerations).Select(ancestor => ancestor.Key);
        // The siblings of a great-grandparent descend from an ancestor further up.
        var withSiblings = Reach(generations.Where(ancestor => ancestor.Value < CollateralGenerations).Select(ancestor => ancestor.Key), siblings);

        var relatives = Reach(nearest.Concat(withSiblings), children);
        relatives.UnionWith(generations.Keys);

        var otherParents = relatives.Where(child => parents[child].Any(relatives.Contains)).SelectMany(child => parents[child]);
        return relatives.Concat(relatives.SelectMany(relative => partners[relative])).Concat(otherParents).ToHashSet();
    }

    /// <summary>Someone and all their ancestors, with how many generations up each is at the nearest.</summary>
    private Dictionary<Guid, int> AncestorsOf(Guid personId)
    {
        var generations = new Dictionary<Guid, int> { [personId] = 0 };
        var pending = new Queue<Guid>([personId]);
        while (pending.TryDequeue(out var person))
        {
            foreach (var parent in parents[person].Where(parent => generations.TryAdd(parent, generations[person] + 1)))
            {
                pending.Enqueue(parent);
            }
        }
        return generations;
    }

    private static HashSet<Guid> Reach(IEnumerable<Guid> from, ILookup<Guid, Guid> relation)
    {
        var reached = from.ToHashSet();
        var pending = new Queue<Guid>(reached);
        while (pending.TryDequeue(out var person))
        {
            foreach (var next in relation[person].Where(reached.Add))
            {
                pending.Enqueue(next);
            }
        }
        return reached;
    }

    // A full adoption replaces the first filiation, except towards the partner whose child is adopted.
    private bool IsReplaced(Guid parent, IEnumerable<Guid> fullAdopters)
    {
        var adopters = fullAdopters.ToArray();
        return adopters.Length > 0 && !adopters.Contains(parent) && !partners[parent].Any(adopters.Contains);
    }

    private static ILookup<Guid, Guid> BothWays(IEnumerable<LifeEvent> facts, string kind) =>
        facts.Where(fact => fact.Kind == kind)
            .SelectMany(fact => new[]
            {
                (From: fact.Details.PersonId, To: fact.Details.Related()[0]),
                (From: fact.Details.Related()[0], To: fact.Details.PersonId),
            })
            .ToLookup(link => link.From, link => link.To);
}
