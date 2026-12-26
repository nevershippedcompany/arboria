import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { AppConfig } from '../core/app-config';

export interface Person {
  id: string;
  /** What is shown: the given name then the surname, or the name as recorded when its parts are unknown. */
  name: string;
  givenName: string;
  otherGivenNames: string;
  surname: string;
  recordKind: string;
  privacy: string;
  note: string;
}

export interface HistoricalDate {
  wording: string;
  value: string | null;
  precision: string | null;
  certainty: string | null;
}

export interface Location {
  placeId: string | null;
  wording: string;
  detail: string;
  certainty: string | null;
}

export interface LifeEvent {
  id: string;
  kind: string;
  personId: string;
  relatedIds: string[];
  type: string | null;
  text: string | null;
  date: HistoricalDate | null;
  endDate: HistoricalDate | null;
  location: Location | null;
  origin: Location | null;
  unionId: string | null;
  /** The surname each partner used through a union, such as a married name. */
  personUsedSurname: string | null;
  partnerUsedSurname: string | null;
  certainty: string;
  note: string;
  /** The record shown among several candidates for a fact that happens once in a life. */
  isRetained: boolean;
  isRuledOut: boolean;
  ruledOutReason: string;
}

export interface Place {
  id: string;
  name: string;
  kind: string;
  within: string;
  latitude: number | null;
  longitude: number | null;
  pointPrecision: string | null;
}

export interface Participant {
  id: string;
  lifeEventId: string;
  personId: string | null;
  name: string;
  role: string;
  note: string;
}

export interface Certainty {
  code: string;
  label: string;
  definition: string;
}

export interface Evidence {
  factId: string;
  sourceId: string;
  role: 'supports' | 'context' | 'contradicts';
  note: string;
  aspect: string;
  citation: string;
}

export interface Source {
  id: string;
  title: string;
  kind: string;
  reference: string;
  summary: string;
  limitations: string;
}

export interface Document {
  id: string;
  sourceId: string;
  title: string;
  reference: string;
  filename: string;
}

export interface Tree {
  people: Person[];
  lifeEvents: LifeEvent[];
  places: Place[];
  participants: Participant[];
  certainties: Certainty[];
  evidence: Evidence[];
  sources: Source[];
  documents: Document[];
  links: { sourceId: string; label: string; url: string }[];
  personSources: { personId: string; sourceId: string; note: string }[];
  notes: { personId: string | null; sourceId: string | null; category: string; content: string; status: string }[];
}

/** What the holder of an upload ticket is about to send. */
export interface PendingTransfer {
  sourceTitle: string;
  title: string;
  reference: string;
  expiresAt: string;
  maximumBytes: number;
}

@Injectable({ providedIn: 'root' })
export class GenealogyApi {
  private readonly http = inject(HttpClient);
  private readonly base = inject(AppConfig).apiUrl;

  tree() {
    return this.http.get<Tree>(`${this.base}/api/genealogy/tree`);
  }

  pendingTransfer(ticket: string) {
    return this.http.get<PendingTransfer>(this.transferUrl(ticket));
  }

  upload(ticket: string, file: File) {
    return this.http.put<{ id: string }>(this.transferUrl(ticket), file, {
      headers: { 'X-Document-Filename': encodeURIComponent(file.name), 'Content-Type': 'application/octet-stream' },
    });
  }

  private transferUrl(ticket: string): string {
    return `${this.base}/api/genealogy/documents/${encodeURIComponent(ticket)}/upload`;
  }

  download(id: string) {
    return this.http.get(`${this.base}/api/genealogy/documents/${encodeURIComponent(id)}`, { responseType: 'blob' });
  }
}
