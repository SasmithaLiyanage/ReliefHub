'use client';

import { useEffect } from 'react';
import { usePathname } from 'next/navigation';
import { useQueryClient } from '@tanstack/react-query';
import { useAuth } from '@/lib/auth';
import { setupRealtimeConnection } from '@/lib/realtime';

export function RealtimeProvider() {
  const queryClient = useQueryClient();
  const { user } = useAuth();
  const pathname = usePathname();
  const userId = user?.id;

  const isPublicPage = pathname === '/login' || pathname === '/register' || pathname === '/forgot-password';

  useEffect(() => {
    // Only connect if user is authenticated and not on a public auth page
    if (!userId || isPublicPage) return;

    const cleanup = setupRealtimeConnection(queryClient, user);
    return () => {
      cleanup();
    };
  }, [queryClient, userId, isPublicPage, user]);

  return null;
}
