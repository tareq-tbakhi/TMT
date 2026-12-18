import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { rxResource } from '@angular/core/rxjs-interop';
import { Observable } from 'rxjs';
import { Language } from '../../core/i18n/language';
import { inputValue } from '../../shared/input-value';
import { Capability, capabilities } from '../organizations/organization.models';
import { Lookup, LookupKind, LookupsApi, lookupKinds } from '../organizations/lookups.api';

/** The System Administrator keeps the lists everyone picks from. A lookup in use is retired, never deleted. */
@Component({
  selector: 'app-lookups-page',
  templateUrl: './lookups-page.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LookupsPage {
  private readonly api = inject(LookupsApi);
  protected readonly language = inject(Language);
  protected readonly t = this.language.t;
  protected readonly inputValue = inputValue;
  protected readonly kinds = lookupKinds;
  protected readonly categories = capabilities;

  protected readonly lookups = rxResource({ stream: () => this.api.list(true) });
  protected readonly kind = signal<LookupKind>('ServiceKind');
  protected readonly rows = computed(() => (this.lookups.hasValue() ? this.lookups.value() : []).filter((l) => l.kind === this.kind()));

  protected readonly code = signal('');
  protected readonly nameEn = signal('');
  protected readonly nameAr = signal('');
  protected readonly category = signal<Capability>('MedicalEmergency');
  protected readonly editing = signal<{ id: string; nameEn: string; nameAr: string } | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly canAdd = computed(
    () => !this.busy() && /^[a-z0-9]+(-[a-z0-9]+)*$/.test(this.code().trim()) && this.nameEn().trim().length > 0 && this.nameAr().trim().length > 0,
  );

  protected add(event: Event): void {
    event.preventDefault();
    if (!this.canAdd()) return;
    this.run(
      this.api.create({
        kind: this.kind(),
        code: this.code().trim(),
        nameEn: this.nameEn().trim(),
        nameAr: this.nameAr().trim(),
        category: this.kind() === 'ServiceKind' ? this.category() : null,
      }),
      (created) => {
        this.lookups.update((list) => [...(list ?? []), created]);
        this.code.set('');
        this.nameEn.set('');
        this.nameAr.set('');
      },
    );
  }

  protected save(lookup: Lookup): void {
    const edit = this.editing();
    if (!edit) return;
    this.change(lookup, { nameEn: edit.nameEn.trim(), nameAr: edit.nameAr.trim(), isActive: lookup.isActive });
  }

  protected toggleActive(lookup: Lookup): void {
    this.change(lookup, { nameEn: lookup.nameEn, nameAr: lookup.nameAr, isActive: !lookup.isActive });
  }

  private change(lookup: Lookup, change: { nameEn: string; nameAr: string; isActive: boolean }): void {
    this.run(this.api.update(lookup.id, change), (updated) => {
      this.lookups.update((list) => list?.map((l) => (l.id === updated.id ? updated : l)));
      this.editing.set(null);
    });
  }

  private run<T>(call: Observable<T>, done: (value: T) => void): void {
    this.busy.set(true);
    this.error.set(null);
    call.subscribe({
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
