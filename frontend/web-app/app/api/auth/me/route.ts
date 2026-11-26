import { NextRequest, NextResponse } from 'next/server';
import { mapApiRole } from '@/lib/auth/session';

if (process.env.NODE_ENV !== 'production') {
  process.env.NODE_TLS_REJECT_UNAUTHORIZED = '0';
}

const API_URL = process.env.API_URL || 'http://localhost:5100';

export async function GET(req: NextRequest) {
  try {
    let accessToken = req.cookies.get('access_token')?.value;
    const refreshToken = req.cookies.get('refresh_token')?.value;

    if (!accessToken && !refreshToken) {
      return NextResponse.json({ detail: 'Unauthenticated' }, { status: 401 });
    }

    let res: Response | null = null;
    let refreshedTokens: { accessToken: string; refreshToken: string; expiresAtUtc: string } | null = null;

    if (accessToken) {
      res = await fetch(`${API_URL}/api/auth/me`, {
        headers: {
          Authorization: `Bearer ${accessToken}`,
        },
      });
    }

    // If 401 or no access token, try refreshing
    if ((!res || res.status === 401) && refreshToken) {
      const refreshRes = await fetch(`${API_URL}/api/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken }),
      });

      if (refreshRes.ok) {
        const refreshData = await refreshRes.json();
        accessToken = refreshData.accessToken;
        refreshedTokens = refreshData;

        res = await fetch(`${API_URL}/api/auth/me`, {
          headers: {
            Authorization: `Bearer ${accessToken}`,
          },
        });
      }
    }

    if (!res || !res.ok) {
      const response = NextResponse.json({ detail: 'Unauthenticated' }, { status: 401 });
      response.cookies.delete('access_token');
      response.cookies.delete('refresh_token');
      response.cookies.delete('user_role');
      return response;
    }

    const user = await res.json();
    const mappedRole = mapApiRole(user.role) || 'citizen';

    const normalizedUser = {
      id: user.id,
      email: user.email,
      name: user.fullName || user.email?.split('@')[0] || 'User',
      fullName: user.fullName || user.email?.split('@')[0] || 'User',
      role: mappedRole,
      isActive: user.isActive,
      createdAt: new Date().toISOString(),
    };

    const response = NextResponse.json({ user: normalizedUser });

    if (refreshedTokens) {
      const isProd = process.env.NODE_ENV === 'production';
      response.cookies.set('access_token', refreshedTokens.accessToken, {
        httpOnly: true,
        secure: isProd,
        sameSite: 'lax',
        path: '/',
        maxAge: 60 * 60 * 24,
      });
      response.cookies.set('refresh_token', refreshedTokens.refreshToken, {
        httpOnly: true,
        secure: isProd,
        sameSite: 'lax',
        path: '/',
        maxAge: 60 * 60 * 24 * 7,
      });
      response.cookies.set('user_role', mappedRole, {
        httpOnly: false,
        secure: isProd,
        sameSite: 'lax',
        path: '/',
        maxAge: 60 * 60 * 24 * 7,
      });
    }

    return response;
  } catch (err: unknown) {
    const message = err instanceof Error ? err.message : 'Internal Server Error';
    return NextResponse.json({ detail: message }, { status: 500 });
  }
}
