import type { Contact } from './organization.models';

export interface ContactForm {
  name: string;
  phone: string;
  email: string;
}

export const emptyContact: ContactForm = { name: '', phone: '', email: '' };
const emailPattern = /^[^\s@"]+@[^\s@"]+\.[^\s@"]+$/;

/** Arabic-Indic digits (٠-٩, ۰-۹) as ASCII, so numbers typed on an Arabic keyboard are accepted. */
export function asciiDigits(value: string): string {
  return value.replace(/[\u0660-\u0669\u06F0-\u06F9]/g, (d) => String((d.charCodeAt(0) & 0xf) % 10));
}

/** A whole number up to `max`, or null when blank or not a number. */
export function whole(value: string, max: number): number | null {
  const text = asciiDigits(value).trim();
  return /^\d{1,7}$/.test(text) && Number(text) <= max ? Number(text) : null;
}

/** Blank, or a whole number up to `max`. */
export function blankOrWhole(value: string, max: number): boolean {
  return value.trim() === '' || whole(value, max) !== null;
}

export function contactIsValid(c: ContactForm): boolean {
  return c.name.trim().length > 0 && (asciiDigits(c.phone).match(/\d/g)?.length ?? 0) >= 6 && emailPattern.test(c.email.trim());
}

export function isBlank(c: ContactForm): boolean {
  return !c.name.trim() && !c.phone.trim() && !c.email.trim();
}

export function toContact(c: ContactForm): Contact | null {
  return isBlank(c) ? null : { name: c.name.trim(), phone: asciiDigits(c.phone).trim(), email: c.email.trim() };
}

export function fromContact(c: Contact | null): ContactForm {
  return c ? { ...c } : { ...emptyContact };
}

/** A set with `value` added, or removed when it was there. */
export function toggled<T>(set: ReadonlySet<T>, value: T): ReadonlySet<T> {
  const next = new Set(set);
  if (!next.delete(value)) next.add(value);
  return next;
}
