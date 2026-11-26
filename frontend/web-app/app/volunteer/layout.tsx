import { Suspense, type ReactNode } from 'react';
import { RespectReducedMotion } from '@/components/landing/reduced-motion';
import { PortalShell } from '@/components/user-portal/portal-shell';

/** Session-gated like /citizen (see app/citizen/layout.tsx). */
export const instant = false;

/** Volunteer Workplace: same account and shell as the dashboard, with volunteer navigation. */
export default function VolunteerLayout({ children }: { children: ReactNode }) {
  return (
    <RespectReducedMotion>
      <Suspense fallback={<ShellFallback />}>
        <PortalShell area="volunteer">{children}</PortalShell>
      </Suspense>
    </RespectReducedMotion>
  );
}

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
