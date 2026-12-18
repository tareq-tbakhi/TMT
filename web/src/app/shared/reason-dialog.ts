import { ChangeDetectionStrategy, Component, ElementRef, inject, input, output, signal, viewChild } from '@angular/core';
import { Language } from '../core/i18n/language';
import { inputValue } from './input-value';

/** Asks for the reason behind a decision that needs one (reject, suspend) before it is sent. */
@Component({
  selector: 'app-reason-dialog',
  template: `
    <dialog #dialog aria-labelledby="reason-title" (close)="reason.set('')">
      <form (submit)="confirm($event)">
        <h2 id="reason-title">{{ title() }}</h2>
        <div class="field">
          <label for="reason">{{ t('org.reason') }}</label>
          <textarea id="reason" rows="3" maxlength="500" required [value]="reason()" (input)="reason.set(inputValue($event))"></textarea>
        </div>
        <footer class="buttons">
          <button type="button" class="btn" (click)="dialog.close()">{{ t('common.cancel') }}</button>
          <button type="submit" class="btn btn-danger" [disabled]="!reason().trim()">{{ confirmLabel() }}</button>
        </footer>
      </form>
    </dialog>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReasonDialog {
  readonly title = input.required<string>();
  readonly confirmLabel = input.required<string>();
  readonly confirmed = output<string>();

  protected readonly t = inject(Language).t;
  protected readonly inputValue = inputValue;
  protected readonly reason = signal('');
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  open(): void {
    this.dialog().nativeElement.showModal();
  }

  protected confirm(event: Event): void {
    event.preventDefault();
    this.confirmed.emit(this.reason().trim());
    this.dialog().nativeElement.close();
  }
}
