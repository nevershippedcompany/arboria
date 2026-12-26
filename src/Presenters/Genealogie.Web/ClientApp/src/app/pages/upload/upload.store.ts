import { inject } from '@angular/core';
import { tapResponse } from '@ngrx/operators';
import { patchState, signalStore, withMethods, withState } from '@ngrx/signals';
import { rxMethod } from '@ngrx/signals/rxjs-interop';
import { exhaustMap, from, pipe, switchMap, tap } from 'rxjs';
import { describeError } from '../../core/error-messages';
import { GenealogyApi, PendingTransfer } from '../../genealogy/genealogy-api';
import { CONVERT_PICTURE, prepareDocument } from '../../genealogy/prepare-document';

const initialState = {
  transfer: null as PendingTransfer | null,
  /** Why the ticket cannot be used, which leaves nothing to do on the page. */
  unusable: '',
  file: null as File | null,
  /** Whether the chosen picture was converted to be accepted. */
  isConverted: false,
  sending: false,
  sent: false,
  error: '',
};

/** One document sent with one ticket. */
export const UploadStore = signalStore(
  withState(initialState),
  withMethods((store, api = inject(GenealogyApi), convert = inject(CONVERT_PICTURE)) => ({
    load: rxMethod<string>(
      pipe(
        tap(() => patchState(store, initialState)),
        switchMap((ticket) => api.pendingTransfer(ticket).pipe(tapResponse({
          next: (transfer) => patchState(store, { transfer }),
          error: (error) => patchState(store, { unusable: describeError(error) }),
        }))),
      ),
    ),
    choose: rxMethod<File>(
      pipe(
        tap(() => patchState(store, { file: null, error: '' })),
        switchMap((chosen) => from(prepareDocument(chosen, store.transfer()!.maximumBytes, convert)).pipe(tapResponse({
          next: (file) => patchState(store, file.size > store.transfer()!.maximumBytes
            ? { error: 'Le fichier dépasse 8 Mo.' }
            : { file, isConverted: file !== chosen }),
          error: () => patchState(store, { error: 'Cette image ne peut pas être lue ici. Choisissez un JPEG, un PNG ou un PDF.' }),
        }))),
      ),
    ),
    send: rxMethod<string>(
      pipe(
        tap(() => patchState(store, { sending: true, error: '' })),
        exhaustMap((ticket) => api.upload(ticket, store.file()!).pipe(tapResponse({
          next: () => patchState(store, { sending: false, sent: true }),
          error: (error) => patchState(store, { sending: false, error: describeError(error) }),
        }))),
      ),
    ),
  })),
);
