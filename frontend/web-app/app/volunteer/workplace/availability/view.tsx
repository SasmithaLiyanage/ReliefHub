'use client';

import { AnimatePresence, motion } from 'motion/react';
import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import { Loader2, Plus, RotateCcw, Save, Trash2 } from 'lucide-react';
import { cn } from '@/lib/utils';
import { EASE_OUT } from '@/components/landing/config';
import { updateVolunteerAvailability, type Availability, type VolunteerProfile } from '@/lib/api/user-portal';
import { VolunteerAvailabilityCard } from '@/components/user-portal/availability-card';
import { qk } from '@/components/user-portal/queries';
import { DAYS } from '@/components/user-portal/status';
import { btn, Page, PageHeader, Panel } from '@/components/user-portal/ui';
import { Err, fieldCls } from '@/components/user-portal/volunteer-ui';
import { WorkplaceGate } from '@/components/volunteer-workplace/workplace-ui';

type Slot = Availability & { key: string };
const MAX_SLOTS = 21;
let seq = 0;
const withKey = (a: Availability): Slot => ({ ...a, key: `s${++seq}` });
const sortSlots = (list: Availability[]) =>
  [...list].sort((a, b) => a.dayOfWeek - b.dayOfWeek || a.startTime.localeCompare(b.startTime));
const sig = (list: Availability[]) =>
  sortSlots(list)
    .map((s) => `${s.dayOfWeek}@${s.startTime}-${s.endTime}`)
    .join('|');

function validate(slots: Slot[]): Record<string, string> & { form?: string } {
  const e: Record<string, string> = {};
  if (!slots.length) e.form = 'Add at least one time slot when you can help.';
  const seen = new Set<string>();
  for (const s of slots) {
    if (!s.startTime || !s.endTime) e[s.key] = 'Choose a start and end time.';
    else if (s.startTime >= s.endTime) e[s.key] = 'The end time must be after the start time.';
    const id = `${s.dayOfWeek}@${s.startTime}-${s.endTime}`;
    if (seen.has(id)) e[s.key] = 'This time slot is listed twice.';
    seen.add(id);
  }
  return e;
}

function WeeklySchedule({ profile }: { profile: VolunteerProfile }) {
  const qc = useQueryClient();
  const [slots, setSlots] = useState<Slot[]>(() => sortSlots(profile.availability).map(withKey));
  const [errors, setErrors] = useState<Record<string, string>>({});
  const dirty = sig(slots) !== sig(profile.availability);

  const mutation = useMutation({
    mutationFn: () =>
      updateVolunteerAvailability(
        profile.id,
        sortSlots(slots).map(({ dayOfWeek, startTime, endTime }) => ({ dayOfWeek, startTime, endTime })),
      ),
    onSuccess: (updated) => {
      qc.setQueryData(qk.volunteer, updated);
      qc.invalidateQueries({ queryKey: qk.volunteer });
      setSlots(sortSlots(updated.availability).map(withKey));
      toast.success('Your weekly availability has been saved.');
    },
    onError: (e) => setErrors({ form: e instanceof Error ? e.message : 'Could not save your availability.' }),
  });

  const patch = (key: string, p: Partial<Availability>) => {
    setErrors({});
    setSlots((list) => list.map((s) => (s.key === key ? { ...s, ...p } : s)));
  };

  return (
    <Panel
      title="Weekly availability"
      description="When you're usually free to help. Coordinators use this when matching volunteers to tasks."
    >
      <ul className="space-y-3">
        <AnimatePresence initial={false}>
          {slots.map((s) => (
            <motion.li
              key={s.key}
              layout
              initial={{ opacity: 0, height: 0 }}
              animate={{ opacity: 1, height: 'auto' }}
              exit={{ opacity: 0, height: 0 }}
              transition={{ duration: 0.3, ease: EASE_OUT }}
              className="overflow-hidden"
            >
              <div className="grid gap-2 rounded-2xl border border-[var(--border-brand)] p-3 sm:grid-cols-[minmax(0,1.3fr)_minmax(0,1fr)_minmax(0,1fr)_auto] sm:items-center">
                <label className="sr-only" htmlFor={`${s.key}-day`}>
                  Day
                </label>
                <select
                  id={`${s.key}-day`}
                  value={s.dayOfWeek}
                  onChange={(e) => patch(s.key, { dayOfWeek: Number(e.target.value) })}
                  className={cn(fieldCls, 'h-11')}
                >
                  {DAYS.map((d, i) => (
                    <option key={d} value={i}>
                      {d}
                    </option>
                  ))}
                </select>
                <div className="grid grid-cols-2 gap-2 sm:contents">
                  <div>
                    <label className="sr-only" htmlFor={`${s.key}-start`}>
                      From
                    </label>
                    <input
                      id={`${s.key}-start`}
                      type="time"
                      value={s.startTime}
                      onChange={(e) => patch(s.key, { startTime: e.target.value })}
                      aria-invalid={!!errors[s.key]}
                      className={cn(fieldCls, 'h-11')}
                    />
                  </div>
                  <div>
                    <label className="sr-only" htmlFor={`${s.key}-end`}>
                      To
                    </label>
                    <input
                      id={`${s.key}-end`}
                      type="time"
                      value={s.endTime}
                      onChange={(e) => patch(s.key, { endTime: e.target.value })}
                      aria-invalid={!!errors[s.key]}
                      className={cn(fieldCls, 'h-11')}
                    />
                  </div>
                </div>
                <button
                  type="button"
                  onClick={() => {
                    setErrors({});
                    setSlots((list) => list.filter((x) => x.key !== s.key));
                  }}
                  aria-label={`Remove ${DAYS[s.dayOfWeek]} ${s.startTime}–${s.endTime}`}
                  className={cn(btn.ghost, 'h-11 justify-self-end text-[#B81818] hover:bg-[var(--brand-red)]/[0.06]')}
                >
                  <Trash2 className="size-4" />
                  <span className="sm:sr-only">Remove</span>
                </button>
              </div>
              <Err id={`${s.key}-err`} msg={errors[s.key]} />
            </motion.li>
          ))}
        </AnimatePresence>
      </ul>

      <button
        type="button"
        disabled={slots.length >= MAX_SLOTS}
        onClick={() => {
          setErrors({});
          setSlots((list) => [...list, withKey({ dayOfWeek: 6, startTime: '08:00', endTime: '17:00' })]);
        }}
        className={cn(btn.secondary, 'mt-4 h-10')}
      >
        <Plus className="size-4" /> Add time slot
      </button>
      <Err id="avail-form-err" msg={errors.form} />

      <div className="mt-5 flex flex-wrap items-center justify-end gap-3 border-t border-[var(--border-brand)] pt-4">
        {dirty && (
          <button
            type="button"
            onClick={() => {
              setErrors({});
              setSlots(sortSlots(profile.availability).map(withKey));
            }}
            className={cn(btn.ghost, 'h-10')}
          >
            <RotateCcw className="size-4" /> Discard changes
          </button>
        )}
        <button
          type="button"
          disabled={!dirty || mutation.isPending}
          onClick={() => {
            const found = validate(slots);
            setErrors(found);
            if (!Object.keys(found).length) mutation.mutate();
          }}
          className={btn.primary}
        >
          {mutation.isPending ? <Loader2 className="size-4 animate-spin" /> : <Save className="size-4" />}
          Save availability
        </button>
      </div>
    </Panel>
  );
}

export default function AvailabilitySettingsView() {
  return (
    <Page>
      <PageHeader
        eyebrow="Volunteer Workplace"
        title="Availability Settings"
        description="Go online when you're ready to take on new work, and keep your usual weekly hours up to date."
      />
      <WorkplaceGate>
        {(profile) => (
          <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_minmax(0,1.1fr)] xl:items-start">
            <VolunteerAvailabilityCard showWorkplaceLink={false} />
            <WeeklySchedule profile={profile} />
          </div>
        )}
      </WorkplaceGate>
    </Page>
  );
}
