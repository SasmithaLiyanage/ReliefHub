'use client';

import { useState, useEffect } from 'react';
import { useRouter } from 'next/navigation';
import { useQuery } from '@tanstack/react-query';
import { useAuth } from '@/lib/auth';
import { NAV_ITEMS } from '@/lib/auth/roles';
import { RoleSwitcher } from '@/components/auth/role-switcher';
import { Button } from '@/components/ui/button';
import {
  Search, Bell, Sun, Moon, Globe, ChevronDown, Menu,
} from 'lucide-react';
import { cn } from '@/lib/utils';
import { comms } from '@/lib/ops/api';
import { useCrisisScope } from '@/components/ops/crisis-scope';
import { fmtAgo, useOpsMutation } from '@/components/ops/kit';

export function TopBar({ onOpenMenu }: { onOpenMenu?: () => void } = {}) {
  const { user, isAuthenticated, canAccessNav } = useAuth();
  const router = useRouter();
  const [isDark, setIsDark] = useState(false);
  const [showNotifications, setShowNotifications] = useState(false);
  const { crisisId, events: crisisEvents, setCrisisId } = useCrisisScope();
  const [search, setSearch] = useState('');
  const canSearchCases = canAccessNav(NAV_ITEMS.CASES);

  // GET /api/notifications/mine — the signed-in user's own notifications
  const notificationsQuery = useQuery({
    queryKey: ['ops', 'notifications', 'mine'],
    queryFn: () => comms.myNotifications(),
    enabled: isAuthenticated,
    refetchInterval: 60_000,
  });
  const notifications = notificationsQuery.data ?? [];
  const unreadCount = notifications.filter((n) => !n.read).length;
  const markRead = useOpsMutation((id: string) => comms.markRead(id), { invalidate: [['ops', 'notifications']] });
  const markAll = useOpsMutation(() => comms.markAllRead(), { invalidate: [['ops', 'notifications']] });

  useEffect(() => {
    const stored = localStorage.getItem('theme');
    if (stored === 'dark') {
      document.documentElement.classList.add('dark');
      const id = window.setTimeout(() => setIsDark(true), 0);
      return () => window.clearTimeout(id);
    }
  }, []);

  const toggleTheme = () => {
    setIsDark(!isDark);
    if (isDark) {
      document.documentElement.classList.remove('dark');
      localStorage.setItem('theme', 'light');
    } else {
      document.documentElement.classList.add('dark');
      localStorage.setItem('theme', 'dark');
    }
  };

  // Keyboard shortcut focuses the case search
  useEffect(() => {
    const handler = (e: KeyboardEvent) => {
      if ((e.metaKey || e.ctrlKey) && e.key === 'k') {
        e.preventDefault();
        document.getElementById('global-case-search')?.focus();
      }
    };
    window.addEventListener('keydown', handler);
    return () => window.removeEventListener('keydown', handler);
  }, []);

  return (
    <header className="sticky top-0 z-30 flex h-14 items-center gap-2 border-b border-border bg-white/80 px-3 backdrop-blur-md sm:gap-3 sm:px-4 dark:bg-[var(--card)]/80">
      {onOpenMenu && (
        <Button variant="ghost" size="icon-sm" className="md:hidden" onClick={onOpenMenu} aria-label="Open navigation menu">
          <Menu className="size-5" />
        </Button>
      )}
      {/* Case search → /cases?search= (server-side search on GET /api/requests) */}
      {canSearchCases ? (
        <form
          role="search"
          onSubmit={(e) => {
            e.preventDefault();
            const q = search.trim();
            router.push(q ? `/cases?search=${encodeURIComponent(q)}` : '/cases');
          }}
          className="hidden h-9 w-64 items-center gap-2 rounded-lg border border-border bg-[var(--surface)] px-3 text-sm text-muted-foreground transition-colors focus-within:border-[var(--brand-orange)] md:flex"
        >
          <Search className="size-4 shrink-0" />
          <input
            id="global-case-search"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Search cases…"
            aria-label="Search cases"
            className="min-w-0 flex-1 bg-transparent text-sm text-foreground outline-none placeholder:text-muted-foreground"
          />
          <kbd className="rounded bg-white px-1.5 py-0.5 text-[10px] font-mono text-muted-foreground shadow-sm dark:bg-[var(--background)]">
            ⌘K
          </kbd>
        </form>
      ) : null}

      {/* Crisis Event Switcher */}
      <div className="relative ml-auto">
        <select
          value={crisisId}
          onChange={(e) => setCrisisId(e.target.value)}
          aria-label="Crisis event scope"
          className="h-9 max-w-[11rem] sm:max-w-xs appearance-none rounded-lg border border-border bg-[var(--surface)] px-3 pr-8 text-xs font-medium text-foreground focus:outline-none focus:ring-2 focus:ring-[var(--brand-orange)]/30"
        >
          <option value="">All crisis events</option>
          {crisisEvents.map((event) => (
            <option key={event.id} value={event.id}>
              {event.name}
              {event.isActive ? '' : ` (${event.status})`}
            </option>
          ))}
        </select>
        <ChevronDown className="pointer-events-none absolute right-2 top-1/2 size-3.5 -translate-y-1/2 text-muted-foreground" />
      </div>

      {/* Language Switcher */}
      <div className="hidden items-center gap-1 sm:flex">
        <Button variant="ghost" size="icon-sm" aria-label="Switch language">
          <Globe className="size-4" />
        </Button>
        <span className="text-[10px] font-medium text-muted-foreground">EN</span>
      </div>

      {/* Notifications */}
      <div className="relative">
        <Button
          variant="ghost"
          size="icon-sm"
          onClick={() => setShowNotifications(!showNotifications)}
          aria-label={`Notifications (${unreadCount} unread)`}
        >
          <Bell className="size-4" />
          {unreadCount > 0 && (
            <span className="absolute -right-0.5 -top-0.5 flex size-4 items-center justify-center rounded-full bg-[var(--priority-critical)] text-[9px] font-bold text-white">
              {unreadCount > 9 ? '9+' : unreadCount}
            </span>
          )}
        </Button>

        {showNotifications && (
          <>
            <div className="fixed inset-0 z-40" onClick={() => setShowNotifications(false)} />
            <div className="absolute right-0 top-full z-50 mt-2 w-[min(20rem,calc(100vw-1.5rem))] rounded-xl border border-border bg-card p-1 shadow-xl">
              <div className="flex items-center justify-between px-3 py-2">
                <h3 className="text-sm font-semibold font-heading">Notifications</h3>
                {unreadCount > 0 && (
                  <button
                    type="button"
                    onClick={() => markAll.mutate(undefined)}
                    disabled={markAll.isPending}
                    className="text-[11px] font-medium text-[var(--brand-orange)] hover:underline disabled:opacity-50"
                  >
                    Mark all read
                  </button>
                )}
              </div>
              <div className="max-h-80 overflow-y-auto custom-scrollbar">
                {notificationsQuery.isLoading && (
                  <p className="px-3 py-4 text-xs text-muted-foreground">Loading…</p>
                )}
                {notificationsQuery.error && (
                  <p className="px-3 py-4 text-xs text-muted-foreground">Notifications are unavailable right now.</p>
                )}
                {!notificationsQuery.isLoading && !notificationsQuery.error && notifications.length === 0 && (
                  <p className="px-3 py-4 text-xs text-muted-foreground">You&apos;re all caught up.</p>
                )}
                {notifications.map((n) => (
                  <button
                    type="button"
                    key={n.id}
                    onClick={() => {
                      if (!n.read) markRead.mutate(n.id);
                      if (n.actionUrl && n.actionUrl.startsWith('/')) {
                        setShowNotifications(false);
                        router.push(n.actionUrl);
                      }
                    }}
                    className={cn(
                      'flex w-full gap-3 rounded-lg px-3 py-2.5 text-left text-xs transition-colors hover:bg-[var(--surface)]',
                      !n.read && 'bg-[var(--surface)]'
                    )}
                  >
                    <div className={cn(
                      'mt-0.5 size-2 shrink-0 rounded-full',
                      n.type === 'critical' && 'bg-[var(--priority-critical)]',
                      n.type === 'warning' && 'bg-[var(--priority-medium)]',
                      n.type === 'info' && 'bg-blue-500',
                      n.type === 'success' && 'bg-[var(--priority-low)]',
                    )} />
                    <div className="min-w-0">
                      <p className="font-medium text-foreground">{n.title}</p>
                      <p className="mt-0.5 text-muted-foreground line-clamp-2">{n.message}</p>
                      <p className="mt-0.5 text-[10px] text-muted-foreground">{fmtAgo(n.createdAt)}</p>
                    </div>
                  </button>
                ))}
              </div>
            </div>
          </>
        )}
      </div>

      {/* Theme Toggle */}
      <Button variant="ghost" size="icon-sm" onClick={toggleTheme} aria-label="Toggle theme">
        {isDark ? <Sun className="size-4" /> : <Moon className="size-4" />}
      </Button>

      {/* Role Switcher (dev) */}
      <div className="hidden lg:block">
        <RoleSwitcher />
      </div>

      {/* User Avatar */}
      {user && (
        <div className="flex items-center gap-2">
          <div className="flex size-8 items-center justify-center rounded-full brand-gradient text-xs font-bold text-white">
            {user.name.split(' ').map(w => w[0]).join('').slice(0, 2)}
          </div>
        </div>
      )}
    </header>
  );
}
