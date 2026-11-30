// ============================================================
// ReliefHub — Real authentication against the ASP.NET API
// POST {API_BASE}/auth/register → 201 AuthResponse (new Citizen account, signed in)
// POST {API_BASE}/auth/login   → AuthResponse (JWT + refresh token)
// POST {API_BASE}/auth/logout  → revokes the refresh token
// See backend/ReliefHub.Api/Controllers/AuthController.cs
// ============================================================

import { API_BASE } from '@/lib/api';
import type { User, UserRole } from '@/types';

/** Shape returned by the backend (`AuthResponse` / `UserDto`, camelCase JSON) or Next.js auth route. */
interface ApiUser {
  id: string;
  email: string;
  fullName?: string;
  name?: string;
  role: string; // e.g. "EmergencyCoordinator" or "emergency_coordinator"
  isActive: boolean;
}
interface ApiAuthResponse {
  accessToken: string;
  refreshToken: string;
  expiresAtUtc: string;
  user: ApiUser;
}

/** Storage keys – `auth_token` is the key the API client (`lib/api`) already reads. */
const KEYS = {
  access: 'auth_token',
  refresh: 'auth_refresh_token',
  expires: 'auth_expires_at',
  user: 'auth_user',
} as const;

export type AuthField = 'email' | 'password' | 'fullName';

export class AuthError extends Error {
  constructor(
    message: string,
    public readonly status: number | null,
    public readonly fieldErrors: Partial<Record<AuthField, string>> = {},
  ) {
    super(message);
    this.name = 'AuthError';
  }
}

/** "EmergencyCoordinator" → "emergency_coordinator" (backend enum → frontend role id). */
export function mapApiRole(role: string): UserRole | null {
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

function toUser(u: ApiUser): User {
  const role = mapApiRole(u.role) || (u.role as UserRole) || 'citizen';
  const name = u.fullName || u.name || (u.email ? u.email.split('@')[0] : 'User');
  return {
    id: u.id,
    email: u.email,
    name,
    role,
    isActive: u.isActive ?? true,
    createdAt: new Date().toISOString(),
  };
}

/** Turns the API's ProblemDetails / validation responses into a readable message. */
async function readError(res: Response, action: 'login' | 'register' = 'login'): Promise<AuthError> {
  let detail: string | undefined;
  const fieldErrors: AuthError['fieldErrors'] = {};
  try {
    const body = await res.json();
    detail = body?.detail;
    // ASP.NET model validation: { errors: { Email: ["..."], Password: ["..."] } }
    if (body?.errors && typeof body.errors === 'object') {
      for (const [key, msgs] of Object.entries(body.errors as Record<string, string[]>)) {
        const k = key.toLowerCase();
        if (k === 'email' || k === 'password') fieldErrors[k] = msgs?.[0];
        else if (k === 'fullname') fieldErrors.fullName = msgs?.[0];
      }
    }
  } catch {
    /* non-JSON body */
  }

  switch (res.status) {
    case 400:
      return new AuthError(detail ?? 'Please check the highlighted fields.', 400, fieldErrors);
    case 401:
      return new AuthError('Incorrect email or password. Please try again.', 401);
    case 409:
      return new AuthError(detail ?? 'An account with this email already exists.', 409, {
        email: 'This email is already registered.',
      });
    case 403:
      return new AuthError(detail ?? 'This account has been deactivated. Contact your administrator.', 403);
    case 423:
      return new AuthError(
        'Too many failed attempts. Your account is temporarily locked; please try again in 15 minutes.',
        423,
      );
    case 429:
      return new AuthError(
        action === 'register'
          ? 'Too many sign-up attempts from this device. Please wait a minute and try again.'
          : 'Too many sign-in attempts from this device. Please wait a minute and try again.',
        429
      );
    default:
      return new AuthError(detail ?? 'Something went wrong on our side. Please try again shortly.', res.status);
  }
}

function store(remember: boolean): Storage {
  return remember ? window.localStorage : window.sessionStorage;
}

function clearAll() {
  for (const s of [window.localStorage, window.sessionStorage]) {
    Object.values(KEYS).forEach((k) => s.removeItem(k));
  }
}

/** Calls the real login endpoint and persists the session. Throws `AuthError` on failure. */
export async function loginWithPassword(email: string, password: string, remember: boolean): Promise<User> {
  let res: Response;
  try {
    // Call the Next.js /api/auth/login route so it can set the httpOnly access_token cookie
    // that the proxy route reads for all subsequent API calls.
    res = await fetch('/api/auth/login', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email: email.trim(), password }),
    });
  } catch {
    throw new AuthError("We couldn't reach the ReliefHub server. Check your connection and try again.", null);
  }
  if (!res.ok) throw await readError(res);

  const data = await res.json() as { user: ApiUser; expiresAtUtc: string };
  // The Next.js login route already set httpOnly cookies; just persist user metadata locally.
  const user = toUser(data.user);
  clearAll();
  const s = store(remember);
  s.setItem(KEYS.user, JSON.stringify(user));
  s.setItem(KEYS.expires, data.expiresAtUtc);
  window.dispatchEvent(new Event('storage'));
  return user;
}

/** Saves tokens + profile (never the password) and returns the app user. */
function persist(data: ApiAuthResponse, remember: boolean): User {
  const user = toUser(data.user);
  clearAll();
  const s = store(remember);
  s.setItem(KEYS.access, data.accessToken);
  s.setItem(KEYS.refresh, data.refreshToken);
  s.setItem(KEYS.expires, data.expiresAtUtc);
  s.setItem(KEYS.user, JSON.stringify(user));
  return user;
}

/**
 * Creates a public account via `POST /auth/register`. The backend only accepts
 * `fullName`, `email` and `password`, always assigns the Citizen role, and
 * signs the new user in (returns tokens). Throws `AuthError` on failure.
 */
export async function registerAccount(fullName: string, email: string, password: string): Promise<User> {
  let res: Response;
  try {
    res = await fetch(`${API_BASE}/auth/register`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ fullName: fullName.trim(), email: email.trim(), password }),
    });
  } catch {
    throw new AuthError("We couldn't reach the ReliefHub server. Check your connection and try again.", null);
  }
  if (!res.ok) throw await readError(res, 'register');
  return persist((await res.json()) as ApiAuthResponse, true);
}

/** Returns the signed-in user saved by a previous login, if any. */
export function readStoredUser(): User | null {
  if (typeof window === 'undefined') return null;
  try {
    const raw = localStorage.getItem(KEYS.user) ?? sessionStorage.getItem(KEYS.user);
    return raw ? (JSON.parse(raw) as User) : null;
  } catch {
    return null;
  }
}

/** Revokes the session on the server and clears the local session + httpOnly cookies via /api/auth/logout. */
export async function endSession(): Promise<void> {
  if (typeof window === 'undefined') return;
  clearAll();
  try {
    await fetch('/api/auth/logout', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
    });
  } catch {
    /* offline / network error – local session is already cleared */
  }
}

/* ─── Token access for authenticated API calls ──────────────────────────── */

/** Which storage holds the current session (set by "Remember me"). */
function sessionStore(): Storage | null {
  if (typeof window === 'undefined') return null;
  if (localStorage.getItem(KEYS.access)) return localStorage;
  if (sessionStorage.getItem(KEYS.access)) return sessionStorage;
  return null;
}

/** JWT for the signed-in user, or null for guests and demo users. */
export function getAccessToken(): string | null {
  return sessionStore()?.getItem(KEYS.access) ?? null;
}

function hasRoleCookie(): boolean {
  if (typeof document === 'undefined') return false;
  return /(?:^|;\s*)user_role=/.test(document.cookie);
}

/** True when a real (API) session exists – demo role users have none. */
export function hasRealSession(): boolean {
  return getAccessToken() !== null || readStoredUser() !== null || hasRoleCookie();
}

let refreshing: Promise<boolean> | null = null;

/**
 * Exchanges the stored refresh token (or httpOnly refresh_token cookie via /api/auth/refresh)
 * for a new token pair. Concurrent callers share one request. Returns false
 * (and clears the session) when the refresh token is missing or rejected.
 */
export function refreshSession(): Promise<boolean> {
  if (refreshing) return refreshing;
  refreshing = (async () => {
    const s = sessionStore();
    const refreshToken = s?.getItem(KEYS.refresh);
    try {
      if (s && refreshToken) {
        const res = await fetch(`${API_BASE}/auth/refresh`, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({ refreshToken }),
        });
        if (!res.ok) {
          clearAll();
          return false;
        }
        persist((await res.json()) as ApiAuthResponse, s === window.localStorage);
        return true;
      }

      const res = await fetch('/api/auth/refresh', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
      });
      if (!res.ok) {
        clearAll();
        return false;
      }
      const data = (await res.json()) as { user?: ApiUser; expiresAtUtc?: string };
      if (data.user) {
        const targetStore = window.localStorage.getItem(KEYS.user) ? window.localStorage : window.sessionStorage;
        targetStore.setItem(KEYS.user, JSON.stringify(toUser(data.user)));
        if (data.expiresAtUtc) targetStore.setItem(KEYS.expires, data.expiresAtUtc);
      }
      return true;
    } catch {
      return false; // offline – keep the session, the caller reports the error
    } finally {
      refreshing = null;
    }
  })();
  return refreshing;
}
