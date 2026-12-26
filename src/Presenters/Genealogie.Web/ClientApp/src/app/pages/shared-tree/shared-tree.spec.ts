import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { authInterceptor } from '../../auth/auth.interceptor';
import { SESSION_STORAGE } from '../../auth/auth.store';
import { AppConfig } from '../../core/app-config';
import { person, tree } from '../../genealogy/testing/fictive-tree';
import { MemoryStorage } from '../../../testing/memory-storage';
import { SharedTree } from './shared-tree';

describe('SharedTree', () => {
  function openPage(url: string) {
    const storage = new MemoryStorage();
    storage.setItem('genealogie.session', JSON.stringify({ accessToken: 'mine', sessionKey: 'key', expiresAt: '2999-01-01', account: {} }));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'shared-tree', component: SharedTree }]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: AppConfig, useValue: { apiUrl: 'https://api.test' } },
        { provide: SESSION_STORAGE, useValue: storage },
      ],
    });
    return RouterTestingHarness.create(url);
  }

  const treeRequest = () => TestBed.inject(HttpTestingController).expectOne('https://api.test/api/shared/tree');

  it('reads the tree with the key of the link, even for a signed-in person', async () => {
    await openPage('/shared-tree#1.secret');

    const { request } = treeRequest();

    expect(request.headers.get('X-Share-Key')).toBe('1.secret');
    expect(request.headers.has('Authorization')).toBe(false);
  });

  it('never asks who the reader is, even when signed in', async () => {
    const page = await openPage('/shared-tree#1.secret');
    treeRequest().flush(tree([person('a')]));
    page.detectChanges();

    expect(page.routeNativeElement?.textContent).toContain('Personne Fictive a');
    expect(page.routeNativeElement?.textContent).not.toContain('C’est moi');
    TestBed.inject(HttpTestingController).expectNone('https://api.test/api/accounts/me/person');
  });

  it('starts over when another link is opened in the same tab', async () => {
    const page = await openPage('/shared-tree#1.secret');
    treeRequest();

    await page.navigateByUrl('/shared-tree#2.other');

    expect(treeRequest().request.headers.get('X-Share-Key')).toBe('2.other');
  });

  it('names the person centred on in the address without losing the key of the link', async () => {
    const page = await openPage('/shared-tree#1.secret');
    treeRequest().flush(tree([person('a'), person('b')]));
    page.detectChanges();
    const element = page.routeNativeElement!;
    const field = element.querySelector<HTMLInputElement>('#person-search')!;
    field.value = 'Fictive b';
    field.dispatchEvent(new Event('input'));
    page.detectChanges();

    [...element.querySelectorAll('button')].find((item) => item.textContent?.trim() === 'Personne Fictive b')!.click();
    await page.fixture.whenStable();

    expect(TestBed.inject(Router).url).toBe('/shared-tree?person=b#1.secret');
    TestBed.inject(HttpTestingController).expectNone('https://api.test/api/shared/tree');
  });

  it('says that a withdrawn link opens nothing any more', async () => {
    const page = await openPage('/shared-tree#1.secret');

    treeRequest().flush({ code: 'share_link.not_found' }, { status: 404, statusText: 'Not Found' });
    page.detectChanges();

    expect(page.routeNativeElement?.textContent).toContain('a été retiré');
  });

  it('asks for the whole link when its key is missing', async () => {
    const page = await openPage('/shared-tree');

    TestBed.inject(HttpTestingController).expectNone('https://api.test/api/shared/tree');
    expect(page.routeNativeElement?.textContent).toContain('incomplet');
  });
});
