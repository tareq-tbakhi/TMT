import { useQueryClient, type QueryKey } from '@tanstack/react-query';
import { useCallback, useRef, useState } from 'react';
import { useApi } from '../../core/api/api-context';
import { useLanguage } from '../../core/i18n/use-language';
import { applyDecision, type Decision, type OrganizationStatus } from './organization.models';

export interface OrganizationDecisions {
  /** Id of the organisation whose decision is being sent. */
  busy: string | null;
  error: string | null;
  setError(error: string | null): void;
  /** `done` runs after the server accepted the decision, for screens that also show the organisation elsewhere. */
  run(organization: { id: string }, decision: Decision, reason?: string | null, done?: () => void): void;
}

/** Runs one status decision at a time for a screen: blocks double clicks, shows errors, and updates the list in place. */
export function useOrganizationDecisions<T extends { id: string; status: OrganizationStatus }>(listKey: QueryKey): OrganizationDecisions {
  const api = useApi();
  const queryClient = useQueryClient();
  const language = useLanguage();
  const [busy, setBusy] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  // State updates are not visible until the next render: the ref stops a second click in the same tick.
  const sending = useRef(false);

  const run = useCallback(
    (organization: { id: string }, decision: Decision, reason: string | null = null, done?: () => void) => {
      if (sending.current) return;
      sending.current = true;
      setBusy(organization.id);
      setError(null);
      api.organizations.decide(organization.id, decision, reason).then(
        () => {
          queryClient.setQueryData<T[]>(listKey, (items) => items?.map((item) => (item.id === organization.id ? applyDecision(item, decision, reason) : item)));
          done?.();
          sending.current = false;
          setBusy(null);
        },
        (failure: unknown) => {
          setError(language.error(failure));
          sending.current = false;
          setBusy(null);
        },
      );
    },
    [api, queryClient, language, listKey],
  );

  return { busy, error, setError, run };
}
