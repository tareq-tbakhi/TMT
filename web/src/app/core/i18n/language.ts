import { HttpErrorResponse } from '@angular/common/http';
import { DOCUMENT, Injectable, effect, inject, signal } from '@angular/core';
import { ar, en, TranslationKey } from './translations';

export type LanguageCode = 'en' | 'ar';

/** Groups of translated values, such as `type.Ministry` or `gov.nablus`. */
export type LabelGroup =
  | 'type' | 'status' | 'capability' | 'gov' | 'severity' | 'incidentStatus' | 'role'
  | 'lookupKind' | 'hours' | 'module' | 'sensitivity' | 'lang';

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

  readonly current = signal<LanguageCode>(localStorage.getItem(storageKey) === 'ar' ? 'ar' : 'en');

  constructor() {
    effect(() => {
      const code = this.current();
      this.document.documentElement.lang = code;
      this.document.documentElement.dir = code === 'ar' ? 'rtl' : 'ltr';
      localStorage.setItem(storageKey, code);
    });
  }

  readonly t = (key: TranslationKey): string => (this.current() === 'ar' ? ar : en)[key];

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

  toggle(): void {
    this.current.update((code) => (code === 'ar' ? 'en' : 'ar'));
  }
}
