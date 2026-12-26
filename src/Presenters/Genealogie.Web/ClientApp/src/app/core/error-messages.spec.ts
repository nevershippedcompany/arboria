import { HttpErrorResponse } from '@angular/common/http';
import { describeError } from './error-messages';

describe('describeError', () => {
  it('explains a business failure from its code', () => {
    const error = new HttpErrorResponse({ status: 400, error: { code: 'verification.wrong_code' } });

    expect(describeError(error)).toBe("Ce code n'est pas le bon.");
  });


  it('explains that too many requests were made', () => {
    expect(describeError(new HttpErrorResponse({ status: 429 }))).toContain('Trop de demandes');
  });

  it('explains that the server cannot be reached', () => {
    expect(describeError(new HttpErrorResponse({ status: 0 }))).toContain('injoignable');
  });

  it('falls back to a generic message for an unknown failure', () => {
    const error = new HttpErrorResponse({ status: 500, error: { code: 'something.else' } });

    expect(describeError(error)).toBe('Une erreur inattendue est survenue.');
  });
});
