import { httpResource } from '@angular/common/http';
import { afterNextRender, afterRenderEffect, Component, computed, DestroyRef, ElementRef, inject, input, output, signal, untracked, viewChild } from '@angular/core';
import { geoMercator, geoPath } from 'd3-geo';
import { select } from 'd3-selection';
import { zoom, ZoomBehavior, zoomIdentity, ZoomTransform } from 'd3-zoom';
import { Expand, Minus, Plus } from 'lucide';
import { Icon } from '../../core/icon';
import { LifeEvent, Person, Tree } from '../genealogy-api';
import { formatDate, mapFacts, MappedPlace, title } from '../life-events';

const WIDTH = 800;
const HEIGHT = 560;
const MAX_ZOOM = 400;
/** Places closer than this would otherwise fill the first view with a few streets. */
const CLOSEST_START = 40;
const LETTER_WIDTH = 7.5;

interface Box {
  left: number;
  right: number;
  top: number;
  bottom: number;
}

/**
 * Where the facts happened, on outlines served with the application: no request tells a map provider which places the
 * reader looks at.
 */
@Component({
  selector: 'app-family-map',
  imports: [Icon],
  templateUrl: './family-map.html',
})
export class FamilyMap {
  readonly tree = input.required<Tree>();
  readonly person = input.required<Person>();
  readonly chosen = output<string>();

  protected readonly icons = { Expand, Minus, Plus };
  /** The size of the drawing on screen: points and names keep theirs on a phone. */
  private readonly size = signal({ width: WIDTH, height: HEIGHT });
  protected readonly title = title;
  protected readonly date = formatDate;
  protected readonly wholeFamily = signal(true);
  protected readonly transform = signal<ZoomTransform>(zoomIdentity);
  protected readonly openedId = signal('');
  protected readonly outlines = httpResource<GeoJSON.FeatureCollection>(() => '/map/outlines.json');

  private readonly projection = geoMercator().fitSize([WIDTH, HEIGHT], {
    type: 'MultiPoint', coordinates: [[-5.2, 42.2], [8.3, 51.2]],
  });
  protected readonly paths = computed(() => {
    const path = geoPath(this.projection);
    const features = this.outlines.hasValue() ? this.outlines.value().features : [];
    return features.map((feature) => ({ shape: path(feature) ?? '', isDepartment: feature.properties?.['department'] === true }));
  });

  protected readonly facts = computed(() => mapFacts(this.tree(), this.wholeFamily() ? undefined : this.person().id));
  protected readonly points = computed(() => this.facts().places
    .map((mapped) => ({ ...mapped, ...this.position(mapped.coordinates), radius: Math.min(16, 5 + Math.sqrt(mapped.lifeEvents.length) * 2) }))
    // The largest are drawn first, so that they do not cover the others.
    .sort((a, b) => b.radius - a.radius));
  protected readonly moves = computed(() => this.facts().moves.map((move) => {
    const [from, to] = [this.position(move.from), this.position(move.to)];
    return { id: move.lifeEvent.id, path: `M${from.x},${from.y} L${to.x},${to.y}` };
  }));
  /** The names there is room for: one that would cover a point or another name appears when zooming in. */
  protected readonly names = computed(() => {
    const transform = this.transform();
    const points = this.points().map((point) => ({ ...point, x: transform.applyX(point.x), y: transform.applyY(point.y) }));
    const taken: Box[] = points.map(({ x, y, radius }) => ({ left: x - radius, right: x + radius, top: y - radius, bottom: y + radius }));
    return points.flatMap(({ place, x, y, radius }) => {
      const left = x + radius + 4;
      const box = { left, right: left + place.name.length * LETTER_WIDTH, top: y - 8, bottom: y + 8 };
      if (taken.some((other) => overlap(box, other))) return [];
      taken.push(box);
      return [{ id: place.id, name: place.name, x: left, y: y + 4 }];
    });
  });
  protected readonly opened = computed(() => this.facts().places.find((mapped) => mapped.place.id === this.openedId()));

  private readonly peopleById = computed(() => new Map(this.tree().people.map((person) => [person.id, person])));
  private readonly viewport = viewChild.required<ElementRef<SVGSVGElement>>('viewport');
  private readonly behaviour: ZoomBehavior<SVGSVGElement, unknown> = zoom<SVGSVGElement, unknown>()
    .scaleExtent([0.05, MAX_ZOOM])
    .extent(() => [[0, 0], [this.size().width, this.size().height]])
    .clickDistance(4)
    .on('zoom', (event: { transform: ZoomTransform }) => this.transform.set(event.transform));

  constructor() {
    afterRenderEffect(() => {
      const svg = this.viewport().nativeElement;
      this.points();
      this.size();
      untracked(() => {
        select(svg).call(this.behaviour).on('dblclick.zoom', null);
        this.fit();
      });
    });
    const destroyed = inject(DestroyRef);
    destroyed.onDestroy(() => select(this.viewport().nativeElement).on('.zoom', null));
    afterNextRender(() => {
      if (typeof ResizeObserver === 'undefined') return;
      const observer = new ResizeObserver(([{ contentRect: { width, height } }]) => {
        if (width && height) this.size.set({ width, height });
      });
      observer.observe(this.viewport().nativeElement);
      destroyed.onDestroy(() => observer.disconnect());
    });
  }

  /** Shows every place of the map, or France when there is none. */
  fit(): void {
    const { width, height } = this.size();
    const points = this.points().length ? this.points() : [{ x: 0, y: 0 }, { x: WIDTH, y: HEIGHT }];
    const [left, right] = [Math.min(...points.map((point) => point.x)), Math.max(...points.map((point) => point.x))];
    const [top, bottom] = [Math.min(...points.map((point) => point.y)), Math.max(...points.map((point) => point.y))];
    const scale = Math.min(CLOSEST_START, (width * 0.75) / Math.max(right - left, 1), (height * 0.8) / Math.max(bottom - top, 1));
    this.show(zoomIdentity.translate(width / 2, height / 2).scale(scale).translate(-(left + right) / 2, -(top + bottom) / 2));
  }

  zoomBy(factor: number): void {
    select(this.viewport().nativeElement).call(this.behaviour.scaleBy, factor);
  }

  protected describe(mapped: MappedPlace): string {
    const count = mapped.lifeEvents.length;
    return `${mapped.place.name}, ${count} ${count > 1 ? 'faits' : 'fait'}${mapped.isOpen ? ', piste à départager' : ''}`;
  }

  /** Whether the point stands for an area wider than a commune: it is then drawn hollow. */
  protected isVague(mapped: MappedPlace): boolean {
    return mapped.place.pointPrecision === 'department';
  }

  protected people(lifeEvent: LifeEvent): Person[] {
    return [lifeEvent.personId, ...lifeEvent.relatedIds].flatMap((id) => this.peopleById().get(id) ?? []);
  }

  protected onKey(event: KeyboardEvent, id: string): void {
    if (event.key !== 'Enter' && event.key !== ' ') return;
    event.preventDefault();
    this.openedId.set(id);
  }

  private show(transform: ZoomTransform): void {
    select(this.viewport().nativeElement).call(this.behaviour.transform, transform);
  }

  private position(coordinates: [number, number]): { x: number; y: number } {
    const [x, y] = this.projection(coordinates)!;
    return { x, y };
  }
}

function overlap(one: Box, other: Box): boolean {
  return one.left < other.right && other.left < one.right && one.top < other.bottom && other.top < one.bottom;
}
