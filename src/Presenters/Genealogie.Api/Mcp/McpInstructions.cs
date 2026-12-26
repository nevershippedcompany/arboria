namespace Genealogie.Api.Mcp;

public static class McpInstructions
{
    public const string Text = """
        Read or maintain the private family tree of the account holder, with their permission. It is theirs alone: no other
        account is reachable from here. A new tree is empty.
        When the account holder speaks of themselves or their relatives ("me", "my father"), call whoami: its person is the
        record they say is theirs. When it is null, ask them which record is theirs; never infer it from the account's name.
        They declare it themselves in the web application.
        Give the name of a person in its parts: givenName, otherGivenNames and surname. Some older records only have a name;
        to complete them, show the account holder how you would split each name, and correct those they confirm.
        surname is the one at birth. A married name belongs to the union, as personUsedSurname or partnerUsedSurname, and only
        when a source or the account holder says it was used: a marriage alone does not prove it.
        Before any write, call get_genealogy_vocabulary: it lists every accepted code, the date formats, what
        each kind of life event expects, and the certainty levels the account holder has recorded. If none is
        recorded yet, ask the account holder to define them and create each with record_certainty before any life event;
        never invent a certainty level or its definition. DECLARE is recorded by this application for what account holders say
        of themselves when they start their tree: when it is the only level, ask for the others all the same, and never use it
        for anyone else.
        Keep the certainty level of each life event and preserve candidate and contradicting evidence.
        When sources disagree on a birth or another fact, record each version as its own life event.
        Record where facts happened whenever it is known: search for the place, else look up its official code and
        coordinates in a reliable reference and record it. No tool here looks places up; never guess a position.
        Never treat documentary identities or profile references as identified individuals.
        When two records are the same person, merge them with merge_people: run it as a dry run, show the report to the account
        holder, and apply it only once they confirm, as it cannot be undone. withdraw_person is for a record made by mistake.
        To record many entries at once, send them as a typed batch to apply_genealogy_batch: run it as a dry run,
        show the report and its rejections to the account holder, then apply it. Applying the same batch again is harmless.
        This application never reads a database file or a local path: transform any source outside it.
        For documents, request an upload ticket for the source and give the account holder its uploadPage link.
        Source URLs are references. Do not fetch them on behalf of this application.
        """;
}
