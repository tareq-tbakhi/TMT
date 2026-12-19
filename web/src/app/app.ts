import { ChangeDetectionStrategy, Component, DOCUMENT, computed, effect, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { CurrentUser } from './core/auth/current-user';
import { Roles, lookupKeepers, userViewers } from './core/auth/roles';
import { Language } from './core/i18n/language';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.html',
  styleUrl: './app.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class App {
  protected readonly user = inject(CurrentUser);
  protected readonly language = inject(Language);
  protected readonly t = this.language.t;
  protected readonly canApprove = computed(() => this.user.hasAnyRole([Roles.eocSupervisor]));
  protected readonly canSeeUsers = computed(() => this.user.hasAnyRole(userViewers));
  protected readonly canKeepLookups = computed(() => this.user.hasAnyRole(lookupKeepers));
  protected readonly isOrgAdmin = computed(() => this.user.hasAnyRole([Roles.orgAdmin]));

  constructor() {
    // The TMT console colours the interface by the user's service (its role accents).
    const root = inject(DOCUMENT).documentElement;
    effect(() => {
      const accent = accentFor(this.user);
      if (accent) {
        root.dataset['accent'] = accent;
      } else {
        delete root.dataset['accent'];
      }
    });
  }
}

function accentFor(user: CurrentUser): string | null {
  if (user.hasAnyRole([Roles.hospitalCoordinator, Roles.bloodBankOfficer])) return 'hospital';
  if (user.hasAnyRole([Roles.policeOfficer])) return 'police';
  if (user.hasAnyRole([Roles.civilDefenceOfficer])) return 'civil_defense';
  if (user.hasAnyRole([Roles.systemAdmin])) return 'admin';
  return null;
}
