import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { FormField, FormRoot, email, form, required } from '@angular/forms/signals';
import { Router, RouterLink } from '@angular/router';
import { AuthStore } from '../../auth/auth.store';
import { CodeStep } from '../../auth/code-step/code-step';

@Component({
  selector: 'app-login',
  imports: [FormRoot, FormField, RouterLink, CodeStep],
  templateUrl: './login.html',
})
export class Login implements OnInit {
  protected readonly auth = inject(AuthStore);
  private readonly router = inject(Router);

  /** A login link carries the address, the login it was sent for and its code in the query string. */
  readonly email = input<string>();
  readonly verification = input<string>();
  readonly code = input<string>();
  /** The page to open once signed in, such as the authorization page of an assistant. */
  readonly returnUrl = input<string>();
  protected readonly awaitingCode = computed(() => this.auth.verification()?.flow === 'login');

  protected readonly loginForm = form(
    signal({ email: '' }),
    (path) => {
      required(path.email);
      email(path.email);
    },
    {
      submission: {
        action: async (loginForm) => {
          this.auth.requestLogin(loginForm.email().value());
          return undefined;
        },
      },
    },
  );

  constructor() {
    this.auth.restart();
  }

  ngOnInit(): void {
    this.auth.returnAfterSignIn(this.returnUrl());
    const [email, verificationId, code] = [this.email(), this.verification(), this.code()];
    if (email && verificationId && code) {
      // The code is single use: it is removed from the address so that it stays out of the history.
      void this.router.navigate([], { queryParams: {}, replaceUrl: true });
      this.auth.signInWithLink({ email, verificationId, code });
    }
  }
}
