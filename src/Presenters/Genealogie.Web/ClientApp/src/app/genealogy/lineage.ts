import { Tree } from './genealogy-api';
import { isParentage, isUnion } from './life-events';

/** Which part of the tree is drawn around a person. */
export type Scope = 'close' | 'ancestors' | 'descendants' | 'all';

const GENERATIONS_ABOVE = 3;
const GENERATIONS_BELOW = 2;

/** The close relatives a record can show or hide together. */
export type Direction = 'parents' | 'partners' | 'children';

/** The relatives of a record in one direction, which the reader unfolds or folds back. */
export interface BranchKey {
  id: string;
  direction: Direction;
}

/** What a record hides in one direction: how many relatives unfolding it would show, and whether it is unfolded already. */
export interface Branch {
  direction: Direction;
  hidden: number;
  isUnfolded: boolean;
}

export interface Lineage {
  /** The tree reduced to the people drawn. */
  tree: Tree;
  /** The branches that can be unfolded or folded back, by record. */
  branches: ReadonlyMap<string, readonly Branch[]>;
}

const directionsIn: Record<Exclude<Scope, 'all'>, readonly Direction[]> = {
  close: ['parents', 'partners', 'children'],
  ancestors: ['parents'],
  descendants: ['partners', 'children'],
};

/** Who is related to whom, whatever is drawn. */
export interface Kinship {
  parents: ReadonlyMap<string, ReadonlySet<string>>;
  children: ReadonlyMap<string, ReadonlySet<string>>;
  partners: ReadonlyMap<string, ReadonlySet<string>>;
}

export function kinshipOf(tree: Tree): Kinship {
  const known = new Set(tree.people.map((person) => person.id));
  const parents = new Map<string, Set<string>>();
  const children = new Map<string, Set<string>>();
  const partners = new Map<string, Set<string>>();
  const relate = (relation: Map<string, Set<string>>, from: string, to: string) => {
    if (known.has(from) && known.has(to)) relation.set(from, (relation.get(from) ?? new Set()).add(to));
  };
  for (const fact of tree.lifeEvents) {
    const [other] = fact.relatedIds;
    if (isParentage(fact)) {
      relate(parents, other, fact.personId);
      relate(children, fact.personId, other);
    } else if (isUnion(fact)) {
      relate(partners, fact.personId, other);
      relate(partners, other, fact.personId);
    }
  }
  return { parents, children, partners };
}

/** The person with the most relatives: where to open a tree when nobody says who they are. */
export function bestConnected(tree: Tree, kinship: Kinship): string {
  const relatives = (id: string) => related(kinship.parents, id).size + related(kinship.children, id).size + related(kinship.partners, id).size;
  return tree.people.reduce((best, person) => (relatives(person.id) > relatives(best) ? person.id : best), tree.people[0]?.id ?? '');
}

/** Reduces a tree to the relatives of a person, and to those of the branches the reader unfolded. */
export function lineageOf(tree: Tree, kinship: Kinship, rootId: string, scope: Scope, unfolded: readonly BranchKey[]): Lineage {
  if (scope === 'all') return { tree, branches: new Map() };
  const directions = directionsIn[scope];
  const shown = around(rootId, scope, kinship);
  // A branch unfolded may show a record that has one unfolded too.
  const waiting = new Set(unfolded.filter((branch) => directions.includes(branch.direction)));
  for (let next = first(waiting, shown); next; next = first(waiting, shown)) {
    waiting.delete(next);
    relativesIn(next.direction, kinship, next.id).forEach((id) => shown.add(id));
  }

  const branches = new Map<string, Branch[]>();
  for (const id of shown) {
    const foldable = directions
      .map((direction) => ({
        direction,
        hidden: [...relativesIn(direction, kinship, id)].filter((relative) => !shown.has(relative)).length,
        isUnfolded: unfolded.some((branch) => isSameBranch(branch, { id, direction })),
      }))
      .filter((branch) => branch.hidden || branch.isUnfolded);
    if (foldable.length) branches.set(id, foldable);
  }
  return { tree: { ...tree, people: tree.people.filter((person) => shown.has(person.id)) }, branches };
}

export function isSameBranch(one: BranchKey, other: BranchKey): boolean {
  return one.id === other.id && one.direction === other.direction;
}

/** The people drawn before anything is unfolded. */
function around(rootId: string, scope: Scope, kinship: Kinship): Set<string> {
  const shown = new Set([rootId]);
  if (scope !== 'descendants') climb(kinship.parents, rootId, GENERATIONS_ABOVE).forEach((id) => shown.add(id));
  if (scope === 'ancestors') return shown;

  const descendants = climb(kinship.children, rootId, GENERATIONS_BELOW);
  for (const id of [rootId, ...descendants]) {
    shown.add(id);
    related(kinship.partners, id).forEach((partner) => shown.add(partner));
  }
  for (const id of descendants) related(kinship.parents, id).forEach((parent) => shown.add(parent));
  if (scope === 'close') {
    for (const parent of related(kinship.parents, rootId)) related(kinship.children, parent).forEach((sibling) => shown.add(sibling));
  }
  return shown;
}

/** Everyone reached by following a relation for some generations. */
function climb(relation: Kinship['parents'], from: string, generations: number): Set<string> {
  const reached = new Set<string>();
  let current = [from];
  for (let generation = 0; generation < generations; generation++) {
    current = [...new Set(current.flatMap((id) => [...related(relation, id)]))].filter((id) => id !== from && !reached.has(id));
    current.forEach((id) => reached.add(id));
  }
  return reached;
}

/** What unfolding a branch shows. The other parents of the children count as partners, with or without a union. */
function relativesIn(direction: Direction, kinship: Kinship, id: string): ReadonlySet<string> {
  if (direction !== 'partners') return related(kinship[direction], id);
  const otherParents = [...related(kinship.children, id)].flatMap((child) => [...related(kinship.parents, child)]);
  const partners = new Set([...related(kinship.partners, id), ...otherParents]);
  partners.delete(id);
  return partners;
}

function related(relation: Kinship['parents'], id: string): ReadonlySet<string> {
  return relation.get(id) ?? new Set();
}

function first(waiting: Set<BranchKey>, shown: Set<string>): BranchKey | undefined {
  return [...waiting].find((branch) => shown.has(branch.id));
}
