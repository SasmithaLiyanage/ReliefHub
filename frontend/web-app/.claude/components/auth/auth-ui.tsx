'use client';

// Shared building blocks for the ReliefHub auth pages (/login, /register):
// one field style, one password toggle, one submit button, one alert.

import { AnimatePresence, motion } from 'motion/react';
import type { ReactNode } from 'react';
import { AlertCircle, ArrowRight, Check, Eye, EyeOff, Loader2, type LucideIcon } from 'lucide-react';
import { cn } from '@/lib/utils';
import type { UserRole } from '@/types';
import { EASE_OUT } from '@/components/landing/config';

export const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/;

/** Landing route for each role after signing in (same as the original login page). */
export function homeFor(role: UserRole) {
  if (role === 'citizen') return '/citizen';
  if (role === 'donor_officer') return '/donors';
  return '/dashboard';
}

/** Honour `?redirect=/path` from protected pages – same-origin paths only. */
export function redirectTarget(): string | null {
  if (typeof window === 'undefined') return null;
  const r = new URLSearchParams(window.location.search).get('redirect');
  return r && r.startsWith('/') && !r.startsWith('//') ? r : null;
}

/* ─── Field ─────────────────────────────────────────────────────────────── */

export function Field({
  id,
  label,
  error,
  hint,
  icon: Icon,
  children,
  trailing,
}: {
  id: string;
  label: ReactNode;
  error?: string;
  hint?: ReactNode;
  icon: LucideIcon;
  children: ReactNode;
  trailing?: ReactNode;
}) {
  return (
    <div>
      <div className="mb-2 flex items-center justify-between">
        <label htmlFor={id} className="text-sm font-medium text-[var(--navy)]">
          {label}
        </label>
        {hint}
      </div>
      <div className="group/field relative">
        <Icon
          aria-hidden
          className={cn(
            'pointer-events-none absolute left-4 top-1/2 size-[18px] -translate-y-1/2 transition-colors duration-300',
            error ? 'text-destructive' : 'text-[var(--muted-text)] group-focus-within/field:text-[var(--brand-orange)]',
          )}
        />
        {children}
        {trailing}
      </div>
      <AnimatePresence initial={false}>
        {error && (
          <motion.p
            id={`${id}-error`}
            role="alert"
            initial={{ opacity: 0, height: 0, y: -4 }}
            animate={{ opacity: 1, height: 'auto', y: 0 }}
            exit={{ opacity: 0, height: 0, y: -4 }}
            transition={{ duration: 0.25, ease: EASE_OUT }}
            className="overflow-hidden"
          >
            <span className="mt-2 flex items-start gap-1.5 text-[13px] text-destructive">
              <AlertCircle className="mt-px size-3.5 shrink-0" />
              {error}
            </span>
          </motion.p>
        )}
      </AnimatePresence>
    </div>
  );
}

export const inputClass =
  'h-12 rounded-xl border-[var(--border-brand)] bg-[var(--surface)] pl-11 text-[15px] text-[var(--navy)] shadow-none transition-[background-color,border-color,box-shadow] duration-300 placeholder:text-[var(--muted-text)]/70 hover:border-[var(--navy)]/25 focus-visible:border-[var(--brand-orange)] focus-visible:bg-white focus-visible:ring-4 focus-visible:ring-[var(--brand-orange)]/12 disabled:opacity-60 md:text-[15px]';

/* ─── Password show / hide ──────────────────────────────────────────────── */

export function PasswordToggle({
  shown,
  onToggle,
  controls,
  disabled,
}: {
  shown: boolean;
  onToggle: () => void;
  controls: string;
  disabled?: boolean;
}) {
  return (
    <button
      type="button"
      onClick={onToggle}
      aria-label={shown ? 'Hide password' : 'Show password'}
      aria-pressed={shown}
      aria-controls={controls}
      disabled={disabled}
      className="absolute right-1.5 top-1/2 grid size-9 -translate-y-1/2 place-items-center rounded-lg text-[var(--muted-text)] transition-colors hover:bg-[var(--navy)]/[0.05] hover:text-[var(--navy)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/40"
    >
      <AnimatePresence initial={false} mode="wait">
        <motion.span
          key={shown ? 'hide' : 'show'}
          initial={{ opacity: 0, scale: 0.7 }}
          animate={{ opacity: 1, scale: 1 }}
          exit={{ opacity: 0, scale: 0.7 }}
          transition={{ duration: 0.15 }}
        >
          {shown ? <EyeOff className="size-[18px]" /> : <Eye className="size-[18px]" />}
        </motion.span>
      </AnimatePresence>
    </button>
  );
}

/* ─── Submit button ─────────────────────────────────────────────────────── */

export type SubmitStatus = 'idle' | 'submitting' | 'success';

export function SubmitButton({
  status,
  labels,
}: {
  status: SubmitStatus;
  labels: { idle: string; submitting: string; success: string };
}) {
  return (
    <>
      <button
        type="submit"
        disabled={status !== 'idle'}
        className={cn(
          'group/btn relative isolate flex h-12 w-full items-center justify-center gap-2 overflow-hidden rounded-xl text-[15px] font-semibold text-white',
          'brand-gradient shadow-[0_14px_34px_-14px_rgba(229,32,32,0.7)] transition-[transform,box-shadow,opacity] duration-300',
          'hover:-translate-y-0.5 hover:shadow-[0_18px_40px_-12px_rgba(226,98,14,0.75)] active:translate-y-0 active:scale-[0.985]',
          'focus-visible:outline-none focus-visible:ring-4 focus-visible:ring-[var(--brand-orange)]/30',
          'disabled:cursor-not-allowed disabled:hover:translate-y-0',
          status === 'submitting' && 'opacity-90',
        )}
      >
        <span
          aria-hidden
          className="pointer-events-none absolute inset-y-0 -left-1/2 w-1/3 -skew-x-12 bg-gradient-to-r from-transparent via-white/35 to-transparent opacity-0 transition-all duration-700 group-hover/btn:left-[120%] group-hover/btn:opacity-100"
        />
        <AnimatePresence mode="wait" initial={false}>
          <motion.span
            key={status}
            initial={{ opacity: 0, y: 8 }}
            animate={{ opacity: 1, y: 0 }}
            exit={{ opacity: 0, y: -8 }}
            transition={{ duration: 0.2 }}
            className="relative flex items-center gap-2"
          >
            {status === 'submitting' && (
              <>
                <Loader2 className="size-[18px] animate-spin" aria-hidden />
                {labels.submitting}
              </>
            )}
            {status === 'success' && (
              <>
                <Check className="size-[18px]" aria-hidden />
                {labels.success}
              </>
            )}
            {status === 'idle' && (
              <>
                {labels.idle}
                <ArrowRight
                  className="size-[18px] transition-transform duration-300 group-hover/btn:translate-x-1"
                  aria-hidden
                />
              </>
            )}
          </motion.span>
        </AnimatePresence>
      </button>
      <p className="sr-only" aria-live="polite">
        {status === 'submitting' ? labels.submitting : status === 'success' ? `${labels.success}, redirecting` : ''}
      </p>
    </>
  );
}

/* ─── Form-level alert ──────────────────────────────────────────────────── */

export function FormAlert({ message, children }: { message: string | null; children?: ReactNode }) {
  return (
    <AnimatePresence initial={false}>
      {message && (
        <motion.div
          key="form-error"
          role="alert"
          aria-live="assertive"
          initial={{ opacity: 0, height: 0 }}
          animate={{ opacity: 1, height: 'auto' }}
          exit={{ opacity: 0, height: 0 }}
          transition={{ duration: 0.3, ease: EASE_OUT }}
          className="overflow-hidden"
        >
          <div className="flex items-start gap-3 rounded-xl border border-destructive/25 bg-destructive/[0.06] px-4 py-3 text-sm text-destructive">
            <AlertCircle className="mt-0.5 size-4 shrink-0" />
            <span>
              {message}
              {children}
            </span>
          </div>
        </motion.div>
      )}
    </AnimatePresence>
  );
}
