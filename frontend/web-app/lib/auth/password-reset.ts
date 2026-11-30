// ============================================================
// ReliefHub — Forgot / reset password against the ASP.NET API
// POST {API_BASE}/auth/forgot-password          → { message } (always generic)
// POST {API_BASE}/auth/reset-password/validate  → { valid }
// POST {API_BASE}/auth/reset-password           → { message } | 400 ProblemDetails
// See backend/ReliefHub.Api/Controllers/AuthController.cs
// Tokens are only ever sent in request bodies; never logged or stored client-side.
// ============================================================

import { API_BASE } from '@/lib/api';
import { AuthError } from './session';

const UNREACHABLE = "We couldn't reach the ReliefHub server. Check your connection and try again.";

async function post(path: string, body: unknown): Promise<Response> {
  try {
    return await fetch(`${API_BASE}${path}`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
      cache: 'no-store',
      referrerPolicy: 'no-referrer',
    });
  } catch {
    throw new AuthError(UNREACHABLE, null);
  }
}

async function problem(res: Response, fallback: string): Promise<AuthError> {
  let detail: string | undefined;
  const fieldErrors: AuthError['fieldErrors'] = {};
  try {
    const body = await res.json();
    detail = typeof body?.detail === 'string' ? body.detail : undefined;
    if (body?.errors && typeof body.errors === 'object') {
      for (const [key, msgs] of Object.entries(body.errors as Record<string, string[]>)) {
        const k = key.toLowerCase();
        if (k === 'email') fieldErrors.email = msgs?.[0];
        else if (k === 'newpassword' || k === 'password') fieldErrors.password = msgs?.[0];
      }
    }
  } catch {
    /* non-JSON body */
  }
  if (res.status === 429)
    return new AuthError('Too many requests from this device. Please wait a few minutes and try again.', 429);
  if (res.status >= 500 || !detail) return new AuthError(detail ?? fallback, res.status, fieldErrors);
  return new AuthError(detail, res.status, fieldErrors);
}

/** Requests a reset email. Resolves with the server's generic message whether or not the account exists. */
export async function requestPasswordReset(email: string): Promise<string> {
  const res = await post('/auth/forgot-password', { email: email.trim() });
  if (!res.ok) throw await problem(res, 'Something went wrong on our side. Please try again shortly.');
  const data = (await res.json().catch(() => ({}))) as { message?: string };
  return data.message ?? "If an account exists for that email address, we've sent a link to reset your password.";
}

/** Checks a reset link without using it up. */
export async function validateResetToken(email: string, token: string): Promise<boolean> {
  const res = await post('/auth/reset-password/validate', { email: email.trim(), token });
  if (res.status === 400) return false; // malformed email/token → treat as an invalid link
  if (!res.ok) throw await problem(res, 'We couldn’t check this reset link. Please try again.');
  const data = (await res.json()) as { valid?: boolean };
  return data.valid === true;
}

/** Sets the new password. Throws `AuthError` (status 400 for invalid/expired/used links). */
export async function resetPassword(email: string, token: string, newPassword: string): Promise<string> {
  const res = await post('/auth/reset-password', { email: email.trim(), token, newPassword });
  if (!res.ok) throw await problem(res, 'Something went wrong on our side. Please try again shortly.');
  const data = (await res.json().catch(() => ({}))) as { message?: string };
  return data.message ?? 'Your password has been successfully reset.';
}
