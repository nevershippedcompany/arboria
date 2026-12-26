import { HistoricalDate, LifeEvent, Location, Place, Tree } from './genealogy-api';

const months = ['janvier', 'février', 'mars', 'avril', 'mai', 'juin', 'juillet', 'août', 'septembre', 'octobre', 'novembre', 'décembre'];

const kinds: Record<string, string> = {
  birth: 'Naissance', baptism: 'Baptême', death: 'Décès', cremation: 'Crémation', burial: 'Lieu de repos', burial_transfer: 'Transfert de sépulture', parentage: 'Filiation', adoption: 'Adoption',
  sibling: 'Fratrie', union: 'Union', union_end: 'Fin d’union', move: 'Déménagement', residence: 'Résidence',
  occupation: 'Profession', name_variant: 'Variante du nom', other: 'Autre fait',
};

const types: Record<string, Record<string, string>> = {
  union: {
    marriage: 'Mariage', civil_partnership: 'PACS', cohabitation: 'Concubinage', affair: 'Liaison', unknown: 'Union de nature inconnue',
  },
  union_end: { divorce: 'Divorce', separation: 'Séparation', dissolution: 'Dissolution du PACS', annulment: 'Annulation', unknown: 'Fin d’union' },
  burial: {
    grave: 'Inhumation', columbarium: 'Dépôt au columbarium', scattering: 'Dispersion des cendres',
    kept_by_family: 'Cendres conservées par la famille', lost: 'Corps perdu ou jamais retrouvé', unknown: 'Lieu de repos',
  },
  adoption: { simple: 'Adoption simple', full: 'Adoption plénière', unknown: 'Adoption' },
};

/** The facts that happen once in a life: several records of one are candidates for the same fact. */
const unique = new Set(['birth', 'baptism', 'death', 'cremation', 'burial']);
/** The facts that link or name people rather than happen at some moment. */
const timeless = new Set(['parentage', 'sibling', 'name_variant']);

export function isParentage(lifeEvent: LifeEvent): boolean {
  return lifeEvent.kind === 'parentage' && !lifeEvent.isRuledOut;
}

export function isUnion(lifeEvent: LifeEvent): boolean {
  return lifeEvent.kind === 'union' && !lifeEvent.isRuledOut;
}

export function isTimeless(lifeEvent: LifeEvent): boolean {
  return timeless.has(lifeEvent.kind);
}

export function concerns(lifeEvent: LifeEvent, personId: string): boolean {
  return lifeEvent.personId === personId || lifeEvent.relatedIds.includes(personId);
}

/** What happened, such as « Mariage »: the nature of a union rather than the word union. */
export function title(lifeEvent: LifeEvent): string {
  return types[lifeEvent.kind]?.[lifeEvent.type ?? ''] ?? kinds[lifeEvent.kind] ?? lifeEvent.kind;
}

export function formatDate(date: HistoricalDate | null): string {
  if (!date) return '';
  if (!date.value) return date.wording;
  const [year, month, day] = date.value.split('-');
  const written = [day && (day === '01' ? '1er' : String(Number(day))), month && months[Number(month) - 1], year].filter(Boolean).join(' ');
  const precision = date.precision ?? '';
  if (precision.startsWith('before')) return `avant ${day ? 'le ' : ''}${written}`;
  if (precision.startsWith('after')) return `après ${day ? 'le ' : ''}${written}`;
  return precision === 'approx_year' ? `vers ${written}` : written;
}

export function formatLocation(location: Location | null, places: ReadonlyMap<string, Place>): string {
  if (!location) return '';
  const place = places.get(location.placeId ?? '');
  const name = place ? [place.name, place.within && `(${place.within})`].filter(Boolean).join(' ') : location.wording;
  return [location.detail, name].filter(Boolean).join(', ');
}

/** Whether a death, or what follows one, is recorded for someone and was not ruled out. */
export function isRecordedAsDead(personId: string, lifeEvents: LifeEvent[]): boolean {
  return lifeEvents.some((lifeEvent) => lifeEvent.personId === personId && !lifeEvent.isRuledOut
    && ['death', 'cremation', 'burial', 'burial_transfer'].includes(lifeEvent.kind));
}

/** Beyond this age, someone without a recorded death is more likely dead than alive: no age is given. */
const OLDEST_PLAUSIBLE_AGE = 110;

/**
 * The years of someone's life and their age, such as « 1842 – 1901 (59) »: the birth and the age of today while no death
 * is recorded, and nothing when neither year is known. Expects the facts of that person only.
 */
export function lifeYears(personId: string, lifeEvents: LifeEvent[], today = new Date()): string {
  const birth = dateOf('birth', lifeEvents);
  const death = dateOf('death', lifeEvents);
  if (!birth && !death) return '';
  const isDead = isRecordedAsDead(personId, lifeEvents);
  const age = birth && (isDead ? death && ageAt(birth, death) : ageOf(birth, today));
  const years = isDead ? `${formatYear(birth) || '?'} – ${formatYear(death) || '?'}` : formatYear(birth);
  return [years, age && `(${age})`].filter(Boolean).join(' ');
}

/** The years of the life of each person, as `lifeYears` writes them. */
export function lifeYearsByPerson(lifeEvents: readonly LifeEvent[]): Map<string, string> {
  const factsById = new Map<string, LifeEvent[]>();
  for (const fact of lifeEvents) {
    const facts = factsById.get(fact.personId);
    if (facts) facts.push(fact);
    else factsById.set(fact.personId, [fact]);
  }
  return new Map([...factsById].map(([id, facts]) => [id, lifeYears(id, facts)]));
}

interface KnownDate {
  value: string;
  precision: string;
  /** Whether other candidates, none of which is retained, give another year. */
  isDoubtful: boolean;
}

/** The date of a fact that happens once in a life: the earliest one of the candidates while none is retained. */
function dateOf(kind: string, lifeEvents: LifeEvent[]): KnownDate | undefined {
  const candidates = lifeEvents.filter((lifeEvent) => lifeEvent.kind === kind && !lifeEvent.isRuledOut);
  const retained = candidates.find((candidate) => candidate.isRetained);
  const dates = chronology(retained ? [retained] : candidates).flatMap(({ date }) =>
    date?.value ? [{ value: date.value, precision: date.precision ?? '', isDoubtful: false }] : []);
  return dates.length ? { ...dates[0], isDoubtful: new Set(dates.map(formatYear)).size > 1 } : undefined;
}

function formatYear(date: KnownDate | undefined): string {
  if (!date) return '';
  // Before or after a day still allows the year of that day.
  const prefix = { approx_year: 'v. ', before_year: 'av. ', after_year: 'ap. ', before_day: '≤ ', after_day: '≥ ' }[date.precision] ?? '';
  return prefix + date.value.split('-')[0] + (date.isDoubtful ? ' ?' : '');
}

function ageOf(birth: KnownDate, today: Date): string {
  const [month, day] = [today.getMonth() + 1, today.getDate()].map((part) => String(part).padStart(2, '0'));
  const isPlausible = today.getFullYear() - Number(birth.value.split('-')[0]) <= OLDEST_PLAUSIBLE_AGE;
  return isPlausible ? ageAt(birth, { value: `${today.getFullYear()}-${month}-${day}`, precision: 'day', isDoubtful: false }) : '';
}

/** The age reached, marked « ~ » when the dates leave more than one possible, and empty when they tell too little. */
function ageAt(birth: KnownDate, end: KnownDate): string {
  if ([birth, end].some((date) => date.isDoubtful || /^(before|after)/.test(date.precision))) return '';
  const oldest = completedYears(earliestDay(birth.value), latestDay(end.value));
  if (oldest < 0) return '';
  const youngest = Math.max(0, completedYears(latestDay(birth.value), earliestDay(end.value)));
  const isExact = oldest === youngest && ![birth, end].some((date) => date.precision === 'approx_year');
  return isExact ? `${oldest}` : `~${oldest}`;
}

function completedYears(from: string, to: string): number {
  const hadBirthday = to.slice(5) >= from.slice(5);
  return Number(to.slice(0, 4)) - Number(from.slice(0, 4)) - (hadBirthday ? 0 : 1);
}

function earliestDay(value: string): string {
  return value + '-01-01'.slice(value.length - 4);
}

function latestDay(value: string): string {
  return value + '-12-31'.slice(value.length - 4);
}

/** The facts of a life in order. Undated ones sit where they must fall: a birth first, a death last. */
export function chronology(lifeEvents: readonly LifeEvent[]): LifeEvent[] {
  return [...lifeEvents].sort((a, b) => moment(a).localeCompare(moment(b)) || stage(a) - stage(b));
}

function moment(lifeEvent: LifeEvent): string {
  return lifeEvent.date?.value ?? ['0000', '0001', '9995', '9996', '9997', '9998', '9999'][stage(lifeEvent)];
}

function stage(lifeEvent: LifeEvent): number {
  return { birth: 0, baptism: 1, death: 3, cremation: 4, burial: 5, burial_transfer: 6 }[lifeEvent.kind] ?? 2;
}

/** Whether a fact is one of several candidates none of which is retained: the doubt is still open. */
export function isOpenCandidate(lifeEvent: LifeEvent, all: readonly LifeEvent[]): boolean {
  return unique.has(lifeEvent.kind) && !lifeEvent.isRuledOut && !lifeEvent.isRetained && !hasRetained(lifeEvent, all);
}

function hasRetained(lifeEvent: LifeEvent, all: readonly LifeEvent[]): boolean {
  return all.some((other) => other.isRetained && other.kind === lifeEvent.kind && other.personId === lifeEvent.personId);
}

export interface MappedPlace {
  place: Place;
  coordinates: [number, number];
  /** The facts that happened there, in order. */
  lifeEvents: LifeEvent[];
  /** Whether only open candidates put this place on the map. */
  isOpen: boolean;
}

export interface MappedMove {
  lifeEvent: LifeEvent;
  from: [number, number];
  to: [number, number];
}

export interface MappedFacts {
  places: MappedPlace[];
  moves: MappedMove[];
  /** How many facts have a place that cannot be put on the map. */
  unplaced: number;
}

/** What the map shows of some facts: neither the candidates ruled out nor those another one was preferred to. */
export function mapFacts(tree: Tree, personId?: string): MappedFacts {
  const coordinates = new Map(tree.places.flatMap((place) =>
    place.latitude === null || place.longitude === null ? [] : [[place.id, [place.longitude, place.latitude] as [number, number]] as const]));
  const shown = tree.lifeEvents.filter((lifeEvent) =>
    (lifeEvent.location || lifeEvent.origin) && !lifeEvent.isRuledOut
    && (!personId || concerns(lifeEvent, personId))
    && (!unique.has(lifeEvent.kind) || lifeEvent.isRetained || !hasRetained(lifeEvent, tree.lifeEvents)));

  const at = new Map<string, LifeEvent[]>();
  const moves: MappedMove[] = [];
  let unplaced = 0;
  for (const lifeEvent of chronology(shown)) {
    const ends = [lifeEvent.origin, lifeEvent.location].filter((location) => location !== null);
    const known = [...new Set(ends.map((location) => location.placeId ?? '').filter((id) => coordinates.has(id)))];
    for (const id of known) at.set(id, [...(at.get(id) ?? []), lifeEvent]);
    if (known.length === 0) unplaced++;
    const from = coordinates.get(lifeEvent.origin?.placeId ?? '');
    const to = coordinates.get(lifeEvent.location?.placeId ?? '');
    if (from && to && known.length === 2) moves.push({ lifeEvent, from, to });
  }

  const places = tree.places.filter((place) => at.has(place.id)).map((place) => {
    const lifeEvents = at.get(place.id)!;
    return {
      place, lifeEvents, coordinates: coordinates.get(place.id)!,
      isOpen: lifeEvents.every((lifeEvent) => isOpenCandidate(lifeEvent, tree.lifeEvents)),
    };
  });
  return { places, moves, unplaced };
}
