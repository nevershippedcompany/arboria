import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { AppConfig } from '../core/app-config';

export interface ShareLink {
  id: string;
  label: string;
  createdAt: string;
}

export interface CreatedShareLink {
  link: ShareLink;
  /** The address to give away, which the API never shows again. */
  url: string;
}

@Injectable({ providedIn: 'root' })
export class ShareLinksApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${inject(AppConfig).apiUrl}/api/share-links`;

  list() {
    return this.http.get<ShareLink[]>(this.url);
  }

  create(label: string) {
    return this.http.post<CreatedShareLink>(this.url, { label });
  }

  revoke(id: string) {
    return this.http.delete<void>(`${this.url}/${encodeURIComponent(id)}`);
  }
}
