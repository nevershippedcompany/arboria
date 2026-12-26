export interface Account {
  id: string;
  email: string;
  name: string;
  /** The parts of the name, unknown for an account opened before they were asked. */
  givenName?: string | null;
  surname?: string | null;
}

/** What someone gives to open an account. */
export interface Registration {
  givenName: string;
  surname: string;
  email: string;
}

export interface Session {
  accessToken: string;
  /** When the access token expires; the session key then renews the session for a new one. */
  expiresAt: string;
  sessionKey: string;
  account: Account;
}

export interface Verification {
  verificationId: string;
}
