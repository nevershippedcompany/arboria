import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { AuthStore } from '../../auth/auth.store';
import { AppConfig } from '../../core/app-config';
import { MyRecord } from './my-record';

const address = 'https://api.test/api/accounts/me/person';
const ville = { name: 'Ville-Fictive', within: 'Orne, France', officialCode: '61999', postalCodes: ['61990'], latitude: 48.7, longitude: -0.5 };

describe('MyRecord', () => {
  let fixture: ComponentFixture<MyRecord>;
  let http: HttpTestingController;

  async function open(account: object = { name: 'Ada Exemple', givenName: 'Ada', surname: 'Exemple' }) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: AppConfig, useValue: { apiUrl: 'https://api.test' } },
        { provide: AuthStore, useValue: { account: () => account } },
      ],
    });
    fixture = TestBed.createComponent(MyRecord);
    http = TestBed.inject(HttpTestingController);
    await fixture.whenStable();
  }

  const page = () => fixture.nativeElement as HTMLElement;

  async function type(id: string, value: string) {
    const field = page().querySelector<HTMLInputElement>(`#${id}`)!;
    field.value = value;
    field.dispatchEvent(new Event('input', { bubbles: true }));
    await fixture.whenStable();
  }

  async function answer(value: string) {
    page().querySelector<HTMLInputElement>(`[type=radio][value=${value}]`)!.click();
    await fixture.whenStable();
  }

  async function submit() {
    page().querySelector<HTMLButtonElement>('[type=submit]')!.click();
    await fixture.whenStable();
  }

  /** Waits for the pause after which the directory is asked. */
  async function propose(text: string) {
    await type('birthplace', text);
    await new Promise((resolve) => setTimeout(resolve, 300));
    return http.expectOne((request) => request.url === 'https://api.test/api/communes' && request.params.get('search') === text);
  }

  it('asks for nothing already given, and opens the tree once started', async () => {
    await open();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    expect(page().querySelector('#given-name')).toBeNull();

    await submit();
    const started = http.expectOne({ method: 'POST', url: address });
    expect(started.request.body).toEqual({
      givenName: 'Ada', surnameInUse: 'Exemple', surnameAtBirth: 'Exemple', otherGivenNames: '', birthDate: null, birthplace: null,
    });
    started.flush({ personId: 'a' });

    expect(navigate).toHaveBeenCalledWith('/');
  });

  it('needs the birth surname of someone who says it is another one', async () => {
    await open();
    await answer('other');
    await submit();
    http.expectNone(address);
    expect(page().textContent).toContain('Saisissez votre nom de naissance');

    await type('surname-at-birth', 'Fictive');
    await submit();
    expect(http.expectOne(address).request.body.surnameAtBirth).toBe('Fictive');
  });

  it('takes no birth surname from someone who does not know it', async () => {
    await open();
    await answer('unknown');
    await submit();

    expect(http.expectOne(address).request.body.surnameAtBirth).toBeNull();
  });

  it('asks an older account for the parts of its name', async () => {
    await open({ name: 'Ada', givenName: null, surname: null });
    await submit();
    http.expectNone(address);

    await type('given-name', 'Ada');
    await type('surname', 'Exemple');
    await submit();
    expect(http.expectOne(address).request.body).toMatchObject({ givenName: 'Ada', surnameInUse: 'Exemple' });
  });

  it('proposes communes for a postal code, and forgets the one picked when the text changes', async () => {
    await open();
    (await propose('61990')).flush([ville]);
    await fixture.whenStable();
    page().querySelector<HTMLElement>('[role=option]')!.click();
    await fixture.whenStable();
    expect(page().querySelector<HTMLInputElement>('#birthplace')!.value).toBe('Ville-Fictive, Orne, France');

    await submit();
    const refused = http.expectOne(address);
    expect(refused.request.body.birthplace.commune).toEqual(ville);
    refused.flush({ code: 'identification.invalid_birth_date' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();
    expect(page().querySelector('[role=alert]')!.textContent).toContain('Vérifiez la date');

    (await propose('Turin, Italie')).flush([]);
    await fixture.whenStable();
    expect(page().textContent).toContain('Aucune commune trouvée');
    await submit();
    expect(http.expectOne(address).request.body.birthplace).toEqual({ wording: 'Turin, Italie', commune: null });
  });

  it('picks a commune with the keyboard without sending the form', async () => {
    await open();
    (await propose('ville')).flush([ville, { ...ville, name: 'Villette-Fictive', officialCode: '61998' }]);
    await fixture.whenStable();
    const field = page().querySelector<HTMLInputElement>('#birthplace')!;

    for (const key of ['ArrowDown', 'ArrowDown', 'Enter']) {
      const press = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true });
      field.dispatchEvent(press);
      await fixture.whenStable();
      expect(press.defaultPrevented).toBe(true);
    }

    expect(field.value).toBe('Villette-Fictive, Orne, France');
  });

  it('keeps what is typed when the directory is unavailable', async () => {
    await open();
    (await propose('ville')).flush(null, { status: 500, statusText: 'Error' });
    await fixture.whenStable();

    expect(page().textContent).toContain('La recherche est indisponible');
  });
});
