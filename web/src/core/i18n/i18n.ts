import i18next, { type i18n as I18n } from 'i18next';
import { initReactI18next } from 'react-i18next';
import { en } from './translations';

export type LanguageCode = 'en' | 'ar';

const storageKey = 'medaigency.language';

/** The app's i18next instance. Keys are flat (`org.title`), so dots and colons are not separators. */
export const i18n: I18n = i18next.createInstance();

/** Sets <html lang/dir> so layouts flip to right-to-left, and remembers the choice. */
function apply(code: string): void {
  const root = document.documentElement;
  root.lang = code;
  root.dir = code === 'ar' ? 'rtl' : 'ltr';
  localStorage.setItem(storageKey, code);
}

/** Switches language, loading the Arabic texts the first time they are needed. */
export async function setLanguage(code: LanguageCode, instance: I18n = i18n): Promise<void> {
  if (code === 'ar' && !instance.hasResourceBundle('ar', 'translation')) {
    try {
      const { ar } = await import('./translations.ar');
      instance.addResourceBundle('ar', 'translation', ar);
    } catch {
      return; // Offline or a failed download: stay in the current language rather than show blanks.
    }
  }
  await instance.changeLanguage(code);
}

/** Settles once the saved language is ready; the app waits for it so Arabic readers never see English first. */
export async function initLanguage(instance: I18n = i18n): Promise<void> {
  if (!instance.isInitialized) {
    instance.on('languageChanged', apply);
    await instance.use(initReactI18next).init({
      resources: { en: { translation: en } },
      lng: 'en',
      fallbackLng: 'en',
      supportedLngs: ['en', 'ar'],
      keySeparator: false,
      nsSeparator: false,
      // React escapes text; no translation is ever rendered as HTML.
      interpolation: { escapeValue: false },
      returnNull: false,
    });
  }
  await setLanguage(localStorage.getItem(storageKey) === 'ar' ? 'ar' : 'en', instance);
}
