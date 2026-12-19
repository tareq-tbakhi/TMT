import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { App } from './app';
import { createQueryClient } from './core/api/query-client';
import { setTokenProvider } from './core/api/http';
import { accessToken, restoreSession } from './core/auth/oidc';
import { initLanguage } from './core/i18n/i18n';
import './styles/fonts.css';
import './styles/tmt-theme.css';
import './styles/global.css';

setTokenProvider(accessToken);

// The session and the saved language are settled before the first render: no signed-out flash, no English flash.
const [user] = await Promise.all([restoreSession().catch(() => null), initLanguage()]);

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <App user={user} queryClient={createQueryClient()} />
  </StrictMode>,
);
