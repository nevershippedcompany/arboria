import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { AppConfig } from '../../core/app-config';
import { person, tree } from '../../genealogy/testing/fictive-tree';
import { FamilyTree } from './family-tree';

const address = 'https://api.test/api/received-invitations';

describe('FamilyTree', () => {
  it('opens on the record of the reader, who can change nothing', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'family-trees/:invitationId', component: FamilyTree }]),
        provideHttpClient(), provideHttpClientTesting(),
        { provide: AppConfig, useValue: { apiUrl: 'https://api.test' } },
      ],
    });
    const page = await RouterTestingHarness.create('/family-trees/i');
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(`${address}/i/tree`).flush(tree([person('a'), person('b')]));
    http.expectOne(address).flush([{ id: 'i', inviterName: 'Ada', personId: 'b', personName: 'Personne Fictive b', isAccepted: true }]);
    await page.fixture.whenStable();
    const element = page.routeNativeElement!;
    [...element.querySelectorAll('button')].find((item) => item.textContent?.trim() === 'Liste')!.click();
    await page.fixture.whenStable();

    expect(element.querySelector('#person-title')?.textContent).toBe('Personne Fictive b');
    expect(element.textContent).toContain('C’est vous');
    expect(element.textContent).not.toContain('Ce n’est pas moi');
    expect(element.textContent).not.toContain('Inviter');
    http.expectNone('https://api.test/api/accounts/me/person');
  });
});
