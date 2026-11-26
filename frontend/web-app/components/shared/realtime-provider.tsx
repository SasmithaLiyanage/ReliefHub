'use client';

import { useEffect } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import { useAuth } from '@/lib/auth';
import { setupRealtimeConnection } from '@/lib/realtime';

export function RealtimeProvider() {
  const queryClient = useQueryClient();
  const { user } = useAuth();

  useEffect(() => {
    // Only connect if user is authenticated (token exists in cookie)
    if (!user) return;

    const cleanup = setupRealtimeConnection(queryClient, user);
    return () => {
      cleanup();
    };
  }, [queryClient, user]);

  return null;
}
