'use client';

import Link from 'next/link';
import { AnimatePresence, motion, useAnimationControls, type Variants } from 'motion/react';
import { useEffect, useId, useRef, useState } from 'react';
import { ArrowLeft, ArrowRight, CheckCircle2, Link2Off, Loader2, Lock, ShieldCheck } from 'lucide-react';
import { Input } from '@/components/ui/input';
import { AuthError } from '@/lib/auth';
import { resetPassword, validateResetToken } from '@/lib/auth/password-reset';
import { cn } from '@/lib/utils';
import { EASE_OUT } from '@/components/landing/config';
import { Field, FormAlert, inputClass, PasswordToggle, SubmitButton, type SubmitStatus } from './auth-ui';
import { backLinkClass } from './forgot-password-form';
import { meetsPasswordRules, PASSWORD_MAX, PasswordStrength } from './password-strength';

type Phase = 'checking' | 'invalid' | 'unreachable' | 'ready' | 'done';
type Fields = { password: string; confirm: string };
type FieldErrors = Partial<Record<keyof Fields, string>>;

const container: Variants = {
  hidden: {},
  show: { transition: { staggerChildren: 0.07, delayChildren: 0.2 } },
};
const item: Variants = {
  hidden: { opacity: 0, y: 16 },
  show: { opacity: 1, y: 0, transition: { duration: 0.6, ease: EASE_OUT } },
};
const swap = {
  initial: { opacity: 0, y: 16 },
  animate: { opacity: 1, y: 0 },
  exit: { opacity: 0, y: -12 },
  transition: { duration: 0.4, ease: EASE_OUT },
} as const;

const heading =
  'font-heading text-[2rem] font-semibold leading-tight tracking-[-0.03em] text-[var(--navy)] sm:text-[2.4rem]';

function validate(v: Fields): FieldErrors {
  const e: FieldErrors = {};
  if (!v.password) e.password = 'Create a new password.';
  else if (v.password.length > PASSWORD_MAX) e.password = `Use ${PASSWORD_MAX} characters or fewer.`;
  else if (!meetsPasswordRules(v.password)) e.password = 'Your password needs to meet all the requirements below.';
  if (!v.confirm) e.confirm = 'Re-enter your new password.';
  else if (v.confirm !== v.password) e.confirm = "Passwords don't match.";
  return e;
}

/** Primary pill-shaped link styled like the submit button. */
function PrimaryLink({ href, children }: { href: string; children: React.ReactNode }) {
  return (
    <Link
      href={href}
      className="group/btn brand-gradient flex h-12 w-full items-center justify-center gap-2 rounded-xl text-[15px] font-semibold text-white shadow-[0_14px_34px_-14px_rgba(229,32,32,0.7)] transition-[transform,box-shadow] duration-300 hover:-translate-y-0.5 hover:shadow-[0_18px_40px_-12px_rgba(226,98,14,0.75)] focus-visible:outline-none focus-visible:ring-4 focus-visible:ring-[var(--brand-orange)]/30"
    >
      {children}
      <ArrowRight className="size-[18px] transition-transform duration-300 group-hover/btn:translate-x-1" aria-hidden />
    </Link>
  );
}

/**
 * Reset password. Reads `token` and `email` from the emailed link, removes them from the address bar
 * (so they don't linger in history or leak via Referer), validates them with the API, then submits
 * the new password to `POST /api/auth/reset-password`.
 */
export function ResetPasswordForm() {
  const uid = useId();
  const ids = { password: `${uid}-password`, confirm: `${uid}-confirm`, strength: `${uid}-strength` };
  const passwordRef = useRef<HTMLInputElement>(null);
  const confirmRef = useRef<HTMLInputElement>(null);
  const link = useRef<{ token: string; email: string } | null>(null);
  const shake = useAnimationControls();

  const [phase, setPhase] = useState<Phase>('checking');
  const [values, setValues] = useState<Fields>({ password: '', confirm: '' });
  const [touched, setTouched] = useState<Partial<Record<keyof Fields, boolean>>>({});
  const [errors, setErrors] = useState<FieldErrors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [show, setShow] = useState({ password: false, confirm: false });
  const [status, setStatus] = useState<SubmitStatus>('idle');
  const [doneMessage, setDoneMessage] = useState('');

  const busy = status !== 'idle';

  const check = async () => {
    const l = link.current;
    if (!l) {
      setPhase('invalid');
      return;
    }
    setPhase('checking');
    try {
      setPhase((await validateResetToken(l.email, l.token)) ? 'ready' : 'invalid');
    } catch {
      setPhase('unreachable');
    }
  };

  useEffect(() => {
    // Effects can run twice in development (Strict Mode); the ref keeps the link after the URL is stripped.
    if (!link.current) {
      const params = new URLSearchParams(window.location.search);
      const token = params.get('token')?.trim();
      const email = params.get('email')?.trim();
      if (token && email) link.current = { token, email };
      // Strip the secret from the address bar / history; it stays only in memory for this page.
      if (params.has('token') || params.has('email')) window.history.replaceState(null, '', window.location.pathname);
    }
    void check();
  }, []);

  useEffect(() => {
    if (phase === 'ready') passwordRef.current?.focus();
  }, [phase]);

  const update = (key: keyof Fields) => (e: React.ChangeEvent<HTMLInputElement>) => {
    const next = { ...values, [key]: e.target.value };
    setValues(next);
    if (formError) setFormError(null);
    const v = validate(next);
    setErrors((prev) => ({
      ...prev,
      [key]: touched[key] ? v[key] : undefined,
      ...(key === 'password' && touched.confirm && next.confirm ? { confirm: v.confirm } : {}),
    }));
  };
  const blur = (key: keyof Fields) => () => {
    if (!values[key]) return;
    setTouched((t) => ({ ...t, [key]: true }));
    setErrors((prev) => ({ ...prev, [key]: validate(values)[key] }));
  };

  const fail = () => void shake.start({ x: [0, -8, 8, -5, 5, 0], transition: { duration: 0.4 } });

  const onSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (busy || !link.current) return;
    setTouched({ password: true, confirm: true });
    const v = validate(values);
    setErrors(v);
    setFormError(null);
    if (v.password || v.confirm) {
      (v.password ? passwordRef : confirmRef).current?.focus();
      fail();
      return;
    }

    setStatus('submitting');
    try {
      const message = await resetPassword(link.current.email, link.current.token, values.password);
      setStatus('success');
      link.current = null;
      setValues({ password: '', confirm: '' });
      setDoneMessage(message);
      setPhase('done');
    } catch (ex) {
      setStatus('idle');
      if (ex instanceof AuthError) {
        if (ex.status === 400 && /link/i.test(ex.message)) {
          setPhase('invalid');
          return;
        }
        if (ex.fieldErrors.password) setErrors((p) => ({ ...p, password: ex.fieldErrors.password }));
        else if (ex.status === 400) setErrors((p) => ({ ...p, password: ex.message }));
        else setFormError(ex.message);
      } else {
        setFormError('Something went wrong. Please try again.');
      }
      fail();
    }
  };

  return (
    <motion.div variants={container} initial="hidden" animate="show" className="w-full max-w-[420px]">
      <AnimatePresence mode="wait" initial={false}>
        {phase === 'checking' && (
          <motion.div key="checking" {...swap} role="status" aria-live="polite" className="flex flex-col items-start">
            <div className="grid size-16 place-items-center rounded-2xl bg-[var(--navy)]/[0.05] text-[var(--navy)]">
              <Loader2 className="size-7 animate-spin" aria-hidden />
            </div>
            <h2 className={cn(heading, 'mt-6')}>Checking your link…</h2>
            <p className="mt-2 text-[15px] text-[var(--muted-text)]">This only takes a moment.</p>
          </motion.div>
        )}

        {(phase === 'invalid' || phase === 'unreachable') && (
          <motion.div key={phase} {...swap} role="alert">
            <div className="grid size-16 place-items-center rounded-2xl bg-[var(--brand-red)]/10 text-[var(--brand-red)]">
              <Link2Off className="size-7" aria-hidden />
            </div>
            <h2 className={cn(heading, 'mt-6')}>
              {phase === 'invalid' ? 'This Link Has Expired' : "We Couldn't Check Your Link"}
            </h2>
            <p className="mt-3 text-[15px] leading-relaxed text-[var(--muted-text)]">
              {phase === 'invalid'
                ? 'This password reset link is invalid, has already been used, or has expired. Request a new link to continue.'
                : "We couldn't reach the ReliefHub server. Check your connection and try again."}
            </p>
            <div className="mt-8 space-y-5">
              {phase === 'invalid' ? (
                <PrimaryLink href="/forgot-password">Request a New Link</PrimaryLink>
              ) : (
                <button
                  type="button"
                  onClick={() => void check()}
                  className="brand-gradient flex h-12 w-full items-center justify-center gap-2 rounded-xl text-[15px] font-semibold text-white shadow-[0_14px_34px_-14px_rgba(229,32,32,0.7)] focus-visible:outline-none focus-visible:ring-4 focus-visible:ring-[var(--brand-orange)]/30"
                >
                  Try Again
                </button>
              )}
              <p className="text-center">
                <Link href="/login" className={backLinkClass}>
                  <ArrowLeft className="size-4" aria-hidden />
                  Back to Login
                </Link>
              </p>
            </div>
          </motion.div>
        )}

        {phase === 'done' && (
          <motion.div key="done" {...swap} role="status" aria-live="polite">
            <motion.div
              initial={{ scale: 0.6, opacity: 0 }}
              animate={{ scale: 1, opacity: 1 }}
              transition={{ type: 'spring', stiffness: 260, damping: 18, delay: 0.1 }}
              className="grid size-16 place-items-center rounded-2xl bg-[var(--priority-low)]/12 text-[var(--priority-low)]"
            >
              <CheckCircle2 className="size-8" aria-hidden />
            </motion.div>
            <h2 className={cn(heading, 'mt-6')}>Password Updated</h2>
            <p className="mt-3 text-[15px] leading-relaxed text-[var(--muted-text)]">{doneMessage}</p>
            <p className="mt-2 text-sm leading-relaxed text-[var(--muted-text)]">
              For your security, you&apos;ve been signed out on all devices. Sign in with your new password.
            </p>
            <div className="mt-8">
              <PrimaryLink href="/login">Back to Login</PrimaryLink>
            </div>
          </motion.div>
        )}

        {phase === 'ready' && (
          <motion.div key="ready" {...swap}>
            <motion.div variants={item} initial="hidden" animate="show">
              <h2 className={heading}>Create a New Password</h2>
              <p className="mt-2 text-[15px] leading-relaxed text-[var(--muted-text)]">
                Choose a strong password you haven&apos;t used for this account before.
              </p>
            </motion.div>

            <motion.div animate={shake}>
              <form onSubmit={onSubmit} noValidate aria-busy={busy} className="mt-8 space-y-5">
                <FormAlert message={formError} />

                <div>
                  <Field
                    id={ids.password}
                    label="New password"
                    error={errors.password}
                    icon={Lock}
                    trailing={
                      <PasswordToggle
                        shown={show.password}
                        onToggle={() => setShow((s) => ({ ...s, password: !s.password }))}
                        controls={ids.password}
                        disabled={busy}
                      />
                    }
                  >
                    <Input
                      ref={passwordRef}
                      id={ids.password}
                      name="new-password"
                      type={show.password ? 'text' : 'password'}
                      autoComplete="new-password"
                      placeholder="Create a new password"
                      maxLength={PASSWORD_MAX}
                      required
                      disabled={busy}
                      value={values.password}
                      onChange={update('password')}
                      onBlur={blur('password')}
                      aria-invalid={!!errors.password}
                      aria-describedby={
                        [errors.password && `${ids.password}-error`, ids.strength].filter(Boolean).join(' ')
                      }
                      className={cn(inputClass, 'pr-12')}
                    />
                  </Field>
                  <PasswordStrength password={values.password} id={ids.strength} />
                </div>

                <Field
                  id={ids.confirm}
                  label="Confirm new password"
                  error={errors.confirm}
                  icon={ShieldCheck}
                  trailing={
                    <PasswordToggle
                      shown={show.confirm}
                      onToggle={() => setShow((s) => ({ ...s, confirm: !s.confirm }))}
                      controls={ids.confirm}
                      disabled={busy}
                    />
                  }
                >
                  <Input
                    ref={confirmRef}
                    id={ids.confirm}
                    name="confirm-password"
                    type={show.confirm ? 'text' : 'password'}
                    autoComplete="new-password"
                    placeholder="Re-enter your new password"
                    maxLength={PASSWORD_MAX}
                    required
                    disabled={busy}
                    value={values.confirm}
                    onChange={update('confirm')}
                    onBlur={blur('confirm')}
                    aria-invalid={!!errors.confirm}
                    aria-describedby={errors.confirm ? `${ids.confirm}-error` : undefined}
                    className={cn(inputClass, 'pr-12')}
                  />
                </Field>

                <div className="pt-1">
                  <SubmitButton
                    status={status}
                    labels={{ idle: 'Reset Password', submitting: 'Resetting password…', success: 'Password reset' }}
                  />
                </div>
              </form>
            </motion.div>

            <p className="mt-8 text-center">
              <Link href="/login" className={backLinkClass}>
                <ArrowLeft className="size-4" aria-hidden />
                Back to Login
              </Link>
            </p>
          </motion.div>
        )}
      </AnimatePresence>
    </motion.div>
  );
}
