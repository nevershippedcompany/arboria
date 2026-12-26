import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { AppConfig } from '../core/app-config';
import { Commune } from './identification-api';

@Injectable({ providedIn: 'root' })
export class CommunesApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${inject(AppConfig).apiUrl}/api/communes`;

  search(text: string) {
    return this.http.get<Commune[]>(this.url, { params: { search: text } });
  }
}
