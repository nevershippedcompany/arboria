import { Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { TREE_SOURCE } from '../../genealogy/tree-source';
import { SharedTreeApi } from '../../sharing/shared-tree-api';
import { Home } from '../home/home';

/** The tree as opened by a share link, whose key follows the # of the address. */
@Component({
  selector: 'app-shared-tree',
  imports: [Home],
  providers: [{ provide: TREE_SOURCE, useClass: SharedTreeApi }],
  template: `
    <!-- Another link opened in the same tab only changes the key: tracking it starts the page over. -->
    @for (key of keys(); track key) {
      <app-home [isShared]="true" />
    } @empty {
      <p role="alert" class="panel p-6">Ce lien de partage est incomplet. Copiez-le en entier, ou demandez-en un nouveau.</p>
    }
  `,
  host: { class: 'w-full max-w-5xl pt-4 pb-12' },
})
export class SharedTree {
  private readonly key = toSignal(inject(ActivatedRoute).fragment);
  protected readonly keys = computed(() => [this.key()].filter(Boolean));
}
