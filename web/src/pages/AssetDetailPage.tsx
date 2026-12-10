import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import {
  ArrowLeft,
  CalendarClock,
  Download,
  FileText,
  History,
  LogIn,
  Paperclip,
  Plus,
  QrCode,
  Shield,
  Trash2,
  UserCheck,
  UserMinus,
  Wrench
} from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { apiDownload, apiFetch, ApiError, getAccessToken } from '../lib/api';
import type {
  AssetDetail,
  AssetStatus,
  AssignmentDto,
  MaintenanceType,
  PublicAsset,
  UserSummary
} from '../types/api';
import { AssetStatusBadge, MaintenanceTypeBadge } from '../components/StatusBadge';

type TabKey = 'overview' | 'maintenance' | 'warranties' | 'attachments';

export function AssetDetailPage() {
  const { publicCode, id } = useParams<{ publicCode?: string; id?: string }>();
  const { user, isReady, hasRole } = useAuth();
  const navigate = useNavigate();

  const [publicAsset, setPublicAsset] = useState<PublicAsset | null>(null);
  const [asset, setAsset] = useState<AssetDetail | null>(null);
  const [assignments, setAssignments] = useState<AssignmentDto[]>([]);
  const [assignableUsers, setAssignableUsers] = useState<UserSummary[]>([]);
  const [qrPreviewUrl, setQrPreviewUrl] = useState<string | null>(null);
  const [activeTab, setActiveTab] = useState<TabKey>('overview');
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [feedback, setFeedback] = useState<string | null>(null);

  // Formularios
  const [showAssignForm, setShowAssignForm] = useState(false);
  const [assignUserId, setAssignUserId] = useState('');
  const [assignName, setAssignName] = useState('');
  const [assignDept, setAssignDept] = useState('');
  const [assignNotes, setAssignNotes] = useState('');

  const [showReturnForm, setShowReturnForm] = useState(false);
  const [returnNotes, setReturnNotes] = useState('');

  const [showEditForm, setShowEditForm] = useState(false);
  const [editStatus, setEditStatus] = useState<AssetStatus>('Active');
  const [editDept, setEditDept] = useState('');
  const [editNotes, setEditNotes] = useState('');

  const [showMaintForm, setShowMaintForm] = useState(false);
  const [maintType, setMaintType] = useState<MaintenanceType>('Preventive');
  const [maintPlanId, setMaintPlanId] = useState('');
  const [maintDesc, setMaintDesc] = useState('');
  const [maintCost, setMaintCost] = useState('');
  const [maintParts, setMaintParts] = useState('');
  const [maintNewStatus, setMaintNewStatus] = useState<AssetStatus | ''>('');

  const [showPlanForm, setShowPlanForm] = useState(false);
  const [planTitle, setPlanTitle] = useState('');
  const [planInterval, setPlanInterval] = useState('90');
  const [planNextDate, setPlanNextDate] = useState(() => new Date().toISOString().slice(0, 10));
  const [planResponsibleId, setPlanResponsibleId] = useState('');

  const [showWarrantyForm, setShowWarrantyForm] = useState(false);
  const [wProvider, setWProvider] = useState('');
  const [wStart, setWStart] = useState(() => new Date().toISOString().slice(0, 10));
  const [wEnd, setWEnd] = useState(() => new Date().toISOString().slice(0, 10));
  const [wTerms, setWTerms] = useState('');

  const [uploading, setUploading] = useState(false);

  const loadData = useCallback(async () => {
    if (!isReady) return;
    setLoading(true);
    setError(null);

    try {
      if (!user && publicCode) {
        const pub = await apiFetch<PublicAsset>(`/api/v1/assets/public/${encodeURIComponent(publicCode)}`, {}, true);
        setPublicAsset(pub);
        setAsset(null);
        return;
      }

      if (!user && id) {
        navigate(`/login?returnUrl=${encodeURIComponent(`/assets/${id}`)}`, { replace: true });
        return;
      }

      const detail = publicCode
        ? await apiFetch<AssetDetail>(`/api/v1/assets/by-code/${encodeURIComponent(publicCode)}`)
        : await apiFetch<AssetDetail>(`/api/v1/assets/${encodeURIComponent(id!)}`);

      setAsset(detail);
      setEditStatus(detail.status);
      setEditDept(detail.department ?? '');
      setEditNotes(detail.notes ?? '');
      setPublicAsset(null);

      const history = await apiFetch<AssignmentDto[]>(`/api/v1/assets/${detail.id}/assignments`);
      setAssignments(history);

      if (hasRole('Admin', 'Encargado')) {
        const users = await apiFetch<UserSummary[]>('/api/v1/auth/users/assignable');
        setAssignableUsers(users);
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'No se pudo cargar el equipo.');
    } finally {
      setLoading(false);
    }
  }, [isReady, user, publicCode, id, hasRole, navigate]);

  useEffect(() => {
    void loadData();
  }, [loadData]);

  useEffect(() => {
    let active = true;
    let objectUrl: string | null = null;

    if (asset && user) {
      const token = getAccessToken();
      fetch(`/api/v1/assets/${asset.id}/qr?format=png`, {
        headers: token ? { Authorization: `Bearer ${token}` } : undefined,
        credentials: 'include'
      })
        .then((res) => (res.ok ? res.blob() : null))
        .then((blob) => {
          if (active && blob) {
            objectUrl = URL.createObjectURL(blob);
            setQrPreviewUrl(objectUrl);
          }
        })
        .catch(() => undefined);
    }

    return () => {
      active = false;
      if (objectUrl) URL.revokeObjectURL(objectUrl);
    };
  }, [asset, user]);

  const handleAssign = async (e: FormEvent) => {
    e.preventDefault();
    if (!asset) return;
    setError(null);
    try {
      await apiFetch(`/api/v1/assets/${asset.id}/assign`, {
        method: 'POST',
        body: JSON.stringify({
          assigneeUserId: assignUserId || null,
          assigneeName: assignUserId ? null : assignName,
          department: assignDept || null,
          notes: assignNotes || null
        })
      });
      setShowAssignForm(false);
      setAssignUserId('');
      setAssignName('');
      setAssignDept('');
      setAssignNotes('');
      setFeedback('Equipo asignado correctamente.');
      await loadData();
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error asignando equipo.');
    }
  };

  const handleReturn = async (e: FormEvent) => {
    e.preventDefault();
    if (!asset) return;
    setError(null);
    try {
      await apiFetch(`/api/v1/assets/${asset.id}/return`, {
        method: 'POST',
        body: JSON.stringify({ returnNotes: returnNotes || null })
      });
      setShowReturnForm(false);
      setReturnNotes('');
      setFeedback('Devolución registrada.');
      await loadData();
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error registrando devolución.');
    }
  };

  const handleEditAsset = async (e: FormEvent) => {
    e.preventDefault();
    if (!asset) return;
    setError(null);
    try {
      await apiFetch(`/api/v1/assets/${asset.id}`, {
        method: 'PUT',
        body: JSON.stringify({
          internalTag: asset.internalTag,
          name: asset.name,
          categoryId: asset.categoryId,
          brand: asset.brand,
          model: asset.model,
          serialNumber: asset.serialNumber,
          purchaseDate: asset.purchaseDate,
          purchaseCost: asset.purchaseCost,
          supplier: asset.supplier,
          status: editStatus,
          locationId: asset.locationId,
          department: editDept || null,
          notes: editNotes || null
        })
      });
      setShowEditForm(false);
      setFeedback('Equipo actualizado.');
      await loadData();
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error actualizando equipo.');
    }
  };

  const handleRegisterMaintenance = async (e: FormEvent) => {
    e.preventDefault();
    if (!asset) return;
    setError(null);
    try {
      await apiFetch(`/api/v1/assets/${asset.id}/maintenance`, {
        method: 'POST',
        body: JSON.stringify({
          maintenancePlanId: maintPlanId || null,
          type: maintType,
          description: maintDesc,
          cost: maintCost ? Number(maintCost) : null,
          partsUsed: maintParts || null,
          newAssetStatus: maintNewStatus || null
        })
      });
      setShowMaintForm(false);
      setMaintPlanId('');
      setMaintDesc('');
      setMaintCost('');
      setMaintParts('');
      setMaintNewStatus('');
      setFeedback('Mantenimiento registrado y fechas actualizadas.');
      setActiveTab('maintenance');
      await loadData();
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error registrando mantenimiento.');
    }
  };

  const handleCreatePlan = async (e: FormEvent) => {
    e.preventDefault();
    if (!asset) return;
    setError(null);
    try {
      await apiFetch(`/api/v1/assets/${asset.id}/maintenance-plans`, {
        method: 'POST',
        body: JSON.stringify({
          title: planTitle,
          intervalDays: Number(planInterval),
          nextDueDate: planNextDate,
          responsibleUserId: planResponsibleId || null,
          isActive: true
        })
      });
      setShowPlanForm(false);
      setPlanTitle('');
      setFeedback('Plan preventivo creado.');
      await loadData();
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error creando plan.');
    }
  };

  const handleCreateWarranty = async (e: FormEvent) => {
    e.preventDefault();
    if (!asset) return;
    setError(null);
    try {
      await apiFetch(`/api/v1/assets/${asset.id}/warranties`, {
        method: 'POST',
        body: JSON.stringify({
          provider: wProvider,
          startDate: wStart,
          endDate: wEnd,
          terms: wTerms || null
        })
      });
      setShowWarrantyForm(false);
      setWProvider('');
      setWTerms('');
      setFeedback('Garantía registrada.');
      await loadData();
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error registrando garantía.');
    }
  };

  const handleFileUpload = async (file: File | undefined) => {
    if (!file || !asset) return;
    setUploading(true);
    setError(null);
    try {
      const form = new FormData();
      form.append('file', file);
      await apiFetch(`/api/v1/assets/${asset.id}/attachments`, {
        method: 'POST',
        body: form
      });
      setFeedback(`Archivo '${file.name}' adjuntado correctamente.`);
      await loadData();
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error subiendo archivo.');
    } finally {
      setUploading(false);
    }
  };

  const handleDeleteAttachment = async (attachmentId: string) => {
    setError(null);
    try {
      await apiFetch(`/api/v1/attachments/${attachmentId}`, { method: 'DELETE' });
      setFeedback('Adjunto eliminado.');
      await loadData();
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error eliminando adjunto.');
    }
  };

  if (loading) {
    return <div className="p-8 text-center text-slate-500">Cargando ficha del activo...</div>;
  }

  // Vista pública anónima (sin datos sensibles)
  if (!user && publicAsset) {
    return (
      <div className="min-h-screen bg-slate-100 flex items-center justify-center p-4">
        <div className="max-w-md w-full bg-white rounded-2xl shadow-lg border border-slate-200 p-6 space-y-5">
          <div className="flex items-center justify-between">
            <span className="inline-flex items-center gap-1.5 text-xs font-mono bg-slate-100 px-2.5 py-1 rounded-md text-slate-700">
              <QrCode className="w-3.5 h-3.5" />
              {publicAsset.publicCode}
            </span>
            <AssetStatusBadge status={publicAsset.status} />
          </div>

          <div>
            <p className="text-xs uppercase tracking-wide text-slate-500 font-medium">{publicAsset.internalTag}</p>
            <h1 className="text-xl font-bold text-slate-900 mt-0.5">{publicAsset.name}</h1>
          </div>

          <div className="p-4 rounded-xl bg-sky-50 border border-sky-200 text-sky-900 text-sm">
            {publicAsset.contactNotice}
          </div>

          <Link
            to={`/login?returnUrl=${encodeURIComponent(`/a/${publicAsset.publicCode}`)}`}
            className="w-full flex items-center justify-center gap-2 py-2.5 px-4 rounded-lg bg-slate-900 hover:bg-slate-800 text-white font-medium text-sm transition"
          >
            <LogIn className="w-4 h-4" />
            Iniciar sesión para gestionar
          </Link>
        </div>
      </div>
    );
  }

  if (error && !asset) {
    return (
      <div className="max-w-lg mx-auto p-6 bg-white rounded-xl border border-rose-200 text-center space-y-4 mt-8">
        <p className="text-rose-700 font-medium">{error}</p>
        <Link to="/assets" className="inline-flex items-center gap-2 text-sm text-sky-700 hover:underline">
          <ArrowLeft className="w-4 h-4" /> Volver al inventario
        </Link>
      </div>
    );
  }

  if (!asset) return null;

  const canManage = hasRole('Admin', 'Encargado');
  const canMaintain = hasRole('Admin', 'Encargado', 'Tecnico');

  return (
    <div className="space-y-6">
      <div className="flex items-center gap-2 text-sm text-slate-500">
        <Link to="/assets" className="inline-flex items-center gap-1 hover:text-slate-800">
          <ArrowLeft className="w-4 h-4" /> Inventario
        </Link>
        <span>/</span>
        <span className="font-mono text-slate-700">{asset.internalTag}</span>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-800 text-sm">{error}</div>}
      {feedback && (
        <div className="p-3 rounded-lg bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{feedback}</div>
      )}

      {/* Encabezado + QR */}
      <div className="bg-white rounded-xl border border-slate-200 shadow-sm p-5 sm:p-6 flex flex-col lg:flex-row gap-6 justify-between">
        <div className="space-y-3 flex-1">
          <div className="flex flex-wrap items-center gap-2">
            <span className="font-mono text-xs px-2.5 py-1 rounded bg-slate-100 text-slate-800 font-semibold">
              {asset.internalTag}
            </span>
            <AssetStatusBadge status={asset.status} />
            <span className="text-xs text-slate-500">{asset.categoryName}</span>
          </div>

          <h1 className="text-2xl font-bold text-slate-900">{asset.name}</h1>

          <div className="grid grid-cols-2 sm:grid-cols-3 gap-3 text-sm pt-1">
            <div>
              <p className="text-xs text-slate-500">Ubicación</p>
              <p className="font-medium text-slate-800">{asset.locationName}</p>
            </div>
            <div>
              <p className="text-xs text-slate-500">Departamento</p>
              <p className="font-medium text-slate-800">{asset.department || '—'}</p>
            </div>
            <div>
              <p className="text-xs text-slate-500">Responsable actual</p>
              <p className="font-medium text-slate-800">
                {asset.currentAssignment ? asset.currentAssignment.assigneeName : 'Disponible (sin asignar)'}
              </p>
            </div>
          </div>

          {/* Botones de acción rápida */}
          <div className="flex flex-wrap gap-2 pt-3">
            {canManage && !asset.currentAssignment && (
              <button
                onClick={() => {
                  setShowAssignForm((v) => !v);
                  setShowReturnForm(false);
                }}
                className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg bg-sky-600 hover:bg-sky-700 text-white text-sm font-medium cursor-pointer"
              >
                <UserCheck className="w-4 h-4" />
                Asignar responsable
              </button>
            )}
            {canManage && asset.currentAssignment && (
              <button
                onClick={() => {
                  setShowReturnForm((v) => !v);
                  setShowAssignForm(false);
                }}
                className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg bg-amber-600 hover:bg-amber-700 text-white text-sm font-medium cursor-pointer"
              >
                <UserMinus className="w-4 h-4" />
                Registrar devolución
              </button>
            )}
            {canMaintain && (
              <button
                onClick={() => setShowMaintForm((v) => !v)}
                className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg bg-slate-900 hover:bg-slate-800 text-white text-sm font-medium cursor-pointer"
              >
                <Wrench className="w-4 h-4" />
                Registrar mantenimiento
              </button>
            )}
            {canManage && (
              <button
                onClick={() => setShowEditForm((v) => !v)}
                className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg border border-slate-300 bg-white hover:bg-slate-50 text-slate-800 text-sm font-medium cursor-pointer"
              >
                Editar estado/notas
              </button>
            )}
          </div>
        </div>

        {/* Tarjeta QR */}
        <div className="lg:w-60 shrink-0 bg-slate-50 rounded-xl border border-slate-200 p-4 flex flex-col items-center justify-center gap-3">
          {qrPreviewUrl ? (
            <img src={qrPreviewUrl} alt={`QR ${asset.internalTag}`} className="w-36 h-36 bg-white p-1.5 rounded border border-slate-200" />
          ) : (
            <div className="w-36 h-36 bg-white rounded border border-slate-200 flex items-center justify-center text-slate-400">
              <QrCode className="w-12 h-12" />
            </div>
          )}
          <div className="text-center">
            <p className="text-[11px] text-slate-500">Código QR</p>
            <p className="font-mono text-xs font-semibold text-slate-800">{asset.publicCode}</p>
          </div>
          <div className="flex gap-1.5 w-full">
            <button
              type="button"
              onClick={() => void apiDownload(`/api/v1/assets/${asset.id}/qr?format=png`, `${asset.internalTag}.png`)}
              className="flex-1 inline-flex items-center justify-center gap-1 px-2 py-1.5 rounded border border-slate-300 bg-white hover:bg-slate-100 text-xs font-medium cursor-pointer"
            >
              <Download className="w-3 h-3" /> PNG
            </button>
            <button
              type="button"
              onClick={() => void apiDownload(`/api/v1/assets/${asset.id}/qr?format=svg`, `${asset.internalTag}.svg`)}
              className="flex-1 inline-flex items-center justify-center gap-1 px-2 py-1.5 rounded border border-slate-300 bg-white hover:bg-slate-100 text-xs font-medium cursor-pointer"
            >
              <Download className="w-3 h-3" /> SVG
            </button>
            <button
              type="button"
              onClick={() =>
                void apiDownload(`/api/v1/assets/qr-batch`, `etiqueta-${asset.internalTag}.pdf`, {
                  method: 'POST',
                  headers: { 'Content-Type': 'application/json' },
                  body: JSON.stringify({ assetIds: [asset.id] })
                })
              }
              className="flex-1 inline-flex items-center justify-center gap-1 px-2 py-1.5 rounded border border-slate-300 bg-white hover:bg-slate-100 text-xs font-medium cursor-pointer"
            >
              <FileText className="w-3 h-3" /> PDF
            </button>
          </div>
        </div>
      </div>

      {/* Formularios rápidos */}
      {showAssignForm && (
        <form onSubmit={handleAssign} className="bg-white rounded-xl border border-sky-200 p-5 space-y-4">
          <h2 className="font-semibold text-slate-900">Asignar equipo</h2>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-medium text-slate-600 mb-1">Usuario registrado</label>
              <select
                value={assignUserId}
                onChange={(e) => setAssignUserId(e.target.value)}
                className="w-full px-3 py-2 rounded-lg border border-slate-300 text-sm"
              >
                <option value="">-- Asignación externa / manual --</option>
                {assignableUsers.map((u) => (
                  <option key={u.id} value={u.id}>
                    {u.fullName} ({u.department || u.email})
                  </option>
                ))}
              </select>
            </div>
            {!assignUserId && (
              <div>
                <label className="block text-xs font-medium text-slate-600 mb-1">Nombre del responsable</label>
                <input
                  required
                  value={assignName}
                  onChange={(e) => setAssignName(e.target.value)}
                  className="w-full px-3 py-2 rounded-lg border border-slate-300 text-sm"
                />
              </div>
            )}
            <div>
              <label className="block text-xs font-medium text-slate-600 mb-1">Departamento / Área</label>
              <input
                value={assignDept}
                onChange={(e) => setAssignDept(e.target.value)}
                className="w-full px-3 py-2 rounded-lg border border-slate-300 text-sm"
              />
            </div>
            <div>
              <label className="block text-xs font-medium text-slate-600 mb-1">Observaciones</label>
              <input
                value={assignNotes}
                onChange={(e) => setAssignNotes(e.target.value)}
                className="w-full px-3 py-2 rounded-lg border border-slate-300 text-sm"
              />
            </div>
          </div>
          <div className="flex gap-2">
            <button type="submit" className="px-4 py-2 rounded-lg bg-sky-600 text-white text-sm font-medium cursor-pointer">
              Confirmar asignación
            </button>
            <button type="button" onClick={() => setShowAssignForm(false)} className="px-4 py-2 rounded-lg bg-slate-100 text-sm cursor-pointer">
              Cancelar
            </button>
          </div>
        </form>
      )}

      {showReturnForm && (
        <form onSubmit={handleReturn} className="bg-white rounded-xl border border-amber-200 p-5 space-y-4">
          <h2 className="font-semibold text-slate-900">Registrar devolución</h2>
          <div>
            <label className="block text-xs font-medium text-slate-600 mb-1">Notas de recepción / estado</label>
            <input
              value={returnNotes}
              onChange={(e) => setReturnNotes(e.target.value)}
              placeholder="Ej. Entregado completo y operativo"
              className="w-full px-3 py-2 rounded-lg border border-slate-300 text-sm"
            />
          </div>
          <div className="flex gap-2">
            <button type="submit" className="px-4 py-2 rounded-lg bg-amber-600 text-white text-sm font-medium cursor-pointer">
              Confirmar devolución
            </button>
            <button type="button" onClick={() => setShowReturnForm(false)} className="px-4 py-2 rounded-lg bg-slate-100 text-sm cursor-pointer">
              Cancelar
            </button>
          </div>
        </form>
      )}

      {showEditForm && (
        <form onSubmit={handleEditAsset} className="bg-white rounded-xl border border-slate-300 p-5 space-y-4">
          <h2 className="font-semibold text-slate-900">Editar estado y notas</h2>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-medium text-slate-600 mb-1">Estado</label>
              <select
                value={editStatus}
                onChange={(e) => setEditStatus(e.target.value as AssetStatus)}
                className="w-full px-3 py-2 rounded-lg border border-slate-300 text-sm"
              >
                <option value="Active">Activo</option>
                <option value="InRepair">En reparación</option>
                <option value="Retired">Baja</option>
                <option value="Lost">Extraviado</option>
              </select>
            </div>
            <div>
              <label className="block text-xs font-medium text-slate-600 mb-1">Departamento</label>
              <input
                value={editDept}
                onChange={(e) => setEditDept(e.target.value)}
                className="w-full px-3 py-2 rounded-lg border border-slate-300 text-sm"
              />
            </div>
            <div className="sm:col-span-2">
              <label className="block text-xs font-medium text-slate-600 mb-1">Notas</label>
              <textarea
                rows={2}
                value={editNotes}
                onChange={(e) => setEditNotes(e.target.value)}
                className="w-full px-3 py-2 rounded-lg border border-slate-300 text-sm"
              />
            </div>
          </div>
          <div className="flex gap-2">
            <button type="submit" className="px-4 py-2 rounded-lg bg-slate-900 text-white text-sm font-medium cursor-pointer">
              Guardar cambios
            </button>
            <button type="button" onClick={() => setShowEditForm(false)} className="px-4 py-2 rounded-lg bg-slate-100 text-sm cursor-pointer">
              Cancelar
            </button>
          </div>
        </form>
      )}

      {showMaintForm && (
        <form onSubmit={handleRegisterMaintenance} className="bg-white rounded-xl border border-slate-300 p-5 space-y-4">
          <h2 className="font-semibold text-slate-900">Registrar mantenimiento</h2>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-medium text-slate-600 mb-1">Tipo</label>
              <select
                value={maintType}
                onChange={(e) => setMaintType(e.target.value as MaintenanceType)}
                className="w-full px-3 py-2 rounded-lg border border-slate-300 text-sm"
              >
                <option value="Preventive">Preventivo</option>
                <option value="Corrective">Correctivo</option>
              </select>
            </div>
            <div>
              <label className="block text-xs font-medium text-slate-600 mb-1">Plan preventivo asociado (opcional)</label>
              <select
                value={maintPlanId}
                onChange={(e) => setMaintPlanId(e.target.value)}
                className="w-full px-3 py-2 rounded-lg border border-slate-300 text-sm"
              >
                <option value="">-- Ninguno --</option>
                {asset.maintenancePlans.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.title} (próx: {p.nextDueDate})
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label className="block text-xs font-medium text-slate-600 mb-1">Costo (USD)</label>
              <input
                type="number"
                step="0.01"
                min="0"
                value={maintCost}
                onChange={(e) => setMaintCost(e.target.value)}
                className="w-full px-3 py-2 rounded-lg border border-slate-300 text-sm"
              />
            </div>
            <div>
              <label className="block text-xs font-medium text-slate-600 mb-1">Actualizar estado del equipo</label>
              <select
                value={maintNewStatus}
                onChange={(e) => setMaintNewStatus(e.target.value as AssetStatus | '')}
                className="w-full px-3 py-2 rounded-lg border border-slate-300 text-sm"
              >
                <option value="">-- Mantener estado actual --</option>
                <option value="Active">Activo</option>
                <option value="InRepair">En reparación</option>
                <option value="Retired">Baja</option>
              </select>
            </div>
            <div className="sm:col-span-2">
              <label className="block text-xs font-medium text-slate-600 mb-1">Repuestos utilizados</label>
              <input
                value={maintParts}
                onChange={(e) => setMaintParts(e.target.value)}
                className="w-full px-3 py-2 rounded-lg border border-slate-300 text-sm"
              />
            </div>
            <div className="sm:col-span-2">
              <label className="block text-xs font-medium text-slate-600 mb-1">Descripción de trabajos realizados</label>
              <textarea
                required
                rows={3}
                value={maintDesc}
                onChange={(e) => setMaintDesc(e.target.value)}
                className="w-full px-3 py-2 rounded-lg border border-slate-300 text-sm"
              />
            </div>
          </div>
          <div className="flex gap-2">
            <button type="submit" className="px-4 py-2 rounded-lg bg-slate-900 text-white text-sm font-medium cursor-pointer">
              Guardar mantenimiento
            </button>
            <button type="button" onClick={() => setShowMaintForm(false)} className="px-4 py-2 rounded-lg bg-slate-100 text-sm cursor-pointer">
              Cancelar
            </button>
          </div>
        </form>
      )}

      {/* Pestañas */}
      <div className="border-b border-slate-200 flex gap-2 overflow-x-auto">
        {(
          [
            ['overview', 'Ficha y Asignaciones', History],
            ['maintenance', `Mantenimiento (${asset.maintenanceRecords.length})`, Wrench],
            ['warranties', `Garantías (${asset.warranties.length})`, Shield],
            ['attachments', `Adjuntos (${asset.attachments.length})`, Paperclip]
          ] as const
        ).map(([key, label, Icon]) => (
          <button
            key={key}
            onClick={() => setActiveTab(key)}
            className={`inline-flex items-center gap-1.5 px-4 py-2.5 text-sm font-medium border-b-2 whitespace-nowrap cursor-pointer ${
              activeTab === key
                ? 'border-sky-600 text-sky-700'
                : 'border-transparent text-slate-500 hover:text-slate-800'
            }`}
          >
            <Icon className="w-4 h-4" />
            {label}
          </button>
        ))}
      </div>

      {activeTab === 'overview' && (
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
            <h3 className="font-semibold text-slate-900">Especificaciones</h3>
            <dl className="grid grid-cols-2 gap-y-3 text-sm">
              <DetailRow label="Marca" value={asset.brand} />
              <DetailRow label="Modelo" value={asset.model} />
              <DetailRow label="N° Serie" value={asset.serialNumber} />
              <DetailRow label="Proveedor" value={asset.supplier} />
              <DetailRow label="Fecha compra" value={asset.purchaseDate} />
              <DetailRow label="Costo compra" value={asset.purchaseCost != null ? `$${asset.purchaseCost.toFixed(2)}` : null} />
            </dl>
            {asset.notes && (
              <div className="pt-2 border-t border-slate-100 text-sm">
                <p className="text-xs text-slate-500">Notas</p>
                <p className="text-slate-700 mt-0.5">{asset.notes}</p>
              </div>
            )}
          </div>

          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
            <h3 className="font-semibold text-slate-900">Historial de asignaciones</h3>
            {assignments.length === 0 ? (
              <p className="text-sm text-slate-500">Sin asignaciones registradas.</p>
            ) : (
              <ul className="divide-y divide-slate-100 text-sm">
                {assignments.map((a) => (
                  <li key={a.id} className="py-2.5">
                    <div className="flex justify-between items-start">
                      <div>
                        <p className="font-medium text-slate-900">{a.assigneeName}</p>
                        <p className="text-xs text-slate-500">
                          {a.department || 'Sin departamento'} · Entregó: {a.deliveredByName || 'Sistema'}
                        </p>
                      </div>
                      <span
                        className={`text-xs px-2 py-0.5 rounded-full font-medium ${
                          a.returnedAt ? 'bg-slate-100 text-slate-600' : 'bg-emerald-100 text-emerald-800'
                        }`}
                      >
                        {a.returnedAt ? 'Devuelto' : 'Vigente'}
                      </span>
                    </div>
                    <p className="text-xs text-slate-500 mt-1">
                      Desde {new Date(a.assignedAt).toLocaleDateString()}
                      {a.returnedAt ? ` hasta ${new Date(a.returnedAt).toLocaleDateString()}` : ''}
                    </p>
                  </li>
                ))}
              </ul>
            )}
          </div>
        </div>
      )}

      {activeTab === 'maintenance' && (
        <div className="space-y-6">
          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-4">
            <div className="flex items-center justify-between">
              <h3 className="font-semibold text-slate-900 flex items-center gap-2">
                <CalendarClock className="w-4 h-4 text-sky-600" />
                Planes de mantenimiento preventivo
              </h3>
              {canManage && (
                <button
                  onClick={() => setShowPlanForm((v) => !v)}
                  className="inline-flex items-center gap-1 px-3 py-1.5 rounded-lg bg-slate-100 hover:bg-slate-200 text-xs font-medium cursor-pointer"
                >
                  <Plus className="w-3.5 h-3.5" /> Nuevo plan
                </button>
              )}
            </div>

            {showPlanForm && (
              <form onSubmit={handleCreatePlan} className="p-4 rounded-lg bg-slate-50 border border-slate-200 grid grid-cols-1 sm:grid-cols-4 gap-3">
                <input
                  required
                  placeholder="Título del plan"
                  value={planTitle}
                  onChange={(e) => setPlanTitle(e.target.value)}
                  className="sm:col-span-2 px-3 py-1.5 rounded border border-slate-300 text-sm bg-white"
                />
                <input
                  type="number"
                  min={1}
                  required
                  placeholder="Cada (días)"
                  value={planInterval}
                  onChange={(e) => setPlanInterval(e.target.value)}
                  className="px-3 py-1.5 rounded border border-slate-300 text-sm bg-white"
                />
                <input
                  type="date"
                  required
                  value={planNextDate}
                  onChange={(e) => setPlanNextDate(e.target.value)}
                  className="px-3 py-1.5 rounded border border-slate-300 text-sm bg-white"
                />
                <select
                  value={planResponsibleId}
                  onChange={(e) => setPlanResponsibleId(e.target.value)}
                  className="sm:col-span-2 px-3 py-1.5 rounded border border-slate-300 text-sm bg-white"
                >
                  <option value="">-- Responsable (opcional) --</option>
                  {assignableUsers.map((u) => (
                    <option key={u.id} value={u.id}>{u.fullName}</option>
                  ))}
                </select>
                <button type="submit" className="px-3 py-1.5 rounded bg-sky-600 text-white text-sm font-medium cursor-pointer">
                  Guardar plan
                </button>
              </form>
            )}

            {asset.maintenancePlans.length === 0 ? (
              <p className="text-sm text-slate-500">No hay planes preventivos configurados.</p>
            ) : (
              <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
                {asset.maintenancePlans.map((p) => (
                  <div key={p.id} className="p-3.5 rounded-lg border border-slate-200 bg-slate-50/70">
                    <div className="flex justify-between items-start gap-2">
                      <p className="font-medium text-sm text-slate-900">{p.title}</p>
                      <span className="text-xs font-mono bg-white px-2 py-0.5 rounded border border-slate-200">
                        c/{p.intervalDays}d
                      </span>
                    </div>
                    <p className="text-xs text-slate-600 mt-1">
                      Próximo vencimiento: <strong>{p.nextDueDate}</strong>
                      {p.responsibleUserName ? ` · Responsable: ${p.responsibleUserName}` : ''}
                    </p>
                  </div>
                ))}
              </div>
            )}
          </div>

          <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
            <h3 className="font-semibold text-slate-900">Historial de reparaciones y revisiones</h3>
            {asset.maintenanceRecords.length === 0 ? (
              <p className="text-sm text-slate-500">Sin registros de mantenimiento todavía.</p>
            ) : (
              <ul className="divide-y divide-slate-100">
                {asset.maintenanceRecords.map((r) => (
                  <li key={r.id} className="py-3 space-y-1">
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <div className="flex items-center gap-2">
                        <MaintenanceTypeBadge type={r.type} />
                        <span className="text-xs text-slate-500">
                          {new Date(r.performedAt).toLocaleString()} · {r.technicianName || 'Técnico'}
                        </span>
                      </div>
                      {r.cost != null && <span className="text-sm font-semibold text-slate-800">${r.cost.toFixed(2)}</span>}
                    </div>
                    <p className="text-sm text-slate-800">{r.description}</p>
                    {r.partsUsed && <p className="text-xs text-slate-500">Repuestos: {r.partsUsed}</p>}
                    {r.nextDueDateCalculated && (
                      <p className="text-xs text-sky-700">Próxima revisión recalculada: {r.nextDueDateCalculated}</p>
                    )}
                  </li>
                ))}
              </ul>
            )}
          </div>
        </div>
      )}

      {activeTab === 'warranties' && (
        <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-4">
          <div className="flex items-center justify-between">
            <h3 className="font-semibold text-slate-900">Garantías del equipo</h3>
            {canManage && (
              <button
                onClick={() => setShowWarrantyForm((v) => !v)}
                className="inline-flex items-center gap-1 px-3 py-1.5 rounded-lg bg-slate-100 hover:bg-slate-200 text-xs font-medium cursor-pointer"
              >
                <Plus className="w-3.5 h-3.5" /> Nueva garantía
              </button>
            )}
          </div>

          {showWarrantyForm && (
            <form onSubmit={handleCreateWarranty} className="p-4 rounded-lg bg-slate-50 border border-slate-200 grid grid-cols-1 sm:grid-cols-4 gap-3">
              <input
                required
                placeholder="Proveedor / Aseguradora"
                value={wProvider}
                onChange={(e) => setWProvider(e.target.value)}
                className="sm:col-span-2 px-3 py-1.5 rounded border border-slate-300 text-sm bg-white"
              />
              <input type="date" required value={wStart} onChange={(e) => setWStart(e.target.value)} className="px-3 py-1.5 rounded border border-slate-300 text-sm bg-white" />
              <input type="date" required value={wEnd} onChange={(e) => setWEnd(e.target.value)} className="px-3 py-1.5 rounded border border-slate-300 text-sm bg-white" />
              <input
                placeholder="Términos / cobertura"
                value={wTerms}
                onChange={(e) => setWTerms(e.target.value)}
                className="sm:col-span-3 px-3 py-1.5 rounded border border-slate-300 text-sm bg-white"
              />
              <button type="submit" className="px-3 py-1.5 rounded bg-sky-600 text-white text-sm font-medium cursor-pointer">
                Guardar garantía
              </button>
            </form>
          )}

          {asset.warranties.length === 0 ? (
            <p className="text-sm text-slate-500">Sin garantías registradas.</p>
          ) : (
            <div className="divide-y divide-slate-100">
              {asset.warranties.map((w) => (
                <div key={w.id} className="py-3 flex flex-col sm:flex-row sm:items-center justify-between gap-2">
                  <div>
                    <p className="font-medium text-sm text-slate-900">{w.provider}</p>
                    <p className="text-xs text-slate-500">{w.terms || 'Sin condiciones adicionales'}</p>
                  </div>
                  <div className="text-xs font-mono text-slate-700">
                    {w.startDate} → <strong>{w.endDate}</strong>
                  </div>
                </div>
              ))}
            </div>
          )}
        </div>
      )}

      {activeTab === 'attachments' && (
        <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-4">
          <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
            <h3 className="font-semibold text-slate-900">Facturas, manuales y fotos</h3>
            {canMaintain && (
              <label className="inline-flex items-center gap-2 px-3.5 py-2 rounded-lg bg-slate-900 text-white text-xs font-medium cursor-pointer">
                <Plus className="w-3.5 h-3.5" />
                {uploading ? 'Subiendo...' : 'Subir archivo (JPG, PNG, WEBP, PDF)'}
                <input
                  type="file"
                  accept=".jpg,.jpeg,.png,.webp,.pdf"
                  className="hidden"
                  disabled={uploading}
                  onChange={(e) => {
                    const file = e.target.files?.[0];
                    e.target.value = '';
                    void handleFileUpload(file);
                  }}
                />
              </label>
            )}
          </div>

          {asset.attachments.length === 0 ? (
            <p className="text-sm text-slate-500">No hay archivos adjuntos.</p>
          ) : (
            <ul className="divide-y divide-slate-100">
              {asset.attachments.map((att) => (
                <li key={att.id} className="py-3 flex items-center justify-between gap-3">
                  <div>
                    <p className="text-sm font-medium text-slate-900">{att.fileName}</p>
                    <p className="text-xs text-slate-500">
                      {(att.sizeBytes / 1024).toFixed(1)} KB · Subido por {att.uploadedByName || 'Usuario'} el{' '}
                      {new Date(att.uploadedAt).toLocaleDateString()}
                    </p>
                  </div>
                  <div className="flex items-center gap-2">
                    <button
                      type="button"
                      onClick={() => void apiDownload(`/api/v1/attachments/${att.id}`, att.fileName)}
                      className="inline-flex items-center gap-1 px-3 py-1.5 rounded border border-slate-300 text-xs font-medium hover:bg-slate-50 cursor-pointer"
                    >
                      <Download className="w-3.5 h-3.5" /> Descargar
                    </button>
                    {canManage && (
                      <button
                        type="button"
                        onClick={() => void handleDeleteAttachment(att.id)}
                        aria-label={`Eliminar ${att.fileName}`}
                        className="p-1.5 rounded text-rose-600 hover:bg-rose-50 cursor-pointer"
                      >
                        <Trash2 className="w-4 h-4" />
                      </button>
                    )}
                  </div>
                </li>
              ))}
            </ul>
          )}
        </div>
      )}
    </div>
  );
}

function DetailRow({ label, value }: { label: string; value: string | null | undefined }) {
  return (
    <div>
      <dt className="text-xs text-slate-500">{label}</dt>
      <dd className="font-medium text-slate-800">{value || '—'}</dd>
    </div>
  );
}
