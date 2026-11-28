import { createBrowserRouter, Navigate, RouterProvider } from 'react-router';
import AppLayout from './components/layout/AppLayout';
import RequireSession from './components/shared/RequireSession';
import ForcedPasswordChangePage from './pages/ForcedPasswordChangePage';
import SignInPage from './pages/SignInPage';

/**
 * The app's pages (FSD §2.2). A data router is used so that pages can block navigation while a form
 * has unsaved changes (BRD FR-2.6). Pages inside the app are loaded on first visit, so the sign-in page
 * stays small and the chart library is only downloaded with the Dashboard.
 */
const router = createBrowserRouter([
  { path: '/sign-in', element: <SignInPage /> },
  {
    path: '/change-password',
    element: (
      <RequireSession allowPasswordChange>
        <ForcedPasswordChangePage />
      </RequireSession>
    ),
  },
  {
    element: (
      <RequireSession>
        <AppLayout />
      </RequireSession>
    ),
    children: [
      { index: true, lazy: async () => ({ Component: (await import('./pages/DashboardPage')).default }) },
      { path: 'schemes', lazy: async () => ({ Component: (await import('./pages/PipelinePage')).default }) },
      { path: 'schemes/new', lazy: async () => ({ Component: (await import('./pages/SchemeFormPage')).default }) },
      { path: 'schemes/:id', lazy: async () => ({ Component: (await import('./pages/SchemeDetailPage')).default }) },
      { path: 'schemes/:id/edit', lazy: async () => ({ Component: (await import('./pages/SchemeFormPage')).default }) },
      { path: 'users', lazy: async () => ({ Component: (await import('./pages/UsersPage')).default }) },
      { path: 'audit', lazy: async () => ({ Component: (await import('./pages/AuditPage')).default }) },
      { path: 'audit/deleted-schemes/:id', lazy: async () => ({ Component: (await import('./pages/DeletedSchemePage')).default }) },
      { path: 'profile', lazy: async () => ({ Component: (await import('./pages/ProfilePage')).default }) },
    ],
  },
  { path: '*', element: <Navigate to="/" replace /> },
]);

export default function App() {
  return <RouterProvider router={router} />;
}
