import { layoutTree, NODE_HEIGHT, NODE_WIDTH } from './tree-layout';
import { generations, lifeEvent, parentage, person, tree } from './testing/fictive-tree';

describe('layoutTree', () => {
  it('places parents above their children and a generation on one row', () => {
    const layout = layoutTree(tree(
      [person('a'), person('b'), person('c'), person('d')],
      [parentage('a', 'c'), parentage('b', 'c'), parentage('a', 'd'), parentage('b', 'd')],
    ));
    const at = (id: string) => layout.byId.get(id)!;

    expect(at('a').y).toBe(at('b').y);
    expect(at('c').y).toBe(at('d').y);
    expect(at('c').y).toBeGreaterThan(at('a').y + NODE_HEIGHT);
  });

  it('draws the parents of a child side by side', () => {
    const layout = layoutTree(tree(
      [person('a'), person('b'), person('x'), person('y'), person('c'), person('z')],
      [parentage('a', 'c'), parentage('b', 'c'), parentage('x', 'z'), parentage('y', 'z')],
    ));
    const distance = Math.abs(layout.byId.get('a')!.x - layout.byId.get('b')!.x);

    expect(distance).toBeLessThan(NODE_WIDTH * 1.5);
  });

  it('keeps every candidate parent of a child, each line with its own parentage', () => {
    const layout = layoutTree(tree(
      [person('a'), person('b'), person('c')],
      [parentage('a', 'c', 'HYPOTHESE'), parentage('b', 'c', 'DIVERGENCE')],
    ));

    expect(layout.parentages.map((line) => line.parentage.certainty).sort()).toEqual(['DIVERGENCE', 'HYPOTHESE']);
    expect(layout.stems).toHaveLength(1);
  });

  it('marks a parentage that a source contradicts', () => {
    const layout = layoutTree(tree([person('a'), person('c')], [parentage('a', 'c', 'ATTESTE', 'contested')], ['contested']));

    expect(layout.parentages[0].contradicted).toBe(true);
  });

  it('tells records that are not identified individuals apart', () => {
    const layout = layoutTree(tree([person('a'), person('g', 'group'), person('d', 'documentary_identity')]));

    expect(layout.people.filter((laidOut) => !laidOut.isPerson).map((laidOut) => laidOut.person.id).sort()).toEqual(['d', 'g']);
  });

  it('ignores a parentage whose other end the reader may not see', () => {
    const layout = layoutTree(tree([person('a')], [parentage('hidden', 'a')]));

    expect(layout.parentages).toEqual([]);
    expect(layout.people).toHaveLength(1);
  });

  it('gives the keyboard a way up, down and along the generation', () => {
    const layout = layoutTree(tree(
      [person('a'), person('b'), person('c')],
      [parentage('a', 'c'), parentage('b', 'c')],
    ));
    const fromA = layout.neighbours.get('a')!;
    const row = [layout.byId.get('a')!, layout.byId.get('b')!].sort((first, second) => first.x - second.x);

    expect(layout.neighbours.get('c')!.parents.sort()).toEqual(['a', 'b']);
    expect(fromA.children).toEqual(['c']);
    expect(layout.neighbours.get(row[0].person.id)!.next).toBe(row[1].person.id);
    expect(layout.neighbours.get(row[1].person.id)!.previous).toBe(row[0].person.id);
  });

  it('lays out a few hundred people quickly', () => {
    const large = generations(5, 3);
    const started = performance.now();

    const layout = layoutTree(large);

    expect(large.people.length).toBeGreaterThan(200);
    expect(layout.people).toHaveLength(large.people.length);
    expect(performance.now() - started).toBeLessThan(3000);
  });

  it('draws records without parentage below the tree, not among the oldest ancestors', () => {
    const layout = layoutTree(tree(
      [person('a'), person('b'), person('c'), person('alone'), person('other')],
      [parentage('a', 'c'), parentage('b', 'c')],
    ));
    const lowest = Math.max(...['a', 'b', 'c'].map((id) => layout.byId.get(id)!.y));

    expect(layout.byId.get('alone')!.isolated).toBe(true);
    expect(layout.byId.get('a')!.isolated).toBe(false);
    expect(layout.byId.get('alone')!.y).toBeGreaterThan(lowest + NODE_HEIGHT);
    expect(layout.byId.get('alone')!.y).toBe(layout.byId.get('other')!.y);
    expect(layout.isolatedTop).toBeGreaterThan(lowest);
    expect(layout.height).toBeGreaterThanOrEqual(layout.byId.get('alone')!.y + NODE_HEIGHT / 2);
  });

  it('draws partners without a common child side by side, joined by a line', () => {
    const layout = layoutTree(tree(
      [person('a'), person('c'), person('partner')],
      [parentage('a', 'c'), lifeEvent('union', 'c', { relatedIds: ['partner'] })],
    ));

    expect(layout.unions).toHaveLength(1);
    expect(layout.byId.get('partner')!.isolated).toBe(false);
    expect(layout.byId.get('partner')!.y).toBe(layout.byId.get('c')!.y);
  });

  it('draws no line of its own for a union that a common child already shows', () => {
    const layout = layoutTree(tree(
      [person('a'), person('b'), person('c')],
      [parentage('a', 'c'), parentage('b', 'c'), lifeEvent('union', 'a', { relatedIds: ['b'] })],
    ));

    expect(layout.unions).toEqual([]);
  });

  it('gives an empty tree an empty drawing', () => {
    expect(layoutTree(tree([])).people).toEqual([]);
  });
});
