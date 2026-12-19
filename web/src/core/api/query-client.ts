import { QueryClient } from '@tanstack/react-query';

/**
 * Server state. Like the Angular resources: no automatic retries (a 403 or 409 is an answer, not a glitch) and no
 * refetch on window focus; every screen still loads fresh data when it opens.
 */
export function createQueryClient(): QueryClient {
  return new QueryClient({
    defaultOptions: {
      queries: { retry: false, refetchOnWindowFocus: false, staleTime: 0 },
      mutations: { retry: false },
    },
  });
}
