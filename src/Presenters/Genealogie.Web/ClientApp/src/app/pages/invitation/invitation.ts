import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

/** Where an invited relative arrives, usually without an account yet. It names nobody: anyone can open it. */
@Component({
  selector: 'app-invitation',
  imports: [RouterLink],
  template: `
    <main class="panel w-full max-w-md p-8">
      <h1 class="text-3xl font-extrabold tracking-tight">Vous êtes invité dans un arbre familial</h1>
      <p class="mt-3 text-muted">Un proche vous propose de voir votre famille dans son arbre. Utilisez l’adresse email à laquelle il vous a invité : c’est elle qui vous donne accès.</p>
      <div class="mt-6 flex flex-col gap-3">
        <a class="button mt-0 text-center" routerLink="/register" [queryParams]="next">Créer mon compte</a>
        <a class="button-link mt-0 text-center" routerLink="/login" [queryParams]="next">J’ai déjà un compte</a>
      </div>
    </main>
  `,
  host: { class: 'flex w-full justify-center' },
})
export class Invitation {
  protected readonly next = { returnUrl: '/family-trees' };
}
