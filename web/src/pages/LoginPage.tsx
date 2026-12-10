import { useState, type FormEvent } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { Lock, QrCode } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { ApiError } from '../lib/api';

export function LoginPage() {
  const { login } = useAuth();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const returnUrl = searchParams.get('returnUrl');

  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const safeRedirect = returnUrl && returnUrl.startsWith('/') && !returnUrl.startsWith('//') ? returnUrl : '/';

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      await login(email, password);
      navigate(safeRedirect, { replace: true });
    } catch (err) {
      if (err instanceof ApiError) {
        setError(err.detail || err.title);
      } else {
        setError('No se pudo iniciar sesión.');
      }
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div className="min-h-screen bg-slate-900 flex items-center justify-center p-4">
      <div className="w-full max-w-md bg-white rounded-2xl shadow-xl p-8 space-y-6">
        <div className="text-center space-y-2">
          <div className="mx-auto w-12 h-12 rounded-xl bg-slate-900 text-sky-400 flex items-center justify-center">
            <QrCode className="w-7 h-7" />
          </div>
          <h1 className="text-2xl font-bold text-slate-900">InventarioQR</h1>
          <p className="text-sm text-slate-500">
            Inicie sesión para gestionar equipos, asignaciones y mantenimientos
          </p>
        </div>

        {error && (
          <div role="alert" className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-800 text-sm">
            {error}
          </div>
        )}

        <form onSubmit={handleSubmit} className="space-y-4">
          <div>
            <label htmlFor="email" className="block text-sm font-medium text-slate-700 mb-1">
              Correo electrónico
            </label>
            <input
              id="email"
              type="email"
              required
              autoComplete="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              placeholder="usuario@empresa.local"
              className="w-full px-3.5 py-2.5 rounded-lg border border-slate-300 focus:outline-none focus:ring-2 focus:ring-sky-500 text-sm"
            />
          </div>

          <div>
            <label htmlFor="password" className="block text-sm font-medium text-slate-700 mb-1">
              Contraseña
            </label>
            <input
              id="password"
              type="password"
              required
              autoComplete="current-password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder="••••••••"
              className="w-full px-3.5 py-2.5 rounded-lg border border-slate-300 focus:outline-none focus:ring-2 focus:ring-sky-500 text-sm"
            />
          </div>

          <button
            type="submit"
            disabled={submitting}
            className="w-full flex items-center justify-center gap-2 py-2.5 px-4 rounded-lg bg-slate-900 hover:bg-slate-800 disabled:opacity-60 text-white font-medium text-sm transition cursor-pointer"
          >
            <Lock className="w-4 h-4" />
            {submitting ? 'Ingresando...' : 'Ingresar'}
          </button>
        </form>

        {import.meta.env.DEV && (
          <div className="pt-4 border-t border-slate-100 text-xs text-slate-500 space-y-1">
            <p className="font-semibold text-slate-700">Accesos de desarrollo:</p>
            <div className="grid grid-cols-2 gap-1.5">
              <button
                type="button"
                onClick={() => {
                  setEmail('admin@empresa.local');
                  setPassword('Admin123!');
                }}
                className="text-left px-2 py-1 rounded bg-slate-100 hover:bg-slate-200 cursor-pointer"
              >
                Admin
              </button>
              <button
                type="button"
                onClick={() => {
                  setEmail('encargado@empresa.local');
                  setPassword('Encargado123!');
                }}
                className="text-left px-2 py-1 rounded bg-slate-100 hover:bg-slate-200 cursor-pointer"
              >
                Encargado
              </button>
              <button
                type="button"
                onClick={() => {
                  setEmail('tecnico@empresa.local');
                  setPassword('Tecnico123!');
                }}
                className="text-left px-2 py-1 rounded bg-slate-100 hover:bg-slate-200 cursor-pointer"
              >
                Técnico
              </button>
              <button
                type="button"
                onClick={() => {
                  setEmail('consulta@empresa.local');
                  setPassword('Consulta123!');
                }}
                className="text-left px-2 py-1 rounded bg-slate-100 hover:bg-slate-200 cursor-pointer"
              >
                Consulta
              </button>
            </div>
          </div>
        )}
      </div>
    </div>
  );
}
