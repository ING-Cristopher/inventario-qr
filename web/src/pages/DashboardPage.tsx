import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { AlertTriangle, BellRing, Boxes, CheckCircle2, QrCode, ShieldAlert, Wrench } from 'lucide-react';
import { apiFetch, ApiError } from '../lib/api';
import { useAuth } from '../context/AuthContext';
import type { AlertEvaluationResult, DashboardSummary } from '../types/api';
import { DueBadge } from '../components/StatusBadge';

export function DashboardPage() {
  const { hasRole } = useAuth();
  const [summary, setSummary] = useState<DashboardSummary | null>(null);
  const [days, setDays] = useState(30);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [evalMessage, setEvalMessage] = useState<string | null>(null);
  const [evaluating, setEvaluating] = useState(false);

  const load = async (windowDays: number) => {
    setLoading(true);
    setError(null);
    try {
      const data = await apiFetch<DashboardSummary>(`/api/v1/dashboard/summary?days=${windowDays}`);
      setSummary(data);
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error cargando el panel.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void load(days);
  }, [days]);

  const handleEvaluateAlerts = async () => {
    setEvaluating(true);
    setEvalMessage(null);
    try {
      const res = await apiFetch<AlertEvaluationResult>('/api/v1/notifications/evaluate', { method: 'POST' });
      setEvalMessage(
        `Evaluación completada: ${res.notificationsCreated} notificaciones nuevas, ${res.emailsSent} correos enviados (${res.emailsFailed} fallidos).`
      );
      await load(days);
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error ejecutando alertas.');
    } finally {
      setEvaluating(false);
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Panel de Control</h1>
          <p className="text-sm text-slate-500">Resumen de activos, vencimientos y alertas preventivas</p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <Link
            to="/scan"
            className="inline-flex items-center gap-2 px-4 py-2 rounded-lg bg-sky-600 hover:bg-sky-700 text-white text-sm font-medium transition"
          >
            <QrCode className="w-4 h-4" />
            Escanear QR
          </Link>
          {hasRole('Admin') && (
            <button
              onClick={handleEvaluateAlerts}
              disabled={evaluating}
              className="inline-flex items-center gap-2 px-4 py-2 rounded-lg bg-slate-900 hover:bg-slate-800 disabled:opacity-60 text-white text-sm font-medium transition cursor-pointer"
            >
              <BellRing className="w-4 h-4" />
              {evaluating ? 'Evaluando...' : 'Evaluar alertas ahora'}
            </button>
          )}
        </div>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-800 text-sm">{error}</div>}
      {evalMessage && (
        <div className="p-3 rounded-lg bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">
          {evalMessage}
        </div>
      )}

      {loading && !summary ? (
        <div className="p-8 text-center text-slate-500">Cargando métricas...</div>
      ) : summary ? (
        <>
          <div className="grid grid-cols-2 lg:grid-cols-4 gap-4">
            <StatCard title="Total activos" value={summary.totalAssets} sub={`${summary.activeAssets} operativos`} icon={Boxes} color="slate" />
            <StatCard title="Asignados" value={summary.assignedAssets} sub={`${summary.inRepairAssets} en reparación`} icon={CheckCircle2} color="sky" />
            <StatCard title="Mant. vencidos" value={summary.overdueMaintenances} sub={`${summary.dueSoonMaintenances} próximos (${days}d)`} icon={Wrench} color="rose" />
            <StatCard title="Garantías / Alertas" value={summary.expiringWarranties} sub={`${summary.unreadNotifications} alertas sin leer`} icon={ShieldAlert} color="amber" />
          </div>

          <div className="bg-white rounded-xl border border-slate-200 shadow-sm overflow-hidden">
            <div className="p-4 sm:p-5 border-b border-slate-200 flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
              <div className="flex items-center gap-2">
                <AlertTriangle className="w-5 h-5 text-amber-600" />
                <h2 className="font-semibold text-slate-900">Vencimientos próximos y atrasados</h2>
              </div>
              <select
                aria-label="Ventana de días"
                value={days}
                onChange={(e) => setDays(Number(e.target.value))}
                className="px-3 py-1.5 rounded-lg border border-slate-300 text-sm bg-white"
              >
                <option value={7}>Próximos 7 días</option>
                <option value={15}>Próximos 15 días</option>
                <option value={30}>Próximos 30 días</option>
                <option value={90}>Próximos 90 días</option>
              </select>
            </div>

            {summary.upcomingItems.length === 0 ? (
              <div className="p-8 text-center text-sm text-slate-500">
                No hay mantenimientos ni garantías por vencer en esta ventana.
              </div>
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full text-left text-sm">
                  <thead className="bg-slate-50 text-slate-600 border-b border-slate-200">
                    <tr>
                      <th className="py-3 px-4 font-medium">Tipo</th>
                      <th className="py-3 px-4 font-medium">Equipo</th>
                      <th className="py-3 px-4 font-medium">Detalle</th>
                      <th className="py-3 px-4 font-medium">Fecha límite</th>
                      <th className="py-3 px-4 font-medium">Estado</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {summary.upcomingItems.map((item) => (
                      <tr key={`${item.kind}-${item.entityId}`} className="hover:bg-slate-50">
                        <td className="py-3 px-4">
                          <span className="text-xs font-medium px-2 py-0.5 rounded bg-slate-100 text-slate-700">
                            {item.kind === 'Maintenance' ? 'Mantenimiento' : 'Garantía'}
                          </span>
                        </td>
                        <td className="py-3 px-4">
                          <Link to={`/a/${item.assetPublicCode}`} className="font-medium text-sky-700 hover:underline">
                            {item.assetInternalTag} — {item.assetName}
                          </Link>
                        </td>
                        <td className="py-3 px-4 text-slate-600">{item.title}</td>
                        <td className="py-3 px-4 font-mono text-xs">{item.dueDate}</td>
                        <td className="py-3 px-4">
                          <DueBadge daysRemaining={item.daysRemaining} />
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </>
      ) : null}
    </div>
  );
}

function StatCard({
  title,
  value,
  sub,
  icon: Icon,
  color
}: {
  title: string;
  value: number;
  sub: string;
  icon: typeof Boxes;
  color: 'slate' | 'sky' | 'rose' | 'amber';
}) {
  const palette = {
    slate: 'bg-slate-100 text-slate-700',
    sky: 'bg-sky-100 text-sky-700',
    rose: 'bg-rose-100 text-rose-700',
    amber: 'bg-amber-100 text-amber-700'
  }[color];

  return (
    <div className="bg-white rounded-xl border border-slate-200 p-4 sm:p-5 shadow-sm">
      <div className="flex items-center justify-between">
        <p className="text-xs font-medium text-slate-500 uppercase tracking-wide">{title}</p>
        <div className={`p-2 rounded-lg ${palette}`}>
          <Icon className="w-4 h-4" />
        </div>
      </div>
      <p className="mt-2 text-2xl sm:text-3xl font-bold text-slate-900">{value}</p>
      <p className="mt-1 text-xs text-slate-500">{sub}</p>
    </div>
  );
}
