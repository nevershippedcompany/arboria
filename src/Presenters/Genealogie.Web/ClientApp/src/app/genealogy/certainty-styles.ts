import { Certainty } from './genealogy-api';

/** How a parentage line is drawn: its dash pattern and its colour token. */
export interface LineStyle {
  dash: string;
  tone: 'ink' | 'accent' | 'watch' | 'muted' | 'danger';
  label: string;
  definition: string;
}

// The owner of the tree defines the certainty levels: the first in their order is drawn plain, the next ones with
// patterns that grow lighter, so the drawing follows the scale whatever its codes are.
const patterns: Pick<LineStyle, 'dash' | 'tone'>[] = [
  { dash: '', tone: 'ink' },
  { dash: '10 5', tone: 'accent' },
  { dash: '6 5', tone: 'watch' },
  { dash: '2 5', tone: 'watch' },
  { dash: '12 4 2 4', tone: 'muted' },
  { dash: '1 7', tone: 'muted' },
];

export const unknownLevel: LineStyle = {
  dash: '1 4',
  tone: 'muted',
  label: 'Niveau non défini',
  definition: 'Code de certitude absent du vocabulaire : à définir avec votre assistant.',
};

export const contradicted: LineStyle = {
  dash: '6 4',
  tone: 'danger',
  label: 'Contredite',
  definition: 'Une source enregistrée contredit cette filiation.',
};

/** The style of each recorded level, keyed by its code, in the order of the scale. */
export function certaintyStyles(certainties: readonly Certainty[]): Map<string, LineStyle> {
  return new Map(
    certainties.map((certainty, index) => [
      certainty.code,
      { ...patterns[Math.min(index, patterns.length - 1)], label: certainty.label, definition: certainty.definition },
    ]),
  );
}

/** Whether a level is below the top of the scale, or unknown: such a parentage is drawn as uncertain. */
export function isTentative(code: string, certainties: readonly Certainty[]): boolean {
  return certainties[0]?.code !== code;
}
