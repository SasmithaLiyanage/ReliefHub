'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { AnimatePresence, motion, useAnimationControls, useReducedMotion, type Variants } from 'motion/react';
import { useEffect, useId, useRef, useState } from 'react';
import { toast } from 'sonner';
import { Check, Info, Lock, Mail, ShieldCheck, User as UserIcon } from 'lucide-react';
import { Checkbox } from '@/components/ui/checkbox';
import { Input } from '@/components/ui/input';
import { AuthError, useAuth, type AuthField } from '@/lib/auth';
import { cn } from '@/lib/utils';
import { EASE_OUT } from '@/components/landing/config';
import {
  EMAIL_RE,
  Field,
  FormAlert,
  homeFor,
  inputClass,
  PasswordToggle,
  redirectTarget,
  SubmitButton,
  type SubmitStatus,
} from './auth-ui';

/* ─── Rules – mirror backend/ReliefHub.Application/DTOs/AuthDtos.cs (RegisterRequest) ── */

const LIMITS = { fullName: 120, email: 200, passwordMin: 8, passwordMax: 100 } as const;

const PASSWORD_RULES = [
  {
    id: 'length',
    label: `At least ${LIMITS.passwordMin} characters`,
    test: (p: string) => p.length >= LIMITS.passwordMin,
  },
  { id: 'upper', label: 'An upper-case letter', test: (p: string) => /[A-Z]/.test(p) },
  { id: 'lower', label: 'A lower-case letter', test: (p: string) => /[a-z]/.test(p) },
  { id: 'digit', label: 'A number', test: (p: string) => /\d/.test(p) },
] as const;

/**
 * Terms & Privacy consent. The app has no /terms or /privacy pages yet and the
 * register API doesn't record consent, so the checkbox stays hidden rather than
 * linking to pages that don't exist. Set both routes once they exist to show
 * it (acceptance is then required before submitting).
 */
const LEGAL_ROUTES: { terms: string | null; privacy: string | null } = { terms: null, privacy: null };
const SHOW_CONSENT = Boolean(LEGAL_ROUTES.terms && LEGAL_ROUTES.privacy);

type Fields = { fullName: string; email: string; password: string; confirm: string };
type Key = keyof Fields;
type FieldErrors = Partial<Record<Key | 'consent', string>>;

function validate(v: Fields, consent: boolean): FieldErrors {
  const e: FieldErrors = {};
  const name = v.fullName.trim();
  if (!name) e.fullName = 'Enter your full name.';
  else if (name.length < 2) e.fullName = 'Enter your full name.';
  else if (name.length > LIMITS.fullName) e.fullName = `Use ${LIMITS.fullName} characters or fewer.`;

  const email = v.email.trim();
  if (!email) e.email = 'Enter your email address.';
  else if (email.length > LIMITS.email) e.email = `Use ${LIMITS.email} characters or fewer.`;
  else if (!EMAIL_RE.test(email)) e.email = 'Enter a valid email address, like name@example.com.';

  if (!v.password) e.password = 'Create a password.';
  else if (v.password.length > LIMITS.passwordMax) e.password = `Use ${LIMITS.passwordMax} characters or fewer.`;
  else if (!PASSWORD_RULES.every((r) => r.test(v.password)))
    e.password = 'Your password needs to meet all the requirements below.';

  if (!v.confirm) e.confirm = 'Re-enter your password.';
  else if (v.confirm !== v.password) e.confirm = "Passwords don't match.";

  if (SHOW_CONSENT && !consent) e.consent = 'Please accept the Terms & Conditions and Privacy Policy.';
  return e;
}

/** Strength = backend rules met, plus credit for length and symbols beyond the minimum. */
function strengthOf(p: string) {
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

function PasswordStrength({ password, id }: { password: string; id: string }) {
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

/* ─── Form ──────────────────────────────────────────────────────────────── */

const container: Variants = {
  hidden: {},
  show: { transition: { staggerChildren: 0.06, delayChildren: 0.35 } },
};

export function RegisterForm() {
  const router = useRouter();
  const { signUp } = useAuth();
  const reduce = useReducedMotion();
  const shake = useAnimationControls();
  const uid = useId();
  const ids = {
    fullName: `${uid}-fullName`,
    email: `${uid}-email`,
    password: `${uid}-password`,
    confirm: `${uid}-confirm`,
    consent: `${uid}-consent`,
    strength: `${uid}-strength`,
  };

  const fullNameRef = useRef<HTMLInputElement>(null);
  const emailRef = useRef<HTMLInputElement>(null);
  const passwordRef = useRef<HTMLInputElement>(null);
  const confirmRef = useRef<HTMLInputElement>(null);
  const inputFor = (k: Key) =>
    ({ fullName: fullNameRef, email: emailRef, password: passwordRef, confirm: confirmRef })[k].current;

  const [values, setValues] = useState<Fields>({ fullName: '', email: '', password: '', confirm: '' });
  const [touched, setTouched] = useState<Partial<Record<Key, boolean>>>({});
  const [errors, setErrors] = useState<FieldErrors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [duplicate, setDuplicate] = useState(false);
  const [showPassword, setShowPassword] = useState(false);
  const [showConfirm, setShowConfirm] = useState(false);
  const [consent, setConsent] = useState(false);
  const [status, setStatus] = useState<SubmitStatus>('idle');
  const busy = status !== 'idle';

  // Inputs are disabled while submitting – move focus only once they're enabled again.
  const pendingFocus = useRef<HTMLInputElement | null>(null);
  useEffect(() => {
    if (status === 'idle' && pendingFocus.current) {
      pendingFocus.current.focus();
      pendingFocus.current = null;
    }
  }, [status]);

  const item: Variants = {
    hidden: { opacity: 0, y: 16 },
    show: { opacity: 1, y: 0, transition: { duration: 0.6, ease: EASE_OUT } },
  };

  const update = (key: Key) => (e: React.ChangeEvent<HTMLInputElement>) => {
    const next = { ...values, [key]: e.target.value };
    setValues(next);
    if (formError) {
      setFormError(null);
      setDuplicate(false);
    }
    const all = validate(next, consent);
    setErrors((prev) => {
      const out = { ...prev };
      if (touched[key]) out[key] = all[key];
      // Keep the confirmation in sync when the password changes.
      if (key === 'password' && touched.confirm) out.confirm = all.confirm;
      return out;
    });
  };

  const blur = (key: Key) => () => {
    setTouched((t) => ({ ...t, [key]: true }));
    if (values[key]) setErrors((prev) => ({ ...prev, [key]: validate(values, consent)[key] }));
  };

  const fail = () => {
    if (!reduce) shake.start({ x: [0, -8, 8, -5, 5, 0], transition: { duration: 0.45 } });
  };

  const onSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (busy) return;

    const found = validate(values, consent);
    setErrors(found);
    setTouched({ fullName: true, email: true, password: true, confirm: true });
    const firstBad = (['fullName', 'email', 'password', 'confirm'] as const).find((k) => found[k]);
    if (firstBad || found.consent) {
      if (firstBad) inputFor(firstBad)?.focus();
      fail();
      return;
    }

    setFormError(null);
    setDuplicate(false);
    setStatus('submitting');
    try {
      // Only fullName, email and password are sent – the confirmation never leaves the browser.
      const user = await signUp(values.fullName, values.email, values.password);
      setStatus('success');
      toast.success(`Welcome to ReliefHub, ${user.name.split(' ')[0]}!`);
      const dest = redirectTarget() ?? homeFor(user.role);
      window.setTimeout(() => router.replace(dest), reduce ? 0 : 800);
    } catch (err) {
      setStatus('idle');
      if (err instanceof AuthError) {
        setFormError(err.message);
        setDuplicate(err.status === 409);
        const fe = err.fieldErrors as Partial<Record<AuthField, string>>;
        setErrors((prev) => ({ ...prev, ...fe }));
        const first = (['fullName', 'email', 'password'] as const).find((k) => fe[k]);
        if (first) pendingFocus.current = inputFor(first);
      } else {
        setFormError('Something went wrong. Please try again.');
      }
      fail();
    }
  };

  const describedBy = (key: Key, extra?: string) =>
    [errors[key] && `${ids[key]}-error`, extra].filter(Boolean).join(' ') || undefined;

  return (
    <motion.div variants={container} initial="hidden" animate="show" className="w-full max-w-[440px]">
      <motion.div variants={item}>
        <h2 className="font-heading text-[2rem] font-semibold leading-tight tracking-[-0.03em] text-[var(--navy)] sm:text-[2.4rem]">
          Create Your Account
        </h2>
        <p className="mt-2 text-[15px] text-[var(--muted-text)]">Join ReliefHub and help make a difference.</p>
      </motion.div>

      <motion.div animate={shake}>
        <form onSubmit={onSubmit} noValidate aria-busy={busy} className="mt-8 space-y-5">
          <FormAlert message={formError}>
            {duplicate && (
              <>
                {' '}
                <Link href="/login" className="font-semibold underline underline-offset-2">
                  Sign in instead
                </Link>
              </>
            )}
          </FormAlert>

          <motion.div variants={item}>
            <Field id={ids.fullName} label="Full name" error={errors.fullName} icon={UserIcon}>
              <Input
                ref={fullNameRef}
                id={ids.fullName}
                name="fullName"
                autoComplete="name"
                placeholder="e.g. Kavindi Perera"
                maxLength={LIMITS.fullName}
                required
                disabled={busy}
                value={values.fullName}
                onChange={update('fullName')}
                onBlur={blur('fullName')}
                aria-invalid={!!errors.fullName}
                aria-describedby={describedBy('fullName')}
                className={inputClass}
              />
            </Field>
          </motion.div>

          <motion.div variants={item}>
            <Field id={ids.email} label="Email address" error={errors.email} icon={Mail}>
              <Input
                ref={emailRef}
                id={ids.email}
                name="email"
                type="email"
                inputMode="email"
                autoComplete="email"
                autoCapitalize="none"
                spellCheck={false}
                placeholder="you@example.com"
                maxLength={LIMITS.email}
                required
                disabled={busy}
                value={values.email}
                onChange={update('email')}
                onBlur={blur('email')}
                aria-invalid={!!errors.email}
                aria-describedby={describedBy('email')}
                className={inputClass}
              />
            </Field>
          </motion.div>

          <motion.div variants={item}>
            <Field
              id={ids.password}
              label="Password"
              error={errors.password}
              icon={Lock}
              trailing={
                <PasswordToggle
                  shown={showPassword}
                  onToggle={() => setShowPassword((v) => !v)}
                  controls={ids.password}
                  disabled={busy}
                />
              }
            >
              <Input
                ref={passwordRef}
                id={ids.password}
                name="password"
                type={showPassword ? 'text' : 'password'}
                autoComplete="new-password"
                placeholder="Create a password"
                maxLength={LIMITS.passwordMax}
                required
                disabled={busy}
                value={values.password}
                onChange={update('password')}
                onBlur={blur('password')}
                aria-invalid={!!errors.password}
                aria-describedby={describedBy('password', ids.strength)}
                className={cn(inputClass, 'pr-12')}
              />
            </Field>
            <PasswordStrength password={values.password} id={ids.strength} />
          </motion.div>

          <motion.div variants={item}>
            <Field
              id={ids.confirm}
              label="Confirm password"
              error={errors.confirm}
              icon={ShieldCheck}
              trailing={
                <PasswordToggle
                  shown={showConfirm}
                  onToggle={() => setShowConfirm((v) => !v)}
                  controls={ids.confirm}
                  disabled={busy}
                />
              }
            >
              <Input
                ref={confirmRef}
                id={ids.confirm}
                name="confirmPassword"
                type={showConfirm ? 'text' : 'password'}
                autoComplete="new-password"
                placeholder="Re-enter your password"
                maxLength={LIMITS.passwordMax}
                required
                disabled={busy}
                value={values.confirm}
                onChange={update('confirm')}
                onBlur={blur('confirm')}
                aria-invalid={!!errors.confirm}
                aria-describedby={describedBy('confirm')}
                className={cn(inputClass, 'pr-12')}
              />
            </Field>
            <AnimatePresence initial={false}>
              {!errors.confirm && values.confirm && values.confirm === values.password && (
                <motion.p
                  initial={{ opacity: 0, height: 0 }}
                  animate={{ opacity: 1, height: 'auto' }}
                  exit={{ opacity: 0, height: 0 }}
                  className="overflow-hidden"
                >
                  <span className="mt-2 flex items-center gap-1.5 text-[13px] text-[var(--navy)]/80">
                    <Check className="size-3.5 text-[var(--priority-low)]" strokeWidth={3} />
                    Passwords match
                  </span>
                </motion.p>
              )}
            </AnimatePresence>
          </motion.div>

          {SHOW_CONSENT && (
            <motion.div variants={item}>
              <label
                htmlFor={ids.consent}
                className="flex cursor-pointer items-start gap-2.5 text-sm text-[var(--navy)]/80"
              >
                <Checkbox
                  id={ids.consent}
                  checked={consent}
                  onCheckedChange={(v) => {
                    setConsent(!!v);
                    if (v) setErrors((p) => ({ ...p, consent: undefined }));
                  }}
                  disabled={busy}
                  aria-invalid={!!errors.consent}
                  className="mt-0.5 size-[18px] rounded-[5px] border-[var(--navy)]/25 data-checked:border-[var(--brand-orange)] data-checked:bg-[var(--brand-orange)]"
                />
                <span>
                  I agree to the{' '}
                  <Link
                    href={LEGAL_ROUTES.terms!}
                    className="font-medium text-[var(--navy)] underline underline-offset-4"
                  >
                    Terms &amp; Conditions
                  </Link>{' '}
                  and{' '}
                  <Link
                    href={LEGAL_ROUTES.privacy!}
                    className="font-medium text-[var(--navy)] underline underline-offset-4"
                  >
                    Privacy Policy
                  </Link>
                  .
                </span>
              </label>
              {errors.consent && (
                <p role="alert" className="mt-2 text-[13px] text-destructive">
                  {errors.consent}
                </p>
              )}
            </motion.div>
          )}

          <motion.div variants={item} className="pt-1">
            <SubmitButton
              status={status}
              labels={{ idle: 'Create account', submitting: 'Creating account…', success: 'Account created' }}
            />
          </motion.div>
        </form>
      </motion.div>

      <motion.div
        variants={item}
        className="mt-6 flex items-start gap-3 rounded-xl border border-[var(--border-brand)] bg-[var(--surface)] px-4 py-3.5 text-[13px] leading-relaxed text-[var(--muted-text)]"
      >
        <Info className="mt-0.5 size-4 shrink-0 text-[var(--brand-orange)]" />
        <p>
          Signing up creates a community member account for requesting and tracking assistance. Responder and partner
          workspaces are set up by a ReliefHub administrator.
        </p>
      </motion.div>

      <motion.p variants={item} className="mt-7 text-center text-sm text-[var(--muted-text)]">
        Already have an account?{' '}
        <Link
          href="/login"
          className="font-semibold text-[var(--navy)] underline decoration-[var(--brand-orange)]/40 decoration-2 underline-offset-4 transition-colors hover:text-[var(--brand-orange)] hover:decoration-[var(--brand-orange)]"
        >
          Sign in
        </Link>
      </motion.p>
    </motion.div>
  );
}
