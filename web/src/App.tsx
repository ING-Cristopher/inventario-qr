import { BrowserRouter, Navigate, Route, Routes, useLocation } from 'react-router-dom';
import { AuthProvider, useAuth } from './context/AuthContext';
import { Layout } from './components/Layout';
import { LoginPage } from './pages/LoginPage';
import { DashboardPage } from './pages/DashboardPage';
import { ScanPage } from './pages/ScanPage';
import { AssetsPage } from './pages/AssetsPage';
import { AssetDetailPage } from './pages/AssetDetailPage';
import { MyAssetsPage } from './pages/MyAssetsPage';
import { NotificationsPage } from './pages/NotificationsPage';
import { CatalogsPage } from './pages/CatalogsPage';
import { AdminPage } from './pages/AdminPage';
import type { RoleName } from './types/api';
import type { ReactNode } from 'react';

function RequireAuth({ children, roles }: { children: ReactNode; roles?: RoleName[] }) {
  const { user, isReady, hasRole } = useAuth();
  const location = useLocation();

  if (!isReady) {
    return <div className="min-h-screen flex items-center justify-center text-slate-500 text-sm">Verificando sesión...</div>;
  }

  if (!user) {
    const returnUrl = encodeURIComponent(location.pathname + location.search);
    return <Navigate to={`/login?returnUrl=${returnUrl}`} replace />;
  }

  if (roles && !hasRole(...roles)) {
    return <Navigate to="/" replace />;
  }

  return <>{children}</>;
}

function QrEntryRoute() {
  const { user, isReady } = useAuth();
  if (!isReady) {
    return <div className="min-h-screen flex items-center justify-center text-slate-500 text-sm">Cargando equipo...</div>;
  }

  if (!user) {
    return <AssetDetailPage />;
  }

  return (
    <Layout>
      <AssetDetailPage />
    </Layout>
  );
}

export function AppRoutes() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route path="/a/:publicCode" element={<QrEntryRoute />} />
      <Route
        element={
          <RequireAuth>
            <Layout />
          </RequireAuth>
        }
      >
        <Route path="/" element={<DashboardPage />} />
        <Route path="/scan" element={<ScanPage />} />
        <Route path="/assets" element={<AssetsPage />} />
        <Route path="/assets/:id" element={<AssetDetailPage />} />
        <Route path="/my-assets" element={<MyAssetsPage />} />
        <Route path="/notifications" element={<NotificationsPage />} />
        <Route
          path="/catalogs"
          element={
            <RequireAuth roles={['Admin', 'Encargado']}>
              <CatalogsPage />
            </RequireAuth>
          }
        />
        <Route
          path="/admin"
          element={
            <RequireAuth roles={['Admin']}>
              <AdminPage />
            </RequireAuth>
          }
        />
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  );
}

export default function App() {
  return (
    <BrowserRouter>
      <AuthProvider>
        <AppRoutes />
      </AuthProvider>
    </BrowserRouter>
  );
}
