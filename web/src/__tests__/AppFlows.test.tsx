import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { AppRoutes } from '../App';
import { AuthProvider } from '../context/AuthContext';
import { setAccessToken } from '../lib/api';

function mockJsonResponse(body: unknown, status = 200): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' }
  });
}

describe('InventarioQR Frontend Flows', () => {
  beforeEach(() => {
    setAccessToken(null);
    vi.restoreAllMocks();
  });

  it('muestra la vista pública mínima al abrir /a/:publicCode sin sesión', async () => {
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/auth/refresh')) {
        return Promise.resolve(new Response(null, { status: 401 }));
      }
      if (url.includes('/api/v1/assets/public/QR9988')) {
        return Promise.resolve(
          mockJsonResponse({
            publicCode: 'QR9988',
            internalTag: 'EQ-0099',
            name: 'Compresor Industrial Test',
            status: 'Active',
            contactNotice: 'Equipo propiedad de la empresa. Entregue en recepción.'
          })
        );
      }
      return Promise.resolve(new Response(null, { status: 404 }));
    });

    render(
      <MemoryRouter initialEntries={['/a/QR9988']}>
        <AuthProvider>
          <AppRoutes />
        </AuthProvider>
      </MemoryRouter>
    );

    expect(await screen.findByText('Compresor Industrial Test')).toBeInTheDocument();
    expect(screen.getByText('EQ-0099')).toBeInTheDocument();
    expect(screen.getByText(/Entregue en recepción/i)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Iniciar sesión para gestionar/i })).toHaveAttribute(
      'href',
      '/login?returnUrl=%2Fa%2FQR9988'
    );
    expect(fetchMock).toHaveBeenCalled();
  });

  it('oculta acciones de creación para Consulta y las muestra para Encargado en /assets', async () => {
    const setupFetchForRole = (role: 'Consulta' | 'Encargado') => {
      vi.spyOn(globalThis, 'fetch').mockImplementation((input) => {
        const url = typeof input === 'string' ? input : input.toString();
        if (url.includes('/api/v1/auth/refresh')) {
          return Promise.resolve(
            mockJsonResponse({
              accessToken: 'jwt-mem-token',
              expiresAt: '2030-01-01T00:00:00Z',
              user: {
                id: 'u1',
                email: `${role.toLowerCase()}@empresa.local`,
                fullName: `Usuario ${role}`,
                department: 'Ops',
                isActive: true,
                roles: [role]
              }
            })
          );
        }
        if (url.includes('/api/v1/categories')) {
          return Promise.resolve(
            mockJsonResponse([{ id: 'c1', name: 'Cómputo', description: null, defaultMaintenanceDays: 180, createdAt: '' }])
          );
        }
        if (url.includes('/api/v1/locations')) {
          return Promise.resolve(
            mockJsonResponse([{ id: 'l1', parentId: null, parentName: null, name: 'Taller A', code: 'TAL-A', description: null, createdAt: '' }])
          );
        }
        if (url.includes('/api/v1/assets')) {
          return Promise.resolve(
            mockJsonResponse({
              items: [
                {
                  id: 'a1',
                  publicCode: 'PUB123',
                  internalTag: 'EQ-0001',
                  name: 'Taladro Bosch',
                  categoryId: 'c1',
                  categoryName: 'Cómputo',
                  brand: 'Bosch',
                  model: 'X1',
                  status: 'Active',
                  locationId: 'l1',
                  locationName: 'Taller A',
                  department: 'Taller',
                  currentAssigneeName: null,
                  nextMaintenanceDueDate: null,
                  warrantyEndDate: null
                }
              ],
              totalCount: 1,
              page: 1,
              pageSize: 15
            })
          );
        }
        return Promise.resolve(mockJsonResponse({}));
      });
    };

    setupFetchForRole('Consulta');
    const { unmount } = render(
      <MemoryRouter initialEntries={['/assets']}>
        <AuthProvider>
          <AppRoutes />
        </AuthProvider>
      </MemoryRouter>
    );

    expect(await screen.findByText('Taladro Bosch')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /Nuevo equipo/i })).not.toBeInTheDocument();
    unmount();

    vi.restoreAllMocks();
    setupFetchForRole('Encargado');
    render(
      <MemoryRouter initialEntries={['/assets']}>
        <AuthProvider>
          <AppRoutes />
        </AuthProvider>
      </MemoryRouter>
    );

    expect(await screen.findByRole('button', { name: /Nuevo equipo/i })).toBeInTheDocument();
    expect(screen.getByText(/Importar CSV/i)).toBeInTheDocument();
  });

  it('permite a un Técnico registrar mantenimiento y valida descripción obligatoria', async () => {
    const postCalls: string[] = [];
    vi.spyOn(globalThis, 'fetch').mockImplementation((input, init) => {
      const url = typeof input === 'string' ? input : input.toString();
      if (url.includes('/api/v1/auth/refresh')) {
        return Promise.resolve(
          mockJsonResponse({
            accessToken: 'jwt-tech',
            expiresAt: '2030-01-01T00:00:00Z',
            user: {
              id: 'u-tech',
              email: 'tecnico@empresa.local',
              fullName: 'Marco Rivas',
              department: 'Mantenimiento',
              isActive: true,
              roles: ['Tecnico']
            }
          })
        );
      }
      if (url.includes('/api/v1/assets/by-code/QR777')) {
        return Promise.resolve(
          mockJsonResponse({
            id: 'a777',
            publicCode: 'QR777',
            internalTag: 'EQ-0777',
            name: 'Generador 15kVA',
            categoryId: 'c1',
            categoryName: 'Maquinaria',
            brand: 'CAT',
            model: 'DE15',
            serialNumber: 'SN-77',
            purchaseDate: null,
            purchaseCost: null,
            supplier: null,
            status: 'Active',
            locationId: 'l1',
            locationName: 'Planta Central',
            department: 'Energía',
            notes: null,
            qrUrl: 'http://localhost:8090/a/QR777',
            createdAt: '',
            updatedAt: '',
            currentAssignment: null,
            warranties: [],
            maintenancePlans: [],
            maintenanceRecords: [],
            attachments: []
          })
        );
      }
      if (url.includes('/api/v1/assets/a777/assignments')) {
        return Promise.resolve(mockJsonResponse([]));
      }
      if (url.includes('/api/v1/assets/a777/qr')) {
        return Promise.resolve(new Response(new Uint8Array([0x89, 0x50, 0x4e, 0x47]), { status: 200 }));
      }
      if (url.includes('/api/v1/assets/a777/maintenance') && init?.method === 'POST') {
        postCalls.push(String(init.body));
        return Promise.resolve(
          mockJsonResponse(
            {
              id: 'r1',
              assetId: 'a777',
              maintenancePlanId: null,
              maintenancePlanTitle: null,
              type: 'Preventive',
              performedAt: '2026-12-10T10:00:00Z',
              technicianUserId: 'u-tech',
              technicianName: 'Marco Rivas',
              description: 'Cambio de filtro de aire',
              cost: 45,
              partsUsed: null,
              nextDueDateCalculated: null,
              createdAt: ''
            },
            201
          )
        );
      }
      return Promise.resolve(mockJsonResponse({}));
    });

    const user = userEvent.setup();
    render(
      <MemoryRouter initialEntries={['/a/QR777']}>
        <AuthProvider>
          <AppRoutes />
        </AuthProvider>
      </MemoryRouter>
    );

    expect(await screen.findByText('Generador 15kVA')).toBeInTheDocument();
    // Técnico no debe ver botón Asignar responsable
    expect(screen.queryByRole('button', { name: /Asignar responsable/i })).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /Registrar mantenimiento/i }));
    const saveBtn = screen.getByRole('button', { name: /Guardar mantenimiento/i });

    // Intentar enviar vacío -> HTML5 required impide el POST
    await user.click(saveBtn);
    expect(postCalls).toHaveLength(0);

    const textarea = document.querySelector('textarea')!;
    await user.type(textarea, 'Cambio de filtro de aire');
    await user.click(saveBtn);

    await waitFor(() => expect(postCalls).toHaveLength(1));
    expect(postCalls[0]).toContain('Cambio de filtro de aire');
  });
});
