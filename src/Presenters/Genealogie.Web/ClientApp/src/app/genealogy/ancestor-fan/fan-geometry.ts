/** The fan goes a little below the horizontal on each side, in radians. */
const SPAN = (190 * Math.PI) / 180;
export const CENTRE_RADIUS = 70;

export interface Ring {
  inner: number;
  outer: number;
  fontSize: number;
  /** Near the centre the names follow the ring; further out its cases are too narrow, and names point to the centre. */
  isCurved: boolean;
  nameLines: number;
  /** Whether the years have a line of their own under the name. */
  hasYears: boolean;
}

/** From the parents outwards. */
export const rings: readonly Ring[] = [
  { inner: 70, outer: 150, fontSize: 13, isCurved: true, nameLines: 2, hasYears: true },
  { inner: 150, outer: 230, fontSize: 12, isCurved: true, nameLines: 2, hasYears: true },
  { inner: 230, outer: 345, fontSize: 11, isCurved: false, nameLines: 2, hasYears: true },
  { inner: 345, outer: 465, fontSize: 10.5, isCurved: false, nameLines: 2, hasYears: true },
  { inner: 465, outer: 585, fontSize: 10, isCurved: false, nameLines: 2, hasYears: true },
  { inner: 585, outer: 710, fontSize: 9, isCurved: false, nameLines: 1, hasYears: true },
  { inner: 710, outer: 860, fontSize: 9, isCurved: false, nameLines: 1, hasYears: false },
];

/** How wide a letter is, on average, for a font of size 1. */
const LETTER_WIDTH = 0.57;
const PADDING = 8;

/** The angles of a place, clockwise from the top. */
function anglesOf(position: number): { from: number; to: number; middle: number } {
  const generation = Math.floor(Math.log2(position));
  const width = SPAN / 2 ** generation;
  const from = -SPAN / 2 + (position - 2 ** generation) * width;
  return { from, to: from + width, middle: from + width / 2 };
}

export function ringOf(position: number): Ring {
  return rings[Math.floor(Math.log2(position)) - 1];
}

/** The outline of the case of a place. */
export function casePath(position: number): string {
  const { inner, outer } = ringOf(position);
  const { from, to } = anglesOf(position);
  return `${arc(outer, from, to)} L${point(inner, to)} A${inner},${inner} 0 0 0 ${point(inner, from)} Z`;
}

/** The inner edge of a case, which is its link to the child. */
export function linkPath(position: number): string {
  const { from, to } = anglesOf(position);
  const { inner } = ringOf(position);
  const inset = 4 / inner;
  return arc(inner + 3, from + inset, to - inset);
}

/** The curve a line of text follows, at some distance from the middle of the ring, downwards. */
export function textPath(position: number, below: number): string {
  const { inner, outer } = ringOf(position);
  const { from, to } = anglesOf(position);
  return arc((inner + outer) / 2 - below, from, to);
}

/** Moves to the middle of a case and turns the text towards the centre, never upside down. */
export function textTransform(position: number): string {
  const { inner, outer } = ringOf(position);
  const { middle } = anglesOf(position);
  const turn = (middle * 180) / Math.PI + (middle < 0 ? 90 : -90);
  return `translate(${point((inner + outer) / 2, middle)}) rotate(${round(turn)})`;
}

/** Where to tell that there are more ancestors, outside the case. */
export function beyond(position: number): { x: number; y: number } {
  const [x, y] = coordinates(ringOf(position).outer + 12, anglesOf(position).middle);
  return { x, y };
}

/** The middle of a place, the centre included. */
export function middleOf(position: number): { x: number; y: number } {
  if (position === 1) return { x: 0, y: 0 };
  const { inner, outer } = ringOf(position);
  const [x, y] = coordinates((inner + outer) / 2, anglesOf(position).middle);
  return { x, y };
}

/** How many letters a line of a case can hold. */
export function lineLength(position: number): number {
  const { inner, outer, fontSize, isCurved } = ringOf(position);
  const { from, to } = anglesOf(position);
  // The lowest of the curved lines is the shortest.
  const length = isCurved ? ((inner + outer) / 2 - fontSize * 1.3) * (to - from) : outer - inner;
  return Math.floor((length - 2 * PADDING) / (fontSize * LETTER_WIDTH));
}

/** How far below the centre the ends of a fan go. */
export function depthBelow(radius: number): number {
  return -radius * Math.cos(SPAN / 2);
}

function arc(radius: number, from: number, to: number): string {
  return `M${point(radius, from)} A${radius},${radius} 0 0 1 ${point(radius, to)}`;
}

function point(radius: number, angle: number): string {
  return coordinates(radius, angle).join(',');
}

function coordinates(radius: number, angle: number): [number, number] {
  return [round(radius * Math.sin(angle)), round(-radius * Math.cos(angle))];
}

function round(value: number): number {
  return Math.round(value * 100) / 100;
}
