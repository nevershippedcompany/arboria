import { ancestorsOf, MAX_GENERATIONS } from './ancestors';
import { parentage, person, tree } from './testing/fictive-tree';

describe('ancestorsOf', () => {
  const places = (family: ReturnType<typeof tree>, rootId: string) =>
    Object.fromEntries(ancestorsOf(family, rootId).ancestors.map((ancestor) => [ancestor.position, ancestor.person.id]));

  it('numbers the parents of n as 2n and 2n + 1, and leaves out everyone else', () => {
    const family = tree(['a', 'b', 'c', 'd', 'me', 'child'].map((id) => person(id)),
      [parentage('a', 'me'), parentage('b', 'me'), parentage('c', 'b'), parentage('d', 'b'), parentage('me', 'child')]);

    expect(places(family, 'me')).toEqual({ 1: 'me', 2: 'a', 3: 'b', 6: 'c', 7: 'd' });
  });

  it('puts the parent whose surname the child bears on the left, and another one known alone on the right', () => {
    const people = [person('a', 'person', 'Rare'), person('b', 'person', 'Fictive'), person('c', 'person', 'Exemple'), person('me', 'person', 'FICTIVE')];

    expect(places(tree(people, [parentage('a', 'me'), parentage('b', 'me')]), 'me')).toEqual({ 1: 'me', 2: 'b', 3: 'a' });
    expect(places(tree(people, [parentage('c', 'me')]), 'me')).toEqual({ 1: 'me', 3: 'c' });
  });

  it('keeps the two most certain of several candidates, and counts the others', () => {
    const family = tree(['a', 'b', 'c', 'd', 'me'].map((id) => person(id)), [
      parentage('a', 'me', 'HYPOTHESE'), parentage('b', 'me', 'ATTESTE', 'contested'), parentage('c', 'me'), parentage('d', 'me', 'DIVERGENCE'),
      { ...parentage('d', 'me', 'ATTESTE', 'ruled-out'), isRuledOut: true },
    ], ['contested']);

    expect(places(family, 'me')).toEqual({ 1: 'me', 2: 'c', 3: 'a' });
    expect(ancestorsOf(family, 'me').leftOut).toBe(2);
  });

  it('gives an ancestor of both parents a place on each side', () => {
    const family = tree(['old', 'a', 'b', 'me'].map((id) => person(id)),
      [parentage('old', 'a'), parentage('old', 'b'), parentage('a', 'me'), parentage('b', 'me')]);

    expect(places(family, 'me')).toEqual({ 1: 'me', 2: 'a', 3: 'b', 4: 'old', 6: 'old' });
  });

  it('stops at the last generation, telling who has more ancestors', () => {
    const ids = Array.from({ length: MAX_GENERATIONS + 2 }, (_, index) => `p${index}`);
    const family = tree(ids.map((id) => person(id)), ids.slice(1).map((id, index) => parentage(id, ids[index])));
    const { ancestors } = ancestorsOf(family, 'p0');

    expect(ancestors).toHaveLength(MAX_GENERATIONS + 1);
    expect(ancestors.filter((ancestor) => ancestor.hasMore).map((ancestor) => ancestor.person.id)).toEqual([`p${MAX_GENERATIONS}`]);
  });

  it('is empty around someone who is not in the tree', () => {
    expect(ancestorsOf(tree([person('a')]), 'ailleurs').ancestors).toEqual([]);
  });
});
