import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { EMPTY } from 'rxjs';
import { AppConfig } from '../core/app-config';
import { Tree } from '../genealogy/genealogy-api';
import { TreeSource } from '../genealogy/tree-source';

/** Reads the tree of a relative through the accepted invitation the address names. */
@Injectable()
export class FamilyTreeApi implements TreeSource {
  private readonly http = inject(HttpClient);
  private readonly base = `${inject(AppConfig).apiUrl}/api/received-invitations`;
  private readonly route = inject(ActivatedRoute);

  tree() {
    return this.http.get<Tree>(`${this.base}/${encodeURIComponent(this.route.snapshot.paramMap.get('invitationId') ?? '')}/tree`);
  }

  /** Such a tree comes without documents: there is never one to download. */
  download() {
    return EMPTY;
  }
}
