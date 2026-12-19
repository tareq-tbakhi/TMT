import { useId, useState, type FormEvent } from 'react';
import { useLanguage } from '../core/i18n/use-language';
import { Dialog } from './dialog';

interface ReasonDialogProps {
  open: boolean;
  title: string;
  confirmLabel: string;
  onConfirm: (reason: string) => void;
  onClose: () => void;
}

/** Asks for the reason behind a decision that needs one (reject, suspend, cancel) before it is sent. */
export function ReasonDialog({ open, title, confirmLabel, onConfirm, onClose }: ReasonDialogProps) {
  const id = useId();
  return (
    <Dialog open={open} onClose={onClose} labelledBy={`${id}-title`}>
      <ReasonForm id={id} title={title} confirmLabel={confirmLabel} onConfirm={onConfirm} onClose={onClose} />
    </Dialog>
  );
}

/** Mounted only while the dialog is open, so the reason starts empty every time. */
function ReasonForm({ id, title, confirmLabel, onConfirm, onClose }: Omit<ReasonDialogProps, 'open'> & { id: string }) {
  const { t } = useLanguage();
  const [reason, setReason] = useState('');

  const confirm = (event: FormEvent) => {
    event.preventDefault();
    const text = reason.trim();
    if (!text) return;
    onConfirm(text);
    onClose();
  };

  return (
    <form onSubmit={confirm}>
      <h2 id={`${id}-title`}>{title}</h2>
      <div className="field">
        <label htmlFor={`${id}-reason`}>{t('org.reason')}</label>
        <textarea id={`${id}-reason`} rows={3} maxLength={500} required value={reason} onChange={(e) => setReason(e.target.value)} />
      </div>
      <footer className="buttons">
        <button type="button" className="btn" onClick={onClose}>
          {t('common.cancel')}
        </button>
        <button type="submit" className="btn btn-danger" disabled={!reason.trim()}>
          {confirmLabel}
        </button>
      </footer>
    </form>
  );
}
