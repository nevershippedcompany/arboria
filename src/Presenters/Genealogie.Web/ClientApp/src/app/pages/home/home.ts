import { NgTemplateOutlet } from '@angular/common';
import { afterNextRender, Component, computed, effect, ElementRef, inject, Injector, input, OnInit, signal, untracked, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ArrowDownToLine, ArrowLeft, ChevronRight, CircleHelp, Crosshair, GitFork, List, Map, Network, Rainbow, Search, UserRound, X } from 'lucide';
import { AppConfig } from '../../core/app-config';
import { Icon } from '../../core/icon';
import { injectIsWideScreen } from '../../core/wide-screen';
import { certaintyStyles, contradicted, isTentative, LineStyle, unknownLevel } from '../../genealogy/certainty-styles';
import { Evidence, LifeEvent, Person } from '../../genealogy/genealogy-api';
import { AncestorFan } from '../../genealogy/ancestor-fan/ancestor-fan';
import { FamilyMap } from '../../genealogy/family-map/family-map';
import { GenealogyStore } from '../../genealogy/genealogy.store';
import { Scope } from '../../genealogy/lineage';
import { LineageStore } from '../../genealogy/lineage.store';
import { chronology, concerns, formatDate, formatLocation, isOpenCandidate, isParentage, isRecordedAsDead, isTimeless, title } from '../../genealogy/life-events';
import { isNamed, normalize, usedSurname, usedSurnamesByPerson } from '../../genealogy/names';
import { surnamesOf } from '../../genealogy/surnames';
import { IdentificationStore } from '../../identification/identification.store';
import { InviteRelative } from '../../invitations/invite-relative/invite-relative';
import { TreeGraph } from '../../genealogy/tree-graph/tree-graph';

const labels: Record<string, string> = {
  person: 'Personne', unidentified_person: 'Personne non identifiée', group: 'Groupe',
  documentary_identity: 'Identité documentaire',
  witness: 'Témoin', godfather: 'Parrain', godmother: 'Marraine', declarant: 'Déclarant', officiant: 'Officiant', other: 'Autre',
  civil_record: 'État civil', parish_record: 'Registre paroissial', census: 'Recensement', notarial_record: 'Acte notarié',
  military_record: 'Registre militaire', newspaper: 'Presse', photograph: 'Photographie', letter: 'Lettre',
  family_testimony: 'Témoignage familial', collaborative_tree: 'Arbre collaboratif',
  supports: 'Étaye', context: 'Contexte', contradicts: 'Contredit',
  date: 'sur la date', place: 'sur le lieu',
  open: 'Ouverte', resolved: 'Résolue', information: 'Information',
};

/** The room the record takes over the right of the graph on a computer: its width and its margin (`lg:w-104 lg:right-3`). */
const RECORD_PANEL_WIDTH = 416 + 12;

type View = 'graph' | 'fan' | 'list' | 'map';

/** The query parameter naming the person the graph is centred on, so that the address can be given to someone. */
const PERSON_PARAMETER = 'person';

@Component({
  selector: 'app-home',
  imports: [AncestorFan, FamilyMap, Icon, InviteRelative, NgTemplateOutlet, RouterLink, TreeGraph],
  providers: [GenealogyStore, LineageStore, IdentificationStore],
  templateUrl: './home.html',
})
export class Home implements OnInit {
  /** Whether this is the tree of someone else: it is only read, and nothing is said or asked of its owner. */
  readonly isShared = input(false);
  /** The record of the reader in the tree of someone else, who said which one it is. */
  readonly readerId = input('');

  protected readonly store = inject(GenealogyStore);
  protected readonly lineage = inject(LineageStore);
  protected readonly scopes: { scope: Scope; label: string }[] = [
    { scope: 'close', label: 'Proches' }, { scope: 'ancestors', label: 'Ancêtres' },
    { scope: 'descendants', label: 'Descendants' }, { scope: 'all', label: 'Tout l’arbre' },
  ];
  /** Where an assistant connects to fill the tree: nothing is typed in here. */
  protected readonly assistantAddress = `${inject(AppConfig).apiUrl}/mcp`;
  protected readonly identification = inject(IdentificationStore);
  /** The record of the reader, when they said which one it is and may see it. */
  protected readonly me = computed(() => this.store.peopleById().get(this.readerId() || (this.identification.personId() ?? '')));
  protected readonly isMe = computed(() => this.me() !== undefined && this.me()?.id === this.store.selected()?.id);
  protected readonly canBeMe = computed(() => {
    const person = this.store.selected();
    return this.identification.loaded() && person?.recordKind === 'person'
      && !isRecordedAsDead(person.id, this.store.tree()?.lifeEvents ?? []);
  });
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly queryParameters = toSignal(this.route.queryParamMap);
  private readonly askedId = computed(() => this.queryParameters()?.get(PERSON_PARAMETER) ?? '');
  /** Whether the address names someone who is not in this tree, such as a link to the tree of another account. */
  protected readonly isAskedPersonMissing = computed(() =>
    this.store.tree() !== null && this.askedId() !== '' && !this.store.peopleById().has(this.askedId()));
  protected readonly query = signal('');
  protected readonly showLegend = signal(false);
  protected readonly view = signal<View>('graph');
  /** Whether the view is a drawing over the whole width, which the record is laid over. */
  protected readonly isDrawing = computed(() => this.view() === 'graph' || this.view() === 'fan');
  /** Whether the record is laid over the drawing; the other views always show it. */
  protected readonly isRecordOpen = signal(false);
  protected readonly isFullScreen = signal(false);
  private readonly isWideScreen = injectIsWideScreen();
  protected readonly coveredRight = computed(() => (this.isRecordOpen() && this.isWideScreen() ? RECORD_PANEL_WIDTH : 0));
  private readonly injector = inject(Injector);
  private readonly stage = viewChild<ElementRef<HTMLElement>>('stage');
  private readonly detail = viewChild<ElementRef<HTMLElement>>('detail');
  private readonly graph = viewChild<TreeGraph>('graph');
  private readonly fan = viewChild<AncestorFan>('fan');
  protected readonly treeHeading = viewChild<ElementRef<HTMLElement>>('treeHeading');
  protected readonly icons = { ArrowDownToLine, ArrowLeft, ChevronRight, CircleHelp, Crosshair, GitFork, List, Map, Network, Rainbow, Search, UserRound, X };
  protected readonly strokes: Record<LineStyle['tone'], string> = {
    ink: 'stroke-ink', accent: 'stroke-accent', watch: 'stroke-watch', muted: 'stroke-muted', danger: 'stroke-danger',
  };
  /** What the legend explains: each recorded level, then the codes used without being recorded, then contradiction. */
  protected readonly lineLegend = computed(() => {
    const tree = this.store.tree();
    if (!tree) return [];
    const styles = certaintyStyles(tree.certainties);
    const used = new Set(tree.lifeEvents.filter(isParentage).map((parentage) => parentage.certainty));
    const unknown = [...used].filter((code) => !styles.has(code)).sort();
    return [
      ...[...styles].map(([code, style]) => ({ code, style })),
      ...unknown.map((code) => ({ code, style: { ...unknownLevel, label: `${code} · ${unknownLevel.label}` } })),
      { code: 'contradicted', style: contradicted },
    ];
  });
  protected readonly surnameSwatches = ['bg-surname-1', 'bg-surname-2', 'bg-surname-3', 'bg-surname-4', 'bg-surname-5', 'bg-surname-6'];
  protected readonly surnames = computed(() => surnamesOf(this.store.tree()?.people ?? []));
  /** The key of the surname brought out in the graph. */
  protected readonly highlightedSurname = signal('');
  private readonly usedSurnames = computed(() => usedSurnamesByPerson(this.store.tree()?.lifeEvents ?? []));
  protected readonly matches = computed(() => {
    const query = normalize(this.query().trim());
    if (!query) return [];
    return (this.store.tree()?.people ?? []).filter((person) => isNamed(person, query, this.usedSurnames().get(person.id))).slice(0, 12);
  });

  /** The facts about the open record, in order: those that happen at some moment, then the links and names. */
  protected readonly facts = computed(() => {
    const id = this.store.selected()?.id ?? '';
    return chronology((this.store.tree()?.lifeEvents ?? []).filter((lifeEvent) => concerns(lifeEvent, id)));
  });
  protected readonly sections = computed(() => [
    { title: 'Chronologie', empty: 'Aucun fait enregistré.', facts: this.facts().filter((fact) => !isTimeless(fact)) },
    { title: 'Liens et noms', empty: 'Aucun lien enregistré.', facts: this.facts().filter(isTimeless) },
  ]);

  protected readonly parents = computed(() => this.relations((parentage, id) => parentage.relatedIds[0] === id, (parentage) => parentage.personId));
  protected readonly children = computed(() => this.relations((parentage, id) => parentage.personId === id, (parentage) => parentage.relatedIds[0]));
  protected readonly sources = computed(() => {
    const tree = this.store.tree();
    const id = this.store.selected()?.id;
    if (!tree) return [];
    const facts = new Set(this.facts().map((fact) => fact.id));
    const direct = new Set(tree.personSources.filter((link) => link.personId === id).map((link) => link.sourceId));
    const related = new Set(tree.evidence.filter((evidence) => facts.has(evidence.factId)).map((evidence) => evidence.sourceId));
    return tree.sources.filter((source) => direct.has(source.id) || related.has(source.id));
  });

  constructor() {
    // The tree opens on the person the address names, else on the reader, unless they already picked someone.
    let followedId = '';
    effect(() => {
      if (!this.store.tree()) return;
      const askedId = this.isAskedPersonMissing() ? '' : this.askedId();
      const meId = this.me()?.id ?? '';
      untracked(() => {
        // Going back in the history may lead to an address that names nobody any more.
        const isBackToDefault = followedId !== '' && askedId === '';
        followedId = askedId;
        if (askedId) {
          if (askedId !== this.lineage.rootId() || !this.store.selectedId()) this.drawAround(askedId);
        } else if (isBackToDefault || (meId && !this.store.selectedId())) {
          this.drawAround(meId);
        }
      });
    });
  }

  ngOnInit(): void {
    if (!this.isShared()) this.identification.load();
  }

  protected select(id: string, focus?: HTMLElement): void {
    this.reveal(id);
    this.store.select(id);
    this.query.set('');
    this.identification.clearError();
    if (this.isDrawing()) this.openRecord();
    else focus?.focus();
  }

  /** Makes sure the view draws someone, the address following when it had to be centred on them. */
  private reveal(id: string): void {
    const rootId = this.lineage.rootId();
    if (this.view() === 'fan') this.lineage.revealAncestor(id);
    else this.lineage.reveal(id);
    if (this.lineage.rootId() !== rootId) this.nameInAddress(id);
  }

  /** Draws the tree around someone, whose record becomes the current one without opening over the graph. */
  protected centerOn(id: string): void {
    this.drawAround(id);
    this.nameInAddress(id);
  }

  private drawAround(id: string): void {
    this.store.select(id);
    this.identification.clearError();
    this.lineage.centerOn(id);
  }

  /** The fragment stays: it holds the key of a share link. */
  private nameInAddress(id: string): void {
    void this.router.navigate([], {
      relativeTo: this.route, queryParams: { [PERSON_PARAMETER]: id }, queryParamsHandling: 'merge', preserveFragment: true,
    });
  }

  protected toggleSurname(key: string): void {
    this.highlightedSurname.update((current) => (current === key ? '' : key));
  }

  protected show(view: View): void {
    this.view.set(view);
    this.isRecordOpen.set(false);
    // The fan goes further up than the graph, which may not draw the ancestor picked there.
    const id = this.store.selectedId();
    if (view === 'graph' && id) this.reveal(id);
  }

  protected openRecord(): void {
    this.isRecordOpen.set(true);
    afterNextRender(() => {
      const detail = this.detail()?.nativeElement;
      detail?.closest('section')?.scrollTo?.({ top: 0 });
      detail?.focus({ preventScroll: true });
    }, { injector: this.injector });
  }

  protected closeRecord(): void {
    this.isRecordOpen.set(false);
    (this.graph() ?? this.fan())?.focusOn(this.store.selected()!.id);
  }

  protected scrollToRecord(): void {
    const detail = this.detail()?.nativeElement;
    detail?.scrollIntoView();
    detail?.focus();
  }

  protected toggleFullScreen(): void {
    if (this.isFullScreen()) this.leaveFullScreen();
    else {
      this.isFullScreen.set(true);
      // Where the browser cannot or will not, as on an iPhone, the graph still fills the window.
      this.stage()?.nativeElement.requestFullscreen?.().catch(() => undefined);
    }
  }

  protected onFullScreenChange(): void {
    this.isFullScreen.set(document.fullscreenElement !== null);
  }

  protected onEscape(): void {
    if (!this.isDrawing()) return;
    if (this.isRecordOpen()) this.closeRecord();
    else if (this.isFullScreen()) this.leaveFullScreen();
  }

  private leaveFullScreen(): void {
    this.isFullScreen.set(false);
    if (document.fullscreenElement) void document.exitFullscreen();
  }

  protected certainty(code: string): string {
    return this.store.certaintiesByCode().get(code)?.label ?? code;
  }

  protected isUncertain(fact: LifeEvent): boolean {
    return isTentative(fact.certainty, this.store.tree()?.certainties ?? [])
      || this.evidence(fact.id).some((item) => item.role === 'contradicts');
  }

  protected label(value: string): string {
    return labels[value] ?? value.replaceAll('_', ' ');
  }

  protected evidence(factId: string): Evidence[] {
    return (this.store.tree()?.evidence ?? []).filter((evidence) => evidence.factId === factId);
  }

  protected sourceTitle(id: string): string {
    return this.store.tree()?.sources.find((source) => source.id === id)?.title ?? 'Source';
  }

  /** Not a link to an anchor, which would replace the key of a share link in the address. */
  protected showSource(id: string): void {
    const source = document.getElementById(`source-${id}`);
    source?.scrollIntoView();
    source?.focus({ preventScroll: true });
  }

  protected readonly title = title;
  protected readonly date = formatDate;

  protected place(location: LifeEvent['location']): string {
    return formatLocation(location, this.store.placesById());
  }

  protected isOpen(fact: LifeEvent): boolean {
    return isOpenCandidate(fact, this.facts());
  }

  /** The other people a fact is about, and what they are in it when that is not plain. */
  protected others(fact: LifeEvent): { person: Person; role: string }[] {
    const id = this.store.selected()?.id;
    return [fact.personId, ...fact.relatedIds].filter((other) => other !== id).flatMap((other) => {
      const person = this.store.peopleById().get(other);
      const role = fact.kind === 'parentage' ? (other === fact.personId ? 'Parent' : 'Enfant')
        : fact.kind === 'adoption' ? (other === fact.personId ? 'Adopté' : 'Adoptant') : '';
      return person ? [{ person, role }] : [];
    });
  }

  /** What the partners of a union were called through it. */
  protected namesUsed(fact: LifeEvent): { person: Person; surname: string }[] {
    return [fact.personId, ...fact.relatedIds].flatMap((id) => {
      const person = this.store.peopleById().get(id);
      const surname = usedSurname(fact, id);
      return person && surname ? [{ person, surname }] : [];
    });
  }

  /** The surnames someone used through their unions, such as « Nom d’usage : Exemple », or nothing. */
  protected usedSurnamesOf(id: string): string {
    const surnames = this.usedSurnames().get(id) ?? [];
    return surnames.length ? `${surnames.length > 1 ? 'Noms' : 'Nom'} d’usage : ${surnames.join(', ')}` : '';
  }

  protected participants(fact: LifeEvent) {
    return (this.store.tree()?.participants ?? []).filter((participant) => participant.lifeEventId === fact.id)
      .map((participant) => ({ ...participant, person: this.store.peopleById().get(participant.personId ?? '') }));
  }

  protected safeReference(url: string): boolean {
    return /^https?:\/\//i.test(url);
  }

  private relations(isAnchoredOn: (parentage: LifeEvent, id: string) => boolean, relative: (parentage: LifeEvent) => string) {
    const id = this.store.selected()?.id ?? '';
    return this.facts()
      .filter((fact) => isParentage(fact) && isAnchoredOn(fact, id))
      .map((parentage) => ({ parentage, person: this.store.peopleById().get(relative(parentage)) }))
      .filter((link): link is { parentage: LifeEvent; person: Person } => link.person !== undefined);
  }
}
