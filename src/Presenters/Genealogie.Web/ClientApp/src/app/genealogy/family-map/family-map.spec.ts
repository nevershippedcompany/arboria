import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { at, lifeEvent, person, place, tree } from '../testing/fictive-tree';
import { FamilyMap } from './family-map';

@Component({
  imports: [FamilyMap],
  template: `<app-family-map [tree]="tree()" [person]="tree().people[0]" (chosen)="chosen.push($event)" />`,
})
class Host {
  readonly tree = signal(tree([person('a'), person('b')], [
    lifeEvent('birth', 'a', { isRetained: true, location: at('v') }),
    lifeEvent('move', 'b', { origin: at('v'), location: at('w') }),
    lifeEvent('death', 'b', { isRetained: true, location: at(null, 'ailleurs') }),
  ], [], [place('v'), place('w', [2, 47])]));
  readonly chosen: string[] = [];
}

describe('FamilyMap', () => {
  async function render() {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const fixture = TestBed.createComponent(Host);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne('/map/outlines.json').flush({ type: 'FeatureCollection', features: [] });
    await fixture.whenStable();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  it('places a point for each located place, apart from one another, and says what it leaves out', async () => {
    const { element } = await render();
    const points = [...element.querySelectorAll('[data-place]')];

    expect(points.map((point) => point.getAttribute('aria-label')).sort()).toEqual(['Ville Fictive v, 2 faits', 'Ville Fictive w, 1 fait']);
    expect(new Set(points.map((point) => point.getAttribute('transform'))).size).toBe(2);
    expect(element.textContent).toContain('1 fait a un lieu sans coordonnées');
  });

  it('opens a place with its facts and lets the reader choose someone', async () => {
    const { fixture, element } = await render();

    element.querySelector('[data-place="w"]')!.dispatchEvent(new MouseEvent('click', { bubbles: true }));
    await fixture.whenStable();
    const section = element.querySelector('section')!;
    section.querySelector('button')!.click();

    expect(section.textContent).toContain('Déménagement');
    expect(fixture.componentInstance.chosen).toEqual(['b']);
  });

  it('can be limited to the open record', async () => {
    const { fixture, element } = await render();

    [...element.querySelectorAll('button')].find((button) => button.textContent!.includes('Personne Fictive a'))!.click();
    await fixture.whenStable();

    expect(element.querySelectorAll('[data-place]')).toHaveLength(1);
  });
});
