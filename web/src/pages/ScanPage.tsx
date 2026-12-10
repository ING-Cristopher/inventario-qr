import { useEffect, useRef, useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { Camera, Search, StopCircle } from 'lucide-react';
import { Html5Qrcode } from 'html5-qrcode';
import { apiFetch } from '../lib/api';
import type { AssetListItem, PagedResult } from '../types/api';

function extractPublicCode(decodedText: string): string {
  const trimmed = decodedText.trim();
  const match = trimmed.match(/\/a\/([A-Za-z0-9_-]+)/i);
  if (match?.[1]) {
    return match[1].toUpperCase();
  }
  return trimmed.toUpperCase();
}

export function ScanPage() {
  const navigate = useNavigate();
  const scannerRef = useRef<Html5Qrcode | null>(null);
  const [scanning, setScanning] = useState(false);
  const [cameraError, setCameraError] = useState<string | null>(null);
  const [manualQuery, setManualQuery] = useState('');
  const [matches, setMatches] = useState<AssetListItem[]>([]);
  const [searching, setSearching] = useState(false);

  const stopScanner = async () => {
    if (scannerRef.current) {
      try {
        if (scannerRef.current.isScanning) {
          await scannerRef.current.stop();
        }
        scannerRef.current.clear();
      } catch {
        // Ignorar errores al liberar cámara
      }
      scannerRef.current = null;
    }
    setScanning(false);
  };

  useEffect(() => {
    return () => {
      void stopScanner();
    };
  }, []);

  const startScanner = async () => {
    setCameraError(null);
    if (!window.isSecureContext) {
      setCameraError(
        'La cámara requiere HTTPS en navegadores móviles (use https://localhost:8443 o un túnel HTTPS). Mientras tanto puede buscar por código manual abajo.'
      );
      return;
    }

    try {
      const instance = new Html5Qrcode('qr-reader');
      scannerRef.current = instance;
      setScanning(true);

      await instance.start(
        { facingMode: 'environment' },
        { fps: 10, qrbox: { width: 240, height: 240 } },
        (decodedText) => {
          const code = extractPublicCode(decodedText);
          void stopScanner().then(() => {
            navigate(`/a/${code}`);
          });
        },
        () => undefined
      );
    } catch {
      setCameraError(
        'No se pudo acceder a la cámara. Verifique los permisos del navegador o utilice la búsqueda manual por código.'
      );
      await stopScanner();
    }
  };

  const handleManualSearch = async (e: FormEvent) => {
    e.preventDefault();
    const term = manualQuery.trim();
    if (!term) return;

    setSearching(true);
    try {
      const res = await apiFetch<PagedResult<AssetListItem>>(
        `/api/v1/assets?q=${encodeURIComponent(term)}&pageSize=10`
      );
      if (res.items.length === 1) {
        navigate(`/a/${res.items[0].publicCode}`);
        return;
      }
      if (res.items.length === 0 && /^[A-Z0-9]{8,20}$/i.test(term)) {
        navigate(`/a/${term.toUpperCase()}`);
        return;
      }
      setMatches(res.items);
    } finally {
      setSearching(false);
    }
  };

  return (
    <div className="max-w-2xl mx-auto space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-slate-900">Escanear Código QR</h1>
        <p className="text-sm text-slate-500">
          Apunte la cámara del celular a la etiqueta del equipo o ingrese el código impreso
        </p>
      </div>

      <div className="bg-white rounded-xl border border-slate-200 p-5 shadow-sm space-y-4">
        <div id="qr-reader" className="w-full rounded-lg overflow-hidden bg-slate-100 min-h-[220px]" />

        {cameraError && (
          <div className="p-3 rounded-lg bg-amber-50 border border-amber-200 text-amber-900 text-sm">
            {cameraError}
          </div>
        )}

        <div className="flex gap-3">
          {!scanning ? (
            <button
              type="button"
              onClick={startScanner}
              className="flex-1 flex items-center justify-center gap-2 py-2.5 px-4 rounded-lg bg-sky-600 hover:bg-sky-700 text-white font-medium text-sm transition cursor-pointer"
            >
              <Camera className="w-4 h-4" />
              Activar cámara
            </button>
          ) : (
            <button
              type="button"
              onClick={() => void stopScanner()}
              className="flex-1 flex items-center justify-center gap-2 py-2.5 px-4 rounded-lg bg-rose-600 hover:bg-rose-700 text-white font-medium text-sm transition cursor-pointer"
            >
              <StopCircle className="w-4 h-4" />
              Detener cámara
            </button>
          )}
        </div>
      </div>

      <div className="bg-white rounded-xl border border-slate-200 p-5 shadow-sm space-y-4">
        <h2 className="font-semibold text-slate-900 text-sm">Búsqueda manual (si la etiqueta está dañada)</h2>
        <form onSubmit={handleManualSearch} className="flex gap-2">
          <input
            type="text"
            value={manualQuery}
            onChange={(e) => setManualQuery(e.target.value)}
            placeholder="Código QR (ej. 8F3K...) o etiqueta interna (EQ-0001)"
            className="flex-1 px-3.5 py-2 rounded-lg border border-slate-300 text-sm focus:outline-none focus:ring-2 focus:ring-sky-500"
          />
          <button
            type="submit"
            disabled={searching}
            className="inline-flex items-center gap-2 px-4 py-2 rounded-lg bg-slate-900 hover:bg-slate-800 text-white text-sm font-medium cursor-pointer"
          >
            <Search className="w-4 h-4" />
            Buscar
          </button>
        </form>

        {matches.length > 0 && (
          <ul className="divide-y divide-slate-100 border border-slate-200 rounded-lg">
            {matches.map((asset) => (
              <li key={asset.id}>
                <button
                  type="button"
                  onClick={() => navigate(`/a/${asset.publicCode}`)}
                  className="w-full text-left px-4 py-3 hover:bg-slate-50 flex items-center justify-between cursor-pointer"
                >
                  <div>
                    <p className="font-medium text-slate-900 text-sm">{asset.name}</p>
                    <p className="text-xs text-slate-500">
                      {asset.internalTag} · {asset.locationName}
                    </p>
                  </div>
                  <span className="text-xs font-mono text-sky-700">{asset.publicCode}</span>
                </button>
              </li>
            ))}
          </ul>
        )}
      </div>
    </div>
  );
}
