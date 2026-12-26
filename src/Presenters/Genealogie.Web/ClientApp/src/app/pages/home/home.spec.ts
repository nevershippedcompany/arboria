import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Location } from '@angular/common';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AppConfig } from '../../core/app-config';
import { lifeEvent, parentage, person, tree } from '../../genealogy/testing/fictive-tree';
import { Home } from './home';

const address = 'https://api.test/api/accounts/me/person';

const family = tree([person('a'), person('b'), person('mort'), person('g', 'group')], [lifeEvent('death', 'mort')]);

describe('Home, for an account holder', () => {
  let fixture: ComponentFixture<Home>;
  let http: HttpTestingController;

  async function open(personId: string | null, opened = family, url = '/') {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), { provide: AppConfig, useValue: { apiUrl: 'https://api.test' } }],
    });
    await TestBed.inject(Router).navigateByUrl(url);
    fixture = TestBed.createComponent(Home);
    http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne('https://api.test/api/genealogy/tree').flush(
      opened);
    http.expectOne(address).flush({ personId });
    await fixture.whenStable();
    button('Liste')!.click();
    await fixture.whenStable();
  }

  function button(label: string): HTMLButtonElement | undefined {
    return [...(fixture.nativeElement as HTMLElement).querySelectorAll('button')].find((item) => item.textContent?.trim() === label);
  }

  const title = () => (fixture.nativeElement as HTMLElement).querySelector('#person-title')?.textContent;

  async function search(name: string) {
    const field = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('#person-search')!;
    field.value = name;
    field.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    button(name)!.click();
    await fixture.whenStable();
  }

  it('lets them say a record is theirs, then take it back', async () => {
    await open(null);

    button('C’est moi')!.click();
    const said = http.expectOne({ method: 'PUT', url: address });
    expect(said.request.body).toEqual({ personId: 'a' });
    said.flush(null);
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('C’est vous');
    expect(button('Ma fiche')).toBeDefined();

    button('Ce n’est pas moi')!.click();
    http.expectOne({ method: 'DELETE', url: address }).flush(null);
    await fixture.whenStable();
    expect(button('C’est moi')).toBeDefined();
    expect(button('Ma fiche')).toBeUndefined();
  });

  it('opens the tree on their record and leads back to it', async () => {
    await open('b');
    expect(title()).toBe('Personne Fictive b');

    await search('Personne Fictive a');
    expect(title()).toBe('Personne Fictive a');

    button('Ma fiche')!.click();
    await fixture.whenStable();
    expect(title()).toBe('Personne Fictive b');
  });

  it('offers nothing on someone recorded as dead or on a group', async () => {
    await open(null);
    for (const name of ['Personne Fictive mort', 'Personne Fictive g']) {
      await search(name);
      expect(title()).toBe(name);
      expect(button('C’est moi')).toBeUndefined();
    }
  });

  it('shows the surname used through a union, and finds the person by it', async () => {
    const ada = { ...person('ada', 'person', 'Fictive'), name: 'Ada Fictive', givenName: 'Ada' };
    const wedding = lifeEvent('union', 'b', { type: 'marriage', relatedIds: ['ada'], partnerUsedSurname: 'Exemple' });
    await open('ada', tree([ada, person('b')], [wedding]));

    const record = () => (fixture.nativeElement as HTMLElement).querySelector('#person-title')!.closest('section')!.textContent;
    expect(title()).toBe('Ada Fictive');
    expect(record()).toContain('Nom d’usage : Exemple');

    await search('Personne Fictive b');
    expect(record()).not.toContain('Nom d’usage :');
    expect(record()).toMatch(/Ada Fictive, nom d’usage :\s*Exemple/);

    const field = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('#person-search')!;
    field.value = 'ada exemple';
    field.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).querySelector('[aria-label="Résultats de recherche"]')!.textContent).toContain('Ada Fictive');
  });

  it('tells how to fill a new tree', async () => {
    await open(null, tree([]));

    expect(fixture.nativeElement.textContent).toContain('Cet arbre est vide');
    expect(fixture.nativeElement.textContent).toContain('https://api.test/mcp');
    expect(fixture.nativeElement.querySelector('a[href="/my-record"]')?.textContent).toContain('Commencer par ma fiche');
  });

  it('tells how to add their family to someone alone in their tree, and to nobody else', async () => {
    await open('a', tree([person('a')]));
    expect(fixture.nativeElement.textContent).toContain('Ajouter votre famille');

    TestBed.resetTestingModule();
    await open('a');
    expect(fixture.nativeElement.textContent).not.toContain('Ajouter votre famille');
  });

  it('says why a record was refused', async () => {
    await open(null);
    button('C’est moi')!.click();
    http.expectOne({ method: 'PUT', url: address })
      .flush({ code: 'identification.person_not_found' }, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelector('[role=alert]')?.textContent).toContain('plus dans l');
    expect(button('C’est moi')).toBeDefined();
  });

  it('draws the ancestors as a fan, which stays in place when one of them is chosen', async () => {
    const ids = ['a', 'b', 'c', 'd', 'e', 'f', 'child'];
    await open('f', tree(ids.map((id) => person(id)), ids.slice(1).map((id, index) => parentage(ids[index], id))));
    button('Éventail')!.click();
    const element = fixture.nativeElement as HTMLElement;
    const drawn = () => [...element.querySelectorAll('[data-ancestor]')].map((place) => place.getAttribute('data-ancestor')).join('');
    await vi.waitFor(async () => {
      await fixture.whenStable();
      expect(drawn()).toBe('fedcba');
    });

    element.querySelector('[data-ancestor="a"]')!.dispatchEvent(new MouseEvent('click', { bubbles: true }));
    await fixture.whenStable();
    expect(title()).toBe('Personne Fictive a');
    expect(drawn()).toBe('fedcba');

    await search('Personne Fictive child');
    expect(drawn()).toBe('childfedcba');
    expect(TestBed.inject(Router).url).toBe('/?person=child');
  });

  describe('on the graph', () => {
    const element = () => fixture.nativeElement as HTMLElement;
    const control = (label: string) => element().querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`);

    async function openGraph() {
      await open(null);
      button('Graphe')!.click();
      await fixture.whenStable();
      button('Tout l’arbre')!.click();
      await vi.waitFor(async () => {
        await fixture.whenStable();
        expect(element().querySelector('[data-person="b"]')).not.toBeNull();
      });
    }

    async function choose(id: string) {
      element().querySelector(`[data-person="${id}"]`)!.dispatchEvent(new MouseEvent('click', { bubbles: true }));
      await fixture.whenStable();
    }

    it('draws the relatives of the reader, unfolds the others and centres on someone else', async () => {
      const ids = ['a', 'b', 'c', 'd', 'e', 'f'];
      const line = tree(ids.map((id) => person(id)), ids.slice(1).map((id, index) => parentage(ids[index], id)));
      await open('f', line);
      button('Graphe')!.click();
      const drawn = () => [...element().querySelectorAll('[data-person]')].map((card) => card.getAttribute('data-person')).sort().join('');
      await vi.waitFor(async () => {
        await fixture.whenStable();
        expect(drawn()).toBe('cdef');
      });

      element().querySelector('[data-branch="c"]')!.dispatchEvent(new MouseEvent('click', { bubbles: true }));
      await fixture.whenStable();
      expect(drawn()).toBe('bcdef');

      await choose('b');
      button('Centrer ici')!.click();
      await fixture.whenStable();
      expect(drawn()).toBe('abcd');

      await search('Personne Fictive f');
      expect(drawn()).toBe('cdef');

      control('Fermer la fiche')!.click();
      await fixture.whenStable();
      element().querySelector('[data-center="d"]')!.dispatchEvent(new MouseEvent('click', { bubbles: true }));
      await fixture.whenStable();
      expect(drawn()).toBe('abcdef');
      expect(title()).toBeUndefined();

      element().querySelector('[data-center="f"]')!.dispatchEvent(new MouseEvent('click', { bubbles: true }));
      await fixture.whenStable();

      button('Descendants')!.click();
      await fixture.whenStable();
      expect(drawn()).toBe('f');
    });

    describe('with an address to give to someone', () => {
      const ids = ['a', 'b', 'c', 'd', 'e', 'f'];
      const line = tree(ids.map((id) => person(id)), ids.slice(1).map((id, index) => parentage(ids[index], id)));
      const drawn = () => [...element().querySelectorAll('[data-person]')].map((card) => card.getAttribute('data-person')).sort().join('');

      async function openAt(url: string, personId: string | null = 'f') {
        await open(personId, line, url);
        button('Graphe')!.click();
        await vi.waitFor(async () => {
          await fixture.whenStable();
          expect(drawn()).not.toBe('');
        });
      }

      async function target(id: string) {
        element().querySelector(`[data-center="${id}"]`)!.dispatchEvent(new MouseEvent('click', { bubbles: true }));
        await fixture.whenStable();
      }

      it('names the person the graph is centred on, and leaves it alone until then', async () => {
        await openAt('/');
        expect(TestBed.inject(Router).url).toBe('/');

        await target('c');

        expect(TestBed.inject(Router).url).toBe('/?person=c');
      });

      it('opens on the person it names rather than on the reader', async () => {
        await openAt('/?person=a');

        expect(drawn()).toBe('abc');
        expect(element().querySelector('[role=alert]')).toBeNull();
      });

      it('goes back to the person before with the history', async () => {
        await openAt('/');
        TestBed.inject(Router).setUpLocationChangeListener();
        await target('c');
        await target('a');
        expect(drawn()).toBe('abc');

        TestBed.inject(Location).back();
        await vi.waitFor(async () => {
          await fixture.whenStable();
          expect(drawn()).toBe('abcde');
        });

        TestBed.inject(Location).back();
        await vi.waitFor(async () => {
          await fixture.whenStable();
          expect(drawn()).toBe('cdef');
        });
      });

      it('says that the person it names is not in this tree', async () => {
        await openAt('/?person=ailleurs');

        expect(element().querySelector('[role=alert]')?.textContent).toContain('n’est pas dans cet arbre');
        expect(drawn()).toBe('cdef');
      });
    });

    it('lays a record over it only once chosen, until it is closed', async () => {
      await openGraph();
      expect(title()).toBeUndefined();

      await choose('b');
      expect(title()).toBe('Personne Fictive b');

      control('Fermer la fiche')!.click();
      await fixture.whenStable();
      expect(title()).toBeUndefined();
    });

    it('closes the record, then leaves the full screen, with the Escape key', async () => {
      await openGraph();
      control('Plein écran')!.click();
      await choose('b');
      const escape = () => element().querySelector('[data-person="b"]')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));

      escape();
      await fixture.whenStable();
      expect(title()).toBeUndefined();
      expect(control('Quitter le plein écran')).not.toBeNull();

      escape();
      await fixture.whenStable();
      expect(control('Plein écran')).not.toBeNull();
    });
  });
});
