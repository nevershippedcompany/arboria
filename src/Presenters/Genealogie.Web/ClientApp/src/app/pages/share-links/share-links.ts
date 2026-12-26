import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormField, FormRoot, form, maxLength, required } from '@angular/forms/signals';
import { SentInvitations } from '../../invitations/sent-invitations/sent-invitations';
import { ShareLinksStore } from '../../sharing/share-links.store';

/** Where an account holder opens their tree to other people, for reading, and closes it again. */
@Component({
  selector: 'app-share-links',
  imports: [DatePipe, FormField, FormRoot, SentInvitations],
  providers: [ShareLinksStore],
  templateUrl: './share-links.html',
})
export class ShareLinks {
  protected readonly store = inject(ShareLinksStore);
  /** The address last copied, so that a new link does not look copied already. */
  protected readonly copied = signal('');
  /** The link whose withdrawal waits for a confirmation. */
  protected readonly withdrawing = signal('');

  private readonly model = signal({ label: '' });
  protected readonly linkForm = form(
    this.model,
    (path) => {
      required(path.label);
      maxLength(path.label, 100);
    },
    {
      submission: {
        action: async (linkForm) => {
          this.store.create(linkForm().value().label);
          linkForm().reset({ label: '' });
          return undefined;
        },
      },
    },
  );

  protected async copy(url: string, field: HTMLInputElement): Promise<void> {
    try {
      await navigator.clipboard.writeText(url);
      this.copied.set(url);
    } catch {
      // Without access to the clipboard, the address is left selected for the person to copy.
      field.select();
    }
  }

  protected revoke(id: string): void {
    this.withdrawing.set('');
    this.store.revoke(id);
  }
}
