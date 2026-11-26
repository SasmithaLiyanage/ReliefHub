'use client';

import { useState, useEffect } from 'react';
import { useAuth } from '@/lib/auth';
import { RoleSwitcher } from '@/components/auth/role-switcher';
import { Button } from '@/components/ui/button';
import {
  Search, Bell, Sun, Moon, Globe, ChevronDown,
} from 'lucide-react';
import { cn } from '@/lib/utils';
import { crisisEvents } from '@/lib/mock';
import { notifications as mockNotifications } from '@/lib/mock';

export function TopBar() {
  const { user } = useAuth();
  const [isDark, setIsDark] = useState(false);
  const [showNotifications, setShowNotifications] = useState(false);
  const [activeCrisis, setActiveCrisis] = useState(crisisEvents[0]?.id || '');
  const [searchOpen, setSearchOpen] = useState(false);
  const unreadCount = mockNotifications.filter((n) => !n.read).length;

  useEffect(() => {
    const stored = localStorage.getItem('theme');
    if (stored === 'dark') {
      setIsDark(true);
      document.documentElement.classList.add('dark');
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

  // Keyboard shortcut for search
  useEffect(() => {
    const handler = (e: KeyboardEvent) => {
      if ((e.metaKey || e.ctrlKey) && e.key === 'k') {
        e.preventDefault();
        setSearchOpen(true);
      }
    };
    window.addEventListener('keydown', handler);
    return () => window.removeEventListener('keydown', handler);
  }, []);

  return (
    <header className="sticky top-0 z-30 flex h-14 items-center gap-3 border-b border-border bg-white/80 px-4 backdrop-blur-md dark:bg-[var(--card)]/80">
      {/* Global Search */}
      <button
        onClick={() => setSearchOpen(true)}
        className="flex h-9 w-64 items-center gap-2 rounded-lg border border-border bg-[var(--surface)] px-3 text-sm text-muted-foreground transition-colors hover:border-[var(--brand-orange)] focus:outline-none"
      >
        <Search className="size-4" />
        <span className="flex-1 text-left">Search...</span>
        <kbd className="rounded bg-white px-1.5 py-0.5 text-[10px] font-mono text-muted-foreground shadow-sm dark:bg-[var(--background)]">
          ⌘K
        </kbd>
      </button>

      {/* Crisis Event Switcher */}
      <div className="relative ml-auto">
        <select
          value={activeCrisis}
          onChange={(e) => setActiveCrisis(e.target.value)}
          className="h-9 appearance-none rounded-lg border border-border bg-[var(--surface)] px-3 pr-8 text-xs font-medium text-foreground focus:outline-none focus:ring-2 focus:ring-[var(--brand-orange)]/30"
        >
          {crisisEvents.map((event) => (
            <option key={event.id} value={event.id}>
              {event.name}
            </option>
          ))}
        </select>
        <ChevronDown className="pointer-events-none absolute right-2 top-1/2 size-3.5 -translate-y-1/2 text-muted-foreground" />
      </div>

      {/* Language Switcher */}
      <div className="flex items-center gap-1">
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
              {unreadCount}
            </span>
          )}
        </Button>

        {showNotifications && (
          <>
            <div className="fixed inset-0 z-40" onClick={() => setShowNotifications(false)} />
            <div className="absolute right-0 top-full z-50 mt-2 w-80 rounded-xl border border-border bg-card p-1 shadow-xl">
              <div className="px-3 py-2">
                <h3 className="text-sm font-semibold font-heading">Notifications</h3>
              </div>
              <div className="max-h-80 overflow-y-auto custom-scrollbar">
                {mockNotifications.map((n) => (
                  <div
                    key={n.id}
                    className={cn(
                      'flex gap-3 rounded-lg px-3 py-2.5 text-xs transition-colors hover:bg-[var(--surface)]',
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
                    </div>
                  </div>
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
