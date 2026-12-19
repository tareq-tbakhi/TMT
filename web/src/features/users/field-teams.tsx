import { useState, type FormEvent } from 'react';
import { useApi } from '../../core/api/api-context';
import { useLanguage } from '../../core/i18n/use-language';
import { lookupName, type Lookup } from '../organizations/lookups.api';
import { teamStatuses, type Team, type TeamStatus } from './teams.api';
import type { Member } from './users.api';

interface TeamForm {
  id: string | null;
  name: string;
  type: string;
  area: string;
  leaderId: string;
  status: TeamStatus;
}

const blank: TeamForm = { id: null, name: '', type: '', area: '', leaderId: '', status: 'Available' };

interface FieldTeamsProps {
  organizationId: string;
  teams: readonly Team[];
  members: readonly Member[];
  coverage: readonly string[];
  teamTypes: readonly string[];
  lookups: readonly Lookup[];
  canManage: boolean;
  /** The saved team, so the page can update its list. */
  onSaved: (team: Team) => void;
  onRemoved: (id: string) => void;
}

/**
 * An organisation's field teams: name, type, base governorate, leader and whether it can be sent now. Types and
 * governorates are the ones BZU approved in the organisation's profile.
 */
export function FieldTeams({ organizationId, teams, members, coverage, teamTypes, lookups, canManage, onSaved, onRemoved }: FieldTeamsProps) {
  const api = useApi();
  const language = useLanguage();
  const { t } = language;
  const [form, setForm] = useState<TeamForm | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const memberNames = new Map(members.map((m) => [m.id, `${m.firstName} ${m.lastName}`]));
  const activeMembers = members.filter((m) => !m.isDisabled);
  const canSave = !!form && !busy && form.name.trim().length > 0 && !!form.type && !!form.area;

  const leaderName = (id: string | null) => (id && memberNames.get(id)) || t('teams.noLeader');
  const typeName = (code: string) => lookupName(lookups, 'TeamType', code, (l) => language.pick(l));

  const start = (team?: Team) => {
    setError(null);
    setForm(
      team
        ? { id: team.id, name: team.name, type: team.type, area: team.area, leaderId: team.leaderId ?? '', status: team.status }
        : { ...blank, type: teamTypes[0] ?? '', area: coverage[0] ?? '' },
    );
  };

  const set = (field: keyof TeamForm, value: string) => setForm((f) => (f ? { ...f, [field]: value } : f));

  const run = async <T,>(call: () => Promise<T>, done: (value: T) => void) => {
    setBusy(true);
    setError(null);
    try {
      const value = await call();
      setBusy(false);
      done(value);
    } catch (failure) {
      setBusy(false);
      setError(language.error(failure));
    }
  };

  const save = (event: FormEvent) => {
    event.preventDefault();
    if (!form || !canSave) return;
    const command = { organizationId, name: form.name.trim(), type: form.type, area: form.area, leaderId: form.leaderId || null, status: form.status };
    void run(
      () => (form.id ? api.teams.update(form.id, command) : api.teams.create(command)),
      (team) => {
        onSaved(team);
        setForm(null);
      },
    );
  };

  return (
    <section className="card" aria-labelledby="teams-title">
      <div className="section-head">
        <h2 id="teams-title">{t('teams.title')}</h2>
        {canManage && !form && teamTypes.length > 0 && (
          <button type="button" className="btn" onClick={() => start()}>
            {t('teams.add')}
          </button>
        )}
      </div>

      {teams.length > 0 ? (
        <table className="members">
          <thead>
            <tr>
              <th scope="col">{t('teams.name')}</th>
              <th scope="col">{t('teams.type')}</th>
              <th scope="col">{t('teams.area')}</th>
              <th scope="col">{t('teams.leader')}</th>
              <th scope="col">{t('teams.members')}</th>
              <th scope="col">{t('teams.status')}</th>
              {canManage && (
                <th scope="col">
                  <span className="visually-hidden">{t('users.actions')}</span>
                </th>
              )}
            </tr>
          </thead>
          <tbody>
            {teams.map((team) => (
              <tr key={team.id}>
                <td>{team.name}</td>
                <td>{typeName(team.type)}</td>
                <td>{language.label('gov', team.area)}</td>
                <td>{leaderName(team.leaderId)}</td>
                <td>{team.members}</td>
                <td>
                  <span className={`badge badge-team-${team.status}`}>{language.label('teamStatus', team.status)}</span>
                </td>
                {canManage && (
                  <td>
                    <div className="row-actions">
                      <button type="button" className="btn" disabled={busy} onClick={() => start(team)}>
                        {t('users.edit')}
                      </button>
                      {team.members === 0 && (
                        <button type="button" className="btn btn-link" disabled={busy} onClick={() => void run(() => api.teams.remove(team.id), () => onRemoved(team.id))}>
                          {t('teams.remove')}
                        </button>
                      )}
                    </div>
                  </td>
                )}
              </tr>
            ))}
          </tbody>
        </table>
      ) : teamTypes.length === 0 ? (
        <p className="muted">{t('teams.noTypes')}</p>
      ) : (
        <p className="muted">{t('teams.empty')}</p>
      )}

      {form && (
        <form className="add" onSubmit={save}>
          <div className="field">
            <label htmlFor="team-name">{t('teams.name')}</label>
            <input id="team-name" maxLength={100} required autoComplete="off" value={form.name} onChange={(e) => set('name', e.target.value)} />
          </div>
          <div className="field">
            <label htmlFor="team-type">{t('teams.type')}</label>
            <select id="team-type" value={form.type} onChange={(e) => set('type', e.target.value)}>
              {teamTypes.map((code) => (
                <option key={code} value={code}>
                  {typeName(code)}
                </option>
              ))}
            </select>
          </div>
          <div className="field">
            <label htmlFor="team-area">{t('teams.area')}</label>
            <select id="team-area" value={form.area} onChange={(e) => set('area', e.target.value)}>
              {coverage.map((code) => (
                <option key={code} value={code}>
                  {language.label('gov', code)}
                </option>
              ))}
            </select>
          </div>
          <div className="field">
            <label htmlFor="team-leader">{t('teams.leader')}</label>
            <select id="team-leader" value={form.leaderId} onChange={(e) => set('leaderId', e.target.value)}>
              <option value="">{t('teams.noLeader')}</option>
              {activeMembers.map((member) => (
                <option key={member.id} value={member.id}>
                  {member.firstName} {member.lastName}
                </option>
              ))}
            </select>
          </div>
          <div className="field">
            <label htmlFor="team-status">{t('teams.status')}</label>
            <select id="team-status" value={form.status} onChange={(e) => set('status', e.target.value)}>
              {teamStatuses.map((status) => (
                <option key={status} value={status}>
                  {language.label('teamStatus', status)}
                </option>
              ))}
            </select>
          </div>
          <div className="buttons">
            <button type="button" className="btn" onClick={() => setForm(null)}>
              {t('common.cancel')}
            </button>
            <button type="submit" className="btn btn-primary" disabled={!canSave}>
              {t(form.id ? 'teams.save' : 'teams.add')}
            </button>
          </div>
        </form>
      )}

      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
    </section>
  );
}
