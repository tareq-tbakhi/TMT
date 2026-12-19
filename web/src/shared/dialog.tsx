import { useEffect, useRef, type ReactNode } from 'react';

interface DialogProps {
  open: boolean;
  /** Runs when the dialog closes for any reason (Escape, a button, the parent). */
  onClose: () => void;
  labelledBy: string;
  /** Escape does not close it: for content shown only once, such as a one-time password. */
  keepOnEscape?: boolean;
  className?: string;
  children: ReactNode;
}

/**
 * A modal on the native <dialog>: the browser traps focus, makes the page behind it inert, restores focus on close and
 * closes on Escape. Children render only while it is open, so held data (a password, a form) is dropped on close.
 */
export function Dialog({ open, onClose, labelledBy, keepOnEscape = false, className, children }: DialogProps) {
  const ref = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    const dialog = ref.current;
    if (!dialog) return;
    if (open && !dialog.open) dialog.showModal();
    if (!open && dialog.open) dialog.close();
  }, [open]);

  return (
    <dialog
      ref={ref}
      className={className}
      aria-labelledby={labelledBy}
      onClose={() => {
        if (open) onClose();
      }}
      onCancel={(event) => {
        if (keepOnEscape) event.preventDefault();
      }}
    >
      {open ? children : null}
    </dialog>
  );
}
