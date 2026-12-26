import { LifeEvent } from './genealogy-api';
import { chronology, formatDate, formatLocation, isOpenCandidate, lifeYears, mapFacts, title } from './life-events';
import { at, dated, lifeEvent, person, place, tree } from './testing/fictive-tree';

describe('life events', () => {
  it.each([
    ['1842-03-12', 'day', '12 mars 1842'],
    ['1842-08-01', 'day', '1er août 1842'],
    ['1842-03', 'month', 'mars 1842'],
    ['1842', 'approx_year', 'vers 1842'],
    ['1842-03-12', 'before_day', 'avant le 12 mars 1842'],
    ['1842', 'after_year', 'après 1842'],
  ])('writes %s known as %s in French', (value, precision, written) => {
    expect(formatDate(dated(value, precision))).toBe(written);
  });

  it('falls back on the wording of a date that is not normalized', () => {
    expect(formatDate({ wording: 'le jour de Pâques', value: null, precision: null, certainty: null })).toBe('le jour de Pâques');
  });

  it('names a union by its nature', () => {
    expect(title(lifeEvent('union', 'a', { type: 'affair' }))).toBe('Liaison');
    expect(title(lifeEvent('birth', 'a'))).toBe('Naissance');
    expect(title(lifeEvent('burial', 'a', { type: 'scattering' }))).toBe('Dispersion des cendres');
  });

  it('names the recorded place, or else what the source says', () => {
    const places = new Map([['v', place('v')]]);

    expect(formatLocation({ ...at('v', 'la ville'), detail: 'rue Fictive' }, places)).toBe('rue Fictive, Ville Fictive v (France)');
    expect(formatLocation(at(null, 'la ville'), places)).toBe('la ville');
  });

  describe('the years of a life', () => {
    const birth = (value: string, details: Partial<LifeEvent> = {}, precision = 'year') =>
      lifeEvent('birth', 'a', { date: dated(value, precision), ...details });
    const death = lifeEvent('death', 'a', { date: dated('1901-02-03', 'day') });

    const died = (value: string, precision = 'day') => lifeEvent('death', 'a', { date: dated(value, precision) });
    const today = new Date(2026, 11, 21);

    it.each([
      ['a birth and a death known by the year', [birth('1842'), died('1901', 'year')], '1842 – 1901 (~59)'],
      ['a death before the birthday', [birth('1842-03-12', {}, 'day'), death], '1842 – 1901 (58)'],
      ['a death on the birthday', [birth('1842-02-03', {}, 'day'), death], '1842 – 1901 (59)'],
      ['months that settle the age', [birth('1842-01', {}, 'month'), death], '1842 – 1901 (59)'],
      ['months that do not settle the age', [birth('1842-02', {}, 'month'), death], '1842 – 1901 (~59)'],
      ['a death in the year of the birth', [birth('1842'), died('1842', 'year')], '1842 – 1842 (0)'],
      ['a death before the birth', [birth('1902'), death], '1902 – 1901'],
      ['someone without a recorded death', [birth('1960-12-22', {}, 'day')], '1960 (65)'],
      ['someone born too long ago to be alive', [birth('1842')], '1842'],
      ['a death without a birth', [death], '? – 1901'],
      ['a burial without a dated death', [birth('1960'), lifeEvent('burial', 'a')], '1960 – ?'],
      ['a death ruled out', [birth('1960-12-21', {}, 'day'), { ...death, isRuledOut: true }], '1960 (66)'],
      ['an approximate birth', [birth('1842', {}, 'approx_year'), death], 'v. 1842 – 1901 (~59)'],
      ['a birth before a day of the year', [birth('1842-03-12', {}, 'before_day'), death], '≤ 1842 – 1901'],
      ['a retained birth among candidates', [birth('1840'), birth('1842', { isRetained: true })], '1842'],
      ['candidates that agree on the year', [birth('1842'), birth('1842-03', {}, 'month')], '1842'],
      ['candidates that disagree', [birth('1843'), birth('1842'), death], '1842 ? – 1901'],
      ['no known year', [lifeEvent('birth', 'a'), lifeEvent('death', 'a')], ''],
    ])('writes %s', (_, facts, written) => {
      expect(lifeYears('a', facts, today)).toBe(written);
    });
  });

  it('puts the facts of a life in order, undated ones where they must fall', () => {
    const facts = [lifeEvent('burial_transfer', 'a'), lifeEvent('burial', 'a'), lifeEvent('cremation', 'a'), lifeEvent('death', 'a', { date: dated('1900') }), lifeEvent('move', 'a', { date: dated('1870') }), lifeEvent('birth', 'a')];

    expect(chronology(facts).map((fact) => fact.kind)).toEqual(['birth', 'move', 'death', 'cremation', 'burial', 'burial_transfer']);
  });

  it('keeps a doubt open only while no candidate is retained', () => {
    const first = lifeEvent('birth', 'a', { id: '1' });
    const second = lifeEvent('birth', 'a', { id: '2' });

    expect(isOpenCandidate(first, [first, second])).toBe(true);
    expect(isOpenCandidate(first, [first, { ...second, isRetained: true }])).toBe(false);
  });

  describe('on the map', () => {
    const map = (facts: LifeEvent[], personId?: string) =>
      mapFacts(tree([person('a'), person('b')], facts, [], [place('v'), place('w', [2, 47]), place('x', null)]), personId);

    it('gathers the facts of a place and counts those without a position', () => {
      const facts = map([
        lifeEvent('birth', 'a', { isRetained: true, location: at('v') }),
        lifeEvent('residence', 'b', { location: at('v') }),
        lifeEvent('death', 'a', { isRetained: true, location: at('x') }),
        lifeEvent('death', 'b', { isRetained: true, location: at(null, 'ailleurs') }),
      ]);

      expect(facts.places).toHaveLength(1);
      expect(facts.places[0].lifeEvents).toHaveLength(2);
      expect(facts.unplaced).toBe(2);
    });

    it('shows the retained candidate alone, or all of them while the doubt is open', () => {
      const first = lifeEvent('birth', 'a', { id: '1', location: at('v') });
      const second = lifeEvent('birth', 'a', { id: '2', location: at('w') });

      expect(map([{ ...first, isRetained: true }, second]).places.map((shown) => shown.place.id)).toEqual(['v']);
      expect(map([first, second]).places.map((shown) => shown.isOpen)).toEqual([true, true]);
      expect(map([first, { ...second, isRuledOut: true }]).places).toHaveLength(1);
    });

    it('draws a move between its two places', () => {
      const facts = map([lifeEvent('move', 'a', { origin: at('v'), location: at('w') })]);

      expect(facts.moves).toMatchObject([{ from: [-0.5, 48.5], to: [2, 47] }]);
      expect(facts.places).toHaveLength(2);
    });

    it('can be limited to the facts of one person, alone or with others', () => {
      const facts = [lifeEvent('union', 'b', { relatedIds: ['a'], location: at('v') }), lifeEvent('residence', 'b', { location: at('w') })];

      expect(map(facts, 'a').places.map((shown) => shown.place.id)).toEqual(['v']);
    });
  });
});
