import { Suspense, type ReactNode } from 'react';
import { RespectReducedMotion } from '@/components/landing/reduced-motion';
import { PortalShell } from '@/components/user-portal/portal-shell';

/**
 * The portal renders only after the browser confirms a signed-in session, so
 * it can't be prerendered into an instant static shell (see Next.js
 * "Authentication with Cache Components"). The layout and each page opt out
 * of instant-navigation validation – a dev-only check that doesn't affect builds.
 */
export const instant = false;

/** Signed-in user area: sidebar, top bar and session gate around every /citizen page. */
export default function CitizenLayout({ children }: { children: ReactNode }) {
  return (
    <RespectReducedMotion>
      {/* The shell reads the pathname, which isn't known while prerendering dynamic routes. */}
      <Suspense fallback={<ShellFallback />}>
        <PortalShell>{children}</PortalShell>
      </Suspense>
    </RespectReducedMotion>
  );
}

/** Same footprint as the shell (dark sidebar, top bar) so nothing jumps while it loads. */
function ShellFallback() {
  return (
    <div className="flex min-h-svh w-full bg-[var(--surface)]" aria-busy="true">
      <div className="hidden h-svh w-[272px] shrink-0 bg-[#14152E] lg:block" />
      <div className="flex-1">
        <div className="h-16 border-b border-[var(--border-brand)] bg-white sm:h-[72px]" />
      </div>
    </div>
  );
}
