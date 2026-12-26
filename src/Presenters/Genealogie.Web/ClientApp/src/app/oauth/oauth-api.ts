import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AppConfig } from '../core/app-config';
import { Authorization, AuthorizationRequest } from './oauth.models';

@Injectable({ providedIn: 'root' })
export class OAuthApi {
  private readonly http = inject(HttpClient);
  private readonly config = inject(AppConfig);

  /** Agrees to the request on behalf of the signed-in holder; the API checks where the code may be sent. */
  authorize(request: AuthorizationRequest): Observable<Authorization> {
    return this.http.post<Authorization>(`${this.config.apiUrl}/api/oauth/authorizations`, request);
  }
}
