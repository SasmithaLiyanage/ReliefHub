'use client';

import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { AnimatePresence, motion, useAnimationControls, useReducedMotion, type Variants } from 'motion/react';
import { useEffect, useId, useRef, useState } from 'react';
import { toast } from 'sonner';
import {
  ChevronDown,
  ClipboardCheck,
  HeartHandshake,
  Lock,
  Mail,
  Package,
  Satellite,
  ShieldCheck,
  User as UserIcon,
  type LucideIcon,
} from 'lucide-react';
import { Checkbox } from '@/components/ui/checkbox';
import { Input } from '@/components/ui/input';
import { AuthError, useAuth } from '@/lib/auth';
import { cn } from '@/lib/utils';
import type { UserRole } from '@/types';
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

/* ─── Helpers ───────────────────────────────────────────────────────────── */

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

/* ─── Demo workspaces ────────────────────────────────────────────────────── */

/** Maps each demo role to its seeded backend email (see DbSeeder.cs). Password is always Demo@12345. */
const DEMO_CREDENTIALS: Partial<Record<UserRole, string>> = {
  emergency_coordinator: 'emergency_coordinator@reliefhub.org',
  citizen: 'citizen@reliefhub.org',
  case_manager: 'case_manager@reliefhub.org',
  resource_manager: 'resource_manager@reliefhub.org',
  volunteer_coordinator: 'volunteer_coordinator@reliefhub.org',
  system_admin: 'system_admin@reliefhub.org',
  shelter_admin: 'shelter_admin@reliefhub.org',
  donor_officer: 'donor_officer@reliefhub.org',
  partner_officer: 'partner_officer@reliefhub.org',
};
const DEMO_PASSWORD = 'Demo@12345';

const DEMO_ROLES: { role: UserRole; title: string; icon: LucideIcon }[] = [
  { role: 'emergency_coordinator', title: 'Emergency Coordinator', icon: Satellite },
  { role: 'citizen', title: 'Citizen', icon: UserIcon },
  { role: 'case_manager', title: 'Case Manager', icon: ClipboardCheck },
  { role: 'resource_manager', title: 'Logistics Manager', icon: Package },
  { role: 'volunteer_coordinator', title: 'Volunteer Coordinator', icon: HeartHandshake },
  { role: 'system_admin', title: 'System Admin', icon: ShieldCheck },
];

/* ─── Form ──────────────────────────────────────────────────────────────── */

const container: Variants = {
  hidden: {},
  show: { transition: { staggerChildren: 0.07, delayChildren: 0.35 } },
};

export function LoginForm() {
  const router = useRouter();
  const { signIn, login } = useAuth();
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
  const [status, setStatus] = useState<SubmitStatus>('idle');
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
    hidden: { opacity: 0, y: 16 },
    show: { opacity: 1, y: 0, transition: { duration: 0.6, ease: EASE_OUT } },
  };

  const update = (key: keyof Fields) => (e: React.ChangeEvent<HTMLInputElement>) => {
    const next = { ...values, [key]: e.target.value };
    setValues(next);
    if (formError) setFormError(null);
    // Re-validate live only after the field has been visited.
    if (touched[key]) setErrors((prev) => ({ ...prev, [key]: validate(next)[key] }));
  };

  const blur = (key: keyof Fields) => () => {
    setTouched((t) => ({ ...t, [key]: true }));
    if (values[key]) setErrors((prev) => ({ ...prev, [key]: validate(values)[key] }));
  };

  const fail = () => {
    if (!reduce) shake.start({ x: [0, -8, 8, -5, 5, 0], transition: { duration: 0.45 } });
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

    setFormError(null);
    setStatus('submitting');
    try {
      const user = await signIn(values.email, values.password, { remember });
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
        setFormError('Something went wrong. Please try again.');
      }
      fail();
    }
  };

  const openDemo = async (role: UserRole) => {
    const email = DEMO_CREDENTIALS[role];
    if (!email) {
      // Fallback to mock session if no backend cred mapped
      login(role);
      router.push(homeFor(role));
      return;
    }
    setStatus('submitting');
    try {
      await signIn(email, DEMO_PASSWORD, { remember: true });
      setStatus('success');
      router.push(homeFor(role));
    } catch {
      // If backend unavailable, fall back to mock demo session
      login(role);
      setStatus('idle');
      router.push(homeFor(role));
    }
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
          <FormAlert message={formError} />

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
            <SubmitButton status={status} labels={{ idle: 'Login', submitting: 'Signing in…', success: 'Signed in' }} />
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
            Explore a demo workspace
            <span className="mt-0.5 block text-xs font-normal text-[var(--muted-text)] sm:ml-2 sm:mt-0 sm:inline">
              sample data, no account needed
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
              <ul className="grid grid-cols-2 gap-2 pt-4">
                {DEMO_ROLES.map((r, i) => (
                  <motion.li
                    key={r.role}
                    initial={{ opacity: 0, y: 8 }}
                    animate={{ opacity: 1, y: 0 }}
                    transition={{ duration: 0.3, delay: i * 0.04 }}
                  >
                    <button
                      type="button"
                      onClick={() => openDemo(r.role)}
                      className="group/demo flex w-full items-center gap-2.5 rounded-xl border border-[var(--border-brand)] px-3 py-2.5 text-left text-[13px] font-medium text-[var(--navy)] transition-all duration-300 hover:-translate-y-0.5 hover:border-[var(--brand-orange)]/40 hover:bg-[var(--brand-orange)]/[0.04] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/40"
                    >
                      <r.icon className="size-4 shrink-0 text-[var(--brand-orange)] transition-transform duration-300 group-hover/demo:scale-110" />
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
