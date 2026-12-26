import { bestConnected, BranchKey, Direction, kinshipOf, lineageOf, Scope } from './lineage';
import { lifeEvent, parentage, person, tree } from './testing/fictive-tree';

/** Four generations above `me`, three below, a brother, a cousin, and partners without a common child. */
const family = tree(
  ['old4', 'old3', 'old2', 'dad', 'mum', 'me', 'brother', 'uncle', 'cousin', 'wife', 'child', 'son-in-law', 'grandchild', 'great', 'alone'].map((id) => person(id)),
  [
    parentage('old4', 'old3'), parentage('old3', 'old2'), parentage('old2', 'dad'), parentage('old2', 'uncle'), parentage('uncle', 'cousin'),
    parentage('dad', 'me'), parentage('mum', 'me'), parentage('dad', 'brother'), parentage('me', 'child'), parentage('wife', 'child'),
    parentage('child', 'grandchild'), parentage('grandchild', 'great'),
    lifeEvent('union', 'child', { relatedIds: ['son-in-law'] }),
  ],
);

const branch = (id: string, direction: Direction): BranchKey => ({ id, direction });

describe('lineageOf', () => {
  const lineage = (scope: Scope, unfolded: BranchKey[] = []) => lineageOf(family, kinshipOf(family), 'me', scope, unfolded);
  const shown = (scope: Scope, unfolded: BranchKey[] = []) => lineage(scope, unfolded).tree.people.map((someone) => someone.id).sort();

  it('shows three generations above, two below, the siblings and the partners', () => {
    expect(shown('close')).toEqual(['brother', 'child', 'dad', 'grandchild', 'me', 'mum', 'old2', 'old3', 'son-in-law', 'wife']);
  });

  it('keeps to the ancestors or to the descendants when asked', () => {
    expect(shown('ancestors')).toEqual(['dad', 'me', 'mum', 'old2', 'old3']);
    expect(shown('descendants')).toEqual(['child', 'grandchild', 'me', 'son-in-law', 'wife']);
  });

  it('shows everyone when asked, with nothing to unfold', () => {
    expect(shown('all')).toHaveLength(family.people.length);
    expect(lineage('all').branches.size).toBe(0);
  });

  it('counts, in each direction, exactly the relatives that unfolding it shows', () => {
    const { branches } = lineage('close');

    expect(Object.fromEntries(branches)).toEqual({
      old2: [{ direction: 'children', hidden: 1, isUnfolded: false }],
      old3: [{ direction: 'parents', hidden: 1, isUnfolded: false }],
      grandchild: [{ direction: 'children', hidden: 1, isUnfolded: false }],
    });
    expect(shown('close', [branch('old2', 'children')])).toHaveLength(shown('close').length + 1);
  });

  it('unfolds the parents, the partners and the children of a record apart', () => {
    const relatives = tree(['me', 'dad', 'brother', 'grandpa', 'other', 'nephew', 'sister-in-law'].map((id) => person(id)), [
      parentage('grandpa', 'dad'), parentage('dad', 'me'), parentage('dad', 'brother'), parentage('other', 'brother'),
      parentage('brother', 'nephew'), parentage('sister-in-law', 'nephew'),
    ]);
    const unfold = (direction: Direction) => lineageOf(relatives, kinshipOf(relatives), 'me', 'close', [branch('brother', direction)])
      .tree.people.map((someone) => someone.id).filter((id) => ['other', 'nephew', 'sister-in-law'].includes(id));

    expect(unfold('parents')).toEqual(['other']);
    expect(unfold('partners')).toEqual(['sister-in-law']);
    expect(unfold('children')).toEqual(['nephew']);
  });

  it('counts only the relatives of the lineage looked at', () => {
    expect([...lineage('ancestors').branches.keys()]).toEqual(['old3']);
    expect([...lineage('descendants').branches.keys()]).toEqual(['grandchild']);
  });

  it('unfolds branch after branch, and hides what follows a branch folded back', () => {
    expect(shown('close', [branch('uncle', 'children'), branch('old2', 'children')])).toContain('cousin');
    expect(lineage('close', [branch('old2', 'children')]).branches.get('old2')).toEqual([{ direction: 'children', hidden: 0, isUnfolded: true }]);
    expect(shown('close', [branch('uncle', 'children')])).not.toContain('cousin');
  });

  it('survives people recorded as their own ancestors', () => {
    const loop = tree([person('a'), person('b')], [parentage('a', 'b'), parentage('b', 'a')]);

    expect(lineageOf(loop, kinshipOf(loop), 'a', 'close', [branch('a', 'parents'), branch('b', 'children')]).tree.people).toHaveLength(2);
  });

  it('ignores a parentage ruled out', () => {
    const doubtful = tree([person('a'), person('b')], [{ ...parentage('a', 'b'), isRuledOut: true }]);

    expect(lineageOf(doubtful, kinshipOf(doubtful), 'b', 'close', []).tree.people).toHaveLength(1);
  });
});

it('opens a tree on the person with the most relatives', () => {
  expect(bestConnected(family, kinshipOf(family))).toBe('child');
  expect(bestConnected(tree([]), kinshipOf(tree([])))).toBe('');
});
