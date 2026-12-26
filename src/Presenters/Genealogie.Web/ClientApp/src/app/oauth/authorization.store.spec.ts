import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Observable, of, throwError } from 'rxjs';
import { OAuthApi } from './oauth-api';
import { Authorization, AuthorizationRequest } from './oauth.models';
import { AuthorizationStore, LEAVE_FOR } from './authorization.store';

const request: AuthorizationRequest = {
  clientId: 'claude',
  redirectUri: 'https://claude.ai/api/mcp/auth_callback',
  codeChallenge: 'challenge',
  codeChallengeMethod: 'S256',
  state: 'state-1',
};

class FakeOAuthApi {
  failure: HttpErrorResponse | null = null;
  readonly requests: AuthorizationRequest[] = [];

  authorize(sent: AuthorizationRequest): Observable<Authorization> {
    this.requests.push(sent);
    return this.failure
      ? throwError(() => this.failure)
      : of({ redirectUrl: `${sent.redirectUri}?code=code-1&state=${sent.state}` });
  }
}

describe('AuthorizationStore', () => {
  let api: FakeOAuthApi;
  let left: string[];

  function createStore() {
    TestBed.configureTestingModule({
      providers: [
        AuthorizationStore,
        { provide: OAuthApi, useValue: api },
        { provide: LEAVE_FOR, useValue: (url: string) => left.push(url) },
      ],
    });
    return TestBed.inject(AuthorizationStore);
  }

  beforeEach(() => {
    api = new FakeOAuthApi();
    left = [];
  });

  it('sends the holder back to the client with the code once they agree', () => {
    const store = createStore();

    store.authorize(request);

    expect(api.requests).toEqual([request]);
    expect(left).toEqual(['https://claude.ai/api/mcp/auth_callback?code=code-1&state=state-1']);
  });

  it('explains why the authorization was refused by the API', () => {
    api.failure = new HttpErrorResponse({ status: 400, error: { code: 'oauth.invalid_redirect_uri' } });
    const store = createStore();

    store.authorize(request);

    expect(left).toEqual([]);
    expect(store.pending()).toBe(false);
    expect(store.error()).toContain('ChatGPT');
  });

  it('sends nothing when the holder refuses', () => {
    const store = createStore();

    store.refuse();

    expect(store.refused()).toBe(true);
    expect(api.requests).toEqual([]);
  });
});
