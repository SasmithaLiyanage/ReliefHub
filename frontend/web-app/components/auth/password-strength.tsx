'use client';

// Password rules + strength meter shared by /register and /reset-password.
// Rules mirror backend/ReliefHub.Application/DTOs (RegisterRequest.Password, ResetPasswordRequest.NewPassword).

import { AnimatePresence, motion } from 'motion/react';
import { Check } from 'lucide-react';
import { cn } from '@/lib/utils';
import { EASE_OUT } from '@/components/landing/config';

export const PASSWORD_MIN = 8;
export const PASSWORD_MAX = 100;

export const PASSWORD_RULES = [
  {
    id: 'length',
    label: `At least ${PASSWORD_MIN} characters`,
    test: (p: string) => p.length >= PASSWORD_MIN,
  },
  { id: 'upper', label: 'An upper-case letter', test: (p: string) => /[A-Z]/.test(p) },
  { id: 'lower', label: 'A lower-case letter', test: (p: string) => /[a-z]/.test(p) },
  { id: 'digit', label: 'A number', test: (p: string) => /\d/.test(p) },
] as const;

/** True when the password satisfies every backend rule. */
export const meetsPasswordRules = (p: string) => p.length <= PASSWORD_MAX && PASSWORD_RULES.every((r) => r.test(p));

/** Strength = backend rules met, plus credit for length and symbols beyond the minimum. */
export function strengthOf(p: string) {
  if (!p) return { score: 0, label: '', tone: '' };
  const met = PASSWORD_RULES.filter((r) => r.test(p)).length;
  let score = met <= 2 ? 1 : met === 3 ? 2 : 3;
  if (met === 4 && p.length >= 12 && /[^A-Za-z0-9]/.test(p)) score = 4;
  const labels = ['', 'Weak', 'Fair', 'Good', 'Strong'];
  const tones = [
    '',
    'bg-[var(--brand-red)]',
    'bg-[var(--priority-medium)]',
    'bg-[var(--brand-orange)]',
    'bg-[var(--priority-low)]',
  ];
  return { score, label: labels[score], tone: tones[score] };
}

/* ─── Password strength meter + checklist ───────────────────────────────── */

export function PasswordStrength({ password, id }: { password: string; id: string }) {
  const { score, label, tone } = strengthOf(password);
  return (
    <div id={id} className="mt-3">
      <div className="flex items-center gap-3">
        <div className="grid flex-1 grid-cols-4 gap-1.5" aria-hidden>
          {[1, 2, 3, 4].map((n) => (
            <span key={n} className="h-1.5 overflow-hidden rounded-full bg-[var(--navy)]/[0.08]">
              <motion.span
                className={cn('block h-full rounded-full', tone)}
                initial={false}
                animate={{ width: score >= n ? '100%' : '0%' }}
                transition={{ duration: 0.35, ease: EASE_OUT }}
              />
            </span>
          ))}
        </div>
        <span className="w-14 text-right text-xs font-medium text-[var(--navy)]/70" aria-live="polite">
          {label && <span className="sr-only">Password strength: </span>}
          {label}
        </span>
      </div>
      <ul className="mt-3 grid grid-cols-2 gap-x-3 gap-y-1.5" aria-label="Password requirements">
        {PASSWORD_RULES.map((r) => {
          const ok = r.test(password);
          return (
            <li
              key={r.id}
              className={cn(
                'flex items-center gap-1.5 text-xs transition-colors duration-300',
                ok ? 'text-[var(--navy)]' : 'text-[var(--muted-text)]',
              )}
            >
              <span
                className={cn(
                  'grid size-4 shrink-0 place-items-center rounded-full transition-colors duration-300',
                  ok ? 'bg-[var(--priority-low)] text-white' : 'bg-[var(--navy)]/[0.08]',
                )}
              >
                <AnimatePresence initial={false}>
                  {ok && (
                    <motion.span
                      initial={{ scale: 0 }}
                      animate={{ scale: 1 }}
                      exit={{ scale: 0 }}
                      transition={{ duration: 0.2 }}
                    >
                      <Check className="size-2.5" strokeWidth={3.5} />
                    </motion.span>
                  )}
                </AnimatePresence>
              </span>
              {r.label}
              <span className="sr-only">{ok ? ' (met)' : ' (not met)'}</span>
            </li>
          );
        })}
      </ul>
    </div>
  );
}
