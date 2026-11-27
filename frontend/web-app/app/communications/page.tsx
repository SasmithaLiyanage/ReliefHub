'use client';

// Communication — emergency broadcasts, message log and public announcements.
// GET /api/communications (+/templates), POST /api/communications/broadcast,
// GET/POST/PUT/DELETE /api/announcements, POST /api/announcements/{id}/publish.

import * as React from 'react';
import { useQuery } from '@tanstack/react-query';
import { CheckCheck, Megaphone, MessageSquare, Radio, Send, TriangleAlert, Users } from 'lucide-react';
import { AppShell } from '@/components/layout/app-shell';
import { Button } from '@/components/ui/button';
import { useAuth } from '@/lib/auth';
import { allows } from '@/lib/ops/permissions';
import { comms } from '@/lib/ops/api';
import type { Announcement, Communication, CommunicationType, Severity } from '@/lib/ops/types';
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
  StatGrid,
  StatTile,
  TextArea,
  TextInput,
  fmtDate,
  fmtNum,
  humanize,
  opts,
  useOpsMutation,
  type Column,
} from '@/components/ops/kit';

const SEVERITIES: Severity[] = ['low', 'medium', 'high', 'critical'];
const CHANNELS: CommunicationType[] = ['push', 'sms', 'email'];
const LANGS = [
  { value: 'en', label: 'English' },
  { value: 'si', label: 'Sinhala' },
  { value: 'ta', label: 'Tamil' },
];

export default function CommunicationsPage() {
  const { user } = useAuth();
  const canManage = allows(user?.role, 'manageCommunications');
  const canBroadcast = allows(user?.role, 'sendBroadcast');
  const canPublish = allows(user?.role, 'approveCritical');
  const { crisisId } = useCrisisScope();

  const [type, setType] = React.useState('all');
  const [status, setStatus] = React.useState('all');
  const [search, setSearch] = React.useState('');
  const [openMsg, setOpenMsg] = React.useState<Communication | null>(null);

  const params = { crisisEventId: crisisId || undefined, type: type === 'all' ? undefined : (type as CommunicationType), status: status === 'all' ? undefined : (status as Communication['status']), search: search.trim() || undefined };
  const logQ = useQuery({ queryKey: ['ops', 'comms', 'log', params], queryFn: () => comms.list(params), enabled: canManage });
  const annQ = useQuery({ queryKey: ['ops', 'comms', 'announcements', crisisId], queryFn: () => comms.announcements({ crisisEventId: crisisId || undefined }) });

  const log = logQ.data ?? [];
  const anns = annQ.data ?? [];

  const cols: Column<Communication>[] = [
    { key: 'd', header: 'Sent', cell: (c) => <span className="whitespace-nowrap text-muted-foreground">{fmtDate(c.sentAt)}</span> },
    { key: 'ch', header: 'Channel', cell: (c) => <Pill tone="indigo" label={c.type.toUpperCase()} /> },
    {
      key: 's',
      header: 'Message',
      cell: (c) => (
        <div className="max-w-md">
          <p className="truncate font-medium">{c.subject || '(no subject)'}</p>
          <p className="truncate text-[11px] text-muted-foreground">{c.body}</p>
        </div>
      ),
    },
    { key: 'l', header: 'Lang', hideSm: true, cell: (c) => c.language.toUpperCase() },
    { key: 'r', header: 'Recipients', cell: (c) => <span className="tabular-nums">{fmtNum(c.recipientCount)}</span> },
    {
      key: 'del',
      header: 'Delivered',
      hideSm: true,
      cell: (c) => (
        <span className="tabular-nums">
          {fmtNum(c.deliveredCount)}
          {c.failedCount > 0 && <span className="text-[var(--priority-critical)]"> · {fmtNum(c.failedCount)} failed</span>}
        </span>
      ),
    },
    { key: 'st', header: 'Status', cell: (c) => (c.isDuplicateSuppressed ? <Pill tone="gray" label="Suppressed duplicate" /> : <Pill value={c.status} />) },
  ];

  return (
    <AppShell>
      <OpsPage>
        <PageHeader icon={MessageSquare} title="Communication" subtitle="Emergency broadcasts, delivery tracking and public announcements" />

        {canManage ? (
          <StatGrid>
            <StatTile label="Messages" icon={MessageSquare} value={fmtNum(log.length)} loading={logQ.isLoading} hint="in current filter" />
            <StatTile label="Recipients" icon={Users} tone="blue" value={fmtNum(log.reduce((s, c) => s + c.recipientCount, 0))} loading={logQ.isLoading} />
            <StatTile label="Delivered" icon={CheckCheck} tone="green" value={fmtNum(log.reduce((s, c) => s + c.deliveredCount, 0))} loading={logQ.isLoading} />
            <StatTile label="Failed" icon={TriangleAlert} tone="red" value={fmtNum(log.reduce((s, c) => s + c.failedCount, 0))} loading={logQ.isLoading} />
            <StatTile label="Announcements live" icon={Radio} tone="orange" value={fmtNum(anns.filter((a) => a.isPublished).length)} loading={annQ.isLoading} />
            <StatTile label="Drafts" icon={Megaphone} tone="amber" value={fmtNum(anns.filter((a) => !a.isPublished).length)} loading={annQ.isLoading} />
          </StatGrid>
        ) : (
          <NoAccess what="The message log and broadcasts require the Emergency Coordinator or System Admin role." />
        )}

        {canManage && (
          <div className="grid grid-cols-1 gap-5 xl:grid-cols-[440px_minmax(0,1fr)]">
            <BroadcastComposer canBroadcast={canBroadcast} crisisId={crisisId} />
            <Panel
              title="Message log"
              actions={
                <FilterBar>
                  <SearchInput value={search} onChange={setSearch} placeholder="Search messages…" className="sm:w-44" />
                  <NativeSelect ariaLabel="Channel" value={type} onChange={setType} options={opts(CHANNELS, 'All channels')} />
                  <NativeSelect ariaLabel="Status" value={status} onChange={setStatus} options={opts(['sent', 'failed', 'retrying', 'draft'], 'All statuses')} />
                </FilterBar>
              }
              bodyClassName="p-3"
            >
              <DataState query={logQ} empty={!log.length} emptyTitle="No messages sent" emptyText="Broadcasts and volunteer call-outs are logged here with delivery results.">
                <DataTable rows={log} columns={cols} rowKey={(c) => c.id} onRowClick={setOpenMsg} dense />
              </DataState>
            </Panel>
          </div>
        )}

        <AnnouncementsPanel q={annQ} canManage={canManage} canPublish={canPublish} crisisId={crisisId} />
      </OpsPage>

      <DetailSheet open={!!openMsg} onOpenChange={(o) => !o && setOpenMsg(null)} title={openMsg?.subject || 'Message'} description={openMsg ? `${openMsg.type.toUpperCase()} · ${fmtDate(openMsg.sentAt)}` : undefined}>
        {openMsg && (
          <>
            <KV
              cols={3}
              items={[
                ['Recipients', fmtNum(openMsg.recipientCount)],
                ['Delivered', fmtNum(openMsg.deliveredCount)],
                ['Failed', fmtNum(openMsg.failedCount)],
                ['Status', <Pill key="s" value={openMsg.status} />],
                ['Language', openMsg.language.toUpperCase()],
                ['Duplicate suppressed', openMsg.isDuplicateSuppressed ? 'Yes' : 'No'],
              ]}
            />
            <p className="whitespace-pre-wrap rounded-lg bg-[var(--surface)] p-3 text-sm dark:bg-background">{openMsg.body}</p>
          </>
        )}
      </DetailSheet>
    </AppShell>
  );
}

function BroadcastComposer({ canBroadcast, crisisId }: { canBroadcast: boolean; crisisId: string }) {
  const [f, setF] = React.useState({ templateId: '', subject: '', body: '', severity: 'high' as Severity, language: 'en', channels: ['push', 'sms'] as CommunicationType[] });
  // null = follow the crisis selected in the top bar
  const [crisisOverride, setCrisisOverride] = React.useState<string | null>(null);
  const crisisEventId = crisisOverride ?? crisisId;
  const [confirm, setConfirm] = React.useState(false);
  const tplQ = useQuery({ queryKey: ['ops', 'comms', 'templates', f.language], queryFn: () => comms.templates(f.language) });
  const send = useOpsMutation(
    () =>
      comms.broadcast({
        subject: f.subject.trim(),
        body: f.body.trim(),
        severity: f.severity,
        channels: f.channels,
        language: f.language,
        crisisEventId: crisisEventId || undefined,
        templateId: f.templateId || undefined,
      }),
    {
      success: (r) => {
        const total = (r ?? []).reduce((s, c) => s + c.recipientCount, 0);
        const suppressed = (r ?? []).some((c) => c.isDuplicateSuppressed);
        return suppressed ? 'Identical broadcast already sent recently — duplicate suppressed' : `Broadcast queued to ${fmtNum(total)} recipient(s)`;
      },
      onSuccess: () => {
        setConfirm(false);
        setF((x) => ({ ...x, templateId: '', subject: '', body: '' }));
      },
    },
  );
  const toggle = (c: CommunicationType) => setF((x) => ({ ...x, channels: x.channels.includes(c) ? x.channels.filter((y) => y !== c) : [...x.channels, c] }));
  const applyTemplate = (id: string) => {
    const t = tplQ.data?.find((x) => x.id === id);
    setF((x) => ({ ...x, templateId: id, subject: t?.subject ?? x.subject, body: t?.body ?? x.body }));
  };

  return (
    <Panel
      title={
        <span className="inline-flex items-center gap-1.5">
          <Megaphone className="size-4 text-[var(--brand-orange)]" /> Emergency broadcast
        </span>
      }
      description="Sent to citizens in the selected crisis area through the chosen channels"
    >
      {!canBroadcast ? (
        <NoAccess what="Only the Emergency Coordinator can send broadcasts." />
      ) : (
        <form
          className="grid gap-3"
          onSubmit={(e) => {
            e.preventDefault();
            if (f.subject.trim() && f.body.trim() && f.channels.length) setConfirm(true);
          }}
        >
          <div className="grid grid-cols-2 gap-3">
            <Field label="Crisis event" htmlFor="bc-crisis" className="col-span-2">
              <CrisisPicker id="bc-crisis" allowAll value={crisisEventId} onChange={setCrisisOverride} />
            </Field>
            <Field label="Language" htmlFor="bc-lang">
              <NativeSelect id="bc-lang" className="w-full" value={f.language} onChange={(v) => setF({ ...f, language: v, templateId: '' })} options={LANGS} />
            </Field>
            <Field label="Severity" htmlFor="bc-sev">
              <NativeSelect id="bc-sev" className="w-full" value={f.severity} onChange={(v) => setF({ ...f, severity: v as Severity })} options={opts(SEVERITIES)} />
            </Field>
            <Field label="Template" htmlFor="bc-tpl" className="col-span-2">
              <NativeSelect id="bc-tpl" className="w-full" value={f.templateId} onChange={applyTemplate} placeholder={tplQ.isLoading ? 'Loading…' : 'No template'} options={(tplQ.data ?? []).map((t) => ({ value: t.id, label: `${t.name} (${t.type.toUpperCase()})` }))} />
            </Field>
          </div>
          <Field label="Subject *" htmlFor="bc-subject">
            <TextInput id="bc-subject" required maxLength={200} value={f.subject} onChange={(e) => setF({ ...f, subject: e.target.value })} />
          </Field>
          <Field label="Message *" htmlFor="bc-body" hint={`${f.body.length} characters${f.channels.includes('sms') && f.body.length > 160 ? ' · SMS will be split into multiple parts' : ''}`}>
            <TextArea id="bc-body" required maxLength={2000} value={f.body} onChange={(e) => setF({ ...f, body: e.target.value })} className="min-h-28" />
          </Field>
          <fieldset className="flex flex-wrap items-center gap-3 text-xs">
            <legend className="mb-1 text-xs font-medium">Channels *</legend>
            {CHANNELS.map((c) => (
              <label key={c} className="flex items-center gap-1.5">
                <input type="checkbox" checked={f.channels.includes(c)} onChange={() => toggle(c)} className="accent-[var(--brand-orange)]" /> {c.toUpperCase()}
              </label>
            ))}
          </fieldset>
          <div>
            <PrimaryButton type="submit" disabled={!f.channels.length}>
              <Send className="size-3.5" /> Review & send
            </PrimaryButton>
          </div>
        </form>
      )}
      <ConfirmDialog
        open={confirm}
        onOpenChange={setConfirm}
        title="Send emergency broadcast?"
        description={`“${f.subject}” will go out by ${f.channels.map((c) => c.toUpperCase()).join(', ')} at ${humanize(f.severity)} severity. This cannot be recalled.`}
        confirmLabel="Send broadcast"
        pending={send.isPending}
        onConfirm={() => send.mutate(undefined)}
      />
    </Panel>
  );
}

function AnnouncementsPanel({ q, canManage, canPublish, crisisId }: { q: ReturnType<typeof useQuery<Announcement[]>>; canManage: boolean; canPublish: boolean; crisisId: string }) {
  const [editing, setEditing] = React.useState<Announcement | 'new' | null>(null);
  const [deleting, setDeleting] = React.useState<Announcement | null>(null);
  const [publishing, setPublishing] = React.useState<Announcement | null>(null);
  const del = useOpsMutation((id: string) => comms.deleteAnnouncement(id), { success: 'Announcement deleted', onSuccess: () => setDeleting(null) });
  const pub = useOpsMutation((id: string) => comms.publishAnnouncement(id), { success: 'Announcement published', onSuccess: () => setPublishing(null) });
  const rows = q.data ?? [];
  return (
    <Panel
      title="Public announcements"
      description="Published announcements appear on the citizen portal"
      actions={
        canManage && (
          <PrimaryButton onClick={() => setEditing('new')}>
            <Megaphone className="size-3.5" /> New announcement
          </PrimaryButton>
        )
      }
      bodyClassName="p-3"
    >
      <DataState query={q} empty={!rows.length} emptyTitle="No announcements" rows={2}>
        <ul className="grid gap-3 md:grid-cols-2">
          {rows.map((a) => (
            <li key={a.id} className="rounded-xl border border-border p-3">
              <div className="flex items-start justify-between gap-2">
                <p className="font-heading text-sm font-semibold">{a.title}</p>
                <div className="flex shrink-0 gap-1">
                  <Pill value={a.severity} />
                  <Pill value={a.isPublished ? 'sent' : 'draft'} label={a.isPublished ? 'Published' : 'Draft'} />
                </div>
              </div>
              <p className="mt-1 line-clamp-3 whitespace-pre-line text-xs text-muted-foreground">{a.message}</p>
              <div className="mt-2 flex flex-wrap items-center justify-between gap-2 text-[11px] text-muted-foreground">
                <span>
                  {a.languages.toUpperCase()} · {a.isPublished ? `published ${fmtDate(a.publishedAtUtc)}` : 'not yet published'}
                </span>
                {canManage && !a.isPublished && (
                  <span className="flex gap-1">
                    <Button size="xs" variant="ghost" onClick={() => setEditing(a)}>
                      Edit
                    </Button>
                    <Button size="xs" variant="ghost" onClick={() => setDeleting(a)}>
                      Delete
                    </Button>
                    {canPublish && (
                      <Button size="xs" variant="outline" onClick={() => setPublishing(a)}>
                        Publish
                      </Button>
                    )}
                  </span>
                )}
              </div>
            </li>
          ))}
        </ul>
      </DataState>
      {editing && <AnnouncementDialog ann={editing === 'new' ? null : editing} crisisId={crisisId} onClose={() => setEditing(null)} />}
      <ConfirmDialog open={!!deleting} onOpenChange={(o) => !o && setDeleting(null)} title="Delete draft announcement?" confirmLabel="Delete" destructive pending={del.isPending} onConfirm={() => deleting && del.mutate(deleting.id)} />
      <ConfirmDialog
        open={!!publishing}
        onOpenChange={(o) => !o && setPublishing(null)}
        title="Publish announcement?"
        description="It becomes visible to citizens immediately and subscribers are notified."
        confirmLabel="Publish"
        pending={pub.isPending}
        onConfirm={() => publishing && pub.mutate(publishing.id)}
      />
    </Panel>
  );
}

function AnnouncementDialog({ ann, crisisId, onClose }: { ann: Announcement | null; crisisId: string; onClose: () => void }) {
  const [f, setF] = React.useState({
    crisisEventId: ann?.crisisEventId ?? crisisId,
    title: ann?.title ?? '',
    message: ann?.message ?? '',
    severity: (ann?.severity ?? 'medium') as Severity,
    languages: (ann?.languages ?? 'en,si,ta').split(',').map((s) => s.trim()).filter(Boolean),
  });
  const body = { title: f.title.trim(), message: f.message.trim(), severity: f.severity, languages: f.languages.join(',') };
  const m = useOpsMutation(() => (ann ? comms.updateAnnouncement(ann.id, body) : comms.createAnnouncement({ ...body, crisisEventId: f.crisisEventId })), {
    success: ann ? 'Announcement updated' : 'Draft announcement created',
    onSuccess: onClose,
  });
  return (
    <FormDialog open wide onOpenChange={(o) => !o && onClose()} title={ann ? 'Edit announcement' : 'New announcement'} pending={m.isPending} onSubmit={() => (ann || f.crisisEventId) && f.languages.length && m.mutate(undefined)}>
      <div className="grid gap-3 sm:grid-cols-2">
        {!ann && (
          <Field label="Crisis event *" htmlFor="an-crisis">
            <CrisisPicker id="an-crisis" value={f.crisisEventId} onChange={(v) => setF({ ...f, crisisEventId: v })} />
          </Field>
        )}
        <Field label="Severity" htmlFor="an-sev">
          <NativeSelect id="an-sev" className="w-full" value={f.severity} onChange={(v) => setF({ ...f, severity: v as Severity })} options={opts(SEVERITIES)} />
        </Field>
      </div>
      <Field label="Title *" htmlFor="an-title">
        <TextInput id="an-title" required maxLength={200} value={f.title} onChange={(e) => setF({ ...f, title: e.target.value })} />
      </Field>
      <Field label="Message *" htmlFor="an-msg">
        <TextArea id="an-msg" required maxLength={4000} value={f.message} onChange={(e) => setF({ ...f, message: e.target.value })} className="min-h-28" />
      </Field>
      <fieldset className="flex flex-wrap items-center gap-3 text-xs">
        <legend className="mb-1 text-xs font-medium">Languages *</legend>
        {LANGS.map((l) => (
          <label key={l.value} className="flex items-center gap-1.5">
            <input
              type="checkbox"
              checked={f.languages.includes(l.value)}
              onChange={() => setF((x) => ({ ...x, languages: x.languages.includes(l.value) ? x.languages.filter((y) => y !== l.value) : [...x.languages, l.value] }))}
              className="accent-[var(--brand-orange)]"
            />
            {l.label}
          </label>
        ))}
      </fieldset>
    </FormDialog>
  );
}
