import { QueryClientProvider, type QueryClient } from '@tanstack/react-query';
import type { User } from 'oidc-client-ts';
import { I18nextProvider } from 'react-i18next';
import { BrowserRouter } from 'react-router';
import { ApiProvider, httpApi } from './core/api/api-context';
import { AuthProvider } from './core/auth/auth-context';
import { i18n } from './core/i18n/i18n';
import { AppRoutes } from './routes';
import { Shell } from './shell/shell';

export function App({ user, queryClient }: { user: User | null; queryClient: QueryClient }) {
  return (
    <I18nextProvider i18n={i18n}>
      <AuthProvider initialUser={user}>
        <ApiProvider api={httpApi}>
          <QueryClientProvider client={queryClient}>
            <BrowserRouter>
              <Shell>
                <AppRoutes />
              </Shell>
            </BrowserRouter>
          </QueryClientProvider>
        </ApiProvider>
      </AuthProvider>
    </I18nextProvider>
  );
}
