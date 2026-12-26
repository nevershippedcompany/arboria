import { graphlib, layout } from '@dagrejs/dagre';
import { LifeEvent, Person, Tree } from './genealogy-api';
import { isParentage, isUnion } from './life-events';

export const NODE_WIDTH = 168;
export const NODE_HEIGHT = 60;
const MARGIN = 24;
/** Between two cards: the buttons on the right edge of a card stick out by 20. */
const GAP = 36;
const ISOLATED_GAP = 72;

export interface LaidOutPerson {
  person: Person;
  x: number;
  y: number;
  /** A record that is not an identified individual: a group, a documentary identity or an unidentified person. */
  isPerson: boolean;
  /** A record nothing links to the tree, drawn in rows of its own below it. */
  isolated: boolean;
}

/** One parentage, drawn from the parent down to the point where the child's parents meet. */
export interface LaidOutParentage {
  parentage: LifeEvent;
  parentId: string;
  childId: string;
  contradicted: boolean;
  path: string;
}

/** The stem from the meeting point of a child's parents down to the child. */
export interface LaidOutStem {
  childId: string;
  path: string;
}

/** A union of two people without a common child in the drawing: the line that joins them. */
export interface LaidOutUnion {
  id: string;
  path: string;
}

export interface Neighbours {
  parents: string[];
  children: string[];
  previous?: string;
  next?: string;
}

export interface TreeLayout {
  people: LaidOutPerson[];
  parentages: LaidOutParentage[];
  stems: LaidOutStem[];
  unions: LaidOutUnion[];
  width: number;
  height: number;
  /** Where the rows of records without parentage start, if there are any. */
  isolatedTop?: number;
  byId: Map<string, LaidOutPerson>;
  neighbours: Map<string, Neighbours>;
}

const emptyLayout: TreeLayout = {
  people: [], parentages: [], stems: [], unions: [], width: 0, height: 0, byId: new Map(), neighbours: new Map(),
};

/**
 * Places people by generation with dagre. The parents of a child meet at a point of their own (a family node, used
 * only for the layout) so that co-parents, and candidate parents, are drawn side by side above their children.
 */
export function layoutTree(tree: Tree): TreeLayout {
  if (tree.people.length === 0) return emptyLayout;
  const visible = new Set(tree.people.map((person) => person.id));
  const parentages = tree.lifeEvents.filter(
    (lifeEvent) => isParentage(lifeEvent) && visible.has(lifeEvent.personId) && visible.has(childOf(lifeEvent)),
  );
  const contradictedFacts = new Set(
    tree.evidence.filter((evidence) => evidence.role === 'contradicts').map((evidence) => evidence.factId),
  );

  const parentsOf = new Map<string, Set<string>>();
  for (const parentage of parentages) {
    const child = childOf(parentage);
    parentsOf.set(child, (parentsOf.get(child) ?? new Set()).add(parentage.personId));
  }
  const familyOf = new Map([...parentsOf].map(([child, parents]) => [child, 'family:' + [...parents].sort().join('+')]));

  const linked = new Set(parentages.flatMap((parentage) => [parentage.personId, childOf(parentage)]));
  // Two partners who are both without parentage stay with the isolated records.
  const unions = tree.lifeEvents.filter((lifeEvent) => isUnion(lifeEvent)
    && visible.has(lifeEvent.personId) && visible.has(lifeEvent.relatedIds[0])
    && (linked.has(lifeEvent.personId) || linked.has(lifeEvent.relatedIds[0]))
    && ![...parentsOf.values()].some((parents) => parents.has(lifeEvent.personId) && parents.has(lifeEvent.relatedIds[0])));
  for (const union of unions) linked.add(union.personId).add(union.relatedIds[0]);

  const graph = new graphlib.Graph();
  graph.setGraph({ rankdir: 'TB', nodesep: GAP, ranksep: 46, marginx: MARGIN, marginy: MARGIN });
  graph.setDefaultEdgeLabel(() => ({}));
  // Sorting keeps the drawing stable whatever order the API returns people in.
  const sorted = [...tree.people].sort((a, b) => a.name.localeCompare(b.name, 'fr') || a.id.localeCompare(b.id));
  for (const person of sorted.filter((candidate) => linked.has(candidate.id))) {
    graph.setNode(person.id, { width: NODE_WIDTH, height: NODE_HEIGHT });
  }
  for (const [child, family] of familyOf) {
    if (!graph.hasNode(family)) {
      graph.setNode(family, { width: 2, height: 2 });
      for (const parent of parentsOf.get(child)!) graph.setEdge(parent, family, { weight: 3, minlen: 1 });
    }
    graph.setEdge(family, child, { weight: 3, minlen: 1 });
  }
  // A meeting point under two partners draws them side by side, as it does for the parents of a child.
  for (const union of unions) {
    graph.setNode('union:' + union.id, { width: 2, height: 2 });
    for (const partner of [union.personId, union.relatedIds[0]]) graph.setEdge(partner, 'union:' + union.id, { weight: 3, minlen: 1 });
  }
  layout(graph);

  const label = graph.graph();
  const treeWidth = linked.size ? (label.width ?? 0) : 0;
  const treeHeight = linked.size ? (label.height ?? 0) : 0;
  // Records without a parentage would otherwise sit on the first row, as if they were the oldest ancestors.
  const isolated = sorted.filter((person) => !linked.has(person.id));
  const columns = Math.max(4, Math.floor((treeWidth - MARGIN * 2 + GAP) / (NODE_WIDTH + GAP)));
  const isolatedTop = treeHeight + (linked.size ? ISOLATED_GAP : MARGIN);
  const placed = new Map(isolated.map((person, index) => [person.id, {
    x: MARGIN + (index % columns) * (NODE_WIDTH + GAP) + NODE_WIDTH / 2,
    y: isolatedTop + Math.floor(index / columns) * (NODE_HEIGHT + GAP) + NODE_HEIGHT / 2,
  }]));
  const people = tree.people.map((person) => {
    const node = placed.get(person.id) ?? graph.node(person.id);
    return { person, x: node.x, y: node.y, isPerson: person.recordKind === 'person', isolated: placed.has(person.id) };
  });
  const rows = Math.ceil(isolated.length / columns);
  const byId = new Map(people.map((laidOut) => [laidOut.person.id, laidOut]));
  const point = (id: string) => graph.node(id);

  const drawnParentages = parentages.map((parentage) => {
    const parent = byId.get(parentage.personId)!;
    const family = point(familyOf.get(childOf(parentage))!);
    return {
      parentage,
      parentId: parentage.personId,
      childId: childOf(parentage),
      contradicted: contradictedFacts.has(parentage.id),
      path: curve(parent.x, parent.y + NODE_HEIGHT / 2, family.x, family.y),
    };
  });
  const stems = [...familyOf].map(([childId, family]) => {
    const meeting = point(family);
    const child = byId.get(childId)!;
    return { childId, path: curve(meeting.x, meeting.y, child.x, child.y - NODE_HEIGHT / 2) };
  });
  const drawnUnions = unions.map((union) => ({ id: union.id, path: link(byId.get(union.personId)!, byId.get(union.relatedIds[0])!) }));

  return {
    people,
    parentages: drawnParentages,
    stems,
    unions: drawnUnions,
    width: Math.max(treeWidth, isolated.length ? MARGIN * 2 + Math.min(columns, isolated.length) * (NODE_WIDTH + GAP) - GAP : 0),
    height: rows ? isolatedTop + rows * (NODE_HEIGHT + GAP) - GAP + MARGIN : treeHeight,
    isolatedTop: rows ? isolatedTop : undefined,
    byId,
    neighbours: neighbours(people, parentages),
  };
}

/** Where the keyboard goes from each person: up to a parent, down to a child, sideways within the generation. */
function neighbours(people: LaidOutPerson[], parentages: LifeEvent[]): Map<string, Neighbours> {
  const rows = new Map<number, LaidOutPerson[]>();
  for (const laidOut of people) {
    const row = Math.round(laidOut.y);
    rows.set(row, [...(rows.get(row) ?? []), laidOut]);
  }
  const result = new Map<string, Neighbours>();
  for (const row of rows.values()) {
    row.sort((a, b) => a.x - b.x);
    row.forEach((laidOut, index) => {
      result.set(laidOut.person.id, {
        parents: [],
        children: [],
        previous: row[index - 1]?.person.id,
        next: row[index + 1]?.person.id,
      });
    });
  }
  for (const parentage of parentages) {
    result.get(childOf(parentage))?.parents.push(parentage.personId);
    result.get(parentage.personId)?.children.push(childOf(parentage));
  }
  return result;
}

function childOf(parentage: LifeEvent): string {
  return parentage.relatedIds[0];
}

function curve(fromX: number, fromY: number, toX: number, toY: number): string {
  const middle = (fromY + toY) / 2;
  return `M${round(fromX)},${round(fromY)} C${round(fromX)},${round(middle)} ${round(toX)},${round(middle)} ${round(toX)},${round(toY)}`;
}

/** A line hanging under two cards, from one to the other. */
function link(first: LaidOutPerson, second: LaidOutPerson): string {
  const [from, to] = [first.y + NODE_HEIGHT / 2, second.y + NODE_HEIGHT / 2];
  const low = round(Math.max(from, to) + 30);
  return `M${round(first.x)},${round(from)} C${round(first.x)},${low} ${round(second.x)},${low} ${round(second.x)},${round(to)}`;
}

function round(value: number): number {
  return Math.round(value * 10) / 10;
}
