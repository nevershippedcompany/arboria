import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthStore } from '../../auth/auth.store';
import { ReceivedInvitationsStore } from '../../invitations/received-invitations.store';

/** The trees of relatives the account holder is invited to read. */
@Component({
  selector: 'app-family-trees',
  imports: [RouterLink],
  providers: [ReceivedInvitationsStore],
  templateUrl: './family-trees.html',
})
export class FamilyTrees {
  protected readonly store = inject(ReceivedInvitationsStore);
  protected readonly auth = inject(AuthStore);
}
