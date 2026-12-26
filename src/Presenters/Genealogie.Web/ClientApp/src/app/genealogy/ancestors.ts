import { LifeEvent, Person, Tree } from './genealogy-api';
import { isParentage } from './life-events';
import { surnameKey } from './surnames';

/** Beyond this, the cases of a fan are too narrow for a name. */
export const MAX_GENERATIONS = 7;

/** Someone at their place among the ancestors of a person. The same ancestor may have several places. */
export interface Ancestor {
  /** 1 for the central person, then 2n and 2n + 1 for the parents of n, as in the Sosa numbering. */
  position: number;
  /** 0 for the central person, 1 for the parents. */
  generation: number;
  person: Person;
  /** What makes them a parent of the one below; none for the central person. */
  parentage?: LifeEvent;
  isContradicted: boolean;
  /** Whether they have parents too far up to have a place. */
  hasMore: boolean;
}

export interface Ancestry {
  ancestors: Ancestor[];
  /** How many candidate parents have no place, as there are two places only for the parents of someone. */
  leftOut: number;
}

/** The ancestors of a person, two parents at most for each: the most certain ones when more are recorded. */
export function ancestorsOf(tree: Tree, rootId: string): Ancestry {
  const people = new Map(tree.people.map((person) => [person.id, person]));
  const root = people.get(rootId);
  if (!root) return { ancestors: [], leftOut: 0 };

  const contradicted = new Set(tree.evidence.filter((item) => item.role === 'contradicts').map((item) => item.factId));
  const levels = new Map(tree.certainties.map((certainty, index) => [certainty.code, index]));
  const doubt = (parentage: LifeEvent) =>
    (contradicted.has(parentage.id) ? levels.size + 1 : 0) + (levels.get(parentage.certainty) ?? levels.size);
  const parentagesOf = new Map<string, LifeEvent[]>();
  for (const parentage of tree.lifeEvents.filter(isParentage)) {
    const [child] = parentage.relatedIds;
    if (people.has(parentage.personId)) parentagesOf.set(child, [...(parentagesOf.get(child) ?? []), parentage]);
  }
  /** One parentage for each parent, the most certain first. */
  const candidates = (child: Person) => {
    const sorted = (parentagesOf.get(child.id) ?? []).sort((one, other) => doubt(one) - doubt(other)
      || people.get(one.personId)!.name.localeCompare(people.get(other.personId)!.name, 'fr') || one.id.localeCompare(other.id));
    return [...new Map([...sorted].reverse().map((parentage) => [parentage.personId, parentage])).values()]
      .sort((one, other) => sorted.indexOf(one) - sorted.indexOf(other));
  };

  const ancestors: Ancestor[] = [];
  const crowded = new Map<string, number>();
  let current: Ancestor[] = [{ position: 1, generation: 0, person: root, isContradicted: false, hasMore: false }];
  while (current.length) {
    ancestors.push(...current);
    current = current.flatMap((child) => {
      const parentages = candidates(child.person);
      if (child.generation === MAX_GENERATIONS) {
        child.hasMore = parentages.length > 0;
        return [];
      }
      if (parentages.length > 2) crowded.set(child.person.id, parentages.length - 2);
      return sides(child.person, parentages.slice(0, 2), people).flatMap((parentage, side) => parentage ? [{
        position: child.position * 2 + side,
        generation: child.generation + 1,
        person: people.get(parentage.personId)!,
        parentage,
        isContradicted: contradicted.has(parentage.id),
        hasMore: false,
      }] : []);
    });
  }
  return { ancestors, leftOut: [...crowded.values()].reduce((sum, count) => sum + count, 0) };
}

/**
 * Which parent goes on the left and which on the right. The records do not say who is the father or the mother: the
 * parent whose surname the child bears goes on the left, so that a surname is followed along the edge of the fan.
 */
function sides(child: Person, parentages: LifeEvent[], people: ReadonlyMap<string, Person>): (LifeEvent | undefined)[] {
  const surname = surnameKey(child);
  const sharesSurname = (parentage: LifeEvent) => surname !== '' && surnameKey(people.get(parentage.personId)!) === surname;
  const [first, second] = parentages;
  if (!first) return [];
  if (!second) {
    const bearsAnother = surname !== '' && surnameKey(people.get(first.personId)!) !== '' && !sharesSurname(first);
    return bearsAnother ? [undefined, first] : [first];
  }
  return sharesSurname(second) && !sharesSurname(first) ? [second, first] : [first, second];
}
