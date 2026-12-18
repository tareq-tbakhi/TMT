import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Language } from '../../core/i18n/language';
import { ProfileApi } from './profile.api';

@Component({
  selector: 'app-profile-page',
  template: `
    <header class="page-header"><h1>{{ t('profile.title') }}</h1></header>
    @if (profile.value(); as me) {
      <section class="card">
        <p class="label">{{ t('profile.roles') }}</p>
        <p class="chips">
          @for (role of me.roles; track role) {
            <span class="badge badge-Approved">{{ language.label('role', role) }}</span>
          }
        </p>
        <p class="label">{{ t('profile.organization') }}</p>
        <p>{{ me.organizationName ?? t('profile.noOrganization') }}</p>
      </section>
    } @else if (profile.error()) {
      <p class="error" role="alert">{{ t('common.loadError') }}</p>
    } @else {
      <p class="muted">{{ t('common.loading') }}</p>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfilePage {
  private readonly api = inject(ProfileApi);
  protected readonly language = inject(Language);
  protected readonly t = this.language.t;
  protected readonly profile = rxResource({ stream: () => this.api.me() });
}
