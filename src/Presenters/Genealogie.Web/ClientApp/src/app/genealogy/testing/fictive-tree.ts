import { HistoricalDate, LifeEvent, Location, Person, Place, Tree } from '../genealogy-api';

/** Fictional data only: builders for trees used by the tests. */
export function person(id: string, recordKind = 'person', surname = ''): Person {
  return { id, name: `Personne Fictive ${id}`, givenName: '', otherGivenNames: '', surname, recordKind, privacy: 'historical', note: '' };
}

export function lifeEvent(kind: string, personId: string, details: Partial<LifeEvent> = {}): LifeEvent {
  return {
    id: `${kind}:${personId}`, kind, personId, relatedIds: [], type: null, text: null, date: null, endDate: null, location: null,
    origin: null, unionId: null, personUsedSurname: null, partnerUsedSurname: null, certainty: 'ATTESTE', note: '', isRetained: false, isRuledOut: false, ruledOutReason: '', ...details,
  };
}

export function parentage(parent: string, child: string, certainty = 'ATTESTE', id = `${parent}>${child}`): LifeEvent {
  return lifeEvent('parentage', parent, { id, relatedIds: [child], certainty });
}

export function dated(value: string, precision = 'year'): HistoricalDate {
  return { wording: '', value, precision, certainty: null };
}

export function at(placeId: string | null, wording = ''): Location {
  return { placeId, wording, detail: '', certainty: null };
}

export function place(id: string, coordinates: [number, number] | null = [-0.5, 48.5]): Place {
  return {
    id, name: `Ville Fictive ${id}`, kind: 'commune', within: 'France',
    longitude: coordinates?.[0] ?? null, latitude: coordinates?.[1] ?? null, pointPrecision: coordinates && 'commune',
  };
}

export function tree(people: Person[], lifeEvents: LifeEvent[] = [], contradicted: string[] = [], places: Place[] = []): Tree {
  return {
    people,
    lifeEvents,
    places,
    participants: [],
    certainties: [
      { code: 'ATTESTE', label: 'Attesté', definition: 'Définition fictive.' },
      { code: 'HYPOTHESE', label: 'Hypothèse', definition: 'Définition fictive.' },
      { code: 'DIVERGENCE', label: 'Divergence', definition: 'Définition fictive.' },
    ],
    evidence: contradicted.map((factId) => ({ factId, sourceId: 's', role: 'contradicts', note: '', aspect: 'whole', citation: '' })),
    sources: [],
    documents: [],
    links: [],
    personSources: [],
    notes: [],
  };
}

/** A couple per generation with `width` children each, every child marrying in a spouse of its own. */
export function generations(count: number, width: number): Tree {
  const people: Person[] = [];
  const parentages: LifeEvent[] = [];
  let couples: [string, string][] = [['g0a', 'g0b']];
  people.push(person('g0a'), person('g0b'));
  for (let generation = 1; generation < count; generation++) {
    const next: [string, string][] = [];
    couples.forEach(([first, second], family) => {
      for (let index = 0; index < width; index++) {
        const child = `g${generation}f${family}c${index}`;
        const spouse = `${child}s`;
        people.push(person(child), person(spouse));
        parentages.push(parentage(first, child), parentage(second, child));
        next.push([child, spouse]);
      }
    });
    couples = next;
  }
  return tree(people, parentages);
}
