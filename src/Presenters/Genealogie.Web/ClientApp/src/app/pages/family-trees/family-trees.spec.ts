import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthStore } from '../../auth/auth.store';
import { AppConfig } from '../../core/app-config';
import { FamilyTrees } from './family-trees';

const address = 'https://api.test/api/received-invitations';

describe('FamilyTrees', () => {
  let fixture: ComponentFixture<FamilyTrees>;
  let http: HttpTestingController;
  const element = () => fixture.nativeElement as HTMLElement;

  async function open(invitations: unknown[]) {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: AppConfig, useValue: { apiUrl: 'https://api.test' } },
        { provide: AuthStore, useValue: { account: () => ({ email: 'grace@example.com' }) } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(FamilyTrees);
    fixture.detectChanges();
    http.expectOne(address).flush(invitations);
    await fixture.whenStable();
  }

  it('opens a tree once its invitation is accepted', async () => {
    await open([{ id: 'i', inviterName: 'Ada', personId: 'a', personName: 'Grace Fictive', isAccepted: false }]);
    expect(element().querySelector('a')).toBeNull();

    element().querySelector('button')!.click();
    http.expectOne({ method: 'PUT', url: `${address}/i/acceptance` }).flush(null);
    await fixture.whenStable();

    expect(element().querySelector('a')!.getAttribute('href')).toBe('/family-trees/i');
  });

  it('names the address looked for when nobody invited it', async () => {
    await open([]);

    expect(element().textContent).toContain('grace@example.com');
  });
});
