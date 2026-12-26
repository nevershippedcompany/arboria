using FluentAssertions;
using Genealogie.Domain.Genealogy;

namespace Genealogie.Domain.Tests.Genealogy;

public sealed class KinshipTests
{
    private readonly GenealogyState state = new();
    private readonly Dictionary<string, Guid> ids = [];

    [Fact]
    public void A_family_holds_every_ancestor_and_descendant()
    {
        Lineage("a7", "a6", "a5", "a4", "a3", "a2", "a1", "me", "child", "grandchild");

        FamilyOf("me").Should().BeEquivalentTo("a7", "a6", "a5", "a4", "a3", "a2", "a1", "me", "child", "grandchild");
    }

    [Fact]
    public void It_holds_the_other_descendants_of_the_great_grandparents_but_not_of_older_ancestors()
    {
        Lineage("great-great", "great-grandparent", "grandparent", "parent", "me");
        Lineage("great-grandparent", "great-uncle", "his child", "second cousin", "their child");
        Lineage("great-great", "distant uncle", "distant cousin");

        FamilyOf("me").Should().Contain(["great-great", "great-uncle", "second cousin", "their child"])
            .And.NotContain(["distant uncle", "distant cousin"]);
    }

    [Fact]
    public void It_holds_the_partners_of_relatives_without_their_own_family()
    {
        Lineage("parent", "me");
        Lineage("parent", "sister");
        Link("union", "brother-in-law", "sister");
        Lineage("his father", "brother-in-law");
        Lineage("his father", "his sister");
        Lineage("brother-in-law", "child of another union");

        FamilyOf("me").Should().BeEquivalentTo("parent", "me", "sister", "brother-in-law");
    }

    [Fact]
    public void It_holds_the_other_parent_of_a_relative_even_without_a_union()
    {
        Lineage("parent", "me");
        Lineage("parent", "brother", "nephew");
        Lineage("her father", "nephew's mother", "nephew");

        FamilyOf("me").Should().Contain("nephew's mother").And.NotContain("her father");
    }

    [Fact]
    public void A_link_ruled_out_relates_nobody()
    {
        Lineage("parent", "me");
        state.RuledOutLifeEvents[Link("parentage", "wrong father", "me")] = "Homonyme.";
        state.RuledOutLifeEvents[Link("union", "wrong wife", "me")] = "Homonyme.";
        state.RuledOutLifeEvents[Link("sibling", "wrong brother", "me")] = "Homonyme.";

        FamilyOf("me").Should().BeEquivalentTo("parent", "me");
    }

    [Fact]
    public void Siblings_whose_parents_are_unknown_are_relatives_with_their_descendants()
    {
        Lineage("father", "me");
        Link("sibling", "aunt", "father");
        Link("sibling", "aunt", "uncle");
        Lineage("uncle", "cousin");

        FamilyOf("me").Should().BeEquivalentTo("father", "me", "aunt", "uncle", "cousin");
    }

    [Fact]
    public void A_simple_adoption_adds_a_family_to_the_first_one()
    {
        Lineage("birth mother", "me");
        Adopt("me", "simple", "adopter");

        FamilyOf("me").Should().BeEquivalentTo("birth mother", "me", "adopter");
    }

    [Fact]
    public void A_full_adoption_replaces_the_first_family()
    {
        Lineage("birth grandmother", "birth mother", "adopted");
        Lineage("adopter", "me");
        Adopt("adopted", "full", "adopter");

        FamilyOf("me").Should().BeEquivalentTo("adopter", "me", "adopted");
        FamilyOf("adopted").Should().BeEquivalentTo("adopter", "me", "adopted");
        FamilyOf("birth mother").Should().NotContain("adopted");
    }

    [Fact]
    public void The_full_adoption_of_a_partners_child_keeps_that_partner()
    {
        Lineage("mother", "me");
        Lineage("birth father", "me");
        Link("union", "mother", "stepfather");
        Adopt("me", "full", "stepfather");

        FamilyOf("me").Should().BeEquivalentTo("mother", "me", "stepfather");
    }

    private IEnumerable<string> FamilyOf(string name)
    {
        var family = new Kinship(state).FamilyOf(Id(name));
        return ids.Where(person => family.Contains(person.Value)).Select(person => person.Key);
    }

    private void Lineage(params string[] names)
    {
        foreach (var (parent, child) in names.Zip(names.Skip(1)))
        {
            Link("parentage", parent, child);
        }
    }

    private Guid Link(string kind, string person, string related) => Add(kind, person, null, related);

    private void Adopt(string child, string type, params string[] adopters) => Add("adoption", child, type, adopters);

    private Guid Add(string kind, string person, string? type, params string[] related)
    {
        var id = Guid.NewGuid();
        state.LifeEvents[id] = new LifeEvent(kind, new LifeEventDetails(id, Id(person), null, null, "HYPOTHESE",
            RelatedIds: [.. related.Select(Id)], Type: type));
        return id;
    }

    private Guid Id(string name) => ids.TryGetValue(name, out var id) ? id : ids[name] = Guid.NewGuid();
}
