import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import { Download, Plus, Printer, Search, Upload } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { apiDownload, apiFetch, ApiError } from '../lib/api';
import type {
  AssetCategoryDto,
  AssetListItem,
  AssetStatus,
  CsvImportResult,
  LocationDto,
  PagedResult
} from '../types/api';
import { AssetStatusBadge } from '../components/StatusBadge';

export function AssetsPage() {
  const { hasRole } = useAuth();
  const canManage = hasRole('Admin', 'Encargado');

  const [assets, setAssets] = useState<AssetListItem[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [page, setPage] = useState(1);
  const [q, setQ] = useState('');
  const [status, setStatus] = useState<AssetStatus | ''>('');
  const [categoryId, setCategoryId] = useState('');
  const [locationId, setLocationId] = useState('');

  const [categories, setCategories] = useState<AssetCategoryDto[]>([]);
  const [locations, setLocations] = useState<LocationDto[]>([]);
  const [selectedIds, setSelectedIds] = useState<string[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  // Modal Crear Activo
  const [showCreate, setShowCreate] = useState(false);
  const [internalTag, setInternalTag] = useState('');
  const [name, setName] = useState('');
  const [formCatId, setFormCatId] = useState('');
  const [formLocId, setFormLocId] = useState('');
  const [brand, setBrand] = useState('');
  const [model, setModel] = useState('');
  const [serialNumber, setSerialNumber] = useState('');
  const [department, setDepartment] = useState('');

  // Import CSV
  const [importResult, setImportResult] = useState<CsvImportResult | null>(null);

  useEffect(() => {
    Promise.all([
      apiFetch<AssetCategoryDto[]>('/api/v1/categories'),
      apiFetch<LocationDto[]>('/api/v1/locations')
    ])
      .then(([cats, locs]) => {
        setCategories(cats);
        setLocations(locs);
        if (cats[0]) setFormCatId(cats[0].id);
        if (locs[0]) setFormLocId(locs[0].id);
      })
      .catch(() => undefined);
  }, []);

  const loadAssets = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const params = new URLSearchParams();
      params.set('page', String(page));
      params.set('pageSize', '15');
      if (q.trim()) params.set('q', q.trim());
      if (status) params.set('status', status);
      if (categoryId) params.set('categoryId', categoryId);
      if (locationId) params.set('locationId', locationId);

      const res = await apiFetch<PagedResult<AssetListItem>>(`/api/v1/assets?${params.toString()}`);
      setAssets(res.items);
      setTotalCount(res.totalCount);
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error cargando inventario.');
    } finally {
      setLoading(false);
    }
  }, [page, q, status, categoryId, locationId]);

  useEffect(() => {
    void loadAssets();
  }, [loadAssets]);

  const toggleSelect = (id: string) => {
    setSelectedIds((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));
  };

  const handleCreate = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    try {
      await apiFetch('/api/v1/assets', {
        method: 'POST',
        body: JSON.stringify({
          internalTag,
          name,
          categoryId: formCatId,
          locationId: formLocId,
          brand: brand || null,
          model: model || null,
          serialNumber: serialNumber || null,
          department: department || null,
          status: 'Active'
        })
      });
      setShowCreate(false);
      setInternalTag('');
      setName('');
      setBrand('');
      setModel('');
      setSerialNumber('');
      setDepartment('');
      await loadAssets();
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error creando equipo.');
    }
  };

  const handleImportCsv = async (file: File | undefined) => {
    if (!file) return;
    setError(null);
    setImportResult(null);
    try {
      const form = new FormData();
      form.append('file', file);
      const res = await apiFetch<CsvImportResult>('/api/v1/assets/import', {
        method: 'POST',
        body: form
      });
      setImportResult(res);
      await loadAssets();
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error importando CSV.');
    }
  };

  const handlePrintBatch = async () => {
    if (selectedIds.length === 0) return;
    await apiDownload('/api/v1/assets/qr-batch', 'etiquetas-qr.pdf', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ assetIds: selectedIds })
    });
  };

  const totalPages = Math.max(1, Math.ceil(totalCount / 15));

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-slate-900">Inventario de Equipos</h1>
          <p className="text-sm text-slate-500">{totalCount} activos registrados</p>
        </div>

        <div className="flex flex-wrap gap-2">
          {selectedIds.length > 0 && (
            <button
              type="button"
              onClick={() => void handlePrintBatch()}
              className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg bg-sky-600 hover:bg-sky-700 text-white text-sm font-medium cursor-pointer"
            >
              <Printer className="w-4 h-4" />
              Etiquetas QR ({selectedIds.length})
            </button>
          )}
          <button
            type="button"
            onClick={() => void apiDownload('/api/v1/assets/export', 'inventario.csv')}
            className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg border border-slate-300 bg-white hover:bg-slate-50 text-sm font-medium cursor-pointer"
          >
            <Download className="w-4 h-4" />
            Exportar CSV
          </button>
          {canManage && (
            <>
              <label className="inline-flex items-center gap-1.5 px-3.5 py-2 rounded-lg border border-slate-300 bg-white hover:bg-slate-50 text-sm font-medium cursor-pointer">
                <Upload className="w-4 h-4" />
                Importar CSV
                <input
                  type="file"
                  accept=".csv,text/csv"
                  className="hidden"
                  onChange={(e) => {
                    const f = e.target.files?.[0];
                    e.target.value = '';
                    void handleImportCsv(f);
                  }}
                />
              </label>
              <button
                type="button"
                onClick={() => setShowCreate((v) => !v)}
                className="inline-flex items-center gap-1.5 px-4 py-2 rounded-lg bg-slate-900 hover:bg-slate-800 text-white text-sm font-medium cursor-pointer"
              >
                <Plus className="w-4 h-4" />
                Nuevo equipo
              </button>
            </>
          )}
        </div>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-800 text-sm">{error}</div>}

      {importResult && (
        <div className="p-4 rounded-xl bg-sky-50 border border-sky-200 text-sm space-y-1">
          <p className="font-semibold text-sky-900">
            Importación CSV: {importResult.createdCount} de {importResult.totalRows} filas creadas.
          </p>
          {importResult.errors.length > 0 && (
            <ul className="list-disc pl-5 text-xs text-rose-700">
              {importResult.errors.map((e, i) => (
                <li key={i}>Fila {e.rowNumber}: {e.error}</li>
              ))}
            </ul>
          )}
        </div>
      )}

      {showCreate && canManage && (
        <form onSubmit={handleCreate} className="bg-white rounded-xl border border-slate-200 p-5 shadow-sm space-y-4">
          <h2 className="font-semibold text-slate-900">Registrar nuevo activo</h2>
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
            <input
              required
              placeholder="Etiqueta interna (ej. EQ-0100)"
              value={internalTag}
              onChange={(e) => setInternalTag(e.target.value)}
              className="px-3 py-2 rounded-lg border border-slate-300 text-sm"
            />
            <input
              required
              placeholder="Nombre del equipo"
              value={name}
              onChange={(e) => setName(e.target.value)}
              className="sm:col-span-2 px-3 py-2 rounded-lg border border-slate-300 text-sm"
            />
            <select
              required
              value={formCatId}
              onChange={(e) => setFormCatId(e.target.value)}
              className="px-3 py-2 rounded-lg border border-slate-300 text-sm"
            >
              {categories.map((c) => (
                <option key={c.id} value={c.id}>{c.name}</option>
              ))}
            </select>
            <select
              required
              value={formLocId}
              onChange={(e) => setFormLocId(e.target.value)}
              className="px-3 py-2 rounded-lg border border-slate-300 text-sm"
            >
              {locations.map((l) => (
                <option key={l.id} value={l.id}>{l.name} ({l.code})</option>
              ))}
            </select>
            <input placeholder="Marca" value={brand} onChange={(e) => setBrand(e.target.value)} className="px-3 py-2 rounded-lg border border-slate-300 text-sm" />
            <input placeholder="Modelo" value={model} onChange={(e) => setModel(e.target.value)} className="px-3 py-2 rounded-lg border border-slate-300 text-sm" />
            <input placeholder="N° Serie" value={serialNumber} onChange={(e) => setSerialNumber(e.target.value)} className="px-3 py-2 rounded-lg border border-slate-300 text-sm" />
            <input placeholder="Departamento" value={department} onChange={(e) => setDepartment(e.target.value)} className="px-3 py-2 rounded-lg border border-slate-300 text-sm" />
          </div>
          <div className="flex gap-2">
            <button type="submit" className="px-4 py-2 rounded-lg bg-slate-900 text-white text-sm font-medium cursor-pointer">
              Crear activo y generar QR
            </button>
            <button type="button" onClick={() => setShowCreate(false)} className="px-4 py-2 rounded-lg bg-slate-100 text-sm cursor-pointer">
              Cancelar
            </button>
          </div>
        </form>
      )}

      {/* Filtros */}
      <div className="bg-white rounded-xl border border-slate-200 p-4 grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-3">
        <div className="relative">
          <Search className="w-4 h-4 text-slate-400 absolute left-3 top-2.5" />
          <input
            type="text"
            aria-label="Buscar equipos"
            value={q}
            onChange={(e) => {
              setPage(1);
              setQ(e.target.value);
            }}
            placeholder="Buscar etiqueta, nombre, serie..."
            className="w-full pl-9 pr-3 py-2 rounded-lg border border-slate-300 text-sm"
          />
        </div>

        <select
          aria-label="Filtrar por estado"
          value={status}
          onChange={(e) => {
            setPage(1);
            setStatus(e.target.value as AssetStatus | '');
          }}
          className="px-3 py-2 rounded-lg border border-slate-300 text-sm bg-white"
        >
          <option value="">Todos los estados</option>
          <option value="Active">Activo</option>
          <option value="InRepair">En reparación</option>
          <option value="Retired">Baja</option>
          <option value="Lost">Extraviado</option>
        </select>

        <select
          aria-label="Filtrar por categoría"
          value={categoryId}
          onChange={(e) => {
            setPage(1);
            setCategoryId(e.target.value);
          }}
          className="px-3 py-2 rounded-lg border border-slate-300 text-sm bg-white"
        >
          <option value="">Todas las categorías</option>
          {categories.map((c) => (
            <option key={c.id} value={c.id}>{c.name}</option>
          ))}
        </select>

        <select
          aria-label="Filtrar por ubicación"
          value={locationId}
          onChange={(e) => {
            setPage(1);
            setLocationId(e.target.value);
          }}
          className="px-3 py-2 rounded-lg border border-slate-300 text-sm bg-white"
        >
          <option value="">Todas las ubicaciones</option>
          {locations.map((l) => (
            <option key={l.id} value={l.id}>{l.name}</option>
          ))}
        </select>
      </div>

      {/* Tabla */}
      <div className="bg-white rounded-xl border border-slate-200 shadow-sm overflow-hidden">
        {loading ? (
          <div className="p-8 text-center text-slate-500 text-sm">Cargando activos...</div>
        ) : assets.length === 0 ? (
          <div className="p-8 text-center text-slate-500 text-sm">No hay equipos que coincidan con el filtro.</div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="bg-slate-50 border-b border-slate-200 text-slate-600">
                <tr>
                  <th className="py-3 px-4 w-10"></th>
                  <th className="py-3 px-4 font-medium">Etiqueta</th>
                  <th className="py-3 px-4 font-medium">Equipo</th>
                  <th className="py-3 px-4 font-medium">Ubicación</th>
                  <th className="py-3 px-4 font-medium">Responsable</th>
                  <th className="py-3 px-4 font-medium">Próx. Mant.</th>
                  <th className="py-3 px-4 font-medium">Estado</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {assets.map((a) => (
                  <tr key={a.id} className="hover:bg-slate-50">
                    <td className="py-3 px-4">
                      <input
                        type="checkbox"
                        aria-label={`Seleccionar ${a.internalTag}`}
                        checked={selectedIds.includes(a.id)}
                        onChange={() => toggleSelect(a.id)}
                        className="rounded border-slate-300"
                      />
                    </td>
                    <td className="py-3 px-4 font-mono text-xs font-semibold text-slate-800">
                      <Link to={`/a/${a.publicCode}`} className="text-sky-700 hover:underline">
                        {a.internalTag}
                      </Link>
                    </td>
                    <td className="py-3 px-4">
                      <Link to={`/a/${a.publicCode}`} className="font-medium text-slate-900 hover:underline">
                        {a.name}
                      </Link>
                      <p className="text-xs text-slate-500">{a.categoryName}</p>
                    </td>
                    <td className="py-3 px-4 text-slate-600">{a.locationName}</td>
                    <td className="py-3 px-4 text-slate-600">{a.currentAssigneeName || 'Disponible'}</td>
                    <td className="py-3 px-4 font-mono text-xs text-slate-600">{a.nextMaintenanceDueDate || '—'}</td>
                    <td className="py-3 px-4">
                      <AssetStatusBadge status={a.status} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        {totalPages > 1 && (
          <div className="px-4 py-3 border-t border-slate-200 flex items-center justify-between text-xs text-slate-600">
            <span>
              Página {page} de {totalPages}
            </span>
            <div className="flex gap-2">
              <button
                disabled={page <= 1}
                onClick={() => setPage((p) => p - 1)}
                className="px-3 py-1 rounded border border-slate-300 disabled:opacity-40 cursor-pointer"
              >
                Anterior
              </button>
              <button
                disabled={page >= totalPages}
                onClick={() => setPage((p) => p + 1)}
                className="px-3 py-1 rounded border border-slate-300 disabled:opacity-40 cursor-pointer"
              >
                Siguiente
              </button>
            </div>
          </div>
        )}
      </div>
    </div>
  );
}
