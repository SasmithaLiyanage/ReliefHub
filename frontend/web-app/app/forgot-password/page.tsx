'use client';

import { KeyRound, MailCheck, ShieldCheck } from 'lucide-react';
import { AuthShowcase } from '@/components/auth/login-showcase';
import { AUTH_IMAGES } from '@/components/landing/gallery';
import { ForgotPasswordForm } from '@/components/auth/forgot-password-form';
import { RespectReducedMotion } from '@/components/landing/reduced-motion';

/**
 * Forgot password. Sends a reset link through `POST /api/auth/forgot-password`.
 * The API answers identically for registered and unknown emails.
 */
export default function ForgotPasswordPage() {
  return (
    <RespectReducedMotion>
      <div className="grid min-h-svh w-full bg-white lg:grid-cols-[minmax(0,1.05fr)_minmax(0,1fr)]">
        <AuthShowcase
          eyebrow="Account recovery"
          headingLead="Back to Helping,"
          headingAccent="in a Few Steps."
          description="We'll email you a secure, single-use link so you can choose a new password and get back to your ReliefHub account."
          pillars={[
            { icon: MailCheck, label: 'Secure email link' },
            { icon: KeyRound, label: 'Single-use & time-limited' },
            { icon: ShieldCheck, label: 'Signs out other devices' },
          ]}
          image={AUTH_IMAGES.forgotPassword}
        />
        <main className="relative flex items-start justify-center px-5 py-10 sm:px-10 sm:py-14 lg:items-center lg:py-16">
          <div
            aria-hidden
            className="pointer-events-none absolute right-0 top-0 size-80 rounded-full bg-[var(--brand-orange)]/[0.05] blur-3xl"
          />
          <div className="relative flex w-full justify-center">
            <ForgotPasswordForm />
          </div>
        </main>
      </div>
    </RespectReducedMotion>
  );
}
