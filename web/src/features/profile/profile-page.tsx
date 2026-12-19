import { useQuery } from '@tanstack/react-query';
import { useApi } from '../../core/api/api-context';
import { keys } from '../../core/api/queries';
import { useLanguage } from '../../core/i18n/use-language';

export default function ProfilePage() {
  const api = useApi();
  const language = useLanguage();
  const { t } = language;
  const profile = useQuery({ queryKey: keys.me, queryFn: () => api.profile.me() });

  return (
    <div className="page">
      <header className="page-header">
        <h1>{t('profile.title')}</h1>
      </header>
      {profile.data ? (
        <section className="card">
          <p className="label">{t('profile.roles')}</p>
          <p className="chips">
            {profile.data.roles.map((role) => (
              <span key={role} className="badge badge-Approved">
                {language.label('role', role)}
              </span>
            ))}
          </p>
          <p className="label">{t('profile.organization')}</p>
          <p>{profile.data.organizationName ?? t('profile.noOrganization')}</p>
        </section>
      ) : profile.isError ? (
        <p className="error" role="alert">{t('common.loadError')}</p>
      ) : (
        <p className="muted">{t('common.loading')}</p>
      )}
    </div>
  );
}
