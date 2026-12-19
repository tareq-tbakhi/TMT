import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { Observable } from 'rxjs';
import { Language } from '../../core/i18n/language';
import { inputValue } from '../../shared/input-value';
import { Lookup, lookupName } from '../organizations/lookups.api';
import { Member } from './users.api';
import { Team, TeamStatus, TeamsApi, teamStatuses } from './teams.api';

interface TeamForm {
  id: string | null;
  name: string;
  type: string;
  area: string;
  leaderId: string;
  status: TeamStatus;
}

const blank: TeamForm = { id: null, name: '', type: '', area: '', leaderId: '', status: 'Available' };

/**
 * An organisation's field teams: name, type, base governorate, leader and whether it can be sent now. Types and
 * governorates are the ones BZU approved in the organisation's profile.
 */
@Component({
  selector: 'app-field-teams',
  templateUrl: './field-teams.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FieldTeams {
  private readonly api = inject(TeamsApi);
  protected readonly language = inject(Language);
  protected readonly t = this.language.t;
  protected readonly inputValue = inputValue;
  protected readonly statuses = teamStatuses;

  readonly organizationId = input.required<string>();
  readonly teams = input.required<readonly Team[]>();
  readonly members = input.required<readonly Member[]>();
  readonly coverage = input.required<readonly string[]>();
  readonly teamTypes = input.required<readonly string[]>();
  readonly lookups = input.required<readonly Lookup[]>();
  readonly canManage = input(false);

  /** The saved team, or the id of a removed one, so the page can update its list. */
  readonly saved = output<Team>();
  readonly removed = output<string>();

  protected readonly form = signal<TeamForm | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  private readonly memberNames = computed(() => new Map(this.members().map((m) => [m.id, `${m.firstName} ${m.lastName}`])));
  protected readonly activeMembers = computed(() => this.members().filter((m) => !m.isDisabled));
  protected readonly canSave = computed(() => {
    const f = this.form();
    return !!f && !this.busy() && f.name.trim().length > 0 && !!f.type && !!f.area;
  });

  protected leaderName(id: string | null): string {
    return (id && this.memberNames().get(id)) || this.t('teams.noLeader');
  }

  protected typeName(code: string): string {
    return lookupName(this.lookups(), 'TeamType', code, (l) => this.language.pick(l));
  }

  protected start(team?: Team): void {
    this.error.set(null);
    this.form.set(team
      ? { id: team.id, name: team.name, type: team.type, area: team.area, leaderId: team.leaderId ?? '', status: team.status }
      : { ...blank, type: this.teamTypes()[0] ?? '', area: this.coverage()[0] ?? '' });
  }

  protected set(field: keyof TeamForm, event: Event): void {
    const value = inputValue(event);
    this.form.update((f) => (f ? { ...f, [field]: value } : f));
  }

  protected save(event: Event): void {
    event.preventDefault();
    const f = this.form();
    if (!f || !this.canSave()) return;
    const command = {
      organizationId: this.organizationId(), name: f.name.trim(), type: f.type, area: f.area, leaderId: f.leaderId || null, status: f.status,
    };
    this.run((f.id ? this.api.update(f.id, command) : this.api.create(command)), (team: Team) => {
      this.saved.emit(team);
      this.form.set(null);
    });
  }

  protected remove(team: Team): void {
    this.run(this.api.remove(team.id), () => this.removed.emit(team.id));
  }

  private run<T>(request: Observable<T>, done: (value: T) => void): void {
    this.busy.set(true);
    this.error.set(null);
    request.subscribe({
      next: (value) => {
        this.busy.set(false);
        done(value);
      },
      error: (response: HttpErrorResponse) => {
        this.busy.set(false);
        this.error.set(this.language.error(response));
      },
    });
  }
}
