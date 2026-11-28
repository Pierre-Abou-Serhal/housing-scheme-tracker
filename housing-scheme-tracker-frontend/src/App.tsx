import { Navigate, Route, Routes } from 'react-router';
import AppLayout from './components/layout/AppLayout';
import RequireSession from './components/shared/RequireSession';
import DashboardPage from './pages/DashboardPage';
import ForcedPasswordChangePage from './pages/ForcedPasswordChangePage';
import PipelinePage from './pages/PipelinePage';
import SchemeDetailPage from './pages/SchemeDetailPage';
import SchemeFormPage from './pages/SchemeFormPage';
import SignInPage from './pages/SignInPage';

export default function App() {
  return (
    <Routes>
      <Route path="/sign-in" element={<SignInPage />} />
      <Route
        path="/change-password"
        element={
          <RequireSession allowPasswordChange>
            <ForcedPasswordChangePage />
          </RequireSession>
        }
      />
      <Route
        element={
          <RequireSession>
            <AppLayout />
          </RequireSession>
        }
      >
        <Route index element={<DashboardPage />} />
        <Route path="schemes" element={<PipelinePage />} />
        <Route path="schemes/new" element={<SchemeFormPage />} />
        <Route path="schemes/:id" element={<SchemeDetailPage />} />
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}
