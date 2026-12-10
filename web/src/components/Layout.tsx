import { Link, NavLink, Outlet, useNavigate } from 'react-router-dom';
import type { ReactNode } from 'react';
import {
  Bell,
  Boxes,
  FolderTree,
  LayoutDashboard,
  LogOut,
  QrCode,
  ShieldCheck,
  UserCheck
} from 'lucide-react';
import { useAuth } from '../context/AuthContext';

export function Layout({ children }: { children?: ReactNode }) {
  const { user, logout, hasRole } = useAuth();
  const navigate = useNavigate();

  const handleLogout = async () => {
    await logout();
    navigate('/login');
  };

  const navItems = [
    { to: '/', label: 'Panel', icon: LayoutDashboard, show: true },
    { to: '/scan', label: 'Escanear QR', icon: QrCode, show: true },
    { to: '/assets', label: 'Inventario', icon: Boxes, show: true },
    { to: '/my-assets', label: 'Mis Equipos', icon: UserCheck, show: true },
    { to: '/notifications', label: 'Alertas', icon: Bell, show: true },
    { to: '/catalogs', label: 'Catálogos', icon: FolderTree, show: hasRole('Admin', 'Encargado') },
    { to: '/admin', label: 'Admin', icon: ShieldCheck, show: hasRole('Admin') }
  ].filter((x) => x.show);

  return (
    <div className="min-h-screen bg-slate-50 flex flex-col md:flex-row">
      {/* Desktop Sidebar */}
      <aside className="hidden md:flex md:w-64 md:flex-col bg-slate-900 text-slate-100 shrink-0">
        <div className="p-5 border-b border-slate-800 flex items-center gap-3">
          <div className="p-2 bg-sky-500/20 text-sky-400 rounded-lg">
            <QrCode className="w-6 h-6" />
          </div>
          <div>
            <Link to="/" className="font-bold text-lg tracking-tight text-white">
              InventarioQR
            </Link>
            <p className="text-xs text-slate-400">Activos y Mantenimiento</p>
          </div>
        </div>

        <nav className="flex-1 p-3 space-y-1">
          {navItems.map((item) => {
            const Icon = item.icon;
            return (
              <NavLink
                key={item.to}
                to={item.to}
                end={item.to === '/'}
                className={({ isActive }) =>
                  `flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm font-medium transition ${
                    isActive
                      ? 'bg-sky-600 text-white'
                      : 'text-slate-300 hover:bg-slate-800 hover:text-white'
                  }`
                }
              >
                <Icon className="w-4 h-4" />
                {item.label}
              </NavLink>
            );
          })}
        </nav>

        {user && (
          <div className="p-4 border-t border-slate-800 space-y-3">
            <div>
              <p className="text-sm font-medium text-white truncate">{user.fullName}</p>
              <p className="text-xs text-slate-400 truncate">{user.email}</p>
              <div className="mt-1 flex flex-wrap gap-1">
                {user.roles.map((r) => (
                  <span key={r} className="text-[10px] uppercase tracking-wider px-1.5 py-0.5 rounded bg-slate-800 text-sky-300">
                    {r}
                  </span>
                ))}
              </div>
            </div>
            <button
              onClick={handleLogout}
              className="w-full flex items-center justify-center gap-2 px-3 py-2 rounded-lg text-xs font-medium bg-slate-800 hover:bg-slate-700 text-slate-200 transition cursor-pointer"
            >
              <LogOut className="w-3.5 h-3.5" />
              Cerrar sesión
            </button>
          </div>
        )}
      </aside>

      {/* Mobile Top Bar */}
      <header className="md:hidden bg-slate-900 text-white px-4 py-3 flex items-center justify-between sticky top-0 z-30">
        <Link to="/" className="flex items-center gap-2 font-bold">
          <QrCode className="w-5 h-5 text-sky-400" />
          <span>InventarioQR</span>
        </Link>
        {user && (
          <div className="flex items-center gap-3">
            <span className="text-xs text-slate-300 truncate max-w-[140px]">{user.fullName}</span>
            <button
              onClick={handleLogout}
              aria-label="Cerrar sesión"
              className="p-1.5 rounded-md bg-slate-800 text-slate-200"
            >
              <LogOut className="w-4 h-4" />
            </button>
          </div>
        )}
      </header>

      {/* Main Content */}
      <main className="flex-1 pb-20 md:pb-8 p-4 md:p-8 max-w-7xl w-full mx-auto">
        {children ?? <Outlet />}
      </main>

      {/* Mobile Bottom Navigation */}
      <nav className="md:hidden fixed bottom-0 inset-x-0 bg-white border-t border-slate-200 flex justify-around py-1.5 z-30">
        {navItems.slice(0, 5).map((item) => {
          const Icon = item.icon;
          return (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.to === '/'}
              className={({ isActive }) =>
                `flex flex-col items-center gap-0.5 px-2 py-1 text-[11px] font-medium ${
                  isActive ? 'text-sky-600' : 'text-slate-500'
                }`
              }
            >
              <Icon className="w-5 h-5" />
              <span>{item.label}</span>
            </NavLink>
          );
        })}
      </nav>
    </div>
  );
}
