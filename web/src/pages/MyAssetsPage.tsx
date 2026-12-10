import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { apiFetch, ApiError } from '../lib/api';
import type { AssignmentDto } from '../types/api';

export function MyAssetsPage() {
  const [activeOnly, setActiveOnly] = useState(true);
  const [items, setItems] = useState<AssignmentDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    setLoading(true);
    setError(null);
    apiFetch<AssignmentDto[]>(`/api/v1/assignments/mine?activeOnly=${activeOnly}`)
      .then(setItems)
      .catch((err) => setError(err instanceof ApiError ? err.detail : 'Error cargando asignaciones.'))
      .finally(() => setLoading(false));
  }, [activeOnly]);

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Mis Equipos Asignados</h1>
          <p className="text-sm text-slate-500">Equipos bajo su responsabilidad directa</p>
        </div>
        <label className="inline-flex items-center gap-2 text-sm text-slate-700 cursor-pointer">
          <input
            type="checkbox"
            checked={activeOnly}
            onChange={(e) => setActiveOnly(e.target.checked)}
            className="rounded border-slate-300"
          />
          Solo asignaciones vigentes
        </label>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-800 text-sm">{error}</div>}

      {loading ? (
        <div className="p-8 text-center text-slate-500 text-sm">Cargando equipos...</div>
      ) : items.length === 0 ? (
        <div className="bg-white rounded-xl border border-slate-200 p-8 text-center text-sm text-slate-500">
          No tiene equipos asignados actualmente.
        </div>
      ) : (
        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
          {items.map((a) => (
            <div key={a.id} className="bg-white rounded-xl border border-slate-200 p-5 shadow-sm space-y-2">
              <div className="flex items-center justify-between">
                <span className="font-mono text-xs px-2 py-0.5 rounded bg-slate-100 text-slate-700 font-semibold">
                  {a.assetInternalTag}
                </span>
                <span
                  className={`text-xs px-2 py-0.5 rounded-full font-medium ${
                    a.returnedAt ? 'bg-slate-100 text-slate-600' : 'bg-emerald-100 text-emerald-800'
                  }`}
                >
                  {a.returnedAt ? 'Devuelto' : 'Vigente'}
                </span>
              </div>
              <Link to={`/a/${a.assetPublicCode}`} className="block font-semibold text-slate-900 hover:text-sky-700">
                {a.assetName}
              </Link>
              <p className="text-xs text-slate-500">
                Asignado el {new Date(a.assignedAt).toLocaleDateString()} · Entregó: {a.deliveredByName || 'Sistema'}
              </p>
              {a.notes && <p className="text-xs text-slate-600">{a.notes}</p>}
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
