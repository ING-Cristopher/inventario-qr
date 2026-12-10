import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { Bell, Check } from 'lucide-react';
import { apiFetch, ApiError } from '../lib/api';
import type { NotificationDto, PagedResult } from '../types/api';
import { NotificationStatusBadge } from '../components/StatusBadge';

export function NotificationsPage() {
  const [unreadOnly, setUnreadOnly] = useState(false);
  const [items, setItems] = useState<NotificationDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const res = await apiFetch<PagedResult<NotificationDto>>(
        `/api/v1/notifications?unreadOnly=${unreadOnly}&pageSize=50`
      );
      setItems(res.items);
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error cargando notificaciones.');
    } finally {
      setLoading(false);
    }
  }, [unreadOnly]);

  useEffect(() => {
    void load();
  }, [load]);

  const markRead = async (id: string) => {
    await apiFetch(`/api/v1/notifications/${id}/read`, { method: 'POST' });
    await load();
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Alertas y Notificaciones</h1>
          <p className="text-sm text-slate-500">Avisos automáticos de mantenimiento preventivo y garantías</p>
        </div>
        <label className="inline-flex items-center gap-2 text-sm text-slate-700 cursor-pointer">
          <input
            type="checkbox"
            checked={unreadOnly}
            onChange={(e) => setUnreadOnly(e.target.checked)}
            className="rounded border-slate-300"
          />
          Solo sin leer
        </label>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-800 text-sm">{error}</div>}

      <div className="bg-white rounded-xl border border-slate-200 shadow-sm overflow-hidden">
        {loading ? (
          <div className="p-8 text-center text-slate-500 text-sm">Cargando alertas...</div>
        ) : items.length === 0 ? (
          <div className="p-8 text-center text-slate-500 text-sm flex flex-col items-center gap-2">
            <Bell className="w-8 h-8 text-slate-300" />
            <span>No hay notificaciones para mostrar.</span>
          </div>
        ) : (
          <ul className="divide-y divide-slate-100">
            {items.map((n) => (
              <li key={n.id} className={`p-4 sm:p-5 flex flex-col sm:flex-row sm:items-center justify-between gap-3 ${n.readAt ? 'bg-white' : 'bg-sky-50/40'}`}>
                <div className="space-y-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <NotificationStatusBadge status={n.status} />
                    <span className="text-xs text-slate-500">{new Date(n.createdAt).toLocaleString()}</span>
                  </div>
                  <p className="font-semibold text-sm text-slate-900">{n.title}</p>
                  <p className="text-sm text-slate-600">{n.message}</p>
                  {n.assetPublicCode && (
                    <Link to={`/a/${n.assetPublicCode}`} className="inline-block text-xs font-medium text-sky-700 hover:underline pt-1">
                      Ir a ficha del equipo ({n.assetName})
                    </Link>
                  )}
                </div>

                {!n.readAt && (
                  <button
                    type="button"
                    onClick={() => void markRead(n.id)}
                    className="shrink-0 inline-flex items-center gap-1 px-3 py-1.5 rounded-lg border border-slate-300 bg-white hover:bg-slate-50 text-xs font-medium cursor-pointer"
                  >
                    <Check className="w-3.5 h-3.5" /> Marcar leída
                  </button>
                )}
              </li>
            ))}
          </ul>
        )}
      </div>
    </div>
  );
}
