/** An OAuth authorization request, as an assistant such as Claude or ChatGPT sends it to the authorization page. */
export interface AuthorizationRequest {
  clientId: string;
  redirectUri: string;
  codeChallenge: string;
  codeChallengeMethod: string;
  state: string | null;
}

/** Where to send the browser once the holder agreed: back to the client, with the authorization code. */
export interface Authorization {
  redirectUrl: string;
}
