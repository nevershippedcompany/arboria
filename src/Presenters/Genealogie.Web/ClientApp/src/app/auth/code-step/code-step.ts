import { Component, input, output, signal } from '@angular/core';
import { FormField, FormRoot, form, pattern, required } from '@angular/forms/signals';

/** Asks for the one-time code sent by email. */
@Component({
  selector: 'app-code-step',
  imports: [FormRoot, FormField],
  templateUrl: './code-step.html',
})
export class CodeStep {
  readonly email = input.required<string>();
  readonly verificationId = input<string>();
  readonly pending = input(false);
  readonly error = input<string | null>(null);

  readonly confirmed = output<string>();
  readonly restarted = output<void>();

  protected readonly codeForm = form(
    signal({ code: '' }),
    (path) => {
      required(path.code);
      pattern(path.code, /^\d{6}$/);
    },
    {
      submission: {
        action: async (codeForm) => {
          this.confirmed.emit(codeForm.code().value());
          return undefined;
        },
      },
    },
  );
}
