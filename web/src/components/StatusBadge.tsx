import type { AssetStatus, MaintenanceType, NotificationStatus } from '../types/api';

const ASSET_STATUS_STYLES: Record<AssetStatus, { label: string; cls: string }> = {
  Active: { label: 'Activo', cls: 'bg-emerald-100 text-emerald-800 border-emerald-200' },
  InRepair: { label: 'En reparación', cls: 'bg-amber-100 text-amber-800 border-amber-200' },
  Retired: { label: 'Baja', cls: 'bg-slate-200 text-slate-700 border-slate-300' },
  Lost: { label: 'Extraviado', cls: 'bg-rose-100 text-rose-800 border-rose-200' }
};

export function AssetStatusBadge({ status }: { status: AssetStatus }) {
  const cfg = ASSET_STATUS_STYLES[status] ?? { label: status, cls: 'bg-slate-100 text-slate-700 border-slate-200' };
  return (
    <span className={`inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium border ${cfg.cls}`}>
      {cfg.label}
    </span>
  );
}

export function MaintenanceTypeBadge({ type }: { type: MaintenanceType }) {
  return type === 'Preventive' ? (
    <span className="inline-flex items-center px-2 py-0.5 rounded-md text-xs font-medium bg-sky-100 text-sky-800">
      Preventivo
    </span>
  ) : (
    <span className="inline-flex items-center px-2 py-0.5 rounded-md text-xs font-medium bg-orange-100 text-orange-800">
      Correctivo
    </span>
  );
}

export function DueBadge({ daysRemaining }: { daysRemaining: number }) {
  if (daysRemaining < 0) {
    return (
      <span className="inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-semibold bg-rose-100 text-rose-800">
        Vencido ({Math.abs(daysRemaining)}d)
      </span>
    );
  }
  if (daysRemaining <= 7) {
    return (
      <span className="inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-semibold bg-amber-100 text-amber-800">
        {daysRemaining === 0 ? 'Vence hoy' : `En ${daysRemaining}d`}
      </span>
    );
  }
  return (
    <span className="inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-medium bg-sky-100 text-sky-800">
      En {daysRemaining}d
    </span>
  );
}

export function NotificationStatusBadge({ status }: { status: NotificationStatus }) {
  const map: Record<NotificationStatus, { label: string; cls: string }> = {
    Pending: { label: 'Pendiente', cls: 'bg-slate-100 text-slate-700' },
    Sent: { label: 'Enviada', cls: 'bg-sky-100 text-sky-800' },
    Failed: { label: 'Error envío', cls: 'bg-rose-100 text-rose-800' },
    Read: { label: 'Leída', cls: 'bg-emerald-100 text-emerald-800' }
  };
  const item = map[status] ?? map.Pending;
  return <span className={`px-2 py-0.5 rounded text-xs font-medium ${item.cls}`}>{item.label}</span>;
}
