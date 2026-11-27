'use client';

import {
  HubConnection,
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from '@microsoft/signalr';
import type { QueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import type { User } from '@/types';

const HUB_URL = process.env.NEXT_PUBLIC_HUB_URL || 'http://localhost:5100/hubs/operations';

let connection: HubConnection | null = null;
let fallbackPollingTimer: NodeJS.Timeout | null = null;
let isInitializing = false;

async function getHubToken(): Promise<string> {
  try {
    const res = await fetch('/api/auth/hub-token');
    if (!res.ok) return '';
    const data = await res.json();
    return data.token || '';
  } catch {
    return '';
  }
}

function startFallbackPolling(queryClient: QueryClient) {
  if (fallbackPollingTimer) return;

  // Run fallback refetch every 30 seconds if WebSocket fails/disconnects
  fallbackPollingTimer = setInterval(() => {
    queryClient.invalidateQueries({ queryKey: ['requests'] });
    queryClient.invalidateQueries({ queryKey: ['shelters'] });
    queryClient.invalidateQueries({ queryKey: ['resources'] });
    queryClient.invalidateQueries({ queryKey: ['communications'] });
    queryClient.invalidateQueries({ queryKey: ['notifications'] });
  }, 30_000);
}

function stopFallbackPolling() {
  if (fallbackPollingTimer) {
    clearInterval(fallbackPollingTimer);
    fallbackPollingTimer = null;
  }
}

type EventPayload = Record<string, string | number | boolean | null | undefined>;

export function setupRealtimeConnection(
  queryClient: QueryClient,
  currentUser: User | null
): () => void {
  if (typeof window === 'undefined') return () => {};

  if (
    connection &&
    (connection.state === HubConnectionState.Connected ||
      connection.state === HubConnectionState.Connecting ||
      connection.state === HubConnectionState.Reconnecting)
  ) {
    return () => {};
  }

  if (isInitializing) return () => {};
  isInitializing = true;

  const builder = new HubConnectionBuilder()
    .withUrl(HUB_URL, {
      accessTokenFactory: async () => {
        const token = await getHubToken();
        return token;
      },
    })
    .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
    .configureLogging(LogLevel.None);

  const newConnection = builder.build();
  connection = newConnection;

  // 1. RequestCreated
  newConnection.on('RequestCreated', (payload: EventPayload) => {
    queryClient.invalidateQueries({ queryKey: ['ops', 'requests'] });
    queryClient.invalidateQueries({ queryKey: ['ops', 'analytics'] });
    queryClient.invalidateQueries({ queryKey: ['requests'] });
    queryClient.invalidateQueries({ queryKey: ['assistanceRequests'] });
    queryClient.invalidateQueries({ queryKey: ['analyticsKpis'] });
    queryClient.invalidateQueries({ queryKey: ['analyticsOverview'] });
    toast.info(
      `New assistance request logged: ${payload?.referenceNumber || payload?.id || ''} (${payload?.category || 'General'})`,
      { duration: 5000 }
    );
  });

  // 2. RequestStatusChanged
  newConnection.on('RequestStatusChanged', (payload: EventPayload) => {
    queryClient.invalidateQueries({ queryKey: ['ops', 'requests'] });
    queryClient.invalidateQueries({ queryKey: ['ops', 'analytics'] });
    queryClient.invalidateQueries({ queryKey: ['requests'] });
    queryClient.invalidateQueries({ queryKey: ['assistanceRequests'] });
    queryClient.invalidateQueries({ queryKey: ['analyticsKpis'] });
    toast.info(
      `Request status updated: ${payload?.referenceNumber || payload?.id || ''} -> ${payload?.to || payload?.status || ''}`,
      { duration: 4000 }
    );
  });

  // 3. AiRecommendationCreated
  newConnection.on('AiRecommendationCreated', (payload: EventPayload) => {
    queryClient.invalidateQueries({ queryKey: ['ops', 'requests'] });
    queryClient.invalidateQueries({ queryKey: ['ops', 'ai'] });
    queryClient.invalidateQueries({ queryKey: ['requests'] });
    queryClient.invalidateQueries({ queryKey: ['aiRecommendations'] });
    queryClient.invalidateQueries({ queryKey: ['aiStats'] });
    toast.info(
      `AI Triage Recommendation ready for Request #${payload?.requestId || ''}`,
      { duration: 4000 }
    );
  });

  // 4. AiDecisionMade
  newConnection.on('AiDecisionMade', (payload: EventPayload) => {
    queryClient.invalidateQueries({ queryKey: ['ops', 'requests'] });
    queryClient.invalidateQueries({ queryKey: ['ops', 'ai'] });
    queryClient.invalidateQueries({ queryKey: ['requests'] });
    queryClient.invalidateQueries({ queryKey: ['aiRecommendations'] });
    queryClient.invalidateQueries({ queryKey: ['aiAudit'] });
    queryClient.invalidateQueries({ queryKey: ['auditEvents'] });
    queryClient.invalidateQueries({ queryKey: ['aiStats'] });
    toast.info(
      `AI Decision recorded for #${payload?.requestId || ''}: ${payload?.action || 'Approved'}`,
      { duration: 4000 }
    );
  });

  // 5. InventoryChanged
  newConnection.on('InventoryChanged', (payload: EventPayload) => {
    queryClient.invalidateQueries({ queryKey: ['ops', 'logistics'] });
    queryClient.invalidateQueries({ queryKey: ['resources'] });
    queryClient.invalidateQueries({ queryKey: ['allocations'] });
    queryClient.invalidateQueries({ queryKey: ['depots'] });
    toast.info(
      `Inventory updated for ${payload?.resourceName || payload?.name || 'Stock items'}`,
      { duration: 3500 }
    );
  });

  // 6. ShortageDetected
  newConnection.on('ShortageDetected', (payload: EventPayload) => {
    queryClient.invalidateQueries({ queryKey: ['ops', 'logistics'] });
    queryClient.invalidateQueries({ queryKey: ['resources'] });
    queryClient.invalidateQueries({ queryKey: ['allocations'] });
    toast.warning(
      `Logistics Shortage Alert: ${payload?.resourceType || 'Resource'} supply depleted!`,
      { duration: 6000 }
    );
  });

  // 7. ShelterOccupancyChanged
  newConnection.on('ShelterOccupancyChanged', (payload: EventPayload) => {
    queryClient.invalidateQueries({ queryKey: ['ops', 'shelters'] });
    queryClient.invalidateQueries({ queryKey: ['ops', 'analytics'] });
    queryClient.invalidateQueries({ queryKey: ['shelters'] });
    queryClient.invalidateQueries({ queryKey: ['analyticsKpis'] });
    toast.info(
      `Shelter occupancy updated: ${payload?.shelterName || 'Shelter'} (${payload?.occupancy || 0}/${payload?.capacity || 0})`,
      { duration: 4000 }
    );
  });

  // 8. AnnouncementPublished
  newConnection.on('AnnouncementPublished', (payload: EventPayload) => {
    queryClient.invalidateQueries({ queryKey: ['ops', 'comms'] });
    queryClient.invalidateQueries({ queryKey: ['ops', 'notifications'] });
    queryClient.invalidateQueries({ queryKey: ['communications'] });
    queryClient.invalidateQueries({ queryKey: ['notifications'] });
    toast.warning(
      `EMERGENCY BROADCAST: ${payload?.subject || payload?.title || 'Urgent public alert issued'}`,
      { duration: 8000 }
    );
  });

  // 9. NotificationCreated
  newConnection.on('NotificationCreated', (payload: EventPayload) => {
    queryClient.invalidateQueries({ queryKey: ['ops', 'notifications'] });
    queryClient.invalidateQueries({ queryKey: ['notifications'] });
    toast.info(String(payload?.title || 'You have a new operational notification'));
  });

  // Reconnection lifecycle
  newConnection.onreconnecting(() => {
    startFallbackPolling(queryClient);
  });

  newConnection.onreconnected(() => {
    stopFallbackPolling();
    // Invalidate everything on reconnect to catch up
    queryClient.invalidateQueries();
  });

  newConnection.onclose(() => {
    startFallbackPolling(queryClient);
  });

  // Start connection only if a real JWT hub token is available
  let cancelled = false;
  void getHubToken().then((token) => {
    if (cancelled || !token) {
      isInitializing = false;
      if (connection === newConnection) {
        connection = null;
      }
      return;
    }

    newConnection
      .start()
      .then(() => {
        isInitializing = false;
        stopFallbackPolling();
      })
      .catch((err: unknown) => {
        isInitializing = false;
        startFallbackPolling(queryClient);
        const msg = err instanceof Error ? err.message : String(err);
        if (msg.includes('stopped during negotiation')) {
          return;
        }
        console.warn('[SignalR] Connection error:', msg);
      });
  });

  return () => {
    cancelled = true;
    stopFallbackPolling();
    if (newConnection) {
      if (newConnection.state === HubConnectionState.Connected) {
        newConnection.stop().catch(() => {});
      } else if (newConnection.state === HubConnectionState.Connecting) {
        setTimeout(() => {
          if (newConnection.state === HubConnectionState.Connected) {
            newConnection.stop().catch(() => {});
          }
        }, 1500);
      }
      if (connection === newConnection) {
        connection = null;
      }
    }
  };
}
