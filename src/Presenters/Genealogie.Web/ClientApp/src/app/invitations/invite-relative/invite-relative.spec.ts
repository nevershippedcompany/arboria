import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AppConfig } from '../../core/app-config';
import { person } from '../../genealogy/testing/fictive-tree';
import { SentInvitation } from '../invitations-api';
import { InviteRelative } from './invite-relative';

const address = 'https://api.test/api/invitations';

describe('InviteRelative', () => {
  let fixture: ComponentFixture<InviteRelative>;
  let http: HttpTestingController;

  const element = () => fixture.nativeElement as HTMLElement;
  const button = (label: string) => [...element().querySelectorAll('button')].find((item) => item.textContent?.trim() === label);
  const field = () => element().querySelector<HTMLInputElement>('#relative-email');
  const invitation: SentInvitation = {
    id: 'i', personId: 'a', personName: 'Personne Fictive a', email: 'ada@example.com', createdAt: '2026-12-21', isAccepted: false, url: 'https://app.test/invitation',
  };

  async function open(invitations: SentInvitation[] = []) {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), { provide: AppConfig, useValue: { apiUrl: 'https://api.test' } }],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(InviteRelative);
    fixture.componentRef.setInput('person', person('a'));
    fixture.detectChanges();
    http.expectOne(address).flush(invitations);
    await fixture.whenStable();
  }

  async function type(email: string) {
    button('Inviter')!.click();
    await fixture.whenStable();
    field()!.value = email;
    field()!.dispatchEvent(new Event('input'));
    await fixture.whenStable();
  }

  it('invites the person of the record, then tells it is waiting', async () => {
    await open();
    await type('ada@example.com');
    button('Envoyer l’invitation')!.click();
    await fixture.whenStable();

    const sent = http.expectOne({ method: 'POST', url: address });
    expect(sent.request.body).toEqual({ personId: 'a', email: 'ada@example.com' });
    sent.flush({ id: 'i' });
    http.expectOne({ method: 'POST', url: `${address}/i/email` }).flush(null);
    http.expectOne({ method: 'GET', url: address }).flush([invitation]);
    await fixture.whenStable();

    expect(element().textContent).toContain('Invitation en attente');
    expect(element().textContent).toContain('Email envoyé');
    expect(button('Inviter')).toBeUndefined();
  });

  it('keeps an invitation whose email could not leave, and says so', async () => {
    await open();
    await type('ada@example.com');
    button('Envoyer l’invitation')!.click();
    await fixture.whenStable();
    http.expectOne({ method: 'POST', url: address }).flush({ id: 'i' });
    http.expectOne({ method: 'POST', url: `${address}/i/email` })
      .flush({ code: 'invitation.email_unavailable' }, { status: 409, statusText: 'Conflict' });
    http.expectOne({ method: 'GET', url: address }).flush([invitation]);
    await fixture.whenStable();

    expect(element().textContent).toContain('Invitation en attente');
    expect(element().querySelector('[role=alert]')?.textContent).toContain('écrivez vous-même');
  });

  it('says why an invitation is refused and lets another address be typed', async () => {
    await open();
    await type('ada@example.com');
    button('Envoyer l’invitation')!.click();
    await fixture.whenStable();
    http.expectOne({ method: 'POST', url: address })
      .flush({ code: 'invitation.own_address' }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(element().querySelector('[role=alert]')?.textContent).toContain('votre propre compte');
    expect(field()).not.toBeNull();
  });

  it('forgets an address typed for someone when another record is opened', async () => {
    await open();
    await type('ada@example.com');

    fixture.componentRef.setInput('person', person('b'));
    await fixture.whenStable();
    expect(field()).toBeNull();

    button('Inviter')!.click();
    await fixture.whenStable();
    expect(field()!.value).toBe('');
  });

  it('tells who already has access', async () => {
    await open([{ ...invitation, isAccepted: true }]);

    expect(element().textContent).toContain('A accès à sa famille');
  });
});
