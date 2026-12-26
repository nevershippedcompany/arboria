import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AppConfig } from '../../core/app-config';
import { SentInvitations } from './sent-invitations';

const address = 'https://api.test/api/invitations';

describe('SentInvitations', () => {
  it('prepares the message to a relative and withdraws their invitation once confirmed', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: AppConfig, useValue: { apiUrl: 'https://api.test' } }],
    });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(SentInvitations);
    const element = fixture.nativeElement as HTMLElement;
    const button = (label: string) => [...element.querySelectorAll('button')].find((item) => item.textContent?.trim() === label)!;
    fixture.detectChanges();
    http.expectOne(address).flush([{
      id: 'i', personId: 'a', personName: 'Ada Fictive', email: 'ada@example.com', createdAt: '2026-12-21', isAccepted: false, url: 'https://app.test/invitation',
    }]);
    await fixture.whenStable();

    const message = new URL(element.querySelector('a')!.href);
    expect(decodeURIComponent(message.pathname)).toBe('ada@example.com');
    expect(message.searchParams.get('body')).toContain('https://app.test/invitation');

    button('Renvoyer l’email').click();
    http.expectOne({ method: 'POST', url: `${address}/i/email` })
      .flush({ code: 'invitation.too_many_emails' }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();
    expect(element.querySelector('[role=alert]')?.textContent).toContain('10 envois');
    button('Renvoyer l’email').click();
    http.expectOne({ method: 'POST', url: `${address}/i/email` }).flush(null);
    await fixture.whenStable();
    expect(element.textContent).toContain('Email envoyé');

    button('Retirer').click();
    await fixture.whenStable();
    button('Confirmer le retrait').click();
    http.expectOne({ method: 'DELETE', url: `${address}/i` }).flush(null);
    await fixture.whenStable();
    expect(element.textContent).toContain('Personne n’est invité');
  });
});
