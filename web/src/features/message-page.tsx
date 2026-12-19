import { useLanguage } from '../core/i18n/use-language';
import type { TranslationKey } from '../core/i18n/translations';

/** Simple page for routes that only show a message (coming soon, forbidden). */
export default function MessagePage({ message }: { message: TranslationKey }) {
  const { t } = useLanguage();
  return (
    <section className="card">
      <p>{t(message)}</p>
    </section>
  );
}
