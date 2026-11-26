// Display metadata for backend enums used in the user portal.
// Labels and stages mirror backend/ReliefHub.Domain/Enums (RequestStatus, VolunteerTaskStatus …).

import {
  Apple,
  Bus,
  Droplets,
  GraduationCap,
  HeartPulse,
  Home,
  MoreHorizontal,
  Shirt,
  Smile,
  Sparkles,
  type LucideIcon,
} from 'lucide-react';
import type {
  AssignmentStatus,
  RequestCategory,
  RequestPriority,
  RequestStatus,
  ShelterStatus,
  TaskStatus,
  VerificationStatus,
  VolunteerRestriction,
  VolunteerStatus,
} from '@/lib/api/user-portal';

export type Tone = 'neutral' | 'info' | 'progress' | 'success' | 'warning' | 'danger';

/** Visual tones, all derived from the ReliefHub palette (navy, orange, red, teal, amber). */
export const TONE_CLASSES: Record<Tone, { badge: string; dot: string }> = {
  neutral: { badge: 'bg-[var(--navy)]/[0.06] text-[var(--navy)]/75 ring-[var(--navy)]/10', dot: 'bg-[var(--navy)]/45' },
  info: { badge: 'bg-[var(--navy)]/[0.07] text-[var(--navy)] ring-[var(--navy)]/15', dot: 'bg-[var(--navy)]' },
  progress: {
    badge: 'bg-[var(--brand-orange)]/10 text-[#B44C08] ring-[var(--brand-orange)]/25',
    dot: 'bg-[var(--brand-orange)]',
  },
  success: {
    badge: 'bg-[var(--priority-low)]/12 text-[#1F7360] ring-[var(--priority-low)]/25',
    dot: 'bg-[var(--priority-low)]',
  },
  warning: {
    badge: 'bg-[var(--priority-medium)]/15 text-[#8A5A00] ring-[var(--priority-medium)]/30',
    dot: 'bg-[var(--priority-medium)]',
  },
  danger: { badge: 'bg-[var(--brand-red)]/10 text-[#B81818] ring-[var(--brand-red)]/25', dot: 'bg-[var(--brand-red)]' },
};

/* ─── Request status ─────────────────────────────────────────────────────── */

/** The five-step journey shown in the tracker. */
export const REQUEST_STAGES = ['Submitted', 'Under review', 'Approved', 'In progress', 'Completed'] as const;

export const REQUEST_STATUS: Record<
  RequestStatus,
  { label: string; tone: Tone; stage: number; live: boolean; hint: string }
> = {
  submitted: {
    label: 'Submitted',
    tone: 'info',
    stage: 0,
    live: true,
    hint: 'Your request has been received and is waiting for review.',
  },
  underreview: {
    label: 'Under review',
    tone: 'progress',
    stage: 1,
    live: true,
    hint: 'A case manager is reviewing your request.',
  },
  verified: { label: 'Verified', tone: 'progress', stage: 1, live: true, hint: 'Your details have been verified.' },
  escalated: {
    label: 'Escalated',
    tone: 'warning',
    stage: 1,
    live: true,
    hint: 'Your request has been escalated for urgent attention.',
  },
  approved: {
    label: 'Approved',
    tone: 'progress',
    stage: 2,
    live: true,
    hint: 'Assistance has been approved for your request.',
  },
  allocated: {
    label: 'Resources allocated',
    tone: 'progress',
    stage: 2,
    live: true,
    hint: 'Supplies or services have been allocated to you.',
  },
  dispatched: { label: 'Dispatched', tone: 'progress', stage: 3, live: true, hint: 'Help is on the way.' },
  delivered: { label: 'Delivered', tone: 'success', stage: 4, live: false, hint: 'Assistance has been delivered.' },
  closed: { label: 'Closed', tone: 'neutral', stage: 4, live: false, hint: 'This request is closed.' },
  rejected: { label: 'Rejected', tone: 'danger', stage: -1, live: false, hint: 'This request could not be supported.' },
  merged: {
    label: 'Merged',
    tone: 'neutral',
    stage: -1,
    live: false,
    hint: 'Combined with another request for the same need.',
  },
};

export const statusMeta = (s: string) =>
  REQUEST_STATUS[s as RequestStatus] ?? { label: s, tone: 'neutral' as Tone, stage: 0, live: false, hint: '' };

export const isActiveRequest = (s: RequestStatus) => REQUEST_STATUS[s]?.live ?? false;
export const isResolvedRequest = (s: RequestStatus) => s === 'delivered' || s === 'closed';

/* ─── Categories & priority ─────────────────────────────────────────────── */

export const CATEGORY: Record<RequestCategory, { label: string; icon: LucideIcon; hint: string }> = {
  food: { label: 'Food', icon: Apple, hint: 'Meals, dry rations' },
  water: { label: 'Water', icon: Droplets, hint: 'Drinking water' },
  shelter: { label: 'Shelter', icon: Home, hint: 'Safe place to stay' },
  medical: { label: 'Medical', icon: HeartPulse, hint: 'Care, medicines' },
  clothing: { label: 'Clothing', icon: Shirt, hint: 'Clothes, bedding' },
  sanitation: { label: 'Sanitation', icon: Sparkles, hint: 'Hygiene, toilets' },
  education: { label: 'Education', icon: GraduationCap, hint: 'School supplies' },
  psychosocial: { label: 'Psychosocial', icon: Smile, hint: 'Emotional support' },
  transport: { label: 'Transport', icon: Bus, hint: 'Evacuation, travel' },
  other: { label: 'Other', icon: MoreHorizontal, hint: 'Something else' },
};

export const PRIORITY: Record<RequestPriority, { label: string; tone: Tone; hint: string }> = {
  low: { label: 'Low', tone: 'neutral', hint: 'Can wait a few days' },
  medium: { label: 'Medium', tone: 'info', hint: 'Needed within a day or two' },
  high: { label: 'High', tone: 'warning', hint: 'Needed today' },
  critical: { label: 'Critical', tone: 'danger', hint: 'Life or safety at risk' },
};

/* ─── Volunteering & shelters ───────────────────────────────────────────── */

export const TASK_STATUS: Record<TaskStatus, { label: string; tone: Tone }> = {
  assigned: { label: 'Offered to you', tone: 'warning' },
  accepted: { label: 'Accepted', tone: 'info' },
  in_progress: { label: 'In progress', tone: 'progress' },
  completed: { label: 'Completed', tone: 'success' },
  cancelled: { label: 'Cancelled', tone: 'neutral' },
};

export const VOLUNTEER_STATUS: Record<VolunteerStatus, { label: string; tone: Tone }> = {
  available: { label: 'Available', tone: 'success' },
  on_task: { label: 'On a task', tone: 'progress' },
  unavailable: { label: 'Unavailable', tone: 'neutral' },
};

export const VERIFICATION: Record<VerificationStatus, { label: string; tone: Tone; hint: string }> = {
  pending: {
    label: 'Verification pending',
    tone: 'warning',
    hint: 'A volunteer coordinator will review your registration.',
  },
  verified: { label: 'Verified volunteer', tone: 'success', hint: 'You can be matched to field tasks.' },
  rejected: { label: 'Not approved', tone: 'danger', hint: 'Contact a volunteer coordinator for details.' },
};

export const ASSIGNMENT_STATUS: Record<AssignmentStatus, { label: string; tone: Tone }> = {
  offered: { label: 'Invitation', tone: 'warning' },
  accepted: { label: 'Active', tone: 'progress' },
  completed: { label: 'Completed', tone: 'success' },
  declined: { label: 'Declined', tone: 'neutral' },
  no_show: { label: 'Missed', tone: 'danger' },
};

/** Why a volunteer can't take on new work right now (from the API's `restriction`). */
export const RESTRICTION: Record<Exclude<VolunteerRestriction, null>, { title: string; body: string }> = {
  offline: {
    title: "You're currently offline",
    body: 'Go online to accept new opportunities and invitations. You can still browse and review them.',
  },
  pending_verification: {
    title: 'Verification pending',
    body: 'A volunteer coordinator is reviewing your registration. You can accept opportunities once you are verified.',
  },
  rejected: {
    title: 'Application not approved',
    body: 'Your volunteer application was not approved. Contact a volunteer coordinator for details.',
  },
};

export const SHELTER_STATUS: Record<ShelterStatus, { label: string; tone: Tone }> = {
  open: { label: 'Open', tone: 'success' },
  full: { label: 'Full', tone: 'danger' },
  closed: { label: 'Closed', tone: 'neutral' },
  planned: { label: 'Planned', tone: 'info' },
};

/* ─── Formatting ────────────────────────────────────────────────────────── */

const rtf = new Intl.RelativeTimeFormat('en', { numeric: 'auto' });

export function timeAgo(iso: string, now = Date.now()) {
  const diff = (new Date(iso).getTime() - now) / 1000;
  const abs = Math.abs(diff);
  if (abs < 60) return 'just now';
  if (abs < 3600) return rtf.format(Math.round(diff / 60), 'minute');
  if (abs < 86400) return rtf.format(Math.round(diff / 3600), 'hour');
  if (abs < 86400 * 30) return rtf.format(Math.round(diff / 86400), 'day');
  return formatDate(iso);
}

export const formatDate = (iso: string) =>
  new Date(iso).toLocaleDateString('en-GB', { day: 'numeric', month: 'short', year: 'numeric' });

export const formatDateTime = (iso: string) =>
  new Date(iso).toLocaleString('en-GB', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });

export const DAYS = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];

export const initials = (name: string) =>
  name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((p) => p[0]!.toUpperCase())
    .join('');
