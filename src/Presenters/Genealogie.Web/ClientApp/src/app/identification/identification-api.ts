import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { AppConfig } from '../core/app-config';

/** A commune of today, as the directory of the administration knows it. */
export interface Commune {
  name: string;
  within: string;
  officialCode: string;
  postalCodes: string[];
  latitude: number | null;
  longitude: number | null;
}

/** Where someone was born: a commune picked in the directory, or else what they typed. */
export interface Birthplace {
  wording: string;
  commune: Commune | null;
}

/** What an account holder says of themselves to start their tree. */
export interface FirstRecord {
  givenName: string;
  otherGivenNames: string;
  surnameInUse: string;
  /** Null when they do not know it, or would rather not say. */
  surnameAtBirth: string | null;
  birthDate: string | null;
  birthplace: Birthplace | null;
}

/** Which person of the tree the account holder says they are. */
@Injectable({ providedIn: 'root' })
export class IdentificationApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${inject(AppConfig).apiUrl}/api/accounts/me/person`;

  read() {
    return this.http.get<{ personId: string | null }>(this.url);
  }

  identify(personId: string) {
    return this.http.put<void>(this.url, { personId });
  }

  startTree(record: FirstRecord) {
    return this.http.post<{ personId: string }>(this.url, record);
  }

  withdraw() {
    return this.http.delete<void>(this.url);
  }
}
