import { HttpClient, HttpContext, HttpContextToken } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AppConfig } from '../core/app-config';
import { Account, Registration, Session, Verification } from './auth.models';

/** Marks a request the access token must not be added to, such as the renewal of an expired one. */
export const WITHOUT_ACCESS_TOKEN = new HttpContextToken<boolean>(() => false);

const withoutAccessToken = () => ({ context: new HttpContext().set(WITHOUT_ACCESS_TOKEN, true) });

@Injectable({ providedIn: 'root' })
export class AuthApi {
  private readonly http = inject(HttpClient);
  private readonly config = inject(AppConfig);

  requestRegistration({ email, givenName, surname }: Registration): Observable<Verification> {
    return this.http.post<Verification>(this.url('/api/registrations'), { email, givenName, surname });
  }

  completeRegistration(verificationId: string, code: string): Observable<Session> {
    return this.http.post<Session>(this.url(`/api/registrations/${verificationId}/confirmation`), { code });
  }

  requestLogin(email: string): Observable<Verification> {
    return this.http.post<Verification>(this.url('/api/logins'), { email });
  }

  completeLogin(verificationId: string, code: string): Observable<Session> {
    return this.http.post<Session>(this.url(`/api/logins/${verificationId}/confirmation`), { code });
  }

  renewSession(sessionKey: string): Observable<Session> {
    return this.http.post<Session>(this.url('/api/sessions/renewal'), { sessionKey }, withoutAccessToken());
  }

  closeSession(sessionKey: string): Observable<void> {
    return this.http.post<void>(this.url('/api/sessions/closure'), { sessionKey }, withoutAccessToken());
  }

  currentAccount(): Observable<Account> {
    return this.http.get<Account>(this.url('/api/accounts/me'));
  }

  private url(path: string): string {
    return `${this.config.apiUrl}${path}`;
  }
}
