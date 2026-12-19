import { lazy } from 'react';
import { Navigate, Route, Routes, useParams } from 'react-router';
import { RequireRoles } from './core/auth/require-roles';
import { Roles, lookupKeepers, organizationManagers, staffRoles, userViewers } from './core/auth/roles';
import MessagePage from './features/message-page';

// Every page is its own chunk, fetched after the guard lets the user in. The map and Leaflet load only with the
// dashboard or the registration wizard's map step.
const DashboardPage = lazy(() => import('./features/dashboard/dashboard-page'));
const OrganizationsPage = lazy(() => import('./features/organizations/organizations-page'));
const RegisterOrganizationPage = lazy(() => import('./features/organizations/register-organization-page'));
const ApprovalsPage = lazy(() => import('./features/organizations/approvals-page'));
const MyOrganizationPage = lazy(() => import('./features/my-organization/my-organization-page'));
const LookupsPage = lazy(() => import('./features/lookups/lookups-page'));
const ProfilePage = lazy(() => import('./features/profile/profile-page'));
const UsersPage = lazy(() => import('./features/users/users-page'));

/** A new page per organisation, so a form filled for one can never be saved to another. */
function EditOrganization({ mode }: { mode: 'platform' | 'own' }) {
  const { id } = useParams();
  return <RegisterOrganizationPage key={id} id={id} mode={mode} />;
}

/** The portal's routes and their role guards (mirrors the API; hiding things in the UI is only a convenience). */
export function AppRoutes() {
  return (
    <Routes>
      <Route index element={<Navigate to="/dashboard" replace />} />
      <Route path="dashboard" element={<RequireRoles roles={staffRoles}><DashboardPage /></RequireRoles>} />
      <Route path="organizations" element={<RequireRoles roles={staffRoles}><OrganizationsPage /></RequireRoles>} />
      <Route path="organizations/new" element={<RequireRoles roles={organizationManagers}><RegisterOrganizationPage mode="platform" /></RequireRoles>} />
      <Route path="organizations/:id/edit" element={<RequireRoles roles={organizationManagers}><EditOrganization mode="platform" /></RequireRoles>} />
      <Route path="my-organization" element={<RequireRoles roles={[Roles.orgAdmin]}><MyOrganizationPage /></RequireRoles>} />
      <Route path="my-organization/:id/edit" element={<RequireRoles roles={[Roles.orgAdmin]}><EditOrganization mode="own" /></RequireRoles>} />
      <Route path="lookups" element={<RequireRoles roles={lookupKeepers}><LookupsPage /></RequireRoles>} />
      <Route path="approvals" element={<RequireRoles roles={[Roles.eocSupervisor]}><ApprovalsPage /></RequireRoles>} />
      <Route path="profile" element={<RequireRoles roles={staffRoles}><ProfilePage /></RequireRoles>} />
      <Route path="users" element={<RequireRoles roles={userViewers}><UsersPage /></RequireRoles>} />
      <Route path="incidents" element={<Navigate to="/dashboard" replace />} />
      <Route path="forbidden" element={<MessagePage message="common.forbidden" />} />
      <Route path="*" element={<Navigate to="/dashboard" replace />} />
    </Routes>
  );
}
