import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { AppConfig } from '../core/app-config';

/** An invitation the account holder made to a person of their tree. */
export interface SentInvitation {
  id: string;
  personId: string;
  personName: string;
  email: string;
  createdAt: string;
  isAccepted: boolean;
  /** The page to send the relative to. */
  url: string;
}

/** An invitation made to the email address of the account holder. */
export interface ReceivedInvitation {
  id: string;
  inviterName: string;
  personId: string;
  personName: string;
  isAccepted: boolean;
}

@Injectable({ providedIn: 'root' })
export class InvitationsApi {
  private readonly http = inject(HttpClient);
  private readonly sentUrl = `${inject(AppConfig).apiUrl}/api/invitations`;
  private readonly receivedUrl = `${inject(AppConfig).apiUrl}/api/received-invitations`;

  sent() {
    return this.http.get<SentInvitation[]>(this.sentUrl);
  }

  invite(personId: string, email: string) {
    return this.http.post<{ id: string }>(this.sentUrl, { personId, email });
  }

  /** Has the invitation emailed to the relative, for the first time or again. */
  sendEmail(id: string) {
    return this.http.post<void>(`${this.sentUrl}/${encodeURIComponent(id)}/email`, null);
  }

  withdraw(id: string) {
    return this.http.delete<void>(`${this.sentUrl}/${encodeURIComponent(id)}`);
  }

  received() {
    return this.http.get<ReceivedInvitation[]>(this.receivedUrl);
  }

  accept(id: string) {
    return this.http.put<void>(`${this.receivedUrl}/${encodeURIComponent(id)}/acceptance`, null);
  }
}
