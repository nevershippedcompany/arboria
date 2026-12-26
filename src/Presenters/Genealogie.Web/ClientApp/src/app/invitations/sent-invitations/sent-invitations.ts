import { Component, inject, signal } from '@angular/core';
import { SentInvitation } from '../invitations-api';
import { SentInvitationsStore } from '../sent-invitations.store';

/** The relatives invited to the tree: whom to write to, who accepted, and where to close it to them. */
@Component({
  selector: 'app-sent-invitations',
  providers: [SentInvitationsStore],
  templateUrl: './sent-invitations.html',
  host: { class: 'block' },
})
export class SentInvitations {
  protected readonly store = inject(SentInvitationsStore);
  /** The invitation whose withdrawal waits for a confirmation. */
  protected readonly withdrawing = signal('');

  /** A message ready to send from the holder's own mailbox, for when the email of the application is not enough. */
  protected messageTo({ email, url }: SentInvitation): string {
    const subject = 'Notre arbre généalogique';
    const body = `Bonjour,\n\nJe t’invite à voir notre famille dans mon arbre généalogique :\n${url}\n\n`
      + `Connecte-toi ou crée un compte avec cette adresse : ${email}\n`;
    return `mailto:${encodeURIComponent(email)}?subject=${encodeURIComponent(subject)}&body=${encodeURIComponent(body)}`;
  }

  protected withdraw(id: string): void {
    this.withdrawing.set('');
    this.store.withdraw(id);
  }
}
