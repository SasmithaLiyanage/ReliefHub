'use client';

import { ReactNode, useCallback, useState } from 'react';
import { Sidebar } from './sidebar';
import { TopBar } from './top-bar';

interface AppShellProps {
  children: ReactNode;
}

export function AppShell({ children }: AppShellProps) {
  const [menuOpen, setMenuOpen] = useState(false);
  const closeMenu = useCallback(() => setMenuOpen(false), []);
  return (
    <div className="flex h-screen w-full overflow-hidden bg-background">
      {/* Sidebar navigation */}
      <Sidebar mobileOpen={menuOpen} onMobileClose={closeMenu} />

      {/* Main layout area */}
      <div className="flex flex-1 flex-col overflow-hidden">
        <TopBar onOpenMenu={() => setMenuOpen(true)} />
        <main className="flex-1 overflow-y-auto overflow-x-hidden bg-[var(--surface)] dark:bg-[var(--background)]">
          {children}
        </main>
      </div>
    </div>
  );
}
