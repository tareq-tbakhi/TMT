import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { CurrentUser } from './core/auth/current-user';
import { Roles } from './core/auth/roles';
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
}
