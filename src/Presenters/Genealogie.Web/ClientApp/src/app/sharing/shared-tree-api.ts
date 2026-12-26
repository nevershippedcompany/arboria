import { HttpClient, HttpContext } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { WITHOUT_ACCESS_TOKEN } from '../auth/auth-api';
import { AppConfig } from '../core/app-config';
import { Tree } from '../genealogy/genealogy-api';
import { TreeSource } from '../genealogy/tree-source';

/** Reads the tree with the key of the share link the page was opened with, whoever is signed in. */
@Injectable()
export class SharedTreeApi implements TreeSource {
  private readonly http = inject(HttpClient);
  private readonly base = `${inject(AppConfig).apiUrl}/api/shared`;
  private readonly route = inject(ActivatedRoute);

  tree() {
    return this.http.get<Tree>(`${this.base}/tree`, this.withKey());
  }

  download(id: string) {
    return this.http.get(`${this.base}/documents/${encodeURIComponent(id)}`, { ...this.withKey(), responseType: 'blob' });
  }

  private withKey() {
    return {
      headers: { 'X-Share-Key': this.route.snapshot.fragment ?? '' },
      context: new HttpContext().set(WITHOUT_ACCESS_TOKEN, true),
    };
  }
}
