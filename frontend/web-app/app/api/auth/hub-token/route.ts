import { NextRequest, NextResponse } from 'next/server';

if (process.env.NODE_ENV !== 'production') {
  process.env.NODE_TLS_REJECT_UNAUTHORIZED = '0';
}

const API_URL = process.env.API_URL || 'http://localhost:5100';

export async function GET(req: NextRequest) {
  try {
    let accessToken = req.cookies.get('access_token')?.value;
    const refreshToken = req.cookies.get('refresh_token')?.value;

    if (!accessToken && refreshToken) {
      const refreshRes = await fetch(`${API_URL}/api/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken }),
      });

      if (refreshRes.ok) {
        const refreshData = await refreshRes.json();
        accessToken = refreshData.accessToken;

        const isProd = process.env.NODE_ENV === 'production';
        const response = NextResponse.json({ token: accessToken });
        response.cookies.set('access_token', refreshData.accessToken, {
          httpOnly: true,
          secure: isProd,
          sameSite: 'lax',
          path: '/',
          maxAge: 60 * 60 * 24,
        });
        response.cookies.set('refresh_token', refreshData.refreshToken, {
          httpOnly: true,
          secure: isProd,
          sameSite: 'lax',
          path: '/',
          maxAge: 60 * 60 * 24 * 7,
        });
        return response;
      }
    }

    if (!accessToken) {
      return NextResponse.json({ token: null, authenticated: false }, { status: 200 });
    }

    return NextResponse.json({ token: accessToken, authenticated: true });
  } catch (err: unknown) {
    const message = err instanceof Error ? err.message : 'Internal Server Error';
    return NextResponse.json({ error: message }, { status: 500 });
  }
}
