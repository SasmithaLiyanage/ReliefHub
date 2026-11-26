// ============================================================
// ReliefHub — Authentication Session Client
// Connects to Next.js route handlers (/api/auth/*) with httpOnly cookies
// ============================================================

import type { User, UserRole } from '@/types';

export class AuthError extends Error {
  constructor(
    message: string,
    public readonly status: number | null,
    public readonly fieldErrors: Partial<Record<'email' | 'password', string>> = {},
  ) {
    super(message);
    this.name = 'AuthError';
  }
}

/** "EmergencyCoordinator" → "emergency_coordinator" */
export function mapApiRole(role?: string): UserRole | null {
  if (!role) return null;
  const id = role.replace(/([a-z0-9])([A-Z])/g, '$1_$2').toLowerCase();
  const known: UserRole[] = [
    'citizen',
    'emergency_coordinator',
    'case_manager',
    'resource_manager',
    'shelter_admin',
    'volunteer_coordinator',
    'donor_officer',
    'partner_officer',
    'system_admin',
  ];
  return (known as string[]).includes(id) ? (id as UserRole) : null;
}

const STORAGE_KEY = 'reliefhub_user';

export function readStoredUser(): User | null {
  if (typeof window === 'undefined') return null;
  try {
    const raw = localStorage.getItem(STORAGE_KEY) ?? sessionStorage.getItem(STORAGE_KEY);
    return raw ? (JSON.parse(raw) as User) : null;
  } catch {
    return null;
  }
}

export function saveStoredUser(user: User | null, remember = true) {
  if (typeof window === 'undefined') return;
  if (!user) {
    localStorage.removeItem(STORAGE_KEY);
    sessionStorage.removeItem(STORAGE_KEY);
  } else {
    const s = remember ? localStorage : sessionStorage;
    s.setItem(STORAGE_KEY, JSON.stringify(user));
  }
}

/** Authenticate via /api/auth/login Next route handler */
export async function loginWithPassword(email: string, password: string, remember = true): Promise<User> {
  let res: Response;
  try {
    res = await fetch('/api/auth/login', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email: email.trim(), password }),
    });
  } catch {
    throw new AuthError("We couldn't reach the ReliefHub server. Check your connection and try again.", null);
  }

  const data = await res.json().catch(() => null);

  if (!res.ok) {
    const detail = data?.detail || data?.title;
    const fieldErrors: Record<string, string> = {};
    if (data?.errors && typeof data.errors === 'object') {
      for (const [key, msgs] of Object.entries(data.errors as Record<string, string[]>)) {
        const k = key.toLowerCase();
        if (k === 'email' || k === 'password') fieldErrors[k] = msgs?.[0];
      }
    }
    if (res.status === 401) {
      throw new AuthError('Incorrect email or password. Please try again.', 401);
    }
    throw new AuthError(detail || 'Authentication failed', res.status, fieldErrors);
  }

  const user = data.user as User;
  saveStoredUser(user, remember);
  return user;
}

/** Check current session against /api/auth/me */
export async function fetchCurrentUser(): Promise<User | null> {
  try {
    const res = await fetch('/api/auth/me');
    if (!res.ok) {
      saveStoredUser(null);
      return null;
    }
    const data = await res.json();
    const user = data.user as User;
    saveStoredUser(user, true);
    return user;
  } catch {
    return readStoredUser();
  }
}

/** Log out and clear cookies + storage */
export async function endSession(): Promise<void> {
  saveStoredUser(null);
  try {
    await fetch('/api/auth/logout', { method: 'POST' });
  } catch {
    // Ignore error
  }
}
