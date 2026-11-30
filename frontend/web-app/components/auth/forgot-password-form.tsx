'use client';

import Link from 'next/link';
import { AnimatePresence, motion, type Variants } from 'motion/react';
import { useId, useRef, useState } from 'react';
import { ArrowLeft, Mail, MailCheck, RotateCcw } from 'lucide-react';
import { Input } from '@/components/ui/input';
import { AuthError } from '@/lib/auth';
import { requestPasswordReset } from '@/lib/auth/password-reset';
import { EASE_OUT } from '@/components/landing/config';
import { EMAIL_RE, Field, FormAlert, inputClass, SubmitButton, type SubmitStatus } from './auth-ui';

const container: Variants = {
  hidden: {},
  show: { transition: { staggerChildren: 0.07, delayChildren: 0.3 } },
};
const item: Variants = {
  hidden: { opacity: 0, y: 16 },
  show: { opacity: 1, y: 0, transition: { duration: 0.6, ease: EASE_OUT } },
};

function validateEmail(value: string): string | undefined {
  const email = value.trim();
  if (!email) return 'Enter your email address.';
  if (email.length > 200) return 'Use 200 characters or fewer.';
  if (!EMAIL_RE.test(email)) return 'Enter a valid email address, like name@example.com.';
  return undefined;
}

export const backLinkClass =
  'inline-flex items-center gap-1.5 text-sm font-semibold text-[var(--navy)] underline decoration-[var(--brand-orange)]/40 decoration-2 underline-offset-4 transition-colors hover:text-[var(--brand-orange)] hover:decoration-[var(--brand-orange)] focus-visible:rounded focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/40';

/**
 * Forgot password. Calls `POST /api/auth/forgot-password`, which always answers with the same
 * generic message, so this screen never reveals whether an email is registered.
 */
export function ForgotPasswordForm() {
  const uid = useId();
  const emailId = `${uid}-email`;
  const emailRef = useRef<HTMLInputElement>(null);

  const [email, setEmail] = useState('');
  const [touched, setTouched] = useState(false);
  const [error, setError] = useState<string | undefined>();
  const [formError, setFormError] = useState<string | null>(null);
  const [status, setStatus] = useState<SubmitStatus>('idle');
  const [sentMessage, setSentMessage] = useState<string | null>(null);

  const busy = status !== 'idle';

  const onSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (busy) return;
    setTouched(true);
    const err = validateEmail(email);
    setError(err);
    setFormError(null);
    if (err) {
      emailRef.current?.focus();
      return;
    }

    setStatus('submitting');
    try {
      const message = await requestPasswordReset(email);
      setStatus('success');
      setSentMessage(message);
    } catch (ex) {
      setStatus('idle');
      if (ex instanceof AuthError) {
        if (ex.fieldErrors.email) setError(ex.fieldErrors.email);
        else setFormError(ex.message);
      } else {
        setFormError('Something went wrong. Please try again.');
      }
    }
  };

  const startOver = () => {
    setSentMessage(null);
    setStatus('idle');
    setTouched(false);
    setError(undefined);
  };

  return (
    <motion.div variants={container} initial="hidden" animate="show" className="w-full max-w-[420px]">
      <AnimatePresence mode="wait" initial={false}>
        {sentMessage ? (
          <motion.div
            key="sent"
            initial={{ opacity: 0, y: 16 }}
            animate={{ opacity: 1, y: 0 }}
            exit={{ opacity: 0, y: -12 }}
            transition={{ duration: 0.45, ease: EASE_OUT }}
            role="status"
            aria-live="polite"
          >
            <motion.div
              initial={{ scale: 0.6, opacity: 0 }}
              animate={{ scale: 1, opacity: 1 }}
              transition={{ type: 'spring', stiffness: 260, damping: 18, delay: 0.1 }}
              className="grid size-16 place-items-center rounded-2xl bg-[var(--priority-low)]/12 text-[var(--priority-low)]"
            >
              <MailCheck className="size-8" aria-hidden />
            </motion.div>
            <h2 className="mt-6 font-heading text-[2rem] font-semibold leading-tight tracking-[-0.03em] text-[var(--navy)] sm:text-[2.4rem]">
              Check Your Email
            </h2>
            <p className="mt-3 text-[15px] leading-relaxed text-[var(--muted-text)]">{sentMessage}</p>
            <ul className="mt-6 space-y-2.5 rounded-2xl border border-[var(--border-brand)] bg-[var(--surface)] p-5 text-sm leading-relaxed text-[var(--navy)]/80">
              <li className="flex gap-2.5">
                <span aria-hidden className="mt-2 size-1.5 shrink-0 rounded-full bg-[var(--brand-orange)]" />
                The link works once and expires after a short time.
              </li>
              <li className="flex gap-2.5">
                <span aria-hidden className="mt-2 size-1.5 shrink-0 rounded-full bg-[var(--brand-orange)]" />
                Can&apos;t find it? Check your spam or junk folder.
              </li>
            </ul>
            <div className="mt-8 flex flex-wrap items-center justify-between gap-4">
              <Link href="/login" className={backLinkClass}>
                <ArrowLeft className="size-4" aria-hidden />
                Back to Login
              </Link>
              <button
                type="button"
                onClick={startOver}
                className="inline-flex items-center gap-1.5 rounded-lg text-sm font-medium text-[var(--muted-text)] transition-colors hover:text-[var(--navy)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/40"
              >
                <RotateCcw className="size-3.5" aria-hidden />
                Use a different email
              </button>
            </div>
          </motion.div>
        ) : (
          <motion.div key="form" exit={{ opacity: 0, y: -12 }} transition={{ duration: 0.3 }}>
            <motion.div variants={item}>
              <h2 className="font-heading text-[2rem] font-semibold leading-tight tracking-[-0.03em] text-[var(--navy)] sm:text-[2.4rem]">
                Forgot Your Password?
              </h2>
              <p className="mt-2 text-[15px] leading-relaxed text-[var(--muted-text)]">
                Don&apos;t worry! Enter your registered email address and we&apos;ll help you reset your password.
              </p>
            </motion.div>

            <form onSubmit={onSubmit} noValidate aria-busy={busy} className="mt-8 space-y-5">
              <FormAlert message={formError} />

              <motion.div variants={item}>
                <Field id={emailId} label="Email address" error={error} icon={Mail}>
                  <Input
                    ref={emailRef}
                    id={emailId}
                    name="email"
                    type="email"
                    inputMode="email"
                    autoComplete="email"
                    autoCapitalize="none"
                    spellCheck={false}
                    placeholder="you@example.com"
                    maxLength={200}
                    required
                    disabled={busy}
                    value={email}
                    onChange={(e) => {
                      setEmail(e.target.value);
                      if (formError) setFormError(null);
                      if (touched) setError(validateEmail(e.target.value));
                    }}
                    onBlur={() => {
                      if (email) {
                        setTouched(true);
                        setError(validateEmail(email));
                      }
                    }}
                    aria-invalid={!!error}
                    aria-describedby={error ? `${emailId}-error` : undefined}
                    className={inputClass}
                  />
                </Field>
              </motion.div>

              <motion.div variants={item} className="pt-1">
                <SubmitButton
                  status={status}
                  labels={{ idle: 'Send Reset Link', submitting: 'Sending link…', success: 'Link sent' }}
                />
              </motion.div>
            </form>

            <motion.p variants={item} className="mt-8 text-center">
              <Link href="/login" className={backLinkClass}>
                <ArrowLeft className="size-4" aria-hidden />
                Back to Login
              </Link>
            </motion.p>
          </motion.div>
        )}
      </AnimatePresence>
    </motion.div>
  );
}
