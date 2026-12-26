import { isNamed } from './names';
import { COLOURED_SURNAMES, surnamesOf } from './surnames';
import { person } from './testing/fictive-tree';

const bearing = (...surnames: string[]) => surnames.map((surname, index) => person(`${index}`, 'person', surname));

describe('surnamesOf', () => {
  it('groups the spellings that differ by case or accents under the most frequent one', () => {
    expect(surnamesOf(bearing('FICTIVE', 'Fictivé', 'Fictivé', 'Exemple'))).toEqual([
      { key: 'fictive', label: 'Fictivé', count: 3, colour: 0 },
      { key: 'exemple', label: 'Exemple', count: 1, colour: 1 },
    ]);
  });

  it('leaves out the people without a surname', () => {
    expect(surnamesOf(bearing('', ' '))).toEqual([]);
  });

  it('colours the most borne surnames only', () => {
    const surnames = surnamesOf(bearing('H', 'H', 'A', 'B', 'C', 'D', 'E', 'F'));

    expect(surnames[0]).toMatchObject({ label: 'H', colour: 0 });
    expect(surnames.filter((surname) => surname.colour !== undefined)).toHaveLength(COLOURED_SURNAMES);
  });
});

describe('isNamed', () => {
  it('finds someone by their other given names', () => {
    const ada = { ...person('a'), name: 'Ada Fictive', givenName: 'Ada', otherGivenNames: 'Marie Rosé', surname: 'Fictive' };

    expect(isNamed(ada, 'rose fictive')).toBe(true);
    expect(isNamed(ada, 'ada fictive')).toBe(true);
    expect(isNamed(ada, 'jean')).toBe(false);
  });
});
