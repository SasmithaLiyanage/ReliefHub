import { NextRequest, NextResponse } from 'next/server';
import { mapApiRole } from '@/lib/auth/session';

if (process.env.NODE_ENV !== 'production') {
  process.env.NODE_TLS_REJECT_UNAUTHORIZED = '0';
}

const API_URL = process.env.API_URL || 'http://localhost:5100';

export async function POST(req: NextRequest) {
  try {
    const refreshTokenCookie = req.cookies.get('refresh_token')?.value;
    let refreshToken = refreshTokenCookie;

    if (!refreshToken) {
      try {
        const body = await req.json();
        refreshToken = body.refreshToken;
      } catch {
        // no body
      }
    }

    if (!refreshToken) {
      return NextResponse.json(
        { detail: 'No refresh token available' },
        { status: 401 }
      );
    }

    const res = await fetch(`${API_URL}/api/auth/refresh`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({ refreshToken }),
    });

    const data = await res.json().catch(() => null);

    if (!res.ok) {
      const response = NextResponse.json(
        data || { detail: 'Token refresh failed' },
        { status: res.status }
      );
      response.cookies.delete('access_token');
      response.cookies.delete('refresh_token');
      response.cookies.delete('user_role');
      return response;
    }

    const { accessToken, refreshToken: newRefreshToken, expiresAtUtc, user } = data;
    const mappedRole = mapApiRole(user.role) || 'citizen';

    const normalizedUser = {
      id: user.id,
      email: user.email,
      name: user.fullName,
      role: mappedRole,
      isActive: user.isActive,
      createdAt: new Date().toISOString(),
    };

    const response = NextResponse.json({
      accessToken,
      user: normalizedUser,
      expiresAtUtc,
    });

    const isProd = process.env.NODE_ENV === 'production';

    response.cookies.set('access_token', accessToken, {
      httpOnly: true,
      secure: isProd,
      sameSite: 'lax',
      path: '/',
      maxAge: 60 * 60 * 24,
    });

    response.cookies.set('refresh_token', newRefreshToken, {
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

    return response;
  } catch (err: unknown) {
    const message = err instanceof Error ? err.message : 'Internal Server Error';
    return NextResponse.json({ detail: message }, { status: 500 });
  }
}
