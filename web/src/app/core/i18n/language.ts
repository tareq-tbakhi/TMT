import { HttpErrorResponse } from '@angular/common/http';
import { DOCUMENT, Injectable, effect, inject, signal } from '@angular/core';
import { en, TranslationKey } from './translations';

export type LanguageCode = 'en' | 'ar';

/** Groups of translated values, such as `type.Ministry` or `gov.nablus`. */
export type LabelGroup =
  | 'type' | 'status' | 'capability' | 'gov' | 'severity' | 'incidentStatus' | 'role'
  | 'lookupKind' | 'hours' | 'module' | 'sensitivity' | 'sensitivityHint' | 'lang' | 'teamStatus';

const storageKey = 'medaigency.language';

const errorKeys: Partial<Record<number, TranslationKey>> = {
  400: 'errors.validation',
  403: 'errors.forbidden',
  404: 'errors.notFound',
  409: 'errors.conflict',
};

/** Arabic and English at runtime. Sets <html lang/dir> so layouts flip to right-to-left. */
@Injectable({ providedIn: 'root' })
export class Language {
  private readonly document = inject(DOCUMENT);

  readonly current = signal<LanguageCode>('en');
  private readonly arabic = signal<Record<TranslationKey, string> | null>(null);
  /** Settles once the saved language is ready; the app waits for it so Arabic readers never see English first. */
  readonly ready = this.use(localStorage.getItem(storageKey) === 'ar' ? 'ar' : 'en');

  constructor() {
    effect(() => {
      const code = this.current();
      this.document.documentElement.lang = code;
      this.document.documentElement.dir = code === 'ar' ? 'rtl' : 'ltr';
      localStorage.setItem(storageKey, code);
    });
  }

  readonly t = (key: TranslationKey): string => (this.current() === 'ar' ? (this.arabic() ?? en) : en)[key];

  /** One translated value: `label('gov', 'nablus')`. */
  readonly label = (group: LabelGroup, value: string): string => this.t(`${group}.${value}` as TranslationKey) ?? value;

  /** A record kept in both languages, such as a lookup: its name in the current language. */
  readonly pick = (item: { nameEn: string; nameAr: string }): string => (this.current() === 'ar' ? item.nameAr : item.nameEn);

  /** Several translated values as one line, with the comma of the current language. */
  readonly list = (group: LabelGroup, values: Iterable<string>): string =>
    Array.from(values, (value) => this.label(group, value)).join(this.current() === 'ar' ? '، ' : ', ');

  readonly date = (iso: string): string => new Intl.DateTimeFormat(this.current(), { dateStyle: 'medium' }).format(new Date(iso));

  /** A translated message for a failed request. The server's English detail is added in English only. */
  readonly error = (response: HttpErrorResponse): string => {
    const message = this.t(errorKeys[response.status] ?? 'common.loadError');
    const detail = (response.error as { detail?: unknown } | null)?.detail;
    return this.current() === 'en' && typeof detail === 'string' ? `${message} ${detail}` : message;
  };

  toggle(): Promise<void> {
    return this.use(this.current() === 'ar' ? 'en' : 'ar');
  }

  /** Switches language, loading the Arabic texts the first time they are needed. */
  async use(code: LanguageCode): Promise<void> {
    if (code === 'ar' && !this.arabic()) {
      try {
        this.arabic.set((await import('./translations.ar')).ar);
      } catch {
        return; // Offline or a failed download: stay in the current language rather than show blanks.
      }
    }
    this.current.set(code);
  }
}
