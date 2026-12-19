import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Language } from './language';
import { en } from './translations';
import { ar } from './translations.ar';

describe('Language', () => {
  beforeEach(() => localStorage.clear());

  it('has the same keys in Arabic and English', () => {
    expect(Object.keys(ar).sort()).toEqual(Object.keys(en).sort());
  });

  it('switches labels, list commas and text direction', async () => {
    const language = TestBed.inject(Language);
    expect(language.list('gov', ['nablus', 'jenin'])).toBe('Nablus, Jenin');

    await language.toggle();
    TestBed.tick();

    expect(language.list('gov', ['nablus', 'jenin'])).toBe('نابلس، جنين');
    expect(document.documentElement.dir).toBe('rtl');
  });

  it('adds the server detail to error messages in English only', async () => {
    const language = TestBed.inject(Language);
    const response = new HttpErrorResponse({ status: 409, error: { detail: 'Only a Pending organisation can become Approved.' } });

    expect(language.error(response)).toBe(`${en['errors.conflict']} Only a Pending organisation can become Approved.`);
    await language.toggle();
    expect(language.error(response)).toBe(ar['errors.conflict']);
  });
});
