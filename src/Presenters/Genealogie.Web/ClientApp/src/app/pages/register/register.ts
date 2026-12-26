import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { FormField, FormRoot, email, form, maxLength, required } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { AuthStore } from '../../auth/auth.store';
import { CodeStep } from '../../auth/code-step/code-step';

/** Both names, and the space between them, fit in the 100 characters of the name of an account. */
const MAXIMUM_LENGTH = 49;

@Component({
  selector: 'app-register',
  imports: [FormRoot, FormField, RouterLink, CodeStep],
  templateUrl: './register.html',
})
export class Register implements OnInit {
  protected readonly auth = inject(AuthStore);
  /** The page to open once registered, such as the authorization page of an assistant. */
  readonly returnUrl = input<string>();
  protected readonly awaitingCode = computed(() => this.auth.verification()?.flow === 'registration');

  protected readonly registrationForm = form(
    signal({ givenName: '', surname: '', email: '' }),
    (path) => {
      required(path.givenName);
      maxLength(path.givenName, MAXIMUM_LENGTH);
      required(path.surname);
      maxLength(path.surname, MAXIMUM_LENGTH);
      required(path.email);
      email(path.email);
    },
    {
      submission: {
        action: async (registrationForm) => {
          this.auth.requestRegistration(registrationForm().value());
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
  }
}
