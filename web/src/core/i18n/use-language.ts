import { useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import type { i18n as I18n } from 'i18next';
import { HttpError } from '../api/http';
import { i18n as appI18n, setLanguage, type LanguageCode } from './i18n';
import type { TranslationKey } from './translations';

/** Groups of translated values, such as `type.Ministry` or `gov.nablus`. */
export type LabelGroup =
  | 'type' | 'status' | 'capability' | 'gov' | 'severity' | 'incidentStatus' | 'incidentType' | 'reason' | 'role'
  | 'lookupKind' | 'hours' | 'module' | 'sensitivity' | 'sensitivityHint' | 'lang' | 'teamStatus';

const errorKeys: Partial<Record<number, TranslationKey>> = {
  400: 'errors.validation',
  403: 'errors.forbidden',
  404: 'errors.notFound',
  409: 'errors.conflict',
};

export interface Language {
  current: LanguageCode;
  t(key: TranslationKey): string;
  /** A translated value, or `fallback` when there is no text for the key (a code the server added later). */
  tOr(key: string, fallback: string): string;
  /** One translated value: `label('gov', 'nablus')`; the value itself when unknown. */
  label(group: LabelGroup, value: string): string;
  /** A record kept in both languages, such as a lookup: its name in the current language. */
  pick(item: { nameEn: string; nameAr: string }): string;
  /** Several translated values as one line, with the comma of the current language. */
  list(group: LabelGroup, values: Iterable<string>): string;
  /** Plain strings joined with the comma of the current language. */
  join(values: Iterable<string>): string;
  date(iso: string): string;
  /** A translated message for a failed request. The server's English detail is added in English only. */
  error(failure: unknown): string;
  toggle(): Promise<void>;
}

/** The language helpers over one i18next instance, in its current language. */
export function languageTools(instance: I18n = appI18n): Language {
  const current: LanguageCode = instance.language === 'ar' ? 'ar' : 'en';
  const t = (key: TranslationKey): string => instance.t(key);
  const tOr = (key: string, fallback: string): string => (instance.exists(key) ? instance.t(key) : fallback);
  const label = (group: LabelGroup, value: string): string => tOr(`${group}.${value}`, value);
  const join = (values: Iterable<string>): string => Array.from(values).join(current === 'ar' ? '، ' : ', ');
  return {
    current,
    t,
    tOr,
    label,
    pick: (item) => (current === 'ar' ? item.nameAr : item.nameEn),
    list: (group, values) => join(Array.from(values, (value) => label(group, value))),
    join,
    date: (iso) => new Intl.DateTimeFormat(current, { dateStyle: 'medium' }).format(new Date(iso)),
    error: (failure) => {
      const status = failure instanceof HttpError ? failure.status : 0;
      const message = t(errorKeys[status] ?? 'common.loadError');
      const detail = failure instanceof HttpError ? (failure.body as { detail?: unknown } | null)?.detail : undefined;
      return current === 'en' && typeof detail === 'string' ? `${message} ${detail}` : message;
    },
    toggle: () => setLanguage(current === 'ar' ? 'en' : 'ar', instance),
  };
}

/** The language helpers for a component; it re-renders when the language changes. */
export function useLanguage(): Language {
  const { i18n } = useTranslation();
  const code = i18n.language;
  return useMemo(() => languageTools(i18n), [i18n, code]);
}
