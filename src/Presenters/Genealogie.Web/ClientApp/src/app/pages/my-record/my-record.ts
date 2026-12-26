import { Component, inject, signal } from '@angular/core';
import { form, FormField, FormRoot, hidden, maxLength, required } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { AuthStore } from '../../auth/auth.store';
import { CommuneField } from '../../identification/commune-field/commune-field';
import { FirstRecordStore } from '../../identification/first-record.store';
import { Birthplace } from '../../identification/identification-api';

/** Whether the surname in use is the one at birth; someone adopted may not know, and nobody has to say. */
type SurnameAtBirth = 'same' | 'other' | 'unknown';

/** A new account holder says who they are: their record is the first of their tree. */
@Component({
  selector: 'app-my-record',
  imports: [CommuneField, FormField, FormRoot, RouterLink],
  providers: [FirstRecordStore],
  templateUrl: './my-record.html',
  host: { class: 'flex w-full justify-center' },
})
export class MyRecord {
  protected readonly store = inject(FirstRecordStore);
  private readonly account = inject(AuthStore).account();
  /** Accounts opened before the parts of the name were asked give them here. */
  protected readonly isNameKnown = Boolean(this.account?.givenName && this.account.surname);

  protected readonly recordForm = form(
    signal({
      givenName: this.account?.givenName ?? '',
      surnameInUse: this.account?.surname ?? '',
      isSurnameAtBirth: 'same' as SurnameAtBirth,
      surnameAtBirth: '',
      otherGivenNames: '',
      birthDate: '',
      birthplace: { wording: '', commune: null } as Birthplace,
    }),
    (path) => {
      required(path.givenName);
      maxLength(path.givenName, 49);
      required(path.surnameInUse);
      maxLength(path.surnameInUse, 49);
      hidden(path.surnameAtBirth, { when: ({ valueOf }) => valueOf(path.isSurnameAtBirth) !== 'other' });
      required(path.surnameAtBirth);
      maxLength(path.surnameAtBirth, 100);
      maxLength(path.otherGivenNames, 200);
    },
    {
      submission: {
        action: async (recordForm) => {
          const { isSurnameAtBirth, surnameAtBirth, birthDate, birthplace, ...names } = recordForm().value();
          this.store.start({
            ...names,
            surnameAtBirth: { same: names.surnameInUse, other: surnameAtBirth, unknown: null }[isSurnameAtBirth],
            birthDate: birthDate || null,
            birthplace: birthplace.wording.trim() ? birthplace : null,
          });
          return undefined;
        },
      },
    },
  );
}
