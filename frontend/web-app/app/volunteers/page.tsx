'use client';

// Volunteers — registry & verification, field tasks, AI matching and mobilisation.
// GET /api/volunteers, PUT /{id}/verify, /api/volunteers/tasks (CRUD + status), /tasks/{id}/assignments,
// GET /api/volunteers/match, POST /match/{recId}/approve, POST /assignments/{id}/complete, POST /mobilize.

import * as React from 'react';
import { useQuery } from '@tanstack/react-query';
import { BadgeCheck, ClipboardCheck, Megaphone, Plus, Sparkles, Star, UserCheck, UserRoundCog, Users } from 'lucide-react';
import { AppShell } from '@/components/layout/app-shell';
import { Button } from '@/components/ui/button';
import { useAuth } from '@/lib/auth';
import { allows } from '@/lib/ops/permissions';
import { volunteers as api } from '@/lib/ops/api';
import type { CommunicationType, Volunteer, VolunteerTask, VolunteerTaskStatus } from '@/lib/ops/types';
import { CrisisPicker, useCrisisScope } from '@/components/ops/crisis-scope';
import {
  ConfirmDialog,
  DataState,
  DataTable,
  DetailSheet,
  Field,
  FilterBar,
  FormDialog,
  KV,
  NativeSelect,
  NoAccess,
  OpsPage,
  PageHeader,
  Panel,
  Pill,
  PrimaryButton,
  SearchInput,
  SectionTitle,
  StatGrid,
  StatTile,
  TextArea,
  TextInput,
  fmtDate,
  fmtNum,
  humanize,
  localToIso,
  opts,
  useOpsMutation,
  type Column,
} from '@/components/ops/kit';
import { cn } from '@/lib/utils';

type Tab = 'registry' | 'tasks' | 'mobilize';
const TASK_STATUSES: VolunteerTaskStatus[] = ['assigned', 'accepted', 'in_progress', 'completed', 'cancelled'];

export default function VolunteersPage() {
  const { user } = useAuth();
  const canManage = allows(user?.role, 'manageVolunteers');
  const { crisisId } = useCrisisScope();
  const [tab, setTab] = React.useState<Tab>('registry');

  const volQ = useQuery({ queryKey: ['ops', 'volunteers', 'list', 'all'], queryFn: () => api.list(), enabled: canManage });
  const taskQ = useQuery({ queryKey: ['ops', 'volunteers', 'tasks', crisisId], queryFn: () => api.tasks({ crisisEventId: crisisId || undefined }), enabled: canManage });
  const vols = volQ.data ?? [];
  const tasks = taskQ.data ?? [];

  return (
    <AppShell>
      <OpsPage>
        <PageHeader icon={UserCheck} title="Volunteers" subtitle="Verification, field tasks, AI-assisted matching and mobilisation" />
        {!canManage ? (
          <NoAccess what="Volunteer management requires the Volunteer Coordinator or Emergency Coordinator role." />
        ) : (
          <>
            <StatGrid>
              <StatTile label="Registered" icon={Users} value={fmtNum(vols.length)} loading={volQ.isLoading} />
              <StatTile label="Verified" icon={BadgeCheck} tone="green" value={fmtNum(vols.filter((v) => v.verificationStatus === 'verified').length)} loading={volQ.isLoading} />
              <StatTile label="Awaiting verification" icon={UserRoundCog} tone="amber" value={fmtNum(vols.filter((v) => v.verificationStatus === 'pending').length)} loading={volQ.isLoading} />
              <StatTile label="Available now" icon={UserCheck} tone="blue" value={fmtNum(vols.filter((v) => v.status === 'available' && v.verificationStatus === 'verified').length)} loading={volQ.isLoading} />
              <StatTile label="On task" icon={ClipboardCheck} tone="orange" value={fmtNum(vols.filter((v) => v.status === 'on_task').length)} loading={volQ.isLoading} />
              <StatTile label="Open tasks" icon={ClipboardCheck} tone="purple" value={fmtNum(tasks.filter((t) => t.status !== 'completed' && t.status !== 'cancelled').length)} loading={taskQ.isLoading} />
            </StatGrid>

            <div className="flex gap-1 overflow-x-auto border-b border-border" role="tablist">
              {(
                [
                  ['registry', 'Registry', Users],
                  ['tasks', 'Tasks', ClipboardCheck],
                  ['mobilize', 'Mobilise', Megaphone],
                ] as const
              ).map(([id, label, Icon]) => (
                <button
                  key={id}
                  role="tab"
                  aria-selected={tab === id}
                  onClick={() => setTab(id)}
                  className={cn(
                    '-mb-px flex shrink-0 items-center gap-1.5 border-b-2 px-3 py-2 text-xs font-medium',
                    tab === id ? 'border-[var(--brand-orange)] text-foreground' : 'border-transparent text-muted-foreground hover:text-foreground',
                  )}
                >
                  <Icon className="size-3.5" /> {label}
                </button>
              ))}
            </div>

            {tab === 'registry' && <RegistryTab />}
            {tab === 'tasks' && <TasksTab q={taskQ} crisisId={crisisId} />}
            {tab === 'mobilize' && <MobilizeTab crisisId={crisisId} skills={[...new Set(vols.flatMap((v) => v.skills))].sort()} />}
          </>
        )}
      </OpsPage>
    </AppShell>
  );
}

function RegistryTab() {
  const [search, setSearch] = React.useState('');
  const [status, setStatus] = React.useState('all');
  const [ver, setVer] = React.useState('all');
  const [verifying, setVerifying] = React.useState<{ v: Volunteer; to: 'verified' | 'rejected' } | null>(null);
  const [open, setOpen] = React.useState<Volunteer | null>(null);
  const params = { search: search.trim() || undefined, status: status === 'all' ? undefined : (status as Volunteer['status']), verificationStatus: ver === 'all' ? undefined : (ver as Volunteer['verificationStatus']) };
  const q = useQuery({ queryKey: ['ops', 'volunteers', 'list', params], queryFn: () => api.list(params) });
  const verify = useOpsMutation((v: { id: string; to: 'verified' | 'rejected'; notes: string }) => api.verify(v.id, v.to, v.notes || undefined), {
    success: (_, v) => (v.to === 'verified' ? 'Volunteer verified' : 'Volunteer rejected'),
    onSuccess: () => setVerifying(null),
  });
  const rows = q.data ?? [];
  const cols: Column<Volunteer>[] = [
    {
      key: 'n',
      header: 'Volunteer',
      cell: (v) => (
        <div>
          <p className="font-medium">{v.name}</p>
          <p className="text-[11px] text-muted-foreground">{v.email}</p>
        </div>
      ),
    },
    { key: 'sk', header: 'Skills', cell: (v) => <span className="line-clamp-2 max-w-xs">{v.skills.join(', ') || '—'}</span> },
    { key: 'd', header: 'District', hideSm: true, cell: (v) => v.location?.district || '—' },
    { key: 'c', header: 'Completed', hideSm: true, cell: (v) => <span className="tabular-nums">{v.completedTasks}</span> },
    {
      key: 'r',
      header: 'Rating',
      hideSm: true,
      cell: (v) => (
        <span className="inline-flex items-center gap-0.5 tabular-nums">
          <Star className="size-3 fill-amber-400 text-amber-400" />
          {v.rating ? v.rating.toFixed(1) : '—'}
        </span>
      ),
    },
    { key: 's', header: 'Status', cell: (v) => <Pill value={v.status} /> },
    { key: 'v', header: 'Verification', cell: (v) => <Pill value={v.verificationStatus} /> },
    {
      key: 'a',
      header: '',
      cell: (v) =>
        v.verificationStatus === 'pending' && (
          <div className="flex justify-end gap-1" onClick={(e) => e.stopPropagation()}>
            <Button size="xs" variant="outline" onClick={() => setVerifying({ v, to: 'verified' })}>
              Verify
            </Button>
            <Button size="xs" variant="destructive" onClick={() => setVerifying({ v, to: 'rejected' })}>
              Reject
            </Button>
          </div>
        ),
    },
  ];
  return (
    <Panel
      title="Volunteer registry"
      actions={
        <FilterBar>
          <SearchInput value={search} onChange={setSearch} placeholder="Search name, email…" className="sm:w-52" />
          <NativeSelect ariaLabel="Availability" value={status} onChange={setStatus} options={opts(['available', 'on_task', 'unavailable'], 'Any availability')} />
          <NativeSelect ariaLabel="Verification" value={ver} onChange={setVer} options={opts(['pending', 'verified', 'rejected'], 'Any verification')} />
        </FilterBar>
      }
      bodyClassName="p-3"
    >
      <DataState query={q} empty={!rows.length} emptyTitle="No volunteers" emptyText="Volunteers who register through the volunteer portal appear here.">
        <DataTable rows={rows} columns={cols} rowKey={(v) => v.id} onRowClick={setOpen} />
      </DataState>
      <ConfirmDialog
        open={!!verifying}
        onOpenChange={(o) => !o && setVerifying(null)}
        title={verifying ? `${verifying.to === 'verified' ? 'Verify' : 'Reject'} ${verifying.v.name}?` : ''}
        description={verifying?.to === 'verified' ? 'Verified volunteers become eligible for task matching.' : 'The volunteer will not be offered tasks.'}
        noteLabel="Verification notes"
        noteRequired={verifying?.to === 'rejected'}
        confirmLabel={verifying?.to === 'verified' ? 'Verify' : 'Reject'}
        destructive={verifying?.to === 'rejected'}
        pending={verify.isPending}
        onConfirm={(notes) => verifying && verify.mutate({ id: verifying.v.id, to: verifying.to, notes })}
      />
      <DetailSheet open={!!open} onOpenChange={(o) => !o && setOpen(null)} title={open?.name} description={open?.email}>
        {open && (
          <>
            <div className="flex gap-1.5">
              <Pill value={open.status} />
              <Pill value={open.verificationStatus} />
            </div>
            <KV
              items={[
                ['Phone', open.phone || '—'],
                ['District', open.location?.district || '—'],
                ['Max travel', `${open.maxTravelKm} km`],
                ['Languages', open.languages?.join(', ') || '—'],
                ['Completed tasks', open.completedTasks],
                ['Rating', open.rating ? open.rating.toFixed(1) : '—'],
              ]}
            />
            <div className="space-y-1.5">
              <SectionTitle>Skills</SectionTitle>
              <div className="flex flex-wrap gap-1">{open.skills.length ? open.skills.map((s) => <Pill key={s} tone="indigo" label={s} />) : <span className="text-xs text-muted-foreground">None listed</span>}</div>
            </div>
            <div className="space-y-1.5">
              <SectionTitle>Availability</SectionTitle>
              {open.availability?.length ? (
                <ul className="text-xs">
                  {open.availability.map((a, i) => (
                    <li key={i}>
                      {['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'][a.dayOfWeek] ?? a.dayOfWeek} · {a.startTime}–{a.endTime}
                    </li>
                  ))}
                </ul>
              ) : (
                <p className="text-xs text-muted-foreground">No weekly availability set.</p>
              )}
            </div>
          </>
        )}
      </DetailSheet>
    </Panel>
  );
}

function TasksTab({ q, crisisId }: { q: ReturnType<typeof useQuery<VolunteerTask[]>>; crisisId: string }) {
  const [status, setStatus] = React.useState('all');
  const [editing, setEditing] = React.useState<VolunteerTask | 'new' | null>(null);
  const [openId, setOpenId] = React.useState<string | null>(null);
  const rows = (q.data ?? []).filter((t) => status === 'all' || t.status === status);
  const cols: Column<VolunteerTask>[] = [
    {
      key: 't',
      header: 'Task',
      cell: (t) => (
        <div className="max-w-xs">
          <p className="font-medium">{t.title}</p>
          <p className="truncate text-[11px] text-muted-foreground">{t.location?.address || t.location?.district || '—'}</p>
        </div>
      ),
    },
    { key: 'sk', header: 'Skill', hideSm: true, cell: (t) => t.requiredSkill || '—' },
    { key: 'n', header: 'Needed', cell: (t) => <span className="tabular-nums">{t.volunteersNeeded}</span> },
    { key: 'v', header: 'Lead volunteer', hideSm: true, cell: (t) => t.volunteerName || <span className="text-muted-foreground">Unfilled</span> },
    { key: 'w', header: 'Window', hideSm: true, cell: (t) => <span className="whitespace-nowrap text-[11px]">{fmtDate(t.startsAtUtc)}</span> },
    { key: 's', header: 'Status', cell: (t) => <Pill value={t.status} /> },
  ];
  const open = (q.data ?? []).find((t) => t.id === openId) ?? null;
  return (
    <Panel
      title="Field tasks"
      actions={
        <>
          <NativeSelect ariaLabel="Task status" value={status} onChange={setStatus} options={opts(TASK_STATUSES, 'All statuses')} />
          <PrimaryButton onClick={() => setEditing('new')}>
            <Plus className="size-3.5" /> New task
          </PrimaryButton>
        </>
      }
      bodyClassName="p-3"
    >
      <DataState query={q} empty={!rows.length} emptyTitle="No tasks" emptyText="Create a task, then use AI matching to find suitable verified volunteers.">
        <DataTable rows={rows} columns={cols} rowKey={(t) => t.id} onRowClick={(t) => setOpenId(t.id)} selectedKey={openId} />
      </DataState>
      {editing && <TaskDialog task={editing === 'new' ? null : editing} crisisId={crisisId} onClose={() => setEditing(null)} />}
      {open && <TaskSheet task={open} onClose={() => setOpenId(null)} onEdit={() => setEditing(open)} />}
    </Panel>
  );
}

function TaskSheet({ task: t, onClose, onEdit }: { task: VolunteerTask; onClose: () => void; onEdit: () => void }) {
  const asgQ = useQuery({ queryKey: ['ops', 'volunteers', 'assignments', t.id], queryFn: () => api.assignments(t.id) });
  const volQ = useQuery({ queryKey: ['ops', 'volunteers', 'list', 'verified'], queryFn: () => api.list({ verificationStatus: 'verified' }) });
  const [matchOn, setMatchOn] = React.useState(false);
  const matchQ = useQuery({ queryKey: ['ops', 'volunteers', 'match', t.id], queryFn: () => api.match(t.id), enabled: matchOn, retry: false });
  const [manual, setManual] = React.useState('');
  const [statusDlg, setStatusDlg] = React.useState<VolunteerTaskStatus | null>(null);
  const [hours, setHours] = React.useState('');
  const [completing, setCompleting] = React.useState<string | null>(null);
  const [deleting, setDeleting] = React.useState(false);

  const approve = useOpsMutation((v: { recId: string; volunteerId: string }) => api.approveMatch(v.recId, v.volunteerId), { success: 'Match approved — offer sent to volunteer' });
  const offer = useOpsMutation((volunteerId: string) => api.offer(t.id, volunteerId), { success: 'Task offered to volunteer', onSuccess: () => setManual('') });
  const setStatus = useOpsMutation((v: { s: VolunteerTaskStatus; h?: number }) => api.setTaskStatus(t.id, v.s, v.h), { success: (_, v) => `Task marked ${humanize(v.s)}`, onSuccess: () => setStatusDlg(null) });
  const complete = useOpsMutation((v: { id: string; h: number }) => api.completeAssignment(v.id, v.h), { success: 'Assignment completed', onSuccess: () => setCompleting(null) });
  const del = useOpsMutation(() => api.deleteTask(t.id), { success: 'Task deleted', onSuccess: onClose });

  const asg = asgQ.data ?? [];
  const assignedIds = new Set(asg.filter((a) => a.status !== 'declined').map((a) => a.volunteerId));
  const terminal = t.status === 'completed' || t.status === 'cancelled';
  const m = matchQ.data;

  return (
    <DetailSheet open onOpenChange={(o) => !o && onClose()} title={t.title} description={[t.location?.address, t.location?.district].filter(Boolean).join(' · ')}>
      <div className="flex flex-wrap items-center gap-2">
        <Pill value={t.status} />
        {t.requiredSkill && <Pill tone="indigo" label={t.requiredSkill} />}
        <div className="ml-auto flex flex-wrap gap-1.5">
          {!terminal && (
            <>
              <Button size="sm" variant="outline" onClick={onEdit}>
                Edit
              </Button>
              {t.status !== 'in_progress' && (
                <Button size="sm" variant="outline" onClick={() => setStatusDlg('in_progress')}>
                  Start
                </Button>
              )}
              <Button size="sm" variant="outline" onClick={() => setStatusDlg('completed')}>
                Complete
              </Button>
              <Button size="sm" variant="ghost" onClick={() => setStatusDlg('cancelled')}>
                Cancel
              </Button>
            </>
          )}
          <Button size="sm" variant="destructive" onClick={() => setDeleting(true)}>
            Delete
          </Button>
        </div>
      </div>
      <p className="whitespace-pre-line text-sm">{t.description}</p>
      <KV
        items={[
          ['Volunteers needed', t.volunteersNeeded],
          ['Starts', fmtDate(t.startsAtUtc)],
          ['Ends', fmtDate(t.endsAtUtc)],
          ['Completed', fmtDate(t.completedAt)],
        ]}
      />

      <div className="space-y-2">
        <SectionTitle>Assignments</SectionTitle>
        <DataState query={asgQ} empty={!asg.length} emptyTitle="Nobody offered yet" rows={2}>
          <ul className="divide-y divide-border rounded-lg border border-border">
            {asg.map((a) => (
              <li key={a.id} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2 text-xs">
                <div>
                  <p className="font-medium">{a.volunteerName}</p>
                  <p className="text-[11px] text-muted-foreground">
                    Offered {fmtDate(a.offeredAtUtc)}
                    {a.matchScore != null ? ` · match ${Math.round(a.matchScore)}` : ''}
                    {a.hoursWorked != null ? ` · ${a.hoursWorked}h` : ''}
                  </p>
                </div>
                <div className="flex items-center gap-1.5">
                  <Pill value={a.status} />
                  {a.status === 'accepted' && (
                    <Button size="xs" variant="outline" onClick={() => (setCompleting(a.id), setHours(''))}>
                      Complete
                    </Button>
                  )}
                </div>
              </li>
            ))}
          </ul>
        </DataState>
      </div>

      {!terminal && (
        <div className="space-y-2 rounded-xl border border-border p-3">
          <SectionTitle
            actions={
              <Button size="xs" variant="outline" className="gap-1" onClick={() => (matchOn ? matchQ.refetch() : setMatchOn(true))} disabled={matchQ.isFetching}>
                <Sparkles className="size-3 text-[var(--brand-orange)]" /> {matchOn ? 'Re-run' : 'Find matches'}
              </Button>
            }
          >
            AI volunteer matching
          </SectionTitle>
          {matchOn && (
            <DataState query={matchQ} empty={!m?.matches.length} emptyTitle="No eligible volunteers" emptyText="No verified, available volunteer meets the skill, distance and schedule constraints." rows={2}>
              {m && (
                <ul className="divide-y divide-border">
                  {m.matches.map((x) => (
                    <li key={x.volunteerId} className="flex flex-wrap items-center justify-between gap-2 py-2 text-xs">
                      <div className="min-w-0">
                        <p className="font-medium">
                          {x.volunteerName} <span className="text-muted-foreground">· skill {Math.round(x.skillMatch)}% · {x.distance.toFixed(1)} km</span>
                        </p>
                        {x.matchedReasons?.length > 0 && <p className="text-[11px] text-muted-foreground">{x.matchedReasons.join(' · ')}</p>}
                      </div>
                      <Button
                        size="xs"
                        className="bg-[var(--navy)] text-white"
                        disabled={approve.isPending || assignedIds.has(x.volunteerId) || m.status !== 'pending'}
                        onClick={() => approve.mutate({ recId: m.recommendationId, volunteerId: x.volunteerId })}
                      >
                        {assignedIds.has(x.volunteerId) ? 'Offered' : 'Approve & offer'}
                      </Button>
                    </li>
                  ))}
                </ul>
              )}
            </DataState>
          )}
          <div className="flex items-end gap-2 pt-1">
            <Field label="Or offer manually" htmlFor="manual-vol" className="flex-1">
              <NativeSelect
                id="manual-vol"
                className="w-full"
                value={manual}
                onChange={setManual}
                placeholder="Select a verified volunteer…"
                options={(volQ.data ?? []).filter((v) => !assignedIds.has(v.id)).map((v) => ({ value: v.id, label: `${v.name} · ${humanize(v.status)}${v.skills.length ? ` · ${v.skills.slice(0, 2).join(', ')}` : ''}` }))}
              />
            </Field>
            <Button size="sm" variant="outline" disabled={!manual || offer.isPending} onClick={() => offer.mutate(manual)}>
              Offer
            </Button>
          </div>
        </div>
      )}

      <FormDialog
        open={!!statusDlg}
        onOpenChange={(o) => !o && setStatusDlg(null)}
        title={statusDlg ? `Mark task ${humanize(statusDlg)}` : ''}
        submitLabel="Update"
        destructive={statusDlg === 'cancelled'}
        pending={setStatus.isPending}
        onSubmit={() => statusDlg && setStatus.mutate({ s: statusDlg, h: statusDlg === 'completed' && hours ? Number(hours) : undefined })}
      >
        {statusDlg === 'completed' ? (
          <Field label="Hours worked" htmlFor="task-hours">
            <TextInput id="task-hours" type="number" min={0} max={240} step="0.5" value={hours} onChange={(e) => setHours(e.target.value)} />
          </Field>
        ) : (
          <p className="text-xs text-muted-foreground">{statusDlg === 'cancelled' ? 'Outstanding offers will be withdrawn.' : 'Volunteers on this task will see it as in progress.'}</p>
        )}
      </FormDialog>
      <FormDialog open={!!completing} onOpenChange={(o) => !o && setCompleting(null)} title="Complete assignment" submitLabel="Complete" pending={complete.isPending} onSubmit={() => completing && complete.mutate({ id: completing, h: Number(hours) || 0 })}>
        <Field label="Hours worked *" htmlFor="asg-hours">
          <TextInput id="asg-hours" type="number" min={0} max={240} step="0.5" required value={hours} onChange={(e) => setHours(e.target.value)} />
        </Field>
      </FormDialog>
      <ConfirmDialog open={deleting} onOpenChange={setDeleting} title="Delete this task?" description="This cannot be undone." confirmLabel="Delete" destructive pending={del.isPending} onConfirm={() => del.mutate(undefined)} />
    </DetailSheet>
  );
}

const toLocal = (iso?: string | null) => {
  if (!iso) return '';
  const d = new Date(iso);
  return Number.isNaN(d.getTime()) ? '' : new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
};

function TaskDialog({ task, crisisId, onClose }: { task: VolunteerTask | null; crisisId: string; onClose: () => void }) {
  const [f, setF] = React.useState({
    title: task?.title ?? '',
    description: task?.description ?? '',
    address: task?.location?.address ?? '',
    district: task?.location?.district ?? '',
    lat: task ? String(task.location?.lat ?? '') : '',
    lng: task ? String(task.location?.lng ?? '') : '',
    skill: task?.requiredSkill ?? '',
    needed: String(task?.volunteersNeeded ?? 1),
    starts: toLocal(task?.startsAtUtc),
    ends: toLocal(task?.endsAtUtc),
    crisisEventId: task?.crisisEventId ?? crisisId,
  });
  const location = { lat: Number(f.lat), lng: Number(f.lng), address: f.address.trim() || undefined, district: f.district.trim() || undefined };
  const common = {
    title: f.title.trim(),
    description: f.description.trim(),
    location,
    requiredSkillName: f.skill.trim() || undefined,
    volunteersNeeded: Number(f.needed),
    startsAtUtc: localToIso(f.starts),
    endsAtUtc: localToIso(f.ends),
  };
  const m = useOpsMutation(() => (task ? api.updateTask(task.id, common) : api.createTask({ ...common, crisisEventId: f.crisisEventId || undefined })), {
    success: task ? 'Task updated' : 'Task created',
    onSuccess: onClose,
  });
  return (
    <FormDialog open wide onOpenChange={(o) => !o && onClose()} title={task ? 'Edit task' : 'New field task'} pending={m.isPending} onSubmit={() => m.mutate(undefined)}>
      <div className="grid gap-3 sm:grid-cols-2">
        <Field label="Title *" htmlFor="vt-title" className="sm:col-span-2">
          <TextInput id="vt-title" required maxLength={200} value={f.title} onChange={(e) => setF({ ...f, title: e.target.value })} />
        </Field>
        <Field label="Description *" htmlFor="vt-desc" className="sm:col-span-2">
          <TextArea id="vt-desc" required maxLength={2000} value={f.description} onChange={(e) => setF({ ...f, description: e.target.value })} />
        </Field>
        {!task && (
          <Field label="Crisis event" htmlFor="vt-crisis">
            <CrisisPicker id="vt-crisis" value={f.crisisEventId} onChange={(v) => setF({ ...f, crisisEventId: v })} />
          </Field>
        )}
        <Field label="Required skill" htmlFor="vt-skill">
          <TextInput id="vt-skill" maxLength={120} value={f.skill} onChange={(e) => setF({ ...f, skill: e.target.value })} placeholder="First aid, driving…" />
        </Field>
        <Field label="Address" htmlFor="vt-addr">
          <TextInput id="vt-addr" maxLength={500} value={f.address} onChange={(e) => setF({ ...f, address: e.target.value })} />
        </Field>
        <Field label="District" htmlFor="vt-dist">
          <TextInput id="vt-dist" maxLength={100} value={f.district} onChange={(e) => setF({ ...f, district: e.target.value })} />
        </Field>
        <Field label="Latitude *" htmlFor="vt-lat">
          <TextInput id="vt-lat" type="number" step="any" min={-90} max={90} required value={f.lat} onChange={(e) => setF({ ...f, lat: e.target.value })} />
        </Field>
        <Field label="Longitude *" htmlFor="vt-lng">
          <TextInput id="vt-lng" type="number" step="any" min={-180} max={180} required value={f.lng} onChange={(e) => setF({ ...f, lng: e.target.value })} />
        </Field>
        <Field label="Volunteers needed *" htmlFor="vt-needed">
          <TextInput id="vt-needed" type="number" min={1} max={100} required value={f.needed} onChange={(e) => setF({ ...f, needed: e.target.value })} />
        </Field>
        <Field label="Starts" htmlFor="vt-start">
          <TextInput id="vt-start" type="datetime-local" value={f.starts} onChange={(e) => setF({ ...f, starts: e.target.value })} />
        </Field>
        <Field label="Ends" htmlFor="vt-end">
          <TextInput id="vt-end" type="datetime-local" value={f.ends} onChange={(e) => setF({ ...f, ends: e.target.value })} />
        </Field>
      </div>
    </FormDialog>
  );
}

function MobilizeTab({ crisisId, skills }: { crisisId: string; skills: string[] }) {
  const [f, setF] = React.useState({ subject: '', message: '', skill: '', crisisEventId: crisisId, language: 'en', channels: ['push'] as CommunicationType[] });
  const m = useOpsMutation(
    () => api.mobilize({ subject: f.subject.trim() || undefined, message: f.message.trim(), channels: f.channels, skill: f.skill || undefined, crisisEventId: f.crisisEventId || undefined, language: f.language }),
    {
      success: (r) => `Mobilisation sent to ${fmtNum(r?.recipientCount ?? 0)} volunteer(s)`,
      onSuccess: () => setF((x) => ({ ...x, subject: '', message: '' })),
    },
  );
  const toggle = (c: CommunicationType) => setF((x) => ({ ...x, channels: x.channels.includes(c) ? x.channels.filter((y) => y !== c) : [...x.channels, c] }));
  return (
    <Panel title="Mobilise volunteers" description="Send a call-out to verified volunteers, optionally filtered by skill">
      <form
        className="grid max-w-2xl gap-3"
        onSubmit={(e) => {
          e.preventDefault();
          if (f.message.trim() && f.channels.length) m.mutate(undefined);
        }}
      >
        <div className="grid gap-3 sm:grid-cols-3">
          <Field label="Crisis event" htmlFor="mb-crisis">
            <CrisisPicker id="mb-crisis" allowAll value={f.crisisEventId} onChange={(v) => setF({ ...f, crisisEventId: v })} />
          </Field>
          <Field label="Skill filter" htmlFor="mb-skill">
            <NativeSelect id="mb-skill" className="w-full" value={f.skill} onChange={(v) => setF({ ...f, skill: v })} placeholder="All verified volunteers" options={skills.map((s) => ({ value: s, label: s }))} />
          </Field>
          <Field label="Language" htmlFor="mb-lang">
            <NativeSelect id="mb-lang" className="w-full" value={f.language} onChange={(v) => setF({ ...f, language: v })} options={[{ value: 'en', label: 'English' }, { value: 'si', label: 'Sinhala' }, { value: 'ta', label: 'Tamil' }]} />
          </Field>
        </div>
        <Field label="Subject" htmlFor="mb-subject">
          <TextInput id="mb-subject" maxLength={200} value={f.subject} onChange={(e) => setF({ ...f, subject: e.target.value })} />
        </Field>
        <Field label="Message *" htmlFor="mb-msg">
          <TextArea id="mb-msg" required maxLength={2000} value={f.message} onChange={(e) => setF({ ...f, message: e.target.value })} className="min-h-28" />
        </Field>
        <fieldset className="flex flex-wrap items-center gap-3 text-xs">
          <legend className="mb-1 text-xs font-medium">Channels *</legend>
          {(['push', 'sms', 'email'] as CommunicationType[]).map((c) => (
            <label key={c} className="flex items-center gap-1.5">
              <input type="checkbox" checked={f.channels.includes(c)} onChange={() => toggle(c)} className="accent-[var(--brand-orange)]" /> {c.toUpperCase()}
            </label>
          ))}
        </fieldset>
        <div>
          <PrimaryButton type="submit" disabled={m.isPending || !f.channels.length}>
            <Megaphone className="size-3.5" /> Send call-out
          </PrimaryButton>
        </div>
      </form>
    </Panel>
  );
}
