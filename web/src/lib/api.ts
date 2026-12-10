import type { AuthResponse } from '../types/api';

let accessTokenInMemory: string | null = null;
let refreshInFlight: Promise<AuthResponse | null> | null = null;
let onSessionLost: (() => void) | null = null;

export class ApiError extends Error {
  status: number;
  title: string;
  detail: string;
  errors?: Record<string, string[]>;

  constructor(status: number, title: string, detail: string, errors?: Record<string, string[]>) {
    super(detail || title);
    this.status = status;
    this.title = title;
    this.detail = detail;
    this.errors = errors;
  }
}

export function setAccessToken(token: string | null) {
  accessTokenInMemory = token;
}

export function getAccessToken(): string | null {
  return accessTokenInMemory;
}

export function setSessionLostHandler(handler: (() => void) | null) {
  onSessionLost = handler;
}

export async function refreshAccessToken(): Promise<AuthResponse | null> {
  if (refreshInFlight) {
    return refreshInFlight;
  }

  refreshInFlight = (async () => {
    try {
      const response = await fetch('/api/v1/auth/refresh', {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({})
      });

      if (!response.ok) {
        accessTokenInMemory = null;
        return null;
      }

      const data = (await response.json()) as AuthResponse;
      accessTokenInMemory = data.accessToken;
      return data;
    } catch {
      accessTokenInMemory = null;
      return null;
    } finally {
      refreshInFlight = null;
    }
  })();

  return refreshInFlight;
}

async function parseErrorResponse(response: Response): Promise<ApiError> {
  try {
    const data = (await response.json()) as {
      title?: string;
      detail?: string;
      errors?: Record<string, string[]>;
    };
    return new ApiError(
      response.status,
      data.title || `Error ${response.status}`,
      data.detail || response.statusText || 'Error en la solicitud',
      data.errors
    );
  } catch {
    return new ApiError(response.status, `Error ${response.status}`, response.statusText || 'Error en la solicitud');
  }
}

async function executeWithAuth(path: string, init: RequestInit, retryOn401: boolean): Promise<Response> {
  const headers = new Headers(init.headers);
  if (accessTokenInMemory) {
    headers.set('Authorization', `Bearer ${accessTokenInMemory}`);
  }

  const response = await fetch(path, {
    ...init,
    headers,
    credentials: 'include'
  });

  if (response.status === 401 && retryOn401) {
    const refreshed = await refreshAccessToken();
    if (refreshed?.accessToken) {
      return executeWithAuth(path, init, false);
    }
    onSessionLost?.();
  }

  return response;
}

export async function apiFetch<T>(path: string, init: RequestInit = {}, skipAuthRetry = false): Promise<T> {
  const headers = new Headers(init.headers);
  if (!(init.body instanceof FormData) && init.body && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }

  const response = await executeWithAuth(path, { ...init, headers }, !skipAuthRetry);
  if (!response.ok) {
    throw await parseErrorResponse(response);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  const text = await response.text();
  return (text ? JSON.parse(text) : undefined) as T;
}

export async function apiFetchText(path: string, init: RequestInit = {}): Promise<string> {
  const response = await executeWithAuth(path, init, true);
  if (!response.ok) {
    throw await parseErrorResponse(response);
  }
  return response.text();
}

export async function apiDownload(path: string, fallbackFileName: string, init: RequestInit = {}): Promise<void> {
  const response = await executeWithAuth(path, init, true);
  if (!response.ok) {
    throw await parseErrorResponse(response);
  }

  const blob = await response.blob();
  const disposition = response.headers.get('Content-Disposition');
  let fileName = fallbackFileName;
  if (disposition) {
    const match = disposition.match(/filename\*?=(?:UTF-8'')?"?([^";\n]+)"?/i);
    if (match?.[1]) {
      fileName = decodeURIComponent(match[1]);
    }
  }

  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = fileName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
}
