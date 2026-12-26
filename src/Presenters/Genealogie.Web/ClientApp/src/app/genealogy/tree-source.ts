import { inject, InjectionToken } from '@angular/core';
import { Observable } from 'rxjs';
import { GenealogyApi, Tree } from './genealogy-api';

/** Where the tree shown on a page comes from: the account of the person, unless the page provides another one. */
export interface TreeSource {
  tree(): Observable<Tree>;
  download(id: string): Observable<Blob>;
}

export const TREE_SOURCE = new InjectionToken<TreeSource>('TREE_SOURCE', {
  providedIn: 'root',
  factory: () => inject(GenealogyApi),
});
