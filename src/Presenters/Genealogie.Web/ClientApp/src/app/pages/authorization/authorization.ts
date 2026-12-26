import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthStore } from '../../auth/auth.store';
import { AuthorizationRequest } from '../../oauth/oauth.models';
import { AuthorizationStore } from '../../oauth/authorization.store';
import { assistantName } from '../../oauth/assistant-name';

/**
 * The page an assistant such as Claude or ChatGPT sends the holder to, to ask for access to their accounts (the authorization
 * endpoint of OAuth). The request comes in the query string.
 */
@Component({
  selector: 'app-authorization',
  imports: [RouterLink],
  providers: [AuthorizationStore],
  templateUrl: './authorization.html',
})
export class Authorization {
  protected readonly auth = inject(AuthStore);
  protected readonly authorization = inject(AuthorizationStore);

  readonly responseType = input<string>(undefined, { alias: 'response_type' });
  readonly clientId = input<string>(undefined, { alias: 'client_id' });
  readonly redirectUri = input<string>(undefined, { alias: 'redirect_uri' });
  readonly codeChallenge = input<string>(undefined, { alias: 'code_challenge' });
  readonly codeChallengeMethod = input<string>(undefined, { alias: 'code_challenge_method' });
  readonly state = input<string>();

  protected readonly request = computed<AuthorizationRequest | null>(() => {
    const [clientId, redirectUri, codeChallenge, codeChallengeMethod] = [
      this.clientId(),
      this.redirectUri(),
      this.codeChallenge(),
      this.codeChallengeMethod(),
    ];
    return this.responseType() === 'code' && clientId && redirectUri && codeChallenge && codeChallengeMethod
      ? { clientId, redirectUri, codeChallenge, codeChallengeMethod, state: this.state() ?? null }
      : null;
  });

  /** Where the holder will be sent back; the API alone decides whether the code may go there. */
  protected readonly destination = computed(() => {
    const redirectUri = this.request()?.redirectUri;
    return redirectUri && URL.canParse(redirectUri) ? new URL(redirectUri).hostname : null;
  });

  protected readonly assistant = computed(() => assistantName(this.destination() ?? ''));

  // Any program of the computer can listen there: the holder must know they started it themselves.
  protected readonly toThisComputer = computed(() => ['localhost', '127.0.0.1'].includes(this.destination() ?? ''));
}
