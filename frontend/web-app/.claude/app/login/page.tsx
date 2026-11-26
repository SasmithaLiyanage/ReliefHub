'use client';

import { LoginShowcase } from '@/components/auth/login-showcase';
import { RespectReducedMotion } from '@/components/landing/reduced-motion';
import { LoginForm } from '@/components/auth/login-form';

/**
 * Sign-in page. The form authenticates against the ReliefHub API
 * (`POST /api/auth/login`) through `useAuth().signIn`; demo workspaces
 * remain available for exploring the app with sample data.
 */
export default function LoginPage() {
  return (
    <RespectReducedMotion>
      <div className="grid min-h-svh w-full bg-white lg:grid-cols-[minmax(0,1.05fr)_minmax(0,1fr)]">
        <LoginShowcase />
        <main className="relative flex items-start justify-center px-5 py-10 sm:px-10 sm:py-14 lg:items-center lg:py-16">
          <div
            aria-hidden
            className="pointer-events-none absolute right-0 top-0 size-80 rounded-full bg-[var(--brand-orange)]/[0.05] blur-3xl"
          />
          <div className="relative flex w-full justify-center">
            <LoginForm />
          </div>
        </main>
      </div>
    </RespectReducedMotion>
  );
}
