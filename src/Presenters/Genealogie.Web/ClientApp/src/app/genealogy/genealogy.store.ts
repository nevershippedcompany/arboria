import { computed, inject } from '@angular/core';
import { tapResponse } from '@ngrx/operators';
import { patchState, signalStore, withComputed, withHooks, withMethods, withState } from '@ngrx/signals';
import { rxMethod } from '@ngrx/signals/rxjs-interop';
import { pipe, switchMap, tap } from 'rxjs';
import { describeError } from '../core/error-messages';
import { Document, Tree } from './genealogy-api';
import { TREE_SOURCE } from './tree-source';

export const GenealogyStore = signalStore(
  withState({
    tree: null as Tree | null,
    loading: true,
    error: '',
    downloadError: '',
    selectedId: '',
  }),
  withComputed(({ tree, selectedId }) => ({
    selected: computed(() => {
      const people = tree()?.people ?? [];
      return people.find((person) => person.id === selectedId()) ?? people[0];
    }),
    peopleById: computed(() => new Map(tree()?.people.map((person) => [person.id, person]))),
    placesById: computed(() => new Map(tree()?.places.map((place) => [place.id, place]))),
    certaintiesByCode: computed(() => new Map(tree()?.certainties.map((certainty) => [certainty.code, certainty]))),
  })),
  withMethods((store, source = inject(TREE_SOURCE)) => ({
    select: (id: string) => patchState(store, { selectedId: id, downloadError: '' }),
    load: rxMethod<void>(
      pipe(
        tap(() => patchState(store, { loading: true, error: '' })),
        switchMap(() => source.tree().pipe(tapResponse({
          next: (tree) => patchState(store, { tree, loading: false }),
          error: (error) => patchState(store, { tree: null, error: `L’arbre est indisponible. ${describeError(error)}`, loading: false }),
        }))),
      ),
    ),
    download: rxMethod<Document>(
      pipe(
        tap(() => patchState(store, { downloadError: '' })),
        switchMap((document) => source.download(document.id).pipe(tapResponse({
          next: (blob) => save(blob, document.filename),
          error: () => patchState(store, { downloadError: 'Le téléchargement a échoué.' }),
        }))),
      ),
    ),
  })),
  withHooks({ onInit: (store) => store.load() }),
);

function save(blob: Blob, filename: string): void {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = filename;
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 10_000);
}
