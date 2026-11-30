'use client';

import Link from 'next/link';
import { AnimatePresence, motion } from 'motion/react';
import { useMemo, useRef, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertCircle,
  ArrowLeft,
  ArrowRight,
  Check,
  CheckCircle2,
  Crosshair,
  Loader2,
  MapPin,
  Minus,
  Plus,
  Send,
  ShieldAlert,
  Sparkles,
} from 'lucide-react';
import { cn } from '@/lib/utils';
import { DISASTER_HOTLINE, EASE_OUT } from '@/components/landing/config';
import {
  ApiError,
  createRequest,
  getActiveCrises,
  REQUEST_CATEGORIES,
  type ActiveCrisisSummary,
  type AssistanceRequest,
  type RequestCategory,
  type RequestPriority,
} from '@/lib/api/user-portal';
import {
  calculateDistanceKm,
  findClosestDistrict,
  findDistrict,
  SRI_LANKA_DISTRICTS,
} from '@/lib/geo/sri-lanka';
import { qk } from '@/components/user-portal/queries';
import { CATEGORY, PRIORITY } from '@/components/user-portal/status';
import { btn, ButtonLink, fadeUp, Page, PageHeader } from '@/components/user-portal/ui';

/* Backend limits – CreateAssistanceRequestDto */
const LIMITS = { title: 200, description: 2000, householdMin: 1, householdMax: 100 } as const;
const SPECIAL_NEEDS = [
  'Elderly person',
  'Child under 5',
  'Pregnant',
  'Person with disability',
  'Chronic illness',
  'Infant formula needed',
];
const STEPS = ['What you need', 'Details', 'Location'] as const;

type Form = {
  category: RequestCategory | null;
  priority: RequestPriority;
  title: string;
  description: string;
  householdSize: number;
  specialNeeds: string[];
  district: string;
  address: string;
  coords: { lat: number; lng: number } | null;
  crisisEventId: string;
};

type Errors = Partial<Record<'category' | 'description' | 'title' | 'district' | 'form', string>>;

function validateStep(step: number, f: Form): Errors {
  const e: Errors = {};
  if (step === 0 && !f.category) e.category = 'Choose the type of help you need.';
  if (step === 1) {
    const d = f.description.trim();
    if (!d) e.description = 'Describe what you need so responders can help.';
    else if (d.length < 10) e.description = 'Add a little more detail (at least 10 characters).';
    if (f.title.length > LIMITS.title) e.title = `Use ${LIMITS.title} characters or fewer.`;
  }
  if (step === 2 && !f.district) e.district = 'Choose your district.';
  return e;
}

function newKey() {
  return typeof crypto !== 'undefined' && 'randomUUID' in crypto
    ? crypto.randomUUID()
    : `${Date.now()}-${Math.random().toString(36).slice(2)}`;
}

/* ─── Step indicator ────────────────────────────────────────────────────── */

function Steps({ step }: { step: number }) {
  return (
    <ol className="mb-6 flex items-center gap-2 sm:gap-3" aria-label="Progress">
      {STEPS.map((label, i) => {
        const done = i < step;
        const now = i === step;
        return (
          <li
            key={label}
            className="flex min-w-0 flex-1 items-center gap-2 sm:gap-3"
            aria-current={now ? 'step' : undefined}
          >
            <span
              className={cn(
                'grid size-8 shrink-0 place-items-center rounded-full text-xs font-semibold transition-all duration-500',
                done && 'brand-gradient text-white',
                now && 'bg-[var(--navy)] text-white ring-4 ring-[var(--navy)]/10',
                !done && !now && 'bg-white text-[var(--muted-text)] ring-1 ring-inset ring-[var(--border-brand)]',
              )}
            >
              {done ? <Check className="size-4" strokeWidth={3} /> : i + 1}
            </span>
            <span
              className={cn(
                'hidden truncate text-sm font-medium sm:block',
                now || done ? 'text-[var(--navy)]' : 'text-[var(--muted-text)]',
              )}
            >
              {label}
            </span>
            {i < STEPS.length - 1 && (
              <span className="relative h-0.5 min-w-4 flex-1 overflow-hidden rounded-full bg-[var(--navy)]/[0.08]">
                <motion.span
                  className="absolute inset-y-0 left-0 brand-gradient"
                  initial={false}
                  animate={{ width: done ? '100%' : '0%' }}
                  transition={{ duration: 0.5, ease: EASE_OUT }}
                />
              </span>
            )}
          </li>
        );
      })}
    </ol>
  );
}

function FieldError({ id, message }: { id: string; message?: string }) {
  return (
    <AnimatePresence initial={false}>
      {message && (
        <motion.p
          id={id}
          role="alert"
          initial={{ opacity: 0, height: 0 }}
          animate={{ opacity: 1, height: 'auto' }}
          exit={{ opacity: 0, height: 0 }}
          className="overflow-hidden"
        >
          <span className="mt-2 flex items-center gap-1.5 text-[13px] text-destructive">
            <AlertCircle className="size-3.5" />
            {message}
          </span>
        </motion.p>
      )}
    </AnimatePresence>
  );
}

const fieldCls =
  'w-full rounded-xl border border-[var(--border-brand)] bg-[var(--surface)] px-3.5 text-[15px] text-[var(--navy)] outline-none transition-[background-color,border-color,box-shadow] placeholder:text-[var(--muted-text)]/70 hover:border-[var(--navy)]/25 focus:border-[var(--brand-orange)] focus:bg-white focus:ring-4 focus:ring-[var(--brand-orange)]/12 aria-[invalid=true]:border-destructive';

/* ─── Success ───────────────────────────────────────────────────────────── */

function Submitted({ request }: { request: AssistanceRequest }) {
  return (
    <motion.div
      initial={{ opacity: 0, y: 16 }}
      animate={{ opacity: 1, y: 0 }}
      transition={{ duration: 0.6, ease: EASE_OUT }}
      className="mx-auto max-w-lg rounded-3xl border border-[var(--border-brand)] bg-white p-8 text-center shadow-[0_30px_60px_-30px_rgba(34,35,74,0.35)] sm:p-10"
      role="status"
    >
      <motion.span
        initial={{ scale: 0.4, rotate: -20 }}
        animate={{ scale: 1, rotate: 0 }}
        transition={{ type: 'spring', stiffness: 260, damping: 16, delay: 0.1 }}
        className="mx-auto grid size-16 place-items-center rounded-2xl brand-gradient text-white shadow-[0_16px_32px_-12px_rgba(229,32,32,0.8)]"
      >
        <CheckCircle2 className="size-8" />
      </motion.span>
      <h2 className="mt-6 font-heading text-2xl font-semibold tracking-tight text-[var(--navy)]">Request submitted</h2>
      <p className="mt-2 text-sm text-[var(--muted-text)]">
        Relief teams have received your request. Keep this reference number to track it.
      </p>
      <p className="mx-auto mt-5 w-fit rounded-xl bg-[var(--surface)] px-5 py-3 font-mono text-lg font-semibold tracking-wide text-[var(--navy)]">
        {request.referenceNumber}
      </p>
      <div className="mt-7 flex flex-col gap-2.5 sm:flex-row sm:justify-center">
        <ButtonLink href={`/citizen/requests/${request.id}`} icon={ArrowRight}>
          Track this request
        </ButtonLink>
        <ButtonLink href="/citizen" variant="secondary">
          Back to overview
        </ButtonLink>
      </div>
    </motion.div>
  );
}

/* ─── Page ──────────────────────────────────────────────────────────────── */

export default function NewRequestView() {
  const qc = useQueryClient();
  const [step, setStep] = useState(0);
  const [dir, setDir] = useState(1);
  const [errors, setErrors] = useState<Errors>({});
  const [locating, setLocating] = useState(false);
  const idemKey = useRef<string | null>(null);
  const [f, setF] = useState<Form>({
    category: null,
    priority: 'medium',
    title: '',
    description: '',
    householdSize: 1,
    specialNeeds: [],
    district: '',
    address: '',
    coords: null,
    crisisEventId: 'auto',
  });
  const set = <K extends keyof Form>(k: K, v: Form[K]) => {
    setF((p) => ({ ...p, [k]: v }));
    setErrors((e) => ({ ...e, [k]: undefined, form: undefined }));
  };

  const crisesQ = useQuery({
    queryKey: ['active-crises'],
    queryFn: getActiveCrises,
    staleTime: 60_000,
  });
  const activeCrises = crisesQ.data ?? [];

  // Determine effective coordinates for proximity calculation
  const effectiveCoords = useMemo(() => {
    if (f.coords) return f.coords;
    if (f.district) {
      const d = findDistrict(f.district);
      if (d) return { lat: d.lat, lng: d.lng };
    }
    return null;
  }, [f.coords, f.district]);

  // Find matching crisis based on operational area radius and/or district
  const detectedCrisis = useMemo(() => {
    if (!activeCrises.length) return null;

    if (effectiveCoords) {
      for (const c of activeCrises) {
        const cLat = c.operationalArea?.center?.lat ?? c.location?.lat;
        const cLng = c.operationalArea?.center?.lng ?? c.location?.lng;
        const radius = c.operationalArea?.radiusKm ?? 35;
        if (cLat != null && cLng != null) {
          const dist = calculateDistanceKm(effectiveCoords.lat, effectiveCoords.lng, cLat, cLng);
          if (dist <= radius) {
            return { crisis: c, distanceKm: dist, matchType: 'radius' as const };
          }
        }
      }
    }

    if (f.district) {
      const distMatch = activeCrises.find(
        (c) => c.location?.district?.trim().toLowerCase() === f.district.trim().toLowerCase(),
      );
      if (distMatch) {
        return { crisis: distMatch, distanceKm: null, matchType: 'district' as const };
      }
    }

    if (activeCrises.length === 1) {
      return { crisis: activeCrises[0], distanceKm: null, matchType: 'national' as const };
    }

    return null;
  }, [activeCrises, effectiveCoords, f.district]);

  const mutation = useMutation({
    mutationFn: () => {
      // Same key for retries of this submission → backend returns the original instead of a duplicate.
      idemKey.current ??= newKey();
      const d = findDistrict(f.district)!;
      const targetCrisisId =
        f.crisisEventId === 'auto'
          ? detectedCrisis?.crisis.id
          : f.crisisEventId === 'none'
            ? undefined
            : f.crisisEventId;

      return createRequest(
        {
          category: f.category!,
          priority: f.priority,
          title: f.title.trim() || undefined,
          description: f.description.trim(),
          householdSize: f.householdSize,
          specialNeeds: f.specialNeeds.length ? f.specialNeeds : undefined,
          crisisEventId: targetCrisisId,
          location: {
            lat: f.coords?.lat ?? d.lat,
            lng: f.coords?.lng ?? d.lng,
            address: f.address.trim() || undefined,
            district: d.name,
            province: d.province,
          },
        },
        idemKey.current,
      );
    },
    onSuccess: () => qc.invalidateQueries({ queryKey: qk.requests }),
    onError: (e) => {
      const fe = e instanceof ApiError ? e.fieldErrors : {};
      setErrors({
        description: fe.description,
        title: fe.title,
        form: e instanceof Error ? e.message : 'Something went wrong. Please try again.',
      });
    },
  });

  const go = (next: number) => {
    if (next > step) {
      const found = validateStep(step, f);
      setErrors(found);
      if (Object.keys(found).length) return;
    }
    setDir(next > step ? 1 : -1);
    setStep(next);
  };

  const submit = () => {
    const found = validateStep(2, f);
    setErrors(found);
    if (!Object.keys(found).length) mutation.mutate();
  };

  const locate = () => {
    if (!('geolocation' in navigator)) {
      setErrors((e) => ({ ...e, district: 'Location sharing is not available on this device.' }));
      return;
    }
    setLocating(true);
    navigator.geolocation.getCurrentPosition(
      (pos) => {
        const lat = +pos.coords.latitude.toFixed(6);
        const lng = +pos.coords.longitude.toFixed(6);
        set('coords', { lat, lng });

        // Auto-detect closest district if district is empty
        const closest = findClosestDistrict(lat, lng);
        if (closest && (!f.district || f.district === '')) {
          set('district', closest.name);
        }

        setLocating(false);
      },
      () => {
        setLocating(false);
        setErrors((e) => ({ ...e, district: "We couldn't get your location. Choose your district instead." }));
      },
      { enableHighAccuracy: true, timeout: 10000 },
    );
  };

  if (mutation.isSuccess) {
    return (
      <Page>
        <Submitted request={mutation.data} />
      </Page>
    );
  }

  const busy = mutation.isPending;

  return (
    <Page className="max-w-[880px]">
      <PageHeader
        eyebrow="Get help"
        title="Request Assistance"
        description="Tell us what you need. Your request goes straight to relief coordinators for review."
      />

      <motion.div variants={fadeUp}>
        <Steps step={step} />
      </motion.div>

      <motion.div
        variants={fadeUp}
        className="overflow-hidden rounded-3xl border border-[var(--border-brand)] bg-white shadow-[0_1px_2px_rgba(34,35,74,0.04),0_20px_44px_-24px_rgba(34,35,74,0.3)]"
      >
        <div className="relative p-5 sm:p-8">
          <AnimatePresence mode="wait" custom={dir} initial={false}>
            <motion.div
              key={step}
              custom={dir}
              initial={{ opacity: 0, x: dir * 28 }}
              animate={{ opacity: 1, x: 0 }}
              exit={{ opacity: 0, x: dir * -28 }}
              transition={{ duration: 0.35, ease: EASE_OUT }}
            >
              {step === 0 && (
                <div className="space-y-8">
                  <fieldset aria-describedby={errors.category ? 'cat-error' : undefined}>
                    <legend className="font-heading text-lg font-semibold text-[var(--navy)]">
                      What kind of help do you need?
                    </legend>
                    <div className="mt-4 grid grid-cols-2 gap-2.5 sm:grid-cols-3 lg:grid-cols-5">
                      {REQUEST_CATEGORIES.map((c) => {
                        const meta = CATEGORY[c];
                        const on = f.category === c;
                        return (
                          <label
                            key={c}
                            className={cn(
                              'group relative flex cursor-pointer flex-col items-start gap-3 rounded-2xl border p-3.5 transition-all duration-300 has-[:focus-visible]:ring-4 has-[:focus-visible]:ring-[var(--brand-orange)]/25',
                              on
                                ? 'border-[var(--brand-orange)] bg-[var(--brand-orange)]/[0.05] shadow-[0_10px_24px_-16px_rgba(226,98,14,0.8)]'
                                : 'border-[var(--border-brand)] hover:-translate-y-0.5 hover:border-[var(--navy)]/20 hover:shadow-[0_10px_24px_-18px_rgba(34,35,74,0.5)]',
                            )}
                          >
                            <input
                              type="radio"
                              name="category"
                              value={c}
                              checked={on}
                              onChange={() => set('category', c)}
                              className="sr-only"
                            />
                            <span
                              className={cn(
                                'grid size-10 place-items-center rounded-xl transition-all duration-300',
                                on
                                  ? 'brand-gradient text-white'
                                  : 'bg-[var(--surface)] text-[var(--navy)]/70 group-hover:text-[var(--brand-orange)]',
                              )}
                            >
                              <meta.icon className="size-5" />
                            </span>
                            <span>
                              <span className="block text-sm font-semibold text-[var(--navy)]">{meta.label}</span>
                              <span className="block text-xs text-[var(--muted-text)]">{meta.hint}</span>
                            </span>
                            {on && (
                              <motion.span
                                layoutId="cat-check"
                                className="absolute right-2.5 top-2.5 grid size-5 place-items-center rounded-full brand-gradient text-white"
                              >
                                <Check className="size-3" strokeWidth={3.5} />
                              </motion.span>
                            )}
                          </label>
                        );
                      })}
                    </div>
                    <FieldError id="cat-error" message={errors.category} />
                  </fieldset>

                  <fieldset>
                    <legend className="font-heading text-lg font-semibold text-[var(--navy)]">How urgent is it?</legend>
                    <div className="mt-4 grid grid-cols-2 gap-2.5 sm:grid-cols-4">
                      {(Object.keys(PRIORITY) as RequestPriority[]).map((p) => {
                        const on = f.priority === p;
                        return (
                          <label
                            key={p}
                            className={cn(
                              'cursor-pointer rounded-2xl border p-3.5 transition-all duration-300 has-[:focus-visible]:ring-4 has-[:focus-visible]:ring-[var(--brand-orange)]/25',
                              on
                                ? 'border-[var(--navy)] bg-[var(--navy)] text-white'
                                : 'border-[var(--border-brand)] hover:border-[var(--navy)]/25',
                            )}
                          >
                            <input
                              type="radio"
                              name="priority"
                              value={p}
                              checked={on}
                              onChange={() => set('priority', p)}
                              className="sr-only"
                            />
                            <span className="block text-sm font-semibold">{PRIORITY[p].label}</span>
                            <span className={cn('block text-xs', on ? 'text-white/70' : 'text-[var(--muted-text)]')}>
                              {PRIORITY[p].hint}
                            </span>
                          </label>
                        );
                      })}
                    </div>
                    <p className="mt-3 text-xs text-[var(--muted-text)]">
                      If anyone&apos;s life is in danger right now, call{' '}
                      <strong className="text-[var(--navy)]">{DISASTER_HOTLINE}</strong> first.
                    </p>
                  </fieldset>
                </div>
              )}

              {step === 1 && (
                <div className="space-y-6">
                  <div>
                    <label htmlFor="req-title" className="text-sm font-medium text-[var(--navy)]">
                      Short title <span className="font-normal text-[var(--muted-text)]">(optional)</span>
                    </label>
                    <input
                      id="req-title"
                      value={f.title}
                      onChange={(e) => set('title', e.target.value)}
                      maxLength={LIMITS.title}
                      placeholder={
                        f.category ? `e.g. ${CATEGORY[f.category].label} for family of ${f.householdSize}` : ''
                      }
                      aria-invalid={!!errors.title}
                      aria-describedby={errors.title ? 'title-error' : undefined}
                      className={cn(fieldCls, 'mt-2 h-12')}
                    />
                    <FieldError id="title-error" message={errors.title} />
                  </div>

                  <div>
                    <div className="flex items-baseline justify-between">
                      <label htmlFor="req-desc" className="text-sm font-medium text-[var(--navy)]">
                        What do you need?
                      </label>
                      <span className="text-xs tabular-nums text-[var(--muted-text)]">
                        {f.description.length}/{LIMITS.description}
                      </span>
                    </div>
                    <textarea
                      id="req-desc"
                      value={f.description}
                      onChange={(e) => set('description', e.target.value)}
                      maxLength={LIMITS.description}
                      rows={5}
                      placeholder="Describe your situation: what happened, what you need, and anything responders should know."
                      aria-invalid={!!errors.description}
                      aria-describedby={errors.description ? 'desc-error' : undefined}
                      className={cn(fieldCls, 'mt-2 resize-y py-3 leading-relaxed')}
                    />
                    <FieldError id="desc-error" message={errors.description} />
                  </div>

                  <div className="grid gap-6 sm:grid-cols-[200px_minmax(0,1fr)]">
                    <div>
                      <span id="hh-label" className="text-sm font-medium text-[var(--navy)]">
                        People in household
                      </span>
                      <div
                        className="mt-2 flex h-12 items-center rounded-xl border border-[var(--border-brand)] bg-[var(--surface)]"
                        role="group"
                        aria-labelledby="hh-label"
                      >
                        <button
                          type="button"
                          onClick={() => set('householdSize', Math.max(LIMITS.householdMin, f.householdSize - 1))}
                          aria-label="Fewer people"
                          className="grid h-full w-12 place-items-center rounded-l-xl text-[var(--navy)] hover:bg-[var(--navy)]/[0.05]"
                        >
                          <Minus className="size-4" />
                        </button>
                        <input
                          type="number"
                          inputMode="numeric"
                          min={LIMITS.householdMin}
                          max={LIMITS.householdMax}
                          value={f.householdSize}
                          onChange={(e) =>
                            set(
                              'householdSize',
                              Math.min(LIMITS.householdMax, Math.max(LIMITS.householdMin, +e.target.value || 1)),
                            )
                          }
                          aria-labelledby="hh-label"
                          className="h-full min-w-0 flex-1 bg-transparent text-center font-heading text-lg font-semibold text-[var(--navy)] outline-none [appearance:textfield] [&::-webkit-inner-spin-button]:appearance-none"
                        />
                        <button
                          type="button"
                          onClick={() => set('householdSize', Math.min(LIMITS.householdMax, f.householdSize + 1))}
                          aria-label="More people"
                          className="grid h-full w-12 place-items-center rounded-r-xl text-[var(--navy)] hover:bg-[var(--navy)]/[0.05]"
                        >
                          <Plus className="size-4" />
                        </button>
                      </div>
                    </div>
                    <fieldset>
                      <legend className="text-sm font-medium text-[var(--navy)]">
                        Special needs <span className="font-normal text-[var(--muted-text)]">(optional)</span>
                      </legend>
                      <div className="mt-2 flex flex-wrap gap-2">
                        {SPECIAL_NEEDS.map((n) => {
                          const on = f.specialNeeds.includes(n);
                          return (
                            <label
                              key={n}
                              className={cn(
                                'inline-flex cursor-pointer items-center gap-1.5 rounded-full border px-3 py-1.5 text-[13px] font-medium transition-all duration-200 has-[:focus-visible]:ring-4 has-[:focus-visible]:ring-[var(--brand-orange)]/25',
                                on
                                  ? 'border-[var(--brand-orange)] bg-[var(--brand-orange)]/10 text-[#B44C08]'
                                  : 'border-[var(--border-brand)] text-[var(--navy)]/70 hover:border-[var(--navy)]/25',
                              )}
                            >
                              <input
                                type="checkbox"
                                checked={on}
                                onChange={() =>
                                  set(
                                    'specialNeeds',
                                    on ? f.specialNeeds.filter((x) => x !== n) : [...f.specialNeeds, n],
                                  )
                                }
                                className="sr-only"
                              />
                              {on && <Check className="size-3.5" strokeWidth={3} />}
                              {n}
                            </label>
                          );
                        })}
                      </div>
                    </fieldset>
                  </div>
                </div>
              )}

              {step === 2 && (
                <div className="space-y-6">
                  <div>
                    <label htmlFor="req-district" className="text-sm font-medium text-[var(--navy)]">
                      District
                    </label>
                    <div className="relative mt-2">
                      <MapPin className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-[var(--muted-text)]" />
                      <select
                        id="req-district"
                        value={f.district}
                        onChange={(e) => set('district', e.target.value)}
                        aria-invalid={!!errors.district}
                        aria-describedby={errors.district ? 'district-error' : undefined}
                        className={cn(fieldCls, 'h-12 appearance-none pl-10')}
                      >
                        <option value="">Select your district…</option>
                        {SRI_LANKA_DISTRICTS.map((d) => (
                          <option key={d.name} value={d.name}>
                            {d.name} ({d.province} Province)
                          </option>
                        ))}
                      </select>
                    </div>
                    <FieldError id="district-error" message={errors.district} />
                  </div>

                  <div>
                    <label htmlFor="req-address" className="text-sm font-medium text-[var(--navy)]">
                      Address or landmark <span className="font-normal text-[var(--muted-text)]">(optional)</span>
                    </label>
                    <input
                      id="req-address"
                      value={f.address}
                      onChange={(e) => set('address', e.target.value)}
                      maxLength={500}
                      placeholder="House number, street, village or nearby landmark"
                      className={cn(fieldCls, 'mt-2 h-12')}
                    />
                  </div>

                  <div className="flex flex-col gap-3 rounded-2xl border border-dashed border-[var(--border-brand)] bg-[var(--surface)] p-4 sm:flex-row sm:items-center sm:justify-between">
                    <div className="text-sm">
                      <p className="font-medium text-[var(--navy)]">
                        {f.coords ? 'Exact location shared' : 'Share your exact location'}
                      </p>
                      <p className="text-xs text-[var(--muted-text)]">
                        {f.coords
                          ? `${f.coords.lat}, ${f.coords.lng}`
                          : "Helps teams find you faster. Otherwise we'll use your district centre."}
                      </p>
                    </div>
                    <button type="button" onClick={locate} disabled={locating} className={btn.secondary}>
                      {locating ? (
                        <Loader2 className="size-4 animate-spin" />
                      ) : f.coords ? (
                        <Check className="size-4" />
                      ) : (
                        <Crosshair className="size-4" />
                      )}
                      {f.coords ? 'Update location' : 'Use my location'}
                    </button>
                  </div>

                  {/* Crisis Event / Disaster Auto-Assignment & Selector */}
                  <div className="rounded-2xl border border-[var(--border-brand)] bg-[var(--surface)] p-4 sm:p-5">
                    <div className="flex items-center gap-2.5">
                      <span className="grid size-9 place-items-center rounded-xl brand-gradient text-white shadow-sm">
                        <ShieldAlert className="size-4.5" />
                      </span>
                      <div>
                        <h3 className="font-heading text-sm font-semibold text-[var(--navy)]">Disaster / Crisis Event</h3>
                        <p className="text-xs text-[var(--muted-text)]">
                          Connects your request directly to registered relief operations in your area.
                        </p>
                      </div>
                    </div>

                    {/* Auto-detected badge */}
                    {detectedCrisis && f.crisisEventId === 'auto' && (
                      <div className="mt-3.5 flex items-start gap-2.5 rounded-xl border border-emerald-500/25 bg-emerald-500/[0.08] p-3 text-xs text-emerald-950 sm:items-center">
                        <Sparkles className="size-4 shrink-0 text-emerald-600" />
                        <div className="flex-1">
                          <span className="font-semibold text-emerald-900">
                            Auto-matched: {detectedCrisis.crisis.name}
                          </span>
                          <span className="ml-1 text-emerald-800/80">
                            {detectedCrisis.matchType === 'radius'
                              ? `(${detectedCrisis.distanceKm} km from epicenter • within active operational zone)`
                              : detectedCrisis.matchType === 'district'
                                ? `(${f.district} district disaster response)`
                                : '(National relief operation)'}
                          </span>
                        </div>
                      </div>
                    )}

                    <div className="mt-3.5">
                      <label htmlFor="req-crisis" className="block text-xs font-medium text-[var(--navy)]">
                        Select Disaster Event
                      </label>
                      <div className="relative mt-1.5">
                        <select
                          id="req-crisis"
                          value={f.crisisEventId}
                          onChange={(e) => set('crisisEventId', e.target.value)}
                          className={cn(fieldCls, 'h-11 appearance-none pr-8 text-sm')}
                        >
                          <option value="auto">
                            ✨ Auto-detect from my location {detectedCrisis ? `(Matched: ${detectedCrisis.crisis.name})` : '(Recommended)'}
                          </option>
                          {activeCrises.map((c) => (
                            <option key={c.id} value={c.id}>
                              {c.name} {c.location?.district ? `(${c.location.district})` : `(${c.type})`} — {c.severity.toUpperCase()}
                            </option>
                          ))}
                          <option value="none">Not related to a registered disaster (General Assistance)</option>
                        </select>
                      </div>
                      <p className="mt-2 text-[11px] text-[var(--muted-text)]">
                        Requesting help for family or neighbors in another location? Choose their disaster from the dropdown.
                      </p>
                    </div>
                  </div>

                  {/* Review */}
                  <div className="rounded-2xl bg-[var(--navy)] p-5 text-white">
                    <p className="text-xs font-semibold uppercase tracking-[0.18em] text-white/50">Review</p>
                    <dl className="mt-3 grid gap-x-6 gap-y-2 text-sm sm:grid-cols-2">
                      <div className="flex justify-between gap-3 sm:block">
                        <dt className="text-white/55">Help needed</dt>
                        <dd className="font-medium">{f.category ? CATEGORY[f.category].label : '—'}</dd>
                      </div>
                      <div className="flex justify-between gap-3 sm:block">
                        <dt className="text-white/55">Urgency</dt>
                        <dd className="font-medium">{PRIORITY[f.priority].label}</dd>
                      </div>
                      <div className="flex justify-between gap-3 sm:block">
                        <dt className="text-white/55">Household</dt>
                        <dd className="font-medium">
                          {f.householdSize} {f.householdSize === 1 ? 'person' : 'people'}
                        </dd>
                      </div>
                      <div className="flex justify-between gap-3 sm:block">
                        <dt className="text-white/55">District</dt>
                        <dd className="font-medium">{f.district || '—'}</dd>
                      </div>
                      <div className="flex justify-between gap-3 sm:block sm:col-span-2">
                        <dt className="text-white/55">Disaster / Crisis</dt>
                        <dd className="font-medium">
                          {f.crisisEventId === 'none'
                            ? 'General Assistance (No disaster link)'
                            : f.crisisEventId === 'auto'
                              ? detectedCrisis
                                ? `${detectedCrisis.crisis.name} (Auto-matched)`
                                : 'Auto-assigning…'
                              : activeCrises.find((c) => c.id === f.crisisEventId)?.name || 'Custom event'}
                        </dd>
                      </div>
                    </dl>
                  </div>
                </div>
              )}
            </motion.div>
          </AnimatePresence>

          <AnimatePresence>
            {errors.form && (
              <motion.div
                role="alert"
                initial={{ opacity: 0, height: 0 }}
                animate={{ opacity: 1, height: 'auto' }}
                exit={{ opacity: 0, height: 0 }}
                className="overflow-hidden"
              >
                <div className="mt-6 flex items-start gap-3 rounded-xl border border-destructive/25 bg-destructive/[0.06] px-4 py-3 text-sm text-destructive">
                  <AlertCircle className="mt-0.5 size-4 shrink-0" />
                  <span>
                    {errors.form} If you need urgent help, call <strong>{DISASTER_HOTLINE}</strong>.
                  </span>
                </div>
              </motion.div>
            )}
          </AnimatePresence>
        </div>

        <div className="flex items-center justify-between gap-3 border-t border-[var(--border-brand)] bg-[var(--surface)]/60 px-5 py-4 sm:px-8">
          {step > 0 ? (
            <button type="button" onClick={() => go(step - 1)} disabled={busy} className={btn.ghost}>
              <ArrowLeft className="size-4" /> Back
            </button>
          ) : (
            <Link href="/citizen" className={btn.ghost}>
              Cancel
            </Link>
          )}
          {step < STEPS.length - 1 ? (
            <button type="button" onClick={() => go(step + 1)} className={btn.primary}>
              Continue <ArrowRight className="size-4 transition-transform group-hover/btn:translate-x-0.5" />
            </button>
          ) : (
            <button
              type="button"
              onClick={submit}
              disabled={busy}
              aria-busy={busy}
              className={cn(btn.primary, 'min-w-[170px]')}
            >
              {busy ? <Loader2 className="size-4 animate-spin" /> : <Send className="size-4" />}
              {busy ? 'Submitting…' : 'Submit request'}
            </button>
          )}
        </div>
      </motion.div>
    </Page>
  );
}
