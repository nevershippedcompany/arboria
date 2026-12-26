import { Component, computed, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ancestorsOf } from '../ancestors';
import { dated, lifeEvent, parentage, person, tree } from '../testing/fictive-tree';
import { AncestorFan } from './ancestor-fan';

@Component({
  imports: [AncestorFan],
  template: `<app-ancestor-fan [tree]="tree()" [ancestry]="ancestry()" (chosen)="chosen.push($event)" (rootChosen)="roots.push($event)" />`,
})
class Host {
  readonly tree = signal(tree(['a', 'b', 'c', 'me'].map((id) => person(id)),
    [parentage('a', 'me'), parentage('b', 'me', 'HYPOTHESE'), parentage('c', 'b'), lifeEvent('birth', 'a', { date: dated('1842') }), lifeEvent('death', 'a', { date: dated('1901') })]));
  readonly ancestry = computed(() => ancestorsOf(this.tree(), 'me'));
  readonly chosen: string[] = [];
  readonly roots: string[] = [];
}

describe('AncestorFan', () => {
  async function render(family?: ReturnType<typeof tree>) {
    const fixture = TestBed.createComponent(Host);
    if (family) fixture.componentInstance.tree.set(family);
    fixture.detectChanges();
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const place = (id: string) => element.querySelector<SVGGElement>(`[data-ancestor="${id}"]`)!;
    const press = async (id: string, key: string) => {
      place(id).dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));
      await fixture.whenStable();
    };
    return { host: fixture.componentInstance, element, place, press };
  }

  it('draws each ancestor with the years of their life', async () => {
    const { element, place } = await render();

    expect(element.querySelectorAll('[data-ancestor]')).toHaveLength(4);
    expect(place('a').textContent).toContain('1842 – 1901');
    expect(place('c').getAttribute('aria-label')).toBe('Personne Fictive c, grands-parents, touche C : centrer ici');
  });

  it('marks only the parentages in doubt', async () => {
    const { element, place } = await render();

    expect(element.querySelectorAll('[data-doubt]')).toHaveLength(1);
    expect(place('b').querySelector('[data-doubt]')).not.toBeNull();
    expect(place('b').getAttribute('aria-label')).toContain('filiation : hypothèse');
  });

  it('opens a record on click and on Enter, and centres on it with C', async () => {
    const { host, place, press } = await render();

    place('a').dispatchEvent(new MouseEvent('click', { bubbles: true }));
    await press('b', 'Enter');
    await press('c', 'c');
    await press('me', 'c');

    expect(host.chosen).toEqual(['a', 'b']);
    expect(host.roots).toEqual(['c']);
  });

  it('goes with the arrows to a parent, along the generation and back to the child', async () => {
    const { element, place, press } = await render();
    expect(element.querySelectorAll('[data-ancestor][tabindex="0"]')).toHaveLength(1);

    await press('me', 'ArrowUp');
    expect(document.activeElement).toBe(place('a'));
    await press('a', 'ArrowRight');
    expect(document.activeElement).toBe(place('b'));
    await press('b', 'ArrowDown');
    expect(document.activeElement).toBe(place('me'));
  });

  it('leads to the ancestors beyond the last ring, and tells the candidates left out', async () => {
    const ids = ['me', ...Array.from({ length: 8 }, (_, index) => `p${index + 1}`)];
    const { host, element } = await render(tree([...ids, 'x', 'y'].map((id) => person(id)),
      [...ids.slice(1).map((id, index) => parentage(id, ids[index])), parentage('x', 'me'), parentage('y', 'me')]));

    element.querySelector('[data-more="p7"]')!.dispatchEvent(new MouseEvent('click', { bubbles: true }));

    expect(host.roots).toEqual(['p7']);
    expect(element.querySelector('[data-left-out]')!.textContent).toContain('1 parent(s)');
  });
});
