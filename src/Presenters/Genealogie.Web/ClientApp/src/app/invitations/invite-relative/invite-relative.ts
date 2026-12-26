import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { email, form, FormField, FormRoot, required } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { UserPlus } from 'lucide';
import { Icon } from '../../core/icon';
import { Person } from '../../genealogy/genealogy-api';
import { SentInvitationsStore } from '../sent-invitations.store';

/** On the record of a living person, lets the account holder invite them, or tells how their invitation stands. */
@Component({
  selector: 'app-invite-relative',
  imports: [FormField, FormRoot, Icon, RouterLink],
  providers: [SentInvitationsStore],
  templateUrl: './invite-relative.html',
  host: { class: 'block' },
})
export class InviteRelative {
  readonly person = input.required<Person>();

  protected readonly store = inject(SentInvitationsStore);
  protected readonly icons = { UserPlus };
  protected readonly isAsking = signal(false);
  protected readonly invitation = computed(() =>
    this.store.invitations()?.find((invitation) => invitation.personId === this.person().id));

  protected readonly addressForm = form(
    signal({ email: '' }),
    (path) => {
      required(path.email);
      email(path.email);
    },
    {
      submission: {
        action: async (addressForm) => {
          this.store.invite({ personId: this.person().id, email: addressForm.email().value() });
          return undefined;
        },
      },
    },
  );

  constructor() {
    // An address typed for someone must never be sent for the next record opened.
    effect(() => {
      this.person().id;
      untracked(() => this.stopAsking());
    });
  }

  protected stopAsking(): void {
    this.isAsking.set(false);
    this.addressForm().reset({ email: '' });
    this.store.clearError();
  }
}
