import { afterNextRender, afterRenderEffect, Component, computed, DestroyRef, ElementRef, inject, input, output, signal, untracked, viewChild } from '@angular/core';
import { select } from 'd3-selection';
import { zoom, ZoomBehavior, zoomIdentity, ZoomTransform } from 'd3-zoom';
import { Expand, Maximize, Minimize, Minus, Plus } from 'lucide';
import { Icon } from '../../core/icon';
import { Ancestor, Ancestry } from '../ancestors';
import { certaintyStyles, contradicted, LineStyle, unknownLevel } from '../certainty-styles';
import { Tree } from '../genealogy-api';
import { lifeYearsByPerson } from '../life-events';
import { unusualKinds } from '../names';
import { wrap } from '../wrap';
import { beyond, casePath, CENTRE_RADIUS, depthBelow, lineLength, linkPath, middleOf, ringOf, rings, textPath, textTransform } from './fan-geometry';

const strokes: Record<LineStyle['tone'], string> = {
  ink: 'stroke-ink', accent: 'stroke-accent', watch: 'stroke-watch', muted: 'stroke-muted', danger: 'stroke-danger',
};

const fills = ['fill-generation-1', 'fill-generation-2', 'fill-generation-3', 'fill-generation-4', 'fill-generation-5', 'fill-generation-6', 'fill-generation-7'];
const generationNames = ['Parents', 'Grands-parents', 'Arrière-grands-parents', '4e génération', '5e génération', '6e génération', '7e génération'];

/** A tree just started still looks like a fan, with places to fill. */
const MIN_RINGS = 3;
const MIN_SCALE = 0.1;
const MAX_SCALE = 5;
const MARGIN = 24;
/** The room of the names of the generations, under the fan. */
const KEY_HEIGHT = 44;

interface Line {
  text: string;
  /** From the middle of the case, downwards. */
  offset: number;
  isName: boolean;
}

/**
 * The ancestors of a person as a fan, a ring for each generation. The reader zooms and moves it as the graph; with the
 * keyboard, arrows go to a parent, to the child or along the ring, Enter opens the record and C centres on it.
 */
@Component({
  selector: 'app-ancestor-fan',
  imports: [Icon],
  templateUrl: './ancestor-fan.html',
  host: { class: 'relative block' },
})
export class AncestorFan {
  readonly ancestry = input.required<Ancestry>();
  /** The whole tree, for the years of the lives and the certainty levels. */
  readonly tree = input.required<Tree>();
  readonly selectedId = input<string>();
  /** How much of the right side is hidden, in pixels, by what is laid over the fan. */
  readonly coveredRight = input(0);
  readonly isFullScreen = input(false);
  readonly chosen = output<string>();
  /** The record the reader wants the fan made around. */
  readonly rootChosen = output<string>();
  readonly fullScreenToggled = output<void>();

  protected readonly icons = { Expand, Maximize, Minimize, Minus, Plus };
  protected readonly centreRadius = CENTRE_RADIUS;
  protected readonly casePath = casePath;
  protected readonly linkPath = linkPath;
  protected readonly textPath = textPath;
  protected readonly textTransform = textTransform;
  protected readonly beyond = beyond;
  protected readonly ringOf = ringOf;

  private readonly byPosition = computed(() => new Map(this.ancestry().ancestors.map((ancestor) => [ancestor.position, ancestor])));
  private readonly ringCount = computed(() =>
    Math.max(MIN_RINGS, ...this.ancestry().ancestors.map((ancestor) => ancestor.generation)));
  private readonly radius = computed(() => rings[this.ringCount() - 1].outer);
  /** How far below its middle the fan goes: the centre goes lower than the ends of a small one. */
  private readonly depth = computed(() => Math.max(CENTRE_RADIUS, depthBelow(this.radius())));
  /** The places nobody is known for. */
  protected readonly emptyPositions = computed(() =>
    Array.from({ length: 2 ** (this.ringCount() + 1) - 2 }, (_, index) => index + 2).filter((position) => !this.byPosition().has(position)));
  /** The name of each generation, in a row under the fan. */
  protected readonly key = computed(() => {
    const width = (2 * this.radius()) / this.ringCount();
    return generationNames.slice(0, this.ringCount()).map((name, index) => ({
      name, fill: fills[index], width: width - 8, x: -this.radius() + index * width + 4, y: this.depth() + 16,
    }));
  });
  private readonly styles = computed(() => certaintyStyles(this.tree().certainties));
  private readonly yearsById = computed(() => lifeYearsByPerson(this.tree().lifeEvents));

  protected readonly transform = signal<ZoomTransform>(zoomIdentity);
  private readonly focusedPosition = signal(1);
  /** The one place the Tab key reaches; arrows move it. */
  protected readonly tabStop = computed(() => (this.byPosition().has(this.focusedPosition()) ? this.focusedPosition() : 1));

  private readonly viewport = viewChild.required<ElementRef<SVGSVGElement>>('viewport');
  private readonly destroyed = inject(DestroyRef);
  private behaviour?: ZoomBehavior<SVGSVGElement, unknown>;
  /** Whether the whole fan is shown, and stays so when the room it has changes. */
  private isFitted = true;

  constructor() {
    afterNextRender(() => {
      const svg = this.viewport().nativeElement;
      this.behaviour = zoom<SVGSVGElement, unknown>()
        .scaleExtent([MIN_SCALE, MAX_SCALE])
        .extent(() => [[0, 0], [svg.clientWidth || 1, svg.clientHeight || 1]])
        // A click on a record must stay a click, not the start of a drag.
        .clickDistance(4)
        .on('zoom', (event: { transform: ZoomTransform }) => {
          this.isFitted = false;
          this.transform.set(event.transform);
        });
      select(svg).call(this.behaviour).on('dblclick.zoom', null);
      this.fit();
      if (typeof ResizeObserver === 'undefined') return;
      const observer = new ResizeObserver(() => { if (this.isFitted) this.fit(); });
      observer.observe(svg);
      this.destroyed.onDestroy(() => observer.disconnect());
    });
    this.destroyed.onDestroy(() => {
      if (this.behaviour) select(this.viewport().nativeElement).on('.zoom', null);
    });

    // Another fan is shown whole; a record that opens over a zoomed one leaves its case in view.
    let drawn: Ancestry | undefined;
    afterRenderEffect(() => {
      const isAnother = drawn !== this.ancestry();
      drawn = this.ancestry();
      const isCovered = this.coveredRight() > 0;
      untracked(() => {
        if (isAnother || this.isFitted) this.fit();
        else if (isCovered) this.bringIntoView(this.positionOf(this.selectedId() ?? ''));
      });
    });
  }

  zoomBy(factor: number): void {
    if (this.behaviour) select(this.viewport().nativeElement).call(this.behaviour.scaleBy, factor);
  }

  /** Shows the whole fan. */
  fit(): void {
    if (!this.behaviour) return;
    const { clientHeight } = this.viewport().nativeElement;
    const radius = this.radius();
    const height = radius + this.depth() + KEY_HEIGHT;
    const scale = Math.min(MAX_SCALE, Math.max(MIN_SCALE,
      Math.min((this.uncoveredWidth() - 2 * MARGIN) / (2 * radius), (clientHeight - 2 * MARGIN) / height)));
    this.moveTo(this.uncoveredWidth() / 2, (clientHeight - height * scale) / 2 + radius * scale, scale);
    this.isFitted = true;
  }

  /** Gives the keyboard back to a record, such as when what covered the fan is closed. */
  focusOn(id: string): void {
    this.focusOnPosition(this.positionOf(id));
  }

  protected open(ancestor: Ancestor): void {
    this.focusedPosition.set(ancestor.position);
    this.chosen.emit(ancestor.person.id);
  }

  protected onFocus(position: number): void {
    this.focusedPosition.set(position);
  }

  protected onKey(event: KeyboardEvent, ancestor: Ancestor): void {
    const { position, generation, person } = ancestor;
    const known = this.byPosition();
    const ring = this.ancestry().ancestors.filter((other) => other.generation === generation).map((other) => other.position).sort((a, b) => a - b);
    const targets: Record<string, number | undefined> = {
      ArrowUp: [position * 2, position * 2 + 1].find((parent) => known.has(parent)),
      ArrowDown: position > 1 ? Math.floor(position / 2) : undefined,
      ArrowLeft: ring[ring.indexOf(position) - 1],
      ArrowRight: ring[ring.indexOf(position) + 1],
    };
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      this.open(ancestor);
    } else if (event.key === 'c' && !event.ctrlKey && !event.metaKey) {
      event.preventDefault();
      if (position > 1) this.rootChosen.emit(person.id);
    } else if (event.key in targets) {
      event.preventDefault();
      const target = targets[event.key];
      if (target === undefined) return;
      if (!this.isFitted) this.bringIntoView(target);
      this.focusOnPosition(target);
    }
  }

  protected fill(ancestor: Ancestor): string {
    if (ancestor.person.id === this.selectedId()) return 'fill-accent';
    return ancestor.generation === 0 ? 'fill-surface' : fills[ancestor.generation - 1];
  }

  /** How the link to the child is drawn when it is in doubt; nothing when it is plain. */
  protected doubt(ancestor: Ancestor): { stroke: string; dash: string } | undefined {
    const style = this.linkStyle(ancestor);
    return style?.dash ? { stroke: strokes[style.tone], dash: style.dash } : undefined;
  }

  protected linesOf(ancestor: Ancestor): Line[] {
    const { position, person } = ancestor;
    const years = this.yearsById().get(person.id) ?? '';
    const isCentre = position === 1;
    const { fontSize, nameLines, hasYears } = isCentre ? { fontSize: 13, nameLines: 3, hasYears: true } : ringOf(position);
    const width = isCentre ? 14 : lineLength(position);
    // On a single line, cutting between words would often leave the given names only.
    const names = nameLines === 1 ? [shorten(person.name, width)] : wrap(person.name, width, nameLines);
    const texts = [...names, ...(hasYears && years ? [years] : [])];
    const height = fontSize * 1.25;
    // The baseline of a line is under its middle by about a third of the size of the font.
    return texts.map((text, index) => ({
      text, isName: index < names.length, offset: (index - (texts.length - 1) / 2) * height + fontSize * 0.35,
    }));
  }

  protected describe(ancestor: Ancestor): string {
    const { position, generation, person } = ancestor;
    const style = this.linkStyle(ancestor);
    return [
      person.name, this.yearsById().get(person.id), unusualKinds[person.recordKind],
      generation > 0 && generationNames[generation - 1].toLowerCase(),
      style?.dash && `filiation : ${style.label.toLowerCase()}`,
      ancestor.hasMore && 'a des ancêtres plus lointains',
      position > 1 && 'touche C : centrer ici',
    ].filter(Boolean).join(', ');
  }

  protected scalePercent(): number {
    return Math.round(this.transform().k * 100);
  }

  private linkStyle({ parentage, isContradicted }: Ancestor): LineStyle | undefined {
    if (!parentage) return undefined;
    return isContradicted ? contradicted : (this.styles().get(parentage.certainty) ?? unknownLevel);
  }

  /** The place of a record: the one last used when it has several. */
  private positionOf(id: string): number {
    if (this.byPosition().get(this.focusedPosition())?.person.id === id) return this.focusedPosition();
    return this.ancestry().ancestors.find((ancestor) => ancestor.person.id === id)?.position ?? 1;
  }

  private focusOnPosition(position: number): void {
    this.focusedPosition.set(position);
    // The tab stop moves with the focus once the view has rendered it.
    queueMicrotask(() =>
      this.viewport().nativeElement.querySelector<SVGGElement>(`[data-position="${position}"]`)?.focus({ preventScroll: true }));
  }

  private bringIntoView(position: number): void {
    const { x, y } = middleOf(position);
    const scale = this.transform().k;
    this.moveTo(this.uncoveredWidth() / 2 - x * scale, this.viewport().nativeElement.clientHeight / 2 - y * scale, scale);
  }

  private moveTo(x: number, y: number, scale: number): void {
    if (this.behaviour) select(this.viewport().nativeElement).call(this.behaviour.transform, zoomIdentity.translate(x, y).scale(scale));
  }

  private uncoveredWidth(): number {
    return this.viewport().nativeElement.clientWidth - this.coveredRight();
  }
}

function shorten(text: string, width: number): string {
  return text.length > width ? text.slice(0, width - 1).trimEnd() + '…' : text;
}
