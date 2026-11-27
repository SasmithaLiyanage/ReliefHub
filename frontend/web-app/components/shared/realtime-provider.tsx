'use client';

import { useEffect, useState } from 'react';
import { usePathname } from 'next/navigation';
import { useQueryClient } from '@tanstack/react-query';
import { useAuth } from '@/lib/auth';
import { setupRealtimeConnection } from '@/lib/realtime';

function RealtimeSubscriber() {
  const queryClient = useQueryClient();
  const { user } = useAuth();
  const pathname = usePathname();
  const userId = user?.id;

  const isPublicPage =
    pathname === '/' ||
    pathname === '/login' ||
    pathname === '/register' ||
    pathname === '/forgot-password';

  useEffect(() => {
    // Only connect if user is authenticated and not on a public landing/auth page
    if (!userId || isPublicPage) return;

    const cleanup = setupRealtimeConnection(queryClient, user);
    return () => {
      cleanup();
    };
  }, [queryClient, userId, isPublicPage]); // eslint-disable-line react-hooks/exhaustive-deps

  return null;
}

export function RealtimeProvider() {
  const [mounted, setMounted] = useState(false);

  useEffect(() => {
    // Defer usePathname() until after client hydration so RootLayout neither hits
    // Next.js Suspense prerender bailouts on dynamic routes nor hydration mismatches.
    // eslint-disable-next-line react-hooks/set-state-in-effect -- mount guard for client-only hook
    setMounted(true);
  }, []);

  if (!mounted) return null;
  return <RealtimeSubscriber />;
}
