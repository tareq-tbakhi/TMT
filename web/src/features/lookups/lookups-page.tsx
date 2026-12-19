import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useState, type FormEvent } from 'react';
import { useApi } from '../../core/api/api-context';
import { keys } from '../../core/api/queries';
import { useLanguage } from '../../core/i18n/use-language';
import { lookupKinds, type Lookup, type LookupKind } from '../organizations/lookups.api';
import { capabilities, type Capability } from '../organizations/organization.models';

const codePattern = /^[a-z0-9]+(-[a-z0-9]+)*$/;

/** The System Administrator keeps the lists everyone picks from. A lookup in use is retired, never deleted. */
export default function LookupsPage() {
  const api = useApi();
  const queryClient = useQueryClient();
  const language = useLanguage();
  const { t } = language;

  const lookups = useQuery({ queryKey: keys.lookups(true), queryFn: () => api.lookups.list(true) });
  const [kind, setKind] = useState<LookupKind>('ServiceKind');
  const rows = (lookups.data ?? []).filter((l) => l.kind === kind);

  const [code, setCode] = useState('');
  const [nameEn, setNameEn] = useState('');
  const [nameAr, setNameAr] = useState('');
  const [category, setCategory] = useState<Capability>('MedicalEmergency');
  const [editing, setEditing] = useState<{ id: string; nameEn: string; nameAr: string } | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const canAdd = !busy && codePattern.test(code.trim()) && nameEn.trim().length > 0 && nameAr.trim().length > 0;

  const run = async <T,>(call: () => Promise<T>, done: (value: T) => void) => {
    setBusy(true);
    setError(null);
    try {
      const value = await call();
      setBusy(false);
      done(value);
      // Every screen's active lookups are now out of date.
      void queryClient.invalidateQueries({ queryKey: keys.lookups(false) });
    } catch (failure) {
      setBusy(false);
      setError(language.error(failure));
    }
  };

  const add = (event: FormEvent) => {
    event.preventDefault();
    if (!canAdd) return;
    void run(
      () => api.lookups.create({ kind, code: code.trim(), nameEn: nameEn.trim(), nameAr: nameAr.trim(), category: kind === 'ServiceKind' ? category : null }),
      (created) => {
        queryClient.setQueryData<Lookup[]>(keys.lookups(true), (list) => [...(list ?? []), created]);
        setCode('');
        setNameEn('');
        setNameAr('');
      },
    );
  };

  const change = (lookup: Lookup, update: { nameEn: string; nameAr: string; isActive: boolean }) =>
    void run(
      () => api.lookups.update(lookup.id, update),
      (updated) => {
        queryClient.setQueryData<Lookup[]>(keys.lookups(true), (list) => list?.map((l) => (l.id === updated.id ? updated : l)));
        setEditing(null);
      },
    );

  const save = (lookup: Lookup) => {
    if (editing) change(lookup, { nameEn: editing.nameEn.trim(), nameAr: editing.nameAr.trim(), isActive: lookup.isActive });
  };

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <h1>{t('lookups.title')}</h1>
          <p>{t('lookups.subtitle')}</p>
        </div>
      </header>

      <section className="card">
        <div className="chips" role="tablist" aria-label={t('lookups.title')}>
          {lookupKinds.map((option) => (
            <button
              key={option}
              type="button"
              className="chip"
              role="tab"
              aria-selected={kind === option}
              onClick={() => {
                setKind(option);
                setEditing(null);
              }}
            >
              {language.label('lookupKind', option)}
            </button>
          ))}
        </div>
      </section>

      <section className="card" aria-live="polite">
        {lookups.isError ? (
          <p className="error" role="alert">{t('common.loadError')}</p>
        ) : lookups.isPending ? (
          <p className="muted">{t('common.loading')}</p>
        ) : (
          <table className="members">
            <thead>
              <tr>
                <th scope="col">{t('lookups.nameEn')}</th>
                <th scope="col">{t('lookups.nameAr')}</th>
                {kind === 'ServiceKind' && <th scope="col">{t('lookups.category')}</th>}
                <th scope="col">{t('lookups.code')}</th>
                <th scope="col">{t('users.status')}</th>
                <th scope="col">
                  <span className="visually-hidden">{t('users.actions')}</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {rows.map((lookup) => {
                const edit = editing?.id === lookup.id ? editing : null;
                return (
                  <tr key={lookup.id}>
                    {edit ? (
                      <>
                        <td>
                          <input aria-label={t('lookups.nameEn')} maxLength={100} value={edit.nameEn} onChange={(e) => setEditing({ ...edit, nameEn: e.target.value })} />
                        </td>
                        <td>
                          <input aria-label={t('lookups.nameAr')} dir="rtl" maxLength={100} value={edit.nameAr} onChange={(e) => setEditing({ ...edit, nameAr: e.target.value })} />
                        </td>
                      </>
                    ) : (
                      <>
                        <td>{lookup.nameEn}</td>
                        <td dir="rtl">{lookup.nameAr}</td>
                      </>
                    )}
                    {kind === 'ServiceKind' && <td>{lookup.category ? language.label('capability', lookup.category) : ''}</td>}
                    <td>
                      <code dir="ltr">{lookup.code}</code>
                    </td>
                    <td>
                      <span className={`badge ${lookup.isActive ? 'badge-Approved' : 'badge-Suspended'}`}>{t(lookup.isActive ? 'lookups.active' : 'lookups.retired')}</span>
                    </td>
                    <td className="row-actions">
                      {edit ? (
                        <>
                          <button type="button" className="btn btn-primary" disabled={busy} onClick={() => save(lookup)}>
                            {t('lookups.save')}
                          </button>
                          <button type="button" className="btn" onClick={() => setEditing(null)}>
                            {t('common.cancel')}
                          </button>
                        </>
                      ) : (
                        <>
                          <button type="button" className="btn" onClick={() => setEditing({ id: lookup.id, nameEn: lookup.nameEn, nameAr: lookup.nameAr })}>
                            {t('lookups.rename')}
                          </button>
                          <button
                            type="button"
                            className={lookup.isActive ? 'btn btn-danger' : 'btn'}
                            disabled={busy}
                            onClick={() => change(lookup, { nameEn: lookup.nameEn, nameAr: lookup.nameAr, isActive: !lookup.isActive })}
                          >
                            {t(lookup.isActive ? 'lookups.retire' : 'lookups.restore')}
                          </button>
                        </>
                      )}
                    </td>
                  </tr>
                );
              })}
              {rows.length === 0 && (
                <tr>
                  <td colSpan={5} className="muted">
                    {t('lookups.empty')}
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        )}
      </section>

      <section className="card">
        <h2>{t('lookups.add')}</h2>
        <form className="add" onSubmit={add}>
          <div className="field">
            <label htmlFor="lookup-en">{t('lookups.nameEn')}</label>
            <input id="lookup-en" maxLength={100} required value={nameEn} onChange={(e) => setNameEn(e.target.value)} />
          </div>
          <div className="field">
            <label htmlFor="lookup-ar">{t('lookups.nameAr')}</label>
            <input id="lookup-ar" dir="rtl" maxLength={100} required value={nameAr} onChange={(e) => setNameAr(e.target.value)} />
          </div>
          <div className="field">
            <label htmlFor="lookup-code">{t('lookups.code')}</label>
            <input id="lookup-code" dir="ltr" maxLength={48} aria-describedby="code-hint" required value={code} onChange={(e) => setCode(e.target.value)} />
            <span id="code-hint" className="muted">
              {t('lookups.codeHint')}
            </span>
          </div>
          {kind === 'ServiceKind' && (
            <div className="field">
              <label htmlFor="lookup-category">{t('lookups.category')}</label>
              <select id="lookup-category" value={category} onChange={(e) => setCategory(e.target.value as Capability)}>
                {capabilities.map((option) => (
                  <option key={option} value={option}>
                    {language.label('capability', option)}
                  </option>
                ))}
              </select>
            </div>
          )}
          <button type="submit" className="btn btn-primary" disabled={!canAdd}>
            {t('lookups.add')}
          </button>
        </form>
        {error && (
          <p className="error" role="alert">
            {error}
          </p>
        )}
      </section>
    </div>
  );
}
