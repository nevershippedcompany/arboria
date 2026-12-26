import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Tree } from '../genealogy-api';
import { Branch, BranchKey } from '../lineage';
import { dated, lifeEvent, parentage, person, tree } from '../testing/fictive-tree';
import { Surname } from '../surnames';
import { TreeGraph } from './tree-graph';

@Component({
  imports: [TreeGraph],
  template: `<app-tree-graph [tree]="tree()" rootId="c" [branches]="branches()" [surnames]="surnames()" [highlightedSurname]="highlighted()" (branchToggled)="toggled.push($event)" (rootChosen)="roots.push($event)" [selectedId]="selected()" (chosen)="chosen.push($event); selected.set($event)" style="width: 800px; height: 600px" />`,
})
class Host {
  readonly tree = signal<Tree>(tree(
    [person('a'), person('b'), person('c'), person('g', 'group')],
    [parentage('a', 'c', 'ATTESTE'), parentage('b', 'c', 'HYPOTHESE', 'doubt'), parentage('g', 'c', 'ATTESTE', 'contested')],
    ['contested'],
  ));
  readonly selected = signal('');
  readonly branches = signal(new Map<string, Branch[]>());
  readonly surnames = signal<Surname[]>([]);
  readonly highlighted = signal('');
  readonly toggled: BranchKey[] = [];
  readonly roots: string[] = [];
  readonly chosen: string[] = [];
}

describe('TreeGraph', () => {
  async function render() {
    const fixture = TestBed.createComponent(Host);
    fixture.detectChanges();
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const card = (id: string) => element.querySelector<SVGGElement>(`[data-person="${id}"]`)!;
    return { fixture, element, card };
  }

  it('draws one card per record, each named for assistive technologies', async () => {
    const { element } = await render();

    const cards = [...element.querySelectorAll('[data-person]')];

    expect(cards).toHaveLength(4);
    expect(cards.map((card) => card.getAttribute('aria-label'))).toContain('Personne Fictive c, 3 parent(s), 0 enfant(s)');
    expect(element.querySelector('svg[role="group"]')!.getAttribute('aria-label')).toContain('4 fiches');
  });

  it('lets Tab reach a single card, so the keyboard does not walk through the whole tree', async () => {
    const { element } = await render();

    expect(element.querySelectorAll('[data-person][tabindex="0"]')).toHaveLength(1);
  });

  it('opens a record on click and on Enter', async () => {
    const { fixture, card } = await render();

    card('a').dispatchEvent(new MouseEvent('click', { bubbles: true }));
    card('b').dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));

    expect(fixture.componentInstance.chosen).toEqual(['a', 'b']);
  });

  it('moves the keyboard focus from a parent down to the child', async () => {
    const { fixture, card } = await render();

    card('a').dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
    fixture.detectChanges();
    await Promise.resolve();

    expect(card('c').getAttribute('tabindex')).toBe('0');
    expect(document.activeElement).toBe(card('c'));
  });

  it('zooms in and out with its buttons', async () => {
    const { fixture, element } = await render();
    const scale = () => Number(element.querySelector('[aria-live]')!.textContent!.replace(/\D/g, ''));
    const before = scale();

    element.querySelector<HTMLButtonElement>('[aria-label="Zoomer"]')!.click();
    fixture.detectChanges();
    const zoomed = scale();
    element.querySelector<HTMLButtonElement>('[aria-label="Dézoomer"]')!.click();
    fixture.detectChanges();

    expect(zoomed).toBeGreaterThan(before);
    expect(scale()).toBe(before);
  });

  it('draws a parentage below the top of the scale dashed, and a contradicted one in the danger colour', async () => {
    const { element } = await render();
    const lines = [...element.querySelectorAll('path[stroke-linecap]')];

    expect(lines.filter((line) => line.getAttribute('stroke-dasharray'))).toHaveLength(2);
    expect(lines.filter((line) => line.classList.contains('stroke-danger'))).toHaveLength(1);
    expect(lines.filter((line) => line.classList.contains('stroke-ink'))).toHaveLength(1);
  });

  it('marks the cards with the colour of their surname, and fades the others when one is brought out', async () => {
    const { fixture, card } = await render();
    const people = [person('a', 'person', 'Fictive'), person('b', 'person', 'Rare'), person('c')];
    fixture.componentInstance.tree.set(tree(people, [parentage('a', 'c')]));
    fixture.componentInstance.surnames.set([
      { key: 'fictive', label: 'Fictive', count: 1, colour: 0 }, { key: 'rare', label: 'Rare', count: 1, colour: undefined },
    ]);
    fixture.componentInstance.highlighted.set('fictive');
    fixture.detectChanges();
    const band = (id: string) => card(id).querySelector('[data-surname]')?.getAttribute('class');

    expect([band('a'), band('b'), band('c')]).toEqual(['fill-surname-1', 'fill-muted', undefined]);
    expect(['a', 'b', 'c'].map((id) => card(id).getAttribute('opacity'))).toEqual([null, '0.3', '0.3']);
  });

  it('says that a record has no parentage', async () => {
    const { fixture, card } = await render();
    fixture.componentInstance.tree.update((current) => ({ ...current, people: [...current.people, person('alone')] }));
    fixture.detectChanges();

    expect(card('alone').getAttribute('aria-label')).toBe('Personne Fictive alone, sans filiation, touche C : centrer ici');
  });

  it('unfolds the parents, the partners or the children with a button each, or Shift and an arrow', async () => {
    const { fixture, element, card } = await render();
    fixture.componentInstance.branches.set(new Map([['a', [
      { direction: 'parents', hidden: 2, isUnfolded: false },
      { direction: 'partners', hidden: 1, isUnfolded: false },
      { direction: 'children', hidden: 0, isUnfolded: true },
    ]]]));
    fixture.detectChanges();
    const buttons = [...element.querySelectorAll('[data-branch="a"]')];

    expect(buttons.map((button) => button.querySelector('text')!.textContent)).toEqual(['+2', '+1', '−']);
    expect(card('a').getAttribute('aria-label')).toContain('Maj + flèche haut : afficher 2 parent(s) masqué(s)');
    buttons.forEach((button) => button.dispatchEvent(new MouseEvent('click', { bubbles: true })));
    const all = [{ id: 'a', direction: 'parents' }, { id: 'a', direction: 'partners' }, { id: 'a', direction: 'children' }];
    expect(fixture.componentInstance.toggled).toEqual(all);

    for (const key of ['ArrowUp', 'ArrowRight', 'ArrowDown']) {
      card('a').dispatchEvent(new KeyboardEvent('keydown', { key, shiftKey: true, bubbles: true }));
      card('b').dispatchEvent(new KeyboardEvent('keydown', { key, shiftKey: true, bubbles: true }));
    }
    expect(fixture.componentInstance.toggled).toEqual([...all, ...all]);
    expect(fixture.componentInstance.chosen).toEqual([]);
  });

  it('centres on any other record with its button or the C key, without opening it', async () => {
    const { fixture, element, card } = await render();

    expect(element.querySelector('[data-center="c"]')).toBeNull();
    element.querySelector('[data-center="a"]')!.dispatchEvent(new MouseEvent('click', { bubbles: true }));
    card('b').dispatchEvent(new KeyboardEvent('keydown', { key: 'c', bubbles: true }));
    card('c').dispatchEvent(new KeyboardEvent('keydown', { key: 'c', bubbles: true }));

    expect(fixture.componentInstance.roots).toEqual(['a', 'b']);
    expect(fixture.componentInstance.chosen).toEqual([]);
  });

  it('writes the years of a life under the name', async () => {
    const { fixture, card } = await render();
    const facts = [lifeEvent('birth', 'a', { date: dated('1842') }), lifeEvent('death', 'a', { date: dated('1901') })];
    fixture.componentInstance.tree.update((current) => ({ ...current, lifeEvents: [...current.lifeEvents, ...facts] }));
    fixture.detectChanges();

    expect(card('a').textContent).toContain('1842 – 1901');
    expect(card('a').getAttribute('aria-label')).toContain('1842 – 1901');
  });

  it('shows a record that is not an individual with its kind', async () => {
    const { card } = await render();

    expect(card('g').textContent).toContain('Groupe');
  });
});
