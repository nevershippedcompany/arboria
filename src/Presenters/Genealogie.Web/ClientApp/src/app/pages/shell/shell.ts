import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthStore } from '../../auth/auth.store';
import { Brand } from '../../core/brand';
import { PageFiltersStore } from '../../core/page-filters.store';

/** The frame of every page of a signed-in person. */
@Component({
  selector: 'app-shell',
  imports: [Brand, RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './shell.html',
  providers: [PageFiltersStore],
  host: { class: 'w-full max-w-5xl pb-12' },
})
export class Shell {
  protected readonly auth = inject(AuthStore);
  /** A page is found back as it was left, with its filters. */
  protected readonly filters = inject(PageFiltersStore);

  constructor() {
    this.auth.refreshAccount();
  }
}
