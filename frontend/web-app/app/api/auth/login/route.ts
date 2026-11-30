import { NextRequest, NextResponse } from 'next/server';
import { mapApiRole } from '@/lib/auth/session';

if (process.env.NODE_ENV !== 'production') {
  process.env.NODE_TLS_REJECT_UNAUTHORIZED = '0';
}

const API_URL = process.env.API_URL || 'http://localhost:5100';

export async function POST(req: NextRequest) {
  try {
    const body = await req.json();
    const { email, password } = body;

    if (!email || !password) {
      return NextResponse.json(
        { detail: 'Email and password are required' },
        { status: 400 }
      );
    }

    const res = await fetch(`${API_URL}/api/auth/login`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify({ email: email.trim(), password }),
    });

    const data = await res.json().catch(() => null);

    if (!res.ok) {
      return NextResponse.json(
        data || { detail: 'Authentication failed' },
        { status: res.status }
      );
    }

    const { accessToken, refreshToken, expiresAtUtc, user } = data;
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

    const response = NextResponse.json({
      user: normalizedUser,
      expiresAtUtc,
    });

    const isProd = process.env.NODE_ENV === 'production';

    // Store tokens in secure httpOnly cookies
    response.cookies.set('access_token', accessToken, {
      httpOnly: true,
      secure: isProd,
      sameSite: 'lax',
      path: '/',
      maxAge: 60 * 60 * 24, // 24 hours fallback
    });

    response.cookies.set('refresh_token', refreshToken, {
      httpOnly: true,
      secure: isProd,
      sameSite: 'lax',
      path: '/',
      maxAge: 60 * 60 * 24 * 7, // 7 days
    });

    response.cookies.set('user_role', mappedRole, {
      httpOnly: false, // Accessible to client if needed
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
