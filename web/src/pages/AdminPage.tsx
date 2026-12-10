import { useEffect, useState, type FormEvent } from 'react';
import { apiFetch, ApiError } from '../lib/api';
import type { AuditLogDto, PagedResult, RoleName, UserSummary } from '../types/api';

const ALL_ROLES: RoleName[] = ['Admin', 'Encargado', 'Tecnico', 'Consulta'];

export function AdminPage() {
  const [users, setUsers] = useState<UserSummary[]>([]);
  const [auditLogs, setAuditLogs] = useState<AuditLogDto[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [feedback, setFeedback] = useState<string | null>(null);

  const [email, setEmail] = useState('');
  const [fullName, setFullName] = useState('');
  const [department, setDepartment] = useState('');
  const [password, setPassword] = useState('');
  const [role, setRole] = useState<RoleName>('Tecnico');

  const load = async () => {
    setError(null);
    try {
      const [uList, logs] = await Promise.all([
        apiFetch<UserSummary[]>('/api/v1/auth/users'),
        apiFetch<PagedResult<AuditLogDto>>('/api/v1/audit-logs?pageSize=25')
      ]);
      setUsers(uList);
      setAuditLogs(logs.items);
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error cargando administración.');
    }
  };

  useEffect(() => {
    void load();
  }, []);

  const handleCreateUser = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    setFeedback(null);
    try {
      await apiFetch('/api/v1/auth/users', {
        method: 'POST',
        body: JSON.stringify({
          email,
          password,
          fullName,
          department: department || null,
          roles: [role]
        })
      });
      setEmail('');
      setFullName('');
      setDepartment('');
      setPassword('');
      setFeedback('Usuario creado correctamente.');
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Error creando usuario.');
    }
  };

  const toggleActive = async (u: UserSummary) => {
    setError(null);
    try {
      await apiFetch(`/api/v1/auth/users/${u.id}`, {
        method: 'PUT',
        body: JSON.stringify({
          fullName: u.fullName,
          department: u.department,
          isActive: !u.isActive,
          roles: u.roles,
          newPassword: null
        })
      });
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'No se pudo actualizar el usuario.');
    }
  };

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900">Administración y Auditoría</h1>
        <p className="text-sm text-slate-500">Gestión de usuarios, roles y registro inmutable de auditoría</p>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-800 text-sm">{error}</div>}
      {feedback && <div className="p-3 rounded-lg bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{feedback}</div>}

      <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-4">
        <h2 className="font-semibold text-slate-900">Nuevo usuario</h2>
        <form onSubmit={handleCreateUser} className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-3">
          <input required type="email" placeholder="Correo" value={email} onChange={(e) => setEmail(e.target.value)} className="px-3 py-2 rounded-lg border border-slate-300 text-sm" />
          <input required placeholder="Nombre completo" value={fullName} onChange={(e) => setFullName(e.target.value)} className="px-3 py-2 rounded-lg border border-slate-300 text-sm" />
          <input placeholder="Departamento" value={department} onChange={(e) => setDepartment(e.target.value)} className="px-3 py-2 rounded-lg border border-slate-300 text-sm" />
          <input required type="password" placeholder="Contraseña (mín 8 + May + Simb)" value={password} onChange={(e) => setPassword(e.target.value)} className="px-3 py-2 rounded-lg border border-slate-300 text-sm" />
          <select value={role} onChange={(e) => setRole(e.target.value as RoleName)} className="px-3 py-2 rounded-lg border border-slate-300 text-sm">
            {ALL_ROLES.map((r) => (
              <option key={r} value={r}>{r}</option>
            ))}
          </select>
          <button type="submit" className="sm:col-span-2 lg:col-span-5 py-2 rounded-lg bg-slate-900 text-white text-sm font-medium cursor-pointer">
            Crear usuario
          </button>
        </form>

        <div className="overflow-x-auto pt-2">
          <table className="w-full text-left text-sm">
            <thead className="bg-slate-50 border-b border-slate-200 text-slate-600">
              <tr>
                <th className="py-2.5 px-3 font-medium">Nombre</th>
                <th className="py-2.5 px-3 font-medium">Correo</th>
                <th className="py-2.5 px-3 font-medium">Roles</th>
                <th className="py-2.5 px-3 font-medium">Estado</th>
                <th className="py-2.5 px-3 font-medium">Acción</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {users.map((u) => (
                <tr key={u.id}>
                  <td className="py-2.5 px-3 font-medium text-slate-900">{u.fullName}</td>
                  <td className="py-2.5 px-3 text-slate-600">{u.email}</td>
                  <td className="py-2.5 px-3">
                    {u.roles.map((r) => (
                      <span key={r} className="mr-1 px-2 py-0.5 rounded bg-slate-100 text-xs font-medium">{r}</span>
                    ))}
                  </td>
                  <td className="py-2.5 px-3">
                    <span className={`px-2 py-0.5 rounded-full text-xs ${u.isActive ? 'bg-emerald-100 text-emerald-800' : 'bg-rose-100 text-rose-800'}`}>
                      {u.isActive ? 'Activo' : 'Inactivo'}
                    </span>
                  </td>
                  <td className="py-2.5 px-3">
                    <button
                      type="button"
                      onClick={() => void toggleActive(u)}
                      className="text-xs font-medium text-sky-700 hover:underline cursor-pointer"
                    >
                      {u.isActive ? 'Desactivar' : 'Activar'}
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
        <h2 className="font-semibold text-slate-900">Últimos eventos de auditoría</h2>
        <div className="overflow-x-auto">
          <table className="w-full text-left text-xs">
            <thead className="bg-slate-50 border-b border-slate-200 text-slate-600">
              <tr>
                <th className="py-2 px-3">Fecha</th>
                <th className="py-2 px-3">Usuario</th>
                <th className="py-2 px-3">Acción</th>
                <th className="py-2 px-3">Entidad</th>
                <th className="py-2 px-3">Detalle</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {auditLogs.map((log) => (
                <tr key={log.id}>
                  <td className="py-2 px-3 whitespace-nowrap">{new Date(log.createdAt).toLocaleString()}</td>
                  <td className="py-2 px-3">{log.userEmail || 'Sistema'}</td>
                  <td className="py-2 px-3 font-semibold text-slate-800">{log.action}</td>
                  <td className="py-2 px-3">{log.entityName}</td>
                  <td className="py-2 px-3 font-mono text-[11px] text-slate-600 max-w-md truncate">{log.changesJson}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
