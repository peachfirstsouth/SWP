import { useEffect, useRef, useState } from 'react';
import { HubConnection, HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { useQueryClient } from '@tanstack/react-query';
import { tokenStorage } from '../api/client';

function playBellChime() {
  try {
    const AudioCtx = window.AudioContext || (window as unknown as { webkitAudioContext: typeof AudioContext }).webkitAudioContext;
    if (!AudioCtx) return;
    const ctx = new AudioCtx();
    const osc = ctx.createOscillator();
    const gain = ctx.createGain();
    osc.type = 'sine';
    osc.frequency.value = 880;
    gain.gain.setValueAtTime(0.12, ctx.currentTime);
    gain.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + 0.35);
    osc.connect(gain);
    gain.connect(ctx.destination);
    osc.start();
    osc.stop(ctx.currentTime + 0.35);
  } catch {
    // ignore audio autoplay restriction
  }
}

export interface ReceptionAlertBanner {
  alertType: string;
  bookingId: number;
  bookingCode: string;
  message: string;
}

// API_ID: HUB-01
export function useSignalRReception(options: {
  enabled: boolean;
  branchId?: number;
  isAdmin?: boolean;
  muted?: boolean;
}) {
  const queryClient = useQueryClient();
  const [connected, setConnected] = useState(false);
  const [alerts, setAlerts] = useState<ReceptionAlertBanner[]>([]);
  const mutedRef = useRef(options.muted ?? false);
  mutedRef.current = options.muted ?? false;
  const connRef = useRef<HubConnection | null>(null);

  useEffect(() => {
    if (!options.enabled) return;

    const conn = new HubConnectionBuilder()
      .withUrl('/hubs/reception', {
        accessTokenFactory: () => tokenStorage.getAccess() ?? '',
      })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    conn.on('PendingBookingCreated', () => {
      if (!mutedRef.current) playBellChime();
      void queryClient.invalidateQueries({ queryKey: ['console-board'] });
    });

    conn.on('ReceptionBoardChanged', () => {
      void queryClient.invalidateQueries({ queryKey: ['console-board'] });
      void queryClient.invalidateQueries({ queryKey: ['console-booking-detail'] });
    });

    conn.on('BarberAssigned', () => {
      void queryClient.invalidateQueries({ queryKey: ['console-board'] });
    });

    conn.on('ReceptionAlert', (payload: ReceptionAlertBanner) => {
      setAlerts((prev) => [payload, ...prev.filter((a) => a.bookingId !== payload.bookingId)].slice(0, 5));
      void queryClient.invalidateQueries({ queryKey: ['console-board'] });
    });

    conn.onreconnected(() => setConnected(true));
    conn.onclose(() => setConnected(false));

    connRef.current = conn;
    void conn
      .start()
      .then(async () => {
        setConnected(true);
        if (options.isAdmin && options.branchId) {
          await conn.invoke('JoinBranch', options.branchId);
        }
      })
      .catch(() => setConnected(false));

    return () => {
      connRef.current = null;
      void conn.stop();
    };
  }, [options.enabled, options.isAdmin, options.branchId, queryClient]);

  return {
    connected,
    alerts,
    dismissAlert: (bookingId: number) => setAlerts((prev) => prev.filter((a) => a.bookingId !== bookingId)),
  };
}
