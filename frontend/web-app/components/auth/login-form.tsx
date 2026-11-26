'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { AnimatePresence, motion, useAnimationControls, useReducedMotion, type Variants } from 'motion/react';
import { useEffect, useId, useRef, useState, type ReactNode } from 'react';
import { toast } from 'sonner';
import {
  AlertCircle,
  ArrowRight,
  Check,
  ChevronDown,
  ClipboardCheck,
  Eye,
  EyeOff,
  HeartHandshake,
  Loader2,
  Lock,
  Mail,
  Package,
  Satellite,
  ShieldCheck,
  User as UserIcon,
  Home,
  Coins,
  Building2,
  type LucideIcon,
} from 'lucide-react';
import { Checkbox } from '@/components/ui/checkbox';
import { Input } from '@/components/ui/input';
import { AuthError, useAuth } from '@/lib/auth';
import { DEMO_CREDENTIALS, ROLE_HOME_ROUTE } from '@/lib/roles';
import { cn } from '@/lib/utils';
import type { UserRole } from '@/types';
import { EASE_OUT } from '@/components/landing/config';

/* ─── Helpers ───────────────────────────────────────────────────────────── */

const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/;

type Fields = { email: string; password: string };
type FieldErrors = Partial<Record<keyof Fields, string>>;

function validate(values: Fields): FieldErrors {
  const errors: FieldErrors = {};
  const email = values.email.trim();
  if (!email) errors.email = 'Enter your email address.';
  else if (!EMAIL_RE.test(email)) errors.email = 'Enter a valid email address, like name@example.com.';
  if (!values.password) errors.password = 'Enter your password.';
  return errors;
}

/** Home route for each role after login */
function homeFor(role: UserRole) {
  return ROLE_HOME_ROUTE[role] || '/dashboard';
}

/** Honour `?redirect=/path` from protected pages – same-origin paths only. */
function redirectTarget(): string | null {
  if (typeof window === 'undefined') return null;
  const r = new URLSearchParams(window.location.search).get('redirect');
  return r && r.startsWith('/') && !r.startsWith('//') ? r : null;
}

/* ─── Field ─────────────────────────────────────────────────────────────── */

function Field({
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

const inputClass =
  'h-12 rounded-xl border-[var(--border-brand)] bg-[var(--surface)] pl-11 text-[15px] text-[var(--navy)] shadow-none transition-[background-color,border-color,box-shadow] duration-300 placeholder:text-[var(--muted-text)]/70 hover:border-[var(--navy)]/25 focus-visible:border-[var(--brand-orange)] focus-visible:bg-white focus-visible:ring-4 focus-visible:ring-[var(--brand-orange)]/12 disabled:opacity-60 md:text-[15px]';

/* ─── Seeded Demo Roles ─────────────────────────────────────────────────── */

const DEMO_ROLES: { role: UserRole; title: string; icon: LucideIcon }[] = [
  { role: 'emergency_coordinator', title: 'Emergency Coordinator', icon: Satellite },
  { role: 'citizen', title: 'Citizen', icon: UserIcon },
  { role: 'case_manager', title: 'Case Manager', icon: ClipboardCheck },
  { role: 'resource_manager', title: 'Logistics Manager', icon: Package },
  { role: 'shelter_admin', title: 'Shelter Administrator', icon: Home },
  { role: 'volunteer_coordinator', title: 'Volunteer Coordinator', icon: HeartHandshake },
  { role: 'donor_officer', title: 'Donor Officer', icon: Coins },
  { role: 'partner_officer', title: 'Partner Officer', icon: Building2 },
  { role: 'system_admin', title: 'System Admin', icon: ShieldCheck },
];

/* ─── Form ──────────────────────────────────────────────────────────────── */

const container: Variants = {
  hidden: {},
  show: { transition: { staggerChildren: 0.07, delayChildren: 0.35 } },
};

export function LoginForm() {
  const router = useRouter();
  const { signIn } = useAuth();
  const reduce = useReducedMotion();
  const shake = useAnimationControls();
  const uid = useId();
  const ids = { email: `${uid}-email`, password: `${uid}-password`, remember: `${uid}-remember` };

  const emailRef = useRef<HTMLInputElement>(null);
  const passwordRef = useRef<HTMLInputElement>(null);

  const [values, setValues] = useState<Fields>({ email: '', password: '' });
  const [touched, setTouched] = useState<Partial<Record<keyof Fields, boolean>>>({});
  const [errors, setErrors] = useState<FieldErrors>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [showPassword, setShowPassword] = useState(false);
  const [capsLock, setCapsLock] = useState(false);
  const [remember, setRemember] = useState(true);
  const [status, setStatus] = useState<'idle' | 'submitting' | 'success'>('idle');
  const [demoOpen, setDemoOpen] = useState(false);

  const busy = status !== 'idle';

  // Inputs are disabled while submitting, so move focus only once they're enabled again.
  const pendingFocus = useRef<HTMLInputElement | null>(null);
  useEffect(() => {
    if (status === 'idle' && pendingFocus.current) {
      pendingFocus.current.focus();
      pendingFocus.current = null;
    }
  }, [status]);

  const item: Variants = {
    hidden: { opacity: 0, y: reduce ? 0 : 16 },
    show: { opacity: 1, y: 0, transition: { duration: 0.6, ease: EASE_OUT } },
  };

  const update = (key: keyof Fields) => (e: React.ChangeEvent<HTMLInputElement>) => {
    const next = { ...values, [key]: e.target.value };
    setValues(next);
    if (formError) setFormError(null);
    if (touched[key]) setErrors((prev) => ({ ...prev, [key]: validate(next)[key] }));
  };

  const blur = (key: keyof Fields) => () => {
    setTouched((t) => ({ ...t, [key]: true }));
    if (values[key]) setErrors((prev) => ({ ...prev, [key]: validate(values)[key] }));
  };

  const fail = () => {
    if (!reduce) shake.start({ x: [0, -8, 8, -5, 5, 0], transition: { duration: 0.45 } });
  };

  const executeSignIn = async (email: string, pass: string) => {
    setFormError(null);
    setStatus('submitting');
    try {
      const user = await signIn(email, pass, { remember });
      setStatus('success');
      toast.success(`Welcome back, ${user.name.split(' ')[0]}!`);
      const dest = redirectTarget() ?? homeFor(user.role);
      window.setTimeout(() => router.replace(dest), reduce ? 0 : 650);
    } catch (err) {
      setStatus('idle');
      if (err instanceof AuthError) {
        setErrors((prev) => ({ ...prev, ...err.fieldErrors }));
        setFormError(err.message);
        if (err.status === 401) {
          setValues((v) => ({ ...v, password: '' }));
          pendingFocus.current = passwordRef.current;
        } else if (err.fieldErrors.email) {
          pendingFocus.current = emailRef.current;
        }
      } else {
        setFormError('Something went wrong. Please check your credentials and try again.');
      }
      fail();
    }
  };

  const onSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (busy) return;

    const found = validate(values);
    setErrors(found);
    setTouched({ email: true, password: true });
    if (found.email || found.password) {
      (found.email ? emailRef : passwordRef).current?.focus();
      fail();
      return;
    }

    await executeSignIn(values.email, values.password);
  };

  /** Fill demo credentials and submit normally */
  const selectDemoRole = async (role: UserRole) => {
    if (busy) return;
    const creds = DEMO_CREDENTIALS[role];
    if (!creds) return;
    setValues({ email: creds.email, password: creds.password });
    setErrors({});
    setTouched({ email: true, password: true });
    await executeSignIn(creds.email, creds.password);
  };

  return (
    <motion.div variants={container} initial="hidden" animate="show" className="w-full max-w-[420px]">
      <motion.div variants={item}>
        <h2 className="font-heading text-[2rem] font-semibold leading-tight tracking-[-0.03em] text-[var(--navy)] sm:text-[2.4rem]">
          Welcome Back
        </h2>
        <p className="mt-2 text-[15px] text-[var(--muted-text)]">Sign in to continue to your ReliefHub account.</p>
      </motion.div>

      <motion.div animate={shake}>
        <form onSubmit={onSubmit} noValidate aria-busy={busy} className="mt-8 space-y-5">
          <AnimatePresence initial={false}>
            {formError && (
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
                  <span>{formError}</span>
                </div>
              </motion.div>
            )}
          </AnimatePresence>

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
                required
                disabled={busy}
                value={values.email}
                onChange={update('email')}
                onBlur={blur('email')}
                aria-invalid={!!errors.email}
                aria-describedby={errors.email ? `${ids.email}-error` : undefined}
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
                <button
                  type="button"
                  onClick={() => setShowPassword((s) => !s)}
                  aria-label={showPassword ? 'Hide password' : 'Show password'}
                  aria-pressed={showPassword}
                  aria-controls={ids.password}
                  disabled={busy}
                  className="absolute right-1.5 top-1/2 grid size-9 -translate-y-1/2 place-items-center rounded-lg text-[var(--muted-text)] transition-colors hover:bg-[var(--navy)]/[0.05] hover:text-[var(--navy)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/40"
                >
                  <AnimatePresence initial={false} mode="wait">
                    <motion.span
                      key={showPassword ? 'hide' : 'show'}
                      initial={{ opacity: 0, scale: 0.7 }}
                      animate={{ opacity: 1, scale: 1 }}
                      exit={{ opacity: 0, scale: 0.7 }}
                      transition={{ duration: 0.15 }}
                    >
                      {showPassword ? <EyeOff className="size-[18px]" /> : <Eye className="size-[18px]" />}
                    </motion.span>
                  </AnimatePresence>
                </button>
              }
            >
              <Input
                ref={passwordRef}
                id={ids.password}
                name="password"
                type={showPassword ? 'text' : 'password'}
                autoComplete="current-password"
                placeholder="Enter your password"
                required
                disabled={busy}
                value={values.password}
                onChange={update('password')}
                onBlur={() => {
                  setCapsLock(false);
                  blur('password')();
                }}
                onKeyUp={(e) => setCapsLock(e.getModifierState('CapsLock'))}
                aria-invalid={!!errors.password}
                aria-describedby={
                  [errors.password && `${ids.password}-error`, capsLock && `${ids.password}-caps`]
                    .filter(Boolean)
                    .join(' ') || undefined
                }
                className={cn(inputClass, 'pr-12')}
              />
            </Field>
            <AnimatePresence>
              {capsLock && (
                <motion.p
                  id={`${ids.password}-caps`}
                  initial={{ opacity: 0, y: -4 }}
                  animate={{ opacity: 1, y: 0 }}
                  exit={{ opacity: 0 }}
                  className="mt-2 flex items-center gap-1.5 text-xs font-medium text-[var(--navy)]/75"
                >
                  <span aria-hidden className="size-1.5 rounded-full bg-[var(--priority-medium)]" />
                  Caps Lock is on
                </motion.p>
              )}
            </AnimatePresence>
          </motion.div>

          <motion.div variants={item} className="flex items-center justify-between">
            <label
              htmlFor={ids.remember}
              className="flex cursor-pointer select-none items-center gap-2.5 text-sm text-[var(--navy)]/80"
            >
              <Checkbox
                id={ids.remember}
                checked={remember}
                onCheckedChange={(v) => setRemember(!!v)}
                disabled={busy}
                className="size-[18px] rounded-[5px] border-[var(--navy)]/25 data-checked:border-[var(--brand-orange)] data-checked:bg-[var(--brand-orange)]"
              />
              Remember me
            </label>
            <Link
              href="/forgot-password"
              className="text-[13px] font-medium text-[var(--navy)] underline decoration-[var(--brand-orange)]/40 decoration-2 underline-offset-4 transition-colors hover:text-[var(--brand-orange)] hover:decoration-[var(--brand-orange)] focus-visible:rounded focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/40"
            >
              Forgot password?
            </Link>
          </motion.div>

          <motion.div variants={item} className="pt-1">
            <button
              type="submit"
              disabled={busy}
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
                      Signing in…
                    </>
                  )}
                  {status === 'success' && (
                    <>
                      <Check className="size-[18px]" aria-hidden />
                      Signed in
                    </>
                  )}
                  {status === 'idle' && (
                    <>
                      Login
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
              {status === 'submitting' ? 'Signing in' : status === 'success' ? 'Signed in, redirecting' : ''}
            </p>
          </motion.div>
        </form>
      </motion.div>

      <motion.p variants={item} className="mt-7 text-center text-sm text-[var(--muted-text)]">
        Don&apos;t have an account?{' '}
        <Link
          href="/register"
          className="font-semibold text-[var(--navy)] underline decoration-[var(--brand-orange)]/40 decoration-2 underline-offset-4 transition-colors hover:text-[var(--brand-orange)] hover:decoration-[var(--brand-orange)]"
        >
          Create account
        </Link>
      </motion.p>

      {/* Demo workspaces */}
      <motion.div variants={item} className="mt-8 border-t border-[var(--border-brand)] pt-6">
        <button
          type="button"
          onClick={() => setDemoOpen((o) => !o)}
          aria-expanded={demoOpen}
          aria-controls={`${uid}-demo`}
          className="group flex w-full items-center justify-between rounded-lg text-left text-sm font-medium text-[var(--navy)]/70 transition-colors hover:text-[var(--navy)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/40"
        >
          <span>
            Explore with demo accounts
            <span className="mt-0.5 block text-xs font-normal text-[var(--muted-text)] sm:ml-2 sm:mt-0 sm:inline">
              password: Demo@12345
            </span>
          </span>
          <ChevronDown className={cn('size-4 transition-transform duration-300', demoOpen && 'rotate-180')} />
        </button>
        <AnimatePresence initial={false}>
          {demoOpen && (
            <motion.div
              id={`${uid}-demo`}
              initial={{ height: 0, opacity: 0 }}
              animate={{ height: 'auto', opacity: 1 }}
              exit={{ height: 0, opacity: 0 }}
              transition={{ duration: 0.35, ease: EASE_OUT }}
              className="overflow-hidden"
            >
              <ul className="grid grid-cols-2 sm:grid-cols-3 gap-2 pt-4">
                {DEMO_ROLES.map((r, i) => (
                  <motion.li
                    key={r.role}
                    initial={{ opacity: 0, y: 8 }}
                    animate={{ opacity: 1, y: 0 }}
                    transition={{ duration: 0.3, delay: i * 0.03 }}
                  >
                    <button
                      type="button"
                      disabled={busy}
                      onClick={() => selectDemoRole(r.role)}
                      className="group/demo flex w-full items-center gap-2 rounded-xl border border-[var(--border-brand)] px-2.5 py-2 text-left text-[12px] font-medium text-[var(--navy)] transition-all duration-300 hover:-translate-y-0.5 hover:border-[var(--brand-orange)]/40 hover:bg-[var(--brand-orange)]/[0.04] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/40 disabled:opacity-60"
                    >
                      <r.icon className="size-3.5 shrink-0 text-[var(--brand-orange)] transition-transform duration-300 group-hover/demo:scale-110" />
                      <span className="truncate">{r.title}</span>
                    </button>
                  </motion.li>
                ))}
              </ul>
            </motion.div>
          )}
        </AnimatePresence>
      </motion.div>
    </motion.div>
  );
}
