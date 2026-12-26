import { LifeEvent, Person } from './genealogy-api';

/** What a record is when it is not an identified individual. */
export const unusualKinds: Readonly<Record<string, string>> = {
  unidentified_person: 'Personne non identifiée', group: 'Groupe', documentary_identity: 'Identité documentaire',
};

/** A text as it is compared: without its case nor its accents. */
export function normalize(text: string): string {
  return text.toLocaleLowerCase('fr').normalize('NFD').replace(/\p{Diacritic}/gu, '');
}

/** The surname someone used through a union, such as a married name, or nothing. */
export function usedSurname(lifeEvent: LifeEvent, personId: string): string {
  const surname = lifeEvent.personId === personId ? lifeEvent.personUsedSurname
    : lifeEvent.relatedIds.includes(personId) ? lifeEvent.partnerUsedSurname : null;
  return surname ?? '';
}

/** The surnames each person used through their unions, those ruled out left aside. */
export function usedSurnamesByPerson(lifeEvents: readonly LifeEvent[]): Map<string, string[]> {
  const surnames = new Map<string, string[]>();
  for (const lifeEvent of lifeEvents) {
    if (lifeEvent.isRuledOut) continue;
    for (const id of [lifeEvent.personId, ...lifeEvent.relatedIds]) {
      const surname = usedSurname(lifeEvent, id);
      const known = surnames.get(id) ?? [];
      if (surname && !known.includes(surname)) surnames.set(id, [...known, surname]);
    }
  }
  return surnames;
}

/** Whether a normalized query is in the name shown, in the name with every given name, or in either with a surname used through a union. */
export function isNamed(person: Person, query: string, usedSurnames: readonly string[] = []): boolean {
  const names = [person.surname, ...usedSurnames].flatMap((surname) =>
    [[person.givenName, surname], [person.givenName, person.otherGivenNames, surname]].map((parts) => parts.filter(Boolean).join(' ')));
  return [person.name, ...names].some((name) => normalize(name).includes(query));
}
