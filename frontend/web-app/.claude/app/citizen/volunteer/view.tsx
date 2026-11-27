'use client';

import { AnimatePresence, motion } from 'motion/react';
import { useState, type KeyboardEvent } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import {
  AlertCircle,
  BadgeCheck,
  CalendarClock,
  Check,
  CheckCircle2,
  Clock,
  HandHeart,
  Languages,
  ListChecks,
  Loader2,
  MapPin,
  Phone,
  Play,
  Plus,
  Route,
  Star,
} from 'lucide-react';
import { cn } from '@/lib/utils';
import { EASE_OUT } from '@/components/landing/config';
import {
  Dialog,
  DialogClose,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import {
  ApiError,
  registerVolunteer,
  updateTaskStatus,
  type TaskStatus,
  type VolunteerProfile,
  type VolunteerTask,
} from '@/lib/api/user-portal';
import { findDistrict, SRI_LANKA_DISTRICTS } from '@/lib/geo/sri-lanka';
import { qk, useMyTasks, useVolunteerProfile } from '@/components/user-portal/queries';
import { DAYS, formatDateTime, TASK_STATUS, VERIFICATION, VOLUNTEER_STATUS } from '@/components/user-portal/status';
import {
  btn,
  EmptyState,
  ErrorState,
  fadeUp,
  Page,
  PageHeader,
  Panel,
  SkeletonRows,
  StatusBadge,
} from '@/components/user-portal/ui';

const SKILL_PRESETS = [
  'First aid',
  'Search & rescue',
  'Swimming / boat handling',
  'Cooking',
  'Driving',
  'Logistics',
  'Nursing',
  'Counselling',
  'Teaching',
  'Translation',
  'Construction',
  'IT support',
];
const LANGUAGES = ['Sinhala', 'Tamil', 'English'];

const fieldCls =
  'w-full rounded-xl border border-[var(--border-brand)] bg-[var(--surface)] px-3.5 text-[15px] text-[var(--navy)] outline-none transition-[background-color,border-color,box-shadow] placeholder:text-[var(--muted-text)]/70 hover:border-[var(--navy)]/25 focus:border-[var(--brand-orange)] focus:bg-white focus:ring-4 focus:ring-[var(--brand-orange)]/12 aria-[invalid=true]:border-destructive';

function Err({ id, msg }: { id: string; msg?: string }) {
  return msg ? (
    <p id={id} role="alert" className="mt-2 flex items-center gap-1.5 text-[13px] text-destructive">
      <AlertCircle className="size-3.5" />
      {msg}
    </p>
  ) : null;
}

function Chip({ on, onToggle, children }: { on: boolean; onToggle: () => void; children: React.ReactNode }) {
  return (
    <label
      className={cn(
        'inline-flex cursor-pointer select-none items-center gap-1.5 rounded-full border px-3 py-1.5 text-[13px] font-medium transition-all duration-200 has-[:focus-visible]:ring-4 has-[:focus-visible]:ring-[var(--brand-orange)]/25',
        on
          ? 'border-[var(--brand-orange)] bg-[var(--brand-orange)]/10 text-[#B44C08]'
          : 'border-[var(--border-brand)] text-[var(--navy)]/70 hover:border-[var(--navy)]/25',
      )}
    >
      <input type="checkbox" checked={on} onChange={onToggle} className="sr-only" />
      {on && <Check className="size-3.5" strokeWidth={3} />}
      {children}
    </label>
  );
}

/* ─── Registration (POST /volunteers/register) ──────────────────────────── */

type RegErrors = Partial<Record<'phone' | 'skills' | 'days' | 'time' | 'district' | 'form', string>>;

function RegisterForm() {
  const qc = useQueryClient();
  const [phone, setPhone] = useState('');
  const [skills, setSkills] = useState<string[]>([]);
  const [custom, setCustom] = useState('');
  const [days, setDays] = useState<number[]>([6, 0]);
  const [start, setStart] = useState('08:00');
  const [end, setEnd] = useState('17:00');
  const [district, setDistrict] = useState('');
  const [address, setAddress] = useState('');
  const [travel, setTravel] = useState(25);
  const [langs, setLangs] = useState<string[]>([]);
  const [errors, setErrors] = useState<RegErrors>({});

  const toggle = <T,>(list: T[], v: T) => (list.includes(v) ? list.filter((x) => x !== v) : [...list, v]);

  const addCustom = () => {
    const v = custom.trim();
    if (v && v.length <= 120 && !skills.includes(v)) setSkills([...skills, v]);
    setCustom('');
  };

  const validate = (): RegErrors => {
    const e: RegErrors = {};
    const digits = phone.replace(/[^\d]/g, '');
    if (!phone.trim()) e.phone = 'Enter a phone number coordinators can reach you on.';
    else if (digits.length < 9 || digits.length > 15 || phone.length > 40)
      e.phone = 'Enter a valid phone number, like 077 123 4567.';
    if (!skills.length) e.skills = 'Choose at least one skill.';
    if (!days.length) e.days = 'Choose at least one day you can help.';
    if (start >= end) e.time = 'The end time must be after the start time.';
    if (!district) e.district = 'Choose your district.';
    return e;
  };

  const mutation = useMutation({
    mutationFn: () => {
      const d = findDistrict(district)!;
      return registerVolunteer({
        phone: phone.trim(),
        skills: skills.map((name) => ({ name, level: 3 })),
        availability: [...days].sort().map((dayOfWeek) => ({ dayOfWeek, startTime: start, endTime: end })),
        location: {
          lat: d.lat,
          lng: d.lng,
          address: address.trim() || undefined,
          district: d.name,
          province: d.province,
        },
        languages: langs.length ? langs : undefined,
        maxTravelKm: travel,
      });
    },
    onSuccess: (profile) => {
      qc.setQueryData(qk.volunteer, profile);
      qc.invalidateQueries({ queryKey: qk.tasks });
      toast.success('Thank you for volunteering! A coordinator will review your registration.');
    },
    onError: (e) => {
      if (e instanceof ApiError && e.status === 409) {
        qc.invalidateQueries({ queryKey: qk.volunteer });
        return;
      }
      setErrors({ form: e instanceof Error ? e.message : 'Something went wrong. Please try again.' });
    },
  });

  return (
    <form
      noValidate
      onSubmit={(e) => {
        e.preventDefault();
        const found = validate();
        setErrors(found);
        if (!Object.keys(found).length) mutation.mutate();
      }}
      className="space-y-7"
    >
      <div className="grid gap-6 sm:grid-cols-2">
        <div>
          <label htmlFor="v-phone" className="text-sm font-medium text-[var(--navy)]">
            Phone number
          </label>
          <div className="relative mt-2">
            <Phone className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-[var(--muted-text)]" />
            <input
              id="v-phone"
              type="tel"
              inputMode="tel"
              autoComplete="tel"
              value={phone}
              onChange={(e) => setPhone(e.target.value)}
              maxLength={40}
              placeholder="077 123 4567"
              aria-invalid={!!errors.phone}
              aria-describedby={errors.phone ? 'v-phone-err' : undefined}
              className={cn(fieldCls, 'h-12 pl-10')}
            />
          </div>
          <Err id="v-phone-err" msg={errors.phone} />
        </div>
        <div>
          <label htmlFor="v-district" className="text-sm font-medium text-[var(--navy)]">
            Your district
          </label>
          <div className="relative mt-2">
            <MapPin className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-[var(--muted-text)]" />
            <select
              id="v-district"
              value={district}
              onChange={(e) => setDistrict(e.target.value)}
              aria-invalid={!!errors.district}
              aria-describedby={errors.district ? 'v-district-err' : undefined}
              className={cn(fieldCls, 'h-12 appearance-none pl-10')}
            >
              <option value="">Select district…</option>
              {SRI_LANKA_DISTRICTS.map((d) => (
                <option key={d.name} value={d.name}>
                  {d.name}
                </option>
              ))}
            </select>
          </div>
          <Err id="v-district-err" msg={errors.district} />
        </div>
      </div>

      <fieldset aria-describedby={errors.skills ? 'v-skills-err' : undefined}>
        <legend className="text-sm font-medium text-[var(--navy)]">Skills you can offer</legend>
        <div className="mt-3 flex flex-wrap gap-2">
          {[...SKILL_PRESETS, ...skills.filter((s) => !SKILL_PRESETS.includes(s))].map((s) => (
            <Chip key={s} on={skills.includes(s)} onToggle={() => setSkills(toggle(skills, s))}>
              {s}
            </Chip>
          ))}
        </div>
        <div className="mt-3 flex max-w-sm gap-2">
          <label htmlFor="v-custom" className="sr-only">
            Add another skill
          </label>
          <input
            id="v-custom"
            value={custom}
            onChange={(e) => setCustom(e.target.value)}
            onKeyDown={(e: KeyboardEvent) => {
              if (e.key === 'Enter') {
                e.preventDefault();
                addCustom();
              }
            }}
            maxLength={120}
            placeholder="Add another skill"
            className={cn(fieldCls, 'h-10 text-sm')}
          />
          <button type="button" onClick={addCustom} className={cn(btn.secondary, 'h-10 px-3')} aria-label="Add skill">
            <Plus className="size-4" />
          </button>
        </div>
        <Err id="v-skills-err" msg={errors.skills} />
      </fieldset>

      <fieldset
        aria-describedby={
          [errors.days && 'v-days-err', errors.time && 'v-time-err'].filter(Boolean).join(' ') || undefined
        }
      >
        <legend className="text-sm font-medium text-[var(--navy)]">When are you available?</legend>
        <div className="mt-3 grid grid-cols-7 gap-1.5 sm:max-w-md">
          {DAYS.map((d, i) => {
            const on = days.includes(i);
            return (
              <label
                key={d}
                className={cn(
                  'grid h-11 cursor-pointer place-items-center rounded-xl border text-xs font-semibold transition-all duration-200 has-[:focus-visible]:ring-4 has-[:focus-visible]:ring-[var(--brand-orange)]/25',
                  on
                    ? 'border-transparent bg-[var(--navy)] text-white'
                    : 'border-[var(--border-brand)] text-[var(--navy)]/60 hover:border-[var(--navy)]/25',
                )}
              >
                <input type="checkbox" checked={on} onChange={() => setDays(toggle(days, i))} className="sr-only" />
                <span aria-hidden>{d.slice(0, 3)}</span>
                <span className="sr-only">{d}</span>
              </label>
            );
          })}
        </div>
        <Err id="v-days-err" msg={errors.days} />
        <div className="mt-4 flex flex-wrap items-center gap-3">
          <label className="flex items-center gap-2 text-sm text-[var(--navy)]/80">
            From
            <input
              type="time"
              value={start}
              onChange={(e) => setStart(e.target.value)}
              className={cn(fieldCls, 'h-10 w-[120px] text-sm')}
            />
          </label>
          <label className="flex items-center gap-2 text-sm text-[var(--navy)]/80">
            to
            <input
              type="time"
              value={end}
              onChange={(e) => setEnd(e.target.value)}
              className={cn(fieldCls, 'h-10 w-[120px] text-sm')}
            />
          </label>
        </div>
        <Err id="v-time-err" msg={errors.time} />
      </fieldset>

      <div className="grid gap-6 sm:grid-cols-2">
        <div>
          <label
            htmlFor="v-travel"
            className="flex items-center justify-between text-sm font-medium text-[var(--navy)]"
          >
            How far can you travel?
            <span className="font-heading text-base font-semibold tabular-nums">{travel} km</span>
          </label>
          <input
            id="v-travel"
            type="range"
            min={1}
            max={200}
            value={travel}
            onChange={(e) => setTravel(+e.target.value)}
            className="mt-3 w-full accent-[var(--brand-orange)]"
          />
        </div>
        <fieldset>
          <legend className="text-sm font-medium text-[var(--navy)]">
            Languages <span className="font-normal text-[var(--muted-text)]">(optional)</span>
          </legend>
          <div className="mt-3 flex flex-wrap gap-2">
            {LANGUAGES.map((l) => (
              <Chip key={l} on={langs.includes(l)} onToggle={() => setLangs(toggle(langs, l))}>
                {l}
              </Chip>
            ))}
          </div>
        </fieldset>
      </div>

      <div>
        <label htmlFor="v-address" className="text-sm font-medium text-[var(--navy)]">
          Town or area <span className="font-normal text-[var(--muted-text)]">(optional)</span>
        </label>
        <input
          id="v-address"
          value={address}
          onChange={(e) => setAddress(e.target.value)}
          maxLength={500}
          placeholder="e.g. Kelaniya"
          className={cn(fieldCls, 'mt-2 h-12')}
        />
      </div>

      {errors.form && (
        <p
          role="alert"
          className="flex items-start gap-2 rounded-xl border border-destructive/25 bg-destructive/[0.06] px-4 py-3 text-sm text-destructive"
        >
          <AlertCircle className="mt-0.5 size-4 shrink-0" />
          {errors.form}
        </p>
      )}

      <div className="flex flex-col-reverse gap-3 border-t border-[var(--border-brand)] pt-6 sm:flex-row sm:items-center sm:justify-between">
        <p className="text-xs text-[var(--muted-text)]">
          You can still request assistance for yourself at any time. Volunteering doesn&apos;t change that.
        </p>
        <button type="submit" disabled={mutation.isPending} className={cn(btn.primary, 'min-w-[200px]')}>
          {mutation.isPending ? <Loader2 className="size-4 animate-spin" /> : <HandHeart className="size-4" />}
          {mutation.isPending ? 'Registering…' : 'Register as a volunteer'}
        </button>
      </div>
    </form>
  );
}

/* ─── Task actions (PUT /volunteers/tasks/{id}/status) ──────────────────── */

const NEXT: Partial<Record<TaskStatus, { to: TaskStatus; label: string; icon: typeof Check }>> = {
  assigned: { to: 'accepted', label: 'Accept task', icon: Check },
  accepted: { to: 'in_progress', label: 'Start task', icon: Play },
  in_progress: { to: 'completed', label: 'Mark complete', icon: CheckCircle2 },
};

function TaskCard({ task, index }: { task: VolunteerTask; index: number }) {
  const qc = useQueryClient();
  const [confirm, setConfirm] = useState(false);
  const [hours, setHours] = useState('2');
  const next = NEXT[task.status];
  const meta = TASK_STATUS[task.status] ?? TASK_STATUS.assigned;

  const mutation = useMutation({
    mutationFn: ({ to, h }: { to: TaskStatus; h?: number }) => updateTaskStatus(task.id, to, h),
    onSuccess: (updated) => {
      qc.setQueryData<VolunteerTask[]>(qk.tasks, (old) => old?.map((t) => (t.id === updated.id ? updated : t)));
      qc.invalidateQueries({ queryKey: qk.volunteer });
      setConfirm(false);
      toast.success(`Task ${TASK_STATUS[updated.status]?.label.toLowerCase() ?? 'updated'}.`);
    },
    onError: (e) => toast.error(e instanceof Error ? e.message : 'Could not update the task.'),
  });
  const hoursNum = Number(hours);
  const hoursValid = Number.isFinite(hoursNum) && hoursNum >= 0.1 && hoursNum <= 240;
  const place = [task.location?.address, task.location?.district].filter(Boolean).join(', ');

  return (
    <motion.li
      initial={{ opacity: 0, y: 12 }}
      animate={{ opacity: 1, y: 0 }}
      transition={{ duration: 0.45, ease: EASE_OUT, delay: index * 0.06 }}
      className="group rounded-2xl border border-[var(--border-brand)] bg-white p-5 transition-all duration-300 hover:-translate-y-0.5 hover:shadow-[0_18px_40px_-24px_rgba(34,35,74,0.45)]"
    >
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0">
          <h3 className="font-heading text-base font-semibold text-[var(--navy)]">{task.title}</h3>
          <p className="mt-1 line-clamp-2 text-sm text-[var(--muted-text)]">{task.description}</p>
        </div>
        <StatusBadge
          tone={meta.tone}
          label={meta.label}
          live={task.status === 'in_progress' || task.status === 'assigned'}
        />
      </div>
      <dl className="mt-4 flex flex-wrap gap-x-5 gap-y-2 text-xs text-[var(--navy)]/75">
        {place && (
          <div className="flex items-center gap-1.5">
            <MapPin className="size-3.5 text-[var(--brand-orange)]" />
            <dt className="sr-only">Location</dt>
            <dd>{place}</dd>
          </div>
        )}
        <div className="flex items-center gap-1.5">
          <CalendarClock className="size-3.5 text-[var(--brand-orange)]" />
          <dt className="sr-only">When</dt>
          <dd>
            {formatDateTime(task.startsAtUtc)} – {formatDateTime(task.endsAtUtc)}
          </dd>
        </div>
        {task.requiredSkill && (
          <div className="flex items-center gap-1.5">
            <BadgeCheck className="size-3.5 text-[var(--brand-orange)]" />
            <dt className="sr-only">Skill</dt>
            <dd>{task.requiredSkill}</dd>
          </div>
        )}
      </dl>
      {next && (
        <div className="mt-5 flex justify-end border-t border-[var(--border-brand)] pt-4">
          <button
            type="button"
            disabled={mutation.isPending}
            onClick={() => (next.to === 'completed' ? setConfirm(true) : mutation.mutate({ to: next.to }))}
            className={cn(next.to === 'accepted' ? btn.primary : btn.secondary, 'h-10')}
          >
            {mutation.isPending ? <Loader2 className="size-4 animate-spin" /> : <next.icon className="size-4" />}
            {next.label}
          </button>
        </div>
      )}

      <Dialog open={confirm} onOpenChange={(o) => !mutation.isPending && setConfirm(o)}>
        <DialogContent className="rounded-2xl sm:max-w-md">
          <DialogHeader>
            <DialogTitle className="font-heading text-lg text-[var(--navy)]">Complete “{task.title}”</DialogTitle>
            <DialogDescription>
              Log the hours you worked so coordinators can recognise your contribution.
            </DialogDescription>
          </DialogHeader>
          <label htmlFor={`hours-${task.id}`} className="text-sm font-medium text-[var(--navy)]">
            Hours worked
          </label>
          <input
            id={`hours-${task.id}`}
            type="number"
            min={0.1}
            max={240}
            step={0.5}
            value={hours}
            onChange={(e) => setHours(e.target.value)}
            aria-invalid={!hoursValid}
            className={cn(fieldCls, 'h-11')}
          />
          {!hoursValid && <p className="text-[13px] text-destructive">Enter between 0.1 and 240 hours.</p>}
          <DialogFooter className="gap-2">
            <DialogClose className={btn.secondary} disabled={mutation.isPending}>
              Cancel
            </DialogClose>
            <button
              type="button"
              disabled={!hoursValid || mutation.isPending}
              onClick={() => mutation.mutate({ to: 'completed', h: hoursNum })}
              className={btn.primary}
            >
              {mutation.isPending ? <Loader2 className="size-4 animate-spin" /> : <CheckCircle2 className="size-4" />}
              Complete task
            </button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </motion.li>
  );
}

/* ─── Registered view ───────────────────────────────────────────────────── */

function VolunteerOverview({ profile }: { profile: VolunteerProfile }) {
  const tasks = useMyTasks();
  const [tab, setTab] = useState<'open' | 'done'>('open');
  const ver = VERIFICATION[profile.verificationStatus];
  const st = VOLUNTEER_STATUS[profile.status];
  const all = tasks.data ?? [];
  const open = all.filter((t) => ['assigned', 'accepted', 'in_progress'].includes(t.status));
  const done = all.filter((t) => t.status === 'completed' || t.status === 'cancelled');
  const shown = tab === 'open' ? open : done;

  return (
    <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_340px]">
      <div className="min-w-0 space-y-6">
        <Panel title="My volunteer tasks" description="Tasks coordinators have offered to you">
          <div role="tablist" aria-label="Task filter" className="mb-4 inline-flex rounded-xl bg-[var(--surface)] p-1">
            {(
              [
                ['open', `Open (${open.length})`],
                ['done', `History (${done.length})`],
              ] as const
            ).map(([id, label]) => (
              <button
                key={id}
                type="button"
                role="tab"
                aria-selected={tab === id}
                onClick={() => setTab(id)}
                className={cn(
                  'relative h-9 rounded-lg px-4 text-sm font-medium transition-colors',
                  tab === id ? 'text-[var(--navy)]' : 'text-[var(--muted-text)] hover:text-[var(--navy)]',
                )}
              >
                {tab === id && (
                  <motion.span
                    layoutId="task-tab"
                    className="absolute inset-0 rounded-lg bg-white shadow-sm"
                    transition={{ type: 'spring', stiffness: 420, damping: 36 }}
                  />
                )}
                <span className="relative">{tasks.data ? label : label.replace(/\s\(\d+\)/, '')}</span>
              </button>
            ))}
          </div>
          {tasks.isLoading ? (
            <SkeletonRows rows={2} />
          ) : tasks.isError ? (
            <ErrorState error={tasks.error} onRetry={() => tasks.refetch()} compact />
          ) : shown.length ? (
            <ul className="space-y-3">
              <AnimatePresence initial={false}>
                {shown.map((t, i) => (
                  <TaskCard key={t.id} task={t} index={i} />
                ))}
              </AnimatePresence>
            </ul>
          ) : (
            <EmptyState
              compact
              icon={ListChecks}
              title={tab === 'open' ? 'No open tasks right now' : 'No completed tasks yet'}
              description={
                tab === 'open'
                  ? profile.verificationStatus === 'verified'
                    ? "Coordinators will offer you tasks that match your skills and availability. They'll appear here."
                    : 'Once a coordinator verifies your registration, matching tasks will be offered here.'
                  : 'Tasks you complete will be listed here.'
              }
            />
          )}
        </Panel>
      </div>

      <div className="space-y-6">
        <Panel>
          <div className="flex flex-wrap gap-2">
            <StatusBadge tone={ver.tone} label={ver.label} />
            <StatusBadge tone={st.tone} label={st.label} live={profile.status === 'on_task'} />
          </div>
          <p className="mt-3 text-sm text-[var(--muted-text)]">{ver.hint}</p>
          <dl className="mt-5 grid grid-cols-2 gap-3">
            <div className="rounded-xl bg-[var(--surface)] p-3">
              <dt className="text-xs text-[var(--muted-text)]">Tasks completed</dt>
              <dd className="mt-1 font-heading text-2xl font-semibold text-[var(--navy)]">{profile.completedTasks}</dd>
            </div>
            <div className="rounded-xl bg-[var(--surface)] p-3">
              <dt className="flex items-center gap-1 text-xs text-[var(--muted-text)]">
                <Star className="size-3" /> Rating
              </dt>
              <dd className="mt-1 font-heading text-2xl font-semibold text-[var(--navy)]">
                {profile.rating > 0 ? profile.rating.toFixed(1) : '—'}
              </dd>
            </div>
          </dl>
        </Panel>

        <Panel title="My volunteer profile">
          <dl className="space-y-4 text-sm">
            <div className="flex gap-3">
              <Phone className="mt-0.5 size-4 shrink-0 text-[var(--brand-orange)]" />
              <div>
                <dt className="text-xs text-[var(--muted-text)]">Phone</dt>
                <dd className="font-medium text-[var(--navy)]">{profile.phone}</dd>
              </div>
            </div>
            <div className="flex gap-3">
              <Route className="mt-0.5 size-4 shrink-0 text-[var(--brand-orange)]" />
              <div>
                <dt className="text-xs text-[var(--muted-text)]">Area & travel</dt>
                <dd className="font-medium text-[var(--navy)]">
                  {[profile.location?.district, `up to ${profile.maxTravelKm} km`].filter(Boolean).join(' · ')}
                </dd>
              </div>
            </div>
            <div className="flex gap-3">
              <Clock className="mt-0.5 size-4 shrink-0 text-[var(--brand-orange)]" />
              <div>
                <dt className="text-xs text-[var(--muted-text)]">Availability</dt>
                <dd className="space-y-0.5 font-medium text-[var(--navy)]">
                  {profile.availability.length
                    ? profile.availability.map((a) => (
                        <span key={`${a.dayOfWeek}-${a.startTime}`} className="block">
                          {DAYS[a.dayOfWeek]} · {a.startTime}–{a.endTime}
                        </span>
                      ))
                    : '—'}
                </dd>
              </div>
            </div>
            {!!profile.languages.length && (
              <div className="flex gap-3">
                <Languages className="mt-0.5 size-4 shrink-0 text-[var(--brand-orange)]" />
                <div>
                  <dt className="text-xs text-[var(--muted-text)]">Languages</dt>
                  <dd className="font-medium text-[var(--navy)]">{profile.languages.join(', ')}</dd>
                </div>
              </div>
            )}
          </dl>
          {!!profile.skills.length && (
            <ul className="mt-5 flex flex-wrap gap-1.5 border-t border-[var(--border-brand)] pt-4">
              {profile.skills.map((s) => (
                <li
                  key={s}
                  className="rounded-full bg-[var(--brand-orange)]/10 px-2.5 py-1 text-xs font-medium text-[#B44C08]"
                >
                  {s}
                </li>
              ))}
            </ul>
          )}
        </Panel>
      </div>
    </div>
  );
}

/* ─── Page ──────────────────────────────────────────────────────────────── */

export default function VolunteerView() {
  const volunteer = useVolunteerProfile();

  return (
    <Page>
      <PageHeader
        eyebrow="Offer assistance"
        title="Volunteering"
        description="Give your time and skills to communities affected by disasters. The same account works for requesting help and for volunteering."
      />

      {volunteer.isLoading ? (
        <Panel>
          <SkeletonRows rows={3} />
        </Panel>
      ) : volunteer.isError ? (
        <Panel>
          <ErrorState error={volunteer.error} onRetry={() => volunteer.refetch()} />
        </Panel>
      ) : volunteer.data ? (
        <VolunteerOverview profile={volunteer.data} />
      ) : (
        <div className="grid gap-6 lg:grid-cols-[320px_minmax(0,1fr)]">
          <motion.aside
            variants={fadeUp}
            className="relative isolate overflow-hidden rounded-3xl p-6 text-white shadow-[0_24px_50px_-28px_rgba(229,32,32,0.7)] lg:sticky lg:top-24 lg:self-start"
          >
            <div aria-hidden className="landing-mesh absolute inset-0 -z-10" />
            <span className="grid size-12 place-items-center rounded-2xl bg-white/15 ring-1 ring-inset ring-white/25">
              <HandHeart className="size-6" />
            </span>
            <h2 className="mt-5 font-heading text-2xl font-semibold leading-tight tracking-tight">
              Discover opportunities to make a difference.
            </h2>
            <ol className="mt-6 space-y-4 text-sm text-white/85">
              {[
                'Tell us your skills, area and when you can help.',
                'A volunteer coordinator verifies your registration.',
                'Matching field tasks are offered to you here to accept.',
              ].map((t, i) => (
                <li key={t} className="flex gap-3">
                  <span className="grid size-6 shrink-0 place-items-center rounded-full bg-white/20 text-xs font-semibold">
                    {i + 1}
                  </span>
                  {t}
                </li>
              ))}
            </ol>
          </motion.aside>
          <Panel title="Register as a volunteer" description="Takes about two minutes.">
            <RegisterForm />
          </Panel>
        </div>
      )}
    </Page>
  );
}
