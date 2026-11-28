import { createBrowserRouter, Navigate, RouterProvider } from 'react-router';
import AppLayout from './components/layout/AppLayout';
import RequireSession from './components/shared/RequireSession';
import DashboardPage from './pages/DashboardPage';
import ForcedPasswordChangePage from './pages/ForcedPasswordChangePage';
import PipelinePage from './pages/PipelinePage';
import SchemeDetailPage from './pages/SchemeDetailPage';
import SchemeFormPage from './pages/SchemeFormPage';
import SignInPage from './pages/SignInPage';

/**
 * The app's pages (FSD §2.2). A data router is used so that pages can block navigation while a form
 * has unsaved changes (BRD FR-2.6).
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
      { index: true, element: <DashboardPage /> },
      { path: 'schemes', element: <PipelinePage /> },
      { path: 'schemes/new', element: <SchemeFormPage /> },
      { path: 'schemes/:id', element: <SchemeDetailPage /> },
      { path: 'schemes/:id/edit', element: <SchemeFormPage /> },
    ],
  },
  { path: '*', element: <Navigate to="/" replace /> },
]);

export default function App() {
  return <RouterProvider router={router} />;
}
