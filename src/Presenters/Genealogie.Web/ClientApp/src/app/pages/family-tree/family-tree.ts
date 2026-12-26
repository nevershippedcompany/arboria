import { Component, computed, inject } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { TREE_SOURCE } from '../../genealogy/tree-source';
import { FamilyTreeApi } from '../../invitations/family-tree-api';
import { ReceivedInvitationsStore } from '../../invitations/received-invitations.store';
import { Home } from '../home/home';

/** The part of a relative's tree about the family of the account holder, opened on their own record. */
@Component({
  selector: 'app-family-tree',
  imports: [Home],
  providers: [ReceivedInvitationsStore, { provide: TREE_SOURCE, useClass: FamilyTreeApi }],
  template: `<app-home [isShared]="true" [readerId]="readerId()" />`,
})
export class FamilyTree {
  private readonly invitationId = inject(ActivatedRoute).snapshot.paramMap.get('invitationId');
  private readonly received = inject(ReceivedInvitationsStore);
  protected readonly readerId = computed(() =>
    this.received.invitations()?.find((invitation) => invitation.id === this.invitationId)?.personId ?? '');
}
