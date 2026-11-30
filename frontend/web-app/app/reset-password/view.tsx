'use client';

import { KeyRound, LockKeyhole, ShieldCheck } from 'lucide-react';
import { AuthShowcase } from '@/components/auth/login-showcase';
import { AUTH_IMAGES } from '@/components/landing/gallery';
import { ResetPasswordForm } from '@/components/auth/reset-password-form';
import { RespectReducedMotion } from '@/components/landing/reduced-motion';

/** Reset password from an emailed link (`/reset-password?token=…&email=…`). */
export default function ResetPasswordView() {
  return (
    <RespectReducedMotion>
      <div className="grid min-h-svh w-full bg-white lg:grid-cols-[minmax(0,1.05fr)_minmax(0,1fr)]">
        <AuthShowcase
          eyebrow="Account recovery"
          headingLead="A Fresh Start,"
          headingAccent="Securely."
          description="Choose a new password for your ReliefHub account. Once it's saved, you'll be signed out everywhere so only you can get back in."
          pillars={[
            { icon: LockKeyhole, label: 'Encrypted password' },
            { icon: KeyRound, label: 'One-time link' },
            { icon: ShieldCheck, label: 'Sessions revoked' },
          ]}
          image={AUTH_IMAGES.resetPassword}
        />
        <main className="relative flex items-start justify-center px-5 py-10 sm:px-10 sm:py-14 lg:items-center lg:py-16">
          <div
            aria-hidden
            className="pointer-events-none absolute right-0 top-0 size-80 rounded-full bg-[var(--brand-orange)]/[0.05] blur-3xl"
          />
          <div className="relative flex w-full justify-center">
            <ResetPasswordForm />
          </div>
        </main>
      </div>
    </RespectReducedMotion>
  );
}
