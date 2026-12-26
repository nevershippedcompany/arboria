import { Person } from './genealogy-api';
import { normalize } from './names';

/** The people who bear the same surname, whatever its case and accents. */
export interface Surname {
  key: string;
  /** Its most frequent spelling. */
  label: string;
  count: number;
  /** Its place among the colours, for the most borne surnames only. */
  colour: number | undefined;
}

/** More colours could not be told apart by every reader, those who are colour-blind included. */
export const COLOURED_SURNAMES = 6;

export function surnameKey(person: Person): string {
  return normalize(person.surname.trim());
}

/** The surnames of a tree, the most borne first. Give it the whole tree, so that a surname keeps its colour whatever is drawn. */
export function surnamesOf(people: readonly Person[]): Surname[] {
  const spellings = new Map<string, Map<string, number>>();
  for (const person of people) {
    const key = surnameKey(person);
    if (!key) continue;
    const counts = spellings.get(key) ?? new Map<string, number>();
    const spelling = person.surname.trim();
    spellings.set(key, counts.set(spelling, (counts.get(spelling) ?? 0) + 1));
  }
  return [...spellings]
    .map(([key, counts]) => ({
      key,
      label: [...counts].sort(([, one], [, other]) => other - one)[0][0],
      count: [...counts.values()].reduce((sum, count) => sum + count, 0),
    }))
    .sort((one, other) => other.count - one.count || one.key.localeCompare(other.key))
    .map((surname, index) => ({ ...surname, colour: index < COLOURED_SURNAMES ? index : undefined }));
}
