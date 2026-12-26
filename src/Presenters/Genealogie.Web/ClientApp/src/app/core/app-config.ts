import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

interface ClientConfiguration {
  apiUrl: string;
  sourceUrl: string;
}

/** Settings served at runtime by the Genealogie.Web host, so one build fits every environment. */
@Injectable({ providedIn: 'root' })
export class AppConfig {
  private readonly http = inject(HttpClient);
  private configuration?: ClientConfiguration;

  get apiUrl(): string {
    return this.loaded.apiUrl;
  }

  /** Where the source code of the running version is published. */
  get sourceUrl(): string {
    return this.loaded.sourceUrl;
  }

  async load(): Promise<void> {
    this.configuration = await firstValueFrom(this.http.get<ClientConfiguration>('/config.json'));
  }

  private get loaded(): ClientConfiguration {
    if (!this.configuration) {
      throw new Error('The configuration is not loaded yet.');
    }
    return this.configuration;
  }
}
