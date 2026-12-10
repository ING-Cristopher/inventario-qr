import { useEffect, useState, type FormEvent } from 'react';
import { Trash2 } from 'lucide-react';
import { apiFetch, ApiError } from '../lib/api';
import type { AssetCategoryDto, LocationDto } from '../types/api';

export function CatalogsPage() {
  const [locations, setLocations] = useState<LocationDto[]>([]);
  const [categories, setCategories] = useState<AssetCategoryDto[]>([]);
  const [error, setError] = useState<string | null>(null);

  const [locName, setLocName] = useState('');
  const [locCode, setLocCode] = useState('');
  const [locParentId, setLocParentId] = useState('');

  const [catName, setCatName] = useState('');
  const [catDays, setCatDays] = useState('90');

  const load = async () => {
    setError(null);
    try {
      const [locs, cats] = await Promise.all([
        apiFetch<LocationDto[]>('/api/v1/locations'),
        apiFetch<AssetCategoryDto[]>('/api/v1/categories')
      ]);
      setLocations(locs);
      setCategories(cats);
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error cargando catálogos.');
    }
  };

  useEffect(() => {
    void load();
  }, []);

  const handleCreateLocation = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    try {
      await apiFetch('/api/v1/locations', {
        method: 'POST',
        body: JSON.stringify({
          name: locName,
          code: locCode,
          parentId: locParentId || null
        })
      });
      setLocName('');
      setLocCode('');
      setLocParentId('');
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error creando ubicación.');
    }
  };

  const handleCreateCategory = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    try {
      await apiFetch('/api/v1/categories', {
        method: 'POST',
        body: JSON.stringify({
          name: catName,
          defaultMaintenanceDays: catDays ? Number(catDays) : null
        })
      });
      setCatName('');
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error creando categoría.');
    }
  };

  const deleteLocation = async (id: string) => {
    setError(null);
    try {
      await apiFetch(`/api/v1/locations/${id}`, { method: 'DELETE' });
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'No se pudo eliminar.');
    }
  };

  const deleteCategory = async (id: string) => {
    setError(null);
    try {
      await apiFetch(`/api/v1/categories/${id}`, { method: 'DELETE' });
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'No se pudo eliminar.');
    }
  };

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900">Catálogos</h1>
        <p className="text-sm text-slate-500">Ubicaciones jerárquicas y categorías de equipos</p>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-800 text-sm">{error}</div>}

      <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
        <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-4">
          <h2 className="font-semibold text-slate-900">Ubicaciones</h2>
          <form onSubmit={handleCreateLocation} className="grid grid-cols-1 sm:grid-cols-3 gap-2">
            <input required placeholder="Nombre" value={locName} onChange={(e) => setLocName(e.target.value)} className="px-3 py-1.5 rounded border border-slate-300 text-sm" />
            <input required placeholder="Código (ej. TALLER-B)" value={locCode} onChange={(e) => setLocCode(e.target.value)} className="px-3 py-1.5 rounded border border-slate-300 text-sm" />
            <select value={locParentId} onChange={(e) => setLocParentId(e.target.value)} className="px-3 py-1.5 rounded border border-slate-300 text-sm">
              <option value="">(Raíz)</option>
              {locations.map((l) => (
                <option key={l.id} value={l.id}>{l.name}</option>
              ))}
            </select>
            <button type="submit" className="sm:col-span-3 py-2 rounded-lg bg-slate-900 text-white text-sm font-medium cursor-pointer">
              Agregar ubicación
            </button>
          </form>

          <ul className="divide-y divide-slate-100 text-sm">
            {locations.map((l) => (
              <li key={l.id} className="py-2.5 flex items-center justify-between">
                <div>
                  <p className="font-medium text-slate-900">
                    {l.parentName ? `${l.parentName} → ` : ''}{l.name}
                  </p>
                  <p className="text-xs font-mono text-slate-500">{l.code}</p>
                </div>
                <button type="button" onClick={() => void deleteLocation(l.id)} className="p-1.5 text-rose-600 hover:bg-rose-50 rounded cursor-pointer">
                  <Trash2 className="w-4 h-4" />
                </button>
              </li>
            ))}
          </ul>
        </div>

        <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-4">
          <h2 className="font-semibold text-slate-900">Categorías</h2>
          <form onSubmit={handleCreateCategory} className="grid grid-cols-1 sm:grid-cols-3 gap-2">
            <input required placeholder="Nombre categoría" value={catName} onChange={(e) => setCatName(e.target.value)} className="sm:col-span-2 px-3 py-1.5 rounded border border-slate-300 text-sm" />
            <input type="number" min={1} placeholder="Días mant." value={catDays} onChange={(e) => setCatDays(e.target.value)} className="px-3 py-1.5 rounded border border-slate-300 text-sm" />
            <button type="submit" className="sm:col-span-3 py-2 rounded-lg bg-slate-900 text-white text-sm font-medium cursor-pointer">
              Agregar categoría
            </button>
          </form>

          <ul className="divide-y divide-slate-100 text-sm">
            {categories.map((c) => (
              <li key={c.id} className="py-2.5 flex items-center justify-between">
                <div>
                  <p className="font-medium text-slate-900">{c.name}</p>
                  <p className="text-xs text-slate-500">
                    Intervalo sugerido: {c.defaultMaintenanceDays ? `${c.defaultMaintenanceDays} días` : 'No definido'}
                  </p>
                </div>
                <button type="button" onClick={() => void deleteCategory(c.id)} className="p-1.5 text-rose-600 hover:bg-rose-50 rounded cursor-pointer">
                  <Trash2 className="w-4 h-4" />
                </button>
              </li>
            ))}
          </ul>
        </div>
      </div>
    </div>
  );
}
