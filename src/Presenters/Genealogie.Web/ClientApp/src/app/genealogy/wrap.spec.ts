import { wrap } from './wrap';

describe('wrap', () => {
  it('keeps a short name on one line', () => {
    expect(wrap('Personne Fictive A', 23)).toEqual(['Personne Fictive A']);
  });

  it('splits a long name on two lines and shortens the rest', () => {
    const lines = wrap('Personne Fictive Avec Un Nom Vraiment Très Long Pour La Carte', 23);

    expect(lines).toHaveLength(2);
    expect(lines.every((line) => line.length <= 23)).toBe(true);
    expect(lines[1].endsWith('…')).toBe(true);
  });

  it('takes as many lines as asked', () => {
    expect(wrap('Personne Fictive Avec Un Nom', 10, 3)).toEqual(['Personne', 'Fictive', 'Avec Un…']);
  });
});
