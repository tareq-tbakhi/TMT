import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { Language } from '../core/i18n/language';
import { TranslationKey } from '../core/i18n/translations';

/** Simple page for routes that only show a message (coming soon, forbidden). The message key comes from route data. */
@Component({
  selector: 'app-message-page',
  template: `<section class="card"><p>{{ t(message()) }}</p></section>`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MessagePage {
  protected readonly t = inject(Language).t;
  readonly message = input.required<TranslationKey>();
}
