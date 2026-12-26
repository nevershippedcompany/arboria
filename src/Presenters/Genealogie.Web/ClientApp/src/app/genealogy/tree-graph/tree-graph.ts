import { afterNextRender, afterRenderEffect, Component, computed, DestroyRef, ElementRef, inject, input, output, signal, untracked, viewChild } from '@angular/core';
import { select } from 'd3-selection';
import { zoom, ZoomBehavior, zoomIdentity, ZoomTransform } from 'd3-zoom';
import { Expand, LocateFixed, Maximize, Minimize, Minus, Plus } from 'lucide';
import { Icon } from '../../core/icon';
import { certaintyStyles, contradicted, LineStyle, unknownLevel } from '../certainty-styles';
import { Tree } from '../genealogy-api';
import { lifeYearsByPerson } from '../life-events';
import { Branch, BranchKey, Direction } from '../lineage';
import { unusualKinds } from '../names';
import { Surname, surnameKey } from '../surnames';
import { LaidOutParentage, LaidOutPerson, layoutTree, NODE_HEIGHT, NODE_WIDTH, TreeLayout } from '../tree-layout';
import { wrap } from '../wrap';

const strokes: Record<LineStyle['tone'], string> = {
  ink: 'stroke-ink', accent: 'stroke-accent', watch: 'stroke-watch', muted: 'stroke-muted', danger: 'stroke-danger',
};

/** In the order of the colours of the surnames. */
const surnameFills = ['fill-surname-1', 'fill-surname-2', 'fill-surname-3', 'fill-surname-4', 'fill-surname-5', 'fill-surname-6'];
const OTHER_SURNAME_FILL = 'fill-muted';

/** The buttons of the branches are stacked astride the right edge of the card, clear of the name and of the next card. */
const BRANCH_WIDTH = 30;
const BRANCH_LEFT = NODE_WIDTH / 2 - 10;
/** The top of each button, from the middle of the card. */
const branchTops: Record<Direction, number> = { parents: -42, partners: -12, children: 18 };

const branchNames: Record<Direction, { one: string; all: string; key: string }> = {
  parents: { one: 'parent', all: 'les parents', key: 'Maj + flèche haut' },
  partners: { one: 'conjoint', all: 'les conjoints', key: 'Maj + flèche droite' },
  children: { one: 'enfant', all: 'les enfants', key: 'Maj + flèche bas' },
};

const branchKeys: Record<string, Direction | undefined> = { ArrowUp: 'parents', ArrowRight: 'partners', ArrowDown: 'children' };

export const MIN_SCALE = 0.08;
export const MAX_SCALE = 2.5;
/** Below this scale names cannot be read: the graph then opens on one record instead of all of them. */
export const READABLE_SCALE = 0.45;
const STARTING_SCALE = 0.7;
/** The room kept free above and below when everything is shown: the search and the filters are laid there. */
const OVERLAY_HEIGHT = 60;

/**
 * The family tree as a graph the reader can zoom and move: wheel, trackpad or pinch, drag, buttons, and the keyboard
 * (arrows go to a parent, a child or the neighbour in the generation; Enter opens the record; Shift and
 * an arrow unfold or fold its parents, partners or children; C centres the drawing on it). Read-only.
 */
@Component({
  selector: 'app-tree-graph',
  imports: [Icon],
  templateUrl: './tree-graph.html',
  host: { class: 'relative block' },
})
export class TreeGraph {
  readonly tree = input.required<Tree>();
  /** The record the drawing is made around. */
  readonly rootId = input.required<string>();
  /** Whether only the relatives of the central record are drawn, rather than everyone. */
  readonly isCentered = input(true);
  /** By record, its relatives left out of the drawing, or brought into it. */
  readonly branches = input<ReadonlyMap<string, readonly Branch[]>>(new Map());
  /** The surnames of the whole tree, whose colours mark the cards. */
  readonly surnames = input<readonly Surname[]>([]);
  /** The key of the surname to bring out, the other cards fading. */
  readonly highlightedSurname = input('');
  /** The record whose card is highlighted: the one whose record is open. */
  readonly selectedId = input<string>();
  /** A record the reader asked to see, brought to the middle. */
  readonly focusId = input<string>();
  /** How much of the right side is hidden, in pixels, by what is laid over the graph: records are centred beside it. */
  readonly coveredRight = input(0);
  readonly isFullScreen = input(false);
  readonly chosen = output<string>();
  /** The record the reader wants the drawing made around. */
  readonly rootChosen = output<string>();
  readonly branchToggled = output<BranchKey>();
  readonly fullScreenToggled = output<void>();

  protected readonly icons = { Expand, LocateFixed, Maximize, Minimize, Minus, Plus };
  protected readonly nodeWidth = NODE_WIDTH;
  protected readonly nodeHeight = NODE_HEIGHT;
  protected readonly branchWidth = BRANCH_WIDTH;
  protected readonly branchLeft = BRANCH_LEFT;
  protected readonly branchTops = branchTops;
  protected readonly layout = computed(() => layoutTree(this.tree()));
  protected readonly styles = computed(() => certaintyStyles(this.tree().certainties));
  private readonly surnamesByKey = computed(() => new Map(this.surnames().map((surname) => [surname.key, surname])));
  private readonly yearsById = computed(() => lifeYearsByPerson(this.tree().lifeEvents));
  protected readonly transform = signal<ZoomTransform>(zoomIdentity);
  protected readonly focusedId = signal('');
  protected readonly isolatedLabel = 'Sans filiation enregistrée';
  /** The one record the Tab key reaches; arrows move it. */
  protected readonly tabStop = computed(() =>
    [this.focusedId(), this.selectedId(), this.rootId()].find((id) => id && this.layout().byId.has(id)) ?? this.layout().people[0]?.person.id ?? '');

  private readonly viewport = viewChild.required<ElementRef<SVGSVGElement>>('viewport');
  private readonly destroyed = inject(DestroyRef);
  /** The record whose branch was just unfolded or folded back. */
  private toggledId = '';
  private behaviour?: ZoomBehavior<SVGSVGElement, unknown>;

  constructor() {
    afterNextRender(() => {
      const svg = this.viewport().nativeElement;
      this.behaviour = zoom<SVGSVGElement, unknown>()
        .scaleExtent([MIN_SCALE, MAX_SCALE])
        .extent(() => [[0, 0], [svg.clientWidth || 1, svg.clientHeight || 1]])
        // A click on a record must stay a click, not the start of a drag.
        .clickDistance(4)
        .on('zoom', (event: { transform: ZoomTransform }) => this.transform.set(event.transform));
      select(svg).call(this.behaviour).on('dblclick.zoom', null);
      this.start();
      this.keepMiddleOnResize(svg);
    });
    this.destroyed.onDestroy(() => {
      if (this.behaviour) select(this.viewport().nativeElement).on('.zoom', null);
    });

    // A record picked elsewhere, such as in the search, is brought into view; so is one that gets covered.
    // Once rendered: the size of the graph is only right then.
    let centeredId: string | undefined;
    let drawn: TreeLayout | undefined;
    afterRenderEffect(() => {
      const id = this.focusId();
      const isUncovered = this.coveredRight() === 0;
      const before = drawn;
      drawn = this.layout();
      if (before && before !== drawn) {
        const toggledId = this.toggledId;
        this.toggledId = '';
        centeredId = id;
        untracked(() => { if (!this.keepInPlace(before, toggledId)) this.start(); });
        return;
      }
      if (id === centeredId && isUncovered) return;
      centeredId = id;
      if (id && before) untracked(() => this.centerOn(id));
    });
  }

  zoomBy(factor: number): void {
    if (this.behaviour) select(this.viewport().nativeElement).call(this.behaviour.scaleBy, factor);
  }

  /** Shows everything drawn. */
  fit(): void {
    const svg = this.viewport().nativeElement;
    const { width, height } = this.layout();
    if (!this.behaviour || width === 0) return;
    const scale = this.fitScale();
    const transform = zoomIdentity
      .translate((this.uncoveredWidth() - width * scale) / 2, (svg.clientHeight - height * scale) / 2)
      .scale(scale);
    select(svg).call(this.behaviour.transform, transform);
  }

  /** The first view: everything drawn when it can be read so, else what surrounds the open record or the central one. */
  private start(): void {
    const node = this.layout().byId.get(this.focusId() ?? '') ?? this.layout().byId.get(this.rootId());
    if (this.fitScale() >= READABLE_SCALE || !node) this.fit();
    else this.placeInMiddle(node, STARTING_SCALE);
  }

  private fitScale(): number {
    const { width, height } = this.layout();
    return Math.min(MAX_SCALE, Math.max(MIN_SCALE, Math.min(this.uncoveredWidth() / width, (this.viewport().nativeElement.clientHeight - 2 * OVERLAY_HEIGHT) / height) * 0.9));
  }

  private uncoveredWidth(): number {
    return this.viewport().nativeElement.clientWidth - this.coveredRight();
  }

  /** Brings a record to the middle, zooming in enough to read it. */
  centerOn(id: string, minimumScale = 0.85): void {
    const node = this.layout().byId.get(id);
    if (node) this.placeInMiddle(node, Math.max(this.transform().k, minimumScale));
  }

  private placeInMiddle(node: LaidOutPerson, scale: number): void {
    if (!this.behaviour) return;
    const svg = this.viewport().nativeElement;
    const transform = zoomIdentity.translate(this.uncoveredWidth() / 2 - node.x * scale, svg.clientHeight / 2 - node.y * scale).scale(scale);
    select(svg).call(this.behaviour.transform, transform);
  }

  /** After a branch was unfolded or folded back, its record stays where it was on the screen. Tells whether it could. */
  private keepInPlace(before: TreeLayout, id: string): boolean {
    const from = before.byId.get(id);
    const to = this.layout().byId.get(id);
    if (!from || !to || !this.behaviour) return false;
    select(this.viewport().nativeElement).call(this.behaviour.translateBy, from.x - to.x, from.y - to.y);
    return true;
  }

  /** Gives the keyboard back to a record, such as when what covered the graph is closed. */
  focusOn(id: string): void {
    this.focusedId.set(id);
    // The tab stop moves with the focus once the view has rendered it.
    queueMicrotask(() =>
      this.viewport().nativeElement.querySelector<SVGGElement>(`[data-person="${id.replaceAll('"', '')}"]`)?.focus({ preventScroll: true }));
  }

  protected centerOnSelected(): void {
    const id = this.selectedId();
    if (id) this.centerOn(id);
  }

  protected open(id: string): void {
    this.focusedId.set(id);
    this.chosen.emit(id);
  }

  protected toggleBranch(id: string, direction: Direction): void {
    if (!this.branches().get(id)?.some((branch) => branch.direction === direction)) return;
    this.focusedId.set(id);
    this.toggledId = id;
    this.branchToggled.emit({ id, direction });
  }

  protected canCenterOn(id: string): boolean {
    return !this.isCentered() || id !== this.rootId();
  }

  protected branchLabel(branch: Branch): string {
    const { one, all } = branchNames[branch.direction];
    return branch.isUnfolded ? `Replier ${all}` : `Afficher ${branch.hidden} ${one}(s) masqué(s)`;
  }

  protected onKey(event: KeyboardEvent, id: string): void {
    const direction = event.shiftKey ? branchKeys[event.key] : undefined;
    if (direction) {
      event.preventDefault();
      this.toggleBranch(id, direction);
      return;
    }
    const around = this.layout().neighbours.get(id);
    const target = {
      ArrowUp: around?.parents[0],
      ArrowDown: around?.children[0],
      ArrowLeft: around?.previous,
      ArrowRight: around?.next,
    }[event.key];
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      this.open(id);
    } else if (event.key === 'c' && !event.ctrlKey && !event.metaKey) {
      event.preventDefault();
      if (this.canCenterOn(id)) this.rootChosen.emit(id);
    } else if (event.key in { ArrowUp: 1, ArrowDown: 1, ArrowLeft: 1, ArrowRight: 1 }) {
      event.preventDefault();
      if (target) this.moveFocus(target);
    }
  }

  protected lineStyle(line: LaidOutParentage): LineStyle {
    return line.contradicted ? contradicted : (this.styles().get(line.parentage.certainty) ?? unknownLevel);
  }

  protected stroke(style: LineStyle): string {
    return strokes[style.tone];
  }

  /** The colour of the band of a card; none without a surname. */
  protected surnameFill(node: LaidOutPerson): string {
    const surname = this.surnamesByKey().get(surnameKey(node.person));
    if (!surname) return '';
    return surname.colour === undefined ? OTHER_SURNAME_FILL : surnameFills[surname.colour];
  }

  protected isFaded(node: LaidOutPerson): boolean {
    return this.highlightedSurname() !== '' && surnameKey(node.person) !== this.highlightedSurname();
  }

  protected kind(node: LaidOutPerson): string {
    return unusualKinds[node.person.recordKind] ?? '';
  }

  /** The line under the name: the years of the life, or else what the record is when it is not an individual. */
  protected subtitle(node: LaidOutPerson): string {
    return this.years(node) || this.kind(node);
  }

  private years(node: LaidOutPerson): string {
    return this.yearsById().get(node.person.id) ?? '';
  }

  protected describe(node: LaidOutPerson): string {
    const around = this.layout().neighbours.get(node.person.id);
    const branches = this.branches().get(node.person.id) ?? [];
    const parts = [node.person.name, this.years(node), this.kind(node), node.isolated ? 'sans filiation'
      : `${around?.parents.length ?? 0} parent(s), ${around?.children.length ?? 0} enfant(s)`,
      ...branches.map((branch) => `${branchNames[branch.direction].key} : ${this.branchLabel(branch).toLowerCase()}`),
      this.canCenterOn(node.person.id) && 'touche C : centrer ici'];
    return parts.filter(Boolean).join(', ');
  }

  /** The name on at most two lines that fit the card, the second shortened if needed. */
  protected nameLines(node: LaidOutPerson): string[] {
    return wrap(node.person.name, 19);
  }

  protected scalePercent(): number {
    return Math.round(this.transform().k * 100);
  }

  private moveFocus(id: string): void {
    this.centerOn(id, this.transform().k);
    this.focusOn(id);
  }

  /** What is in the middle stays there when the graph changes size, such as when it takes the full screen. */
  private keepMiddleOnResize(svg: SVGSVGElement): void {
    if (typeof ResizeObserver === 'undefined') return;
    let { clientWidth: width, clientHeight: height } = svg;
    const observer = new ResizeObserver(() => {
      const scale = this.transform().k;
      select(svg).call(this.behaviour!.translateBy, (svg.clientWidth - width) / 2 / scale, (svg.clientHeight - height) / 2 / scale);
      ({ clientWidth: width, clientHeight: height } = svg);
    });
    observer.observe(svg);
    this.destroyed.onDestroy(() => observer.disconnect());
  }
}
