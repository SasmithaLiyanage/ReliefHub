'use client';

import { useState, type KeyboardEvent } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import { Info, Languages, Loader2, Mail, MapPin, Phone, Plus, Route, Save, Star, UserCircle } from 'lucide-react';
import { cn } from '@/lib/utils';
import { updateVolunteerSkills, type VolunteerProfile } from '@/lib/api/user-portal';
import { qk, useProfile } from '@/components/user-portal/queries';
import { VERIFICATION, VOLUNTEER_STATUS } from '@/components/user-portal/status';
import { btn, Page, PageHeader, Panel, StatusBadge } from '@/components/user-portal/ui';
import { Chip, Err, fieldCls, SKILL_PRESETS } from '@/components/user-portal/volunteer-ui';
import { WorkplaceGate } from '@/components/volunteer-workplace/workplace-ui';

function Row({ icon: Icon, label, children }: { icon: typeof Phone; label: string; children: React.ReactNode }) {
  return (
    <div className="flex gap-3">
      <Icon className="mt-0.5 size-4 shrink-0 text-[var(--brand-orange)]" aria-hidden />
      <div className="min-w-0">
        <dt className="text-xs text-[var(--muted-text)]">{label}</dt>
        <dd className="break-words font-medium text-[var(--navy)]">{children}</dd>
      </div>
    </div>
  );
}

function SkillsEditor({ profile }: { profile: VolunteerProfile }) {
  const qc = useQueryClient();
  const [skills, setSkills] = useState<string[]>(profile.skills);
  const [custom, setCustom] = useState('');
  const [error, setError] = useState<string>();
  const dirty = skills.slice().sort().join('|') !== profile.skills.slice().sort().join('|');
  const options = Array.from(new Set([...SKILL_PRESETS, ...profile.skills, ...skills]));

  const mutation = useMutation({
    mutationFn: () => updateVolunteerSkills(profile.id, skills.map((name) => ({ name, level: 3 }))),
    onSuccess: (updated) => {
      qc.setQueryData(qk.volunteer, updated);
      qc.invalidateQueries({ queryKey: qk.volunteer });
      setSkills(updated.skills);
      toast.success('Your skills have been updated.');
    },
    onError: (e) => setError(e instanceof Error ? e.message : 'Could not save your skills.'),
  });

  const toggle = (s: string) => {
    setError(undefined);
    setSkills((list) => (list.includes(s) ? list.filter((x) => x !== s) : [...list, s]));
  };
  const addCustom = () => {
    const v = custom.trim();
    if (!v) return;
    if (v.length > 120) return setError('Keep each skill to 120 characters or fewer.');
    if (!skills.some((s) => s.toLowerCase() === v.toLowerCase())) setSkills([...skills, v]);
    setCustom('');
  };

  return (
    <Panel title="Skills" description="Used to match you with opportunities. Choose at least one.">
      <ul className="flex flex-wrap gap-2" aria-label="Skills">
        {options.map((s) => (
          <li key={s}>
            <Chip on={skills.includes(s)} onToggle={() => toggle(s)}>
              {s}
            </Chip>
          </li>
        ))}
      </ul>
      <div className="mt-4 flex gap-2">
        <label htmlFor="skill-custom" className="sr-only">
          Add another skill
        </label>
        <input
          id="skill-custom"
          value={custom}
          maxLength={120}
          onChange={(e) => setCustom(e.target.value)}
          onKeyDown={(e: KeyboardEvent<HTMLInputElement>) => {
            if (e.key === 'Enter') {
              e.preventDefault();
              addCustom();
            }
          }}
          placeholder="Add another skill"
          className={cn(fieldCls, 'h-11 flex-1')}
        />
        <button type="button" onClick={addCustom} className={cn(btn.secondary, 'h-11')}>
          <Plus className="size-4" /> Add
        </button>
      </div>
      <Err id="skills-err" msg={error} />
      <div className="mt-5 flex items-center justify-end gap-3 border-t border-[var(--border-brand)] pt-4">
        {dirty && <span className="text-xs text-[var(--muted-text)]">Unsaved changes</span>}
        <button
          type="button"
          disabled={!dirty || mutation.isPending}
          onClick={() => {
            if (!skills.length) return setError('Choose at least one skill.');
            mutation.mutate();
          }}
          className={btn.primary}
        >
          {mutation.isPending ? <Loader2 className="size-4 animate-spin" /> : <Save className="size-4" />}
          Save skills
        </button>
      </div>
    </Panel>
  );
}

function ProfileDetails({ profile }: { profile: VolunteerProfile }) {
  const account = useProfile();
  const ver = VERIFICATION[profile.verificationStatus];
  const st = VOLUNTEER_STATUS[profile.status];
  return (
    <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_360px]">
      <div className="min-w-0 space-y-6">
        <SkillsEditor profile={profile} />
      </div>
      <div className="space-y-6">
        <Panel>
          <div className="flex flex-wrap gap-2">
            <StatusBadge tone={ver.tone} label={ver.label} />
            <StatusBadge tone={st.tone} label={st.label} live={profile.status === 'on_task'} />
          </div>
          <p className="mt-3 text-sm text-[var(--muted-text)]">{ver.hint}</p>
          <dl className="mt-5 space-y-4 text-sm">
            <Row icon={UserCircle} label="Name">
              {account.data?.fullName ?? profile.name}
            </Row>
            <Row icon={Mail} label="Email">
              {account.data?.email ?? profile.email}
            </Row>
            <Row icon={Phone} label="Phone">
              {profile.phone || '—'}
            </Row>
            <Row icon={MapPin} label="Area">
              {[profile.location?.address, profile.location?.district].filter(Boolean).join(', ') || '—'}
            </Row>
            <Row icon={Route} label="Willing to travel">
              Up to {profile.maxTravelKm} km
            </Row>
            <Row icon={Languages} label="Languages">
              {profile.languages.length ? profile.languages.join(', ') : '—'}
            </Row>
            <Row icon={Star} label="Rating">
              {profile.rating > 0 ? `${profile.rating.toFixed(1)} / 5` : '—'} · {profile.completedTasks} completed
            </Row>
          </dl>
          <p className="mt-5 flex items-start gap-2 rounded-xl bg-[var(--surface)] px-3.5 py-3 text-xs text-[var(--navy)]/70">
            <Info className="mt-0.5 size-3.5 shrink-0" aria-hidden />
            Phone, area, travel distance and languages can&apos;t be changed online yet. Contact a volunteer coordinator
            to update them.
          </p>
        </Panel>
      </div>
    </div>
  );
}

export default function VolunteerProfileView() {
  return (
    <Page>
      <PageHeader
        eyebrow="Volunteer Workplace"
        title="Volunteer Profile"
        description="How coordinators see you when matching volunteers to tasks."
      />
      <WorkplaceGate>{(profile) => <ProfileDetails key={profile.skills.join('|')} profile={profile} />}</WorkplaceGate>
    </Page>
  );
}
