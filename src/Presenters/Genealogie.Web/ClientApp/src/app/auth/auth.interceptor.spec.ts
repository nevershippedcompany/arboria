import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { MemoryStorage } from '../../testing/memory-storage';
import { AppConfig } from '../core/app-config';
import { authInterceptor } from './auth.interceptor';
import { Session } from './auth.models';
import { SESSION_STORAGE } from './auth.store';

const apiUrl = 'https://api.example.com';
const account = { id: '1', email: 'ada@example.com', name: 'Ada' };
const inAnHour = () => new Date(Date.now() + 3_600_000).toISOString();
const session: Session = { accessToken: 'token', expiresAt: inAnHour(), sessionKey: 'key-1', account };
const renewed: Session = { ...session, accessToken: 'renewed-token', sessionKey: 'key-2' };

describe('authInterceptor', () => {
  let storage: MemoryStorage;

  function setUp() {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: AppConfig, useValue: { apiUrl } },
        { provide: SESSION_STORAGE, useValue: storage },
      ],
    });
    return { http: TestBed.inject(HttpClient), backend: TestBed.inject(HttpTestingController) };
  }

  beforeEach(() => {
    storage = new MemoryStorage();
  });

  it('sends the access token to the API', () => {
    storage.setItem('genealogie.session', JSON.stringify(session));
    const { http, backend } = setUp();

    http.get(`${apiUrl}/api/accounts/me`).subscribe();

    expect(backend.expectOne(`${apiUrl}/api/accounts/me`).request.headers.get('Authorization')).toBe('Bearer token');
  });

  it('renews an expired access token before sending the request', () => {
    storage.setItem('genealogie.session', JSON.stringify({ ...session, expiresAt: '2020-01-01T00:00:00Z' }));
    const { http, backend } = setUp();

    http.get(`${apiUrl}/api/accounts/me`).subscribe();

    const renewal = backend.expectOne(`${apiUrl}/api/sessions/renewal`);
    expect(renewal.request.headers.has('Authorization')).toBe(false);
    expect(renewal.request.body).toEqual({ sessionKey: 'key-1' });
    renewal.flush(renewed);
    expect(backend.expectOne(`${apiUrl}/api/accounts/me`).request.headers.get('Authorization')).toBe(
      'Bearer renewed-token',
    );
  });

  it('renews the session and sends the request again when the access token is refused', () => {
    storage.setItem('genealogie.session', JSON.stringify(session));
    const { http, backend } = setUp();
    let answer: unknown;

    http.get(`${apiUrl}/api/accounts/me`).subscribe((value) => (answer = value));
    backend.expectOne(`${apiUrl}/api/accounts/me`).flush(null, { status: 401, statusText: 'Unauthorized' });
    backend.expectOne(`${apiUrl}/api/sessions/renewal`).flush(renewed);
    backend.expectOne(`${apiUrl}/api/accounts/me`).flush(account);

    expect(answer).toEqual(account);
  });

  it('sends nothing more once the session can no longer be renewed', () => {
    storage.setItem('genealogie.session', JSON.stringify(session));
    const { http, backend } = setUp();
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    let failed = false;

    http.get(`${apiUrl}/api/accounts/me`).subscribe({ error: () => (failed = true) });
    backend.expectOne(`${apiUrl}/api/accounts/me`).flush(null, { status: 401, statusText: 'Unauthorized' });
    backend
      .expectOne(`${apiUrl}/api/sessions/renewal`)
      .flush({ code: 'session.ended' }, { status: 401, statusText: 'Unauthorized' });

    expect(failed).toBe(true);
    expect(storage.length).toBe(0);
    backend.verify();
  });
});
