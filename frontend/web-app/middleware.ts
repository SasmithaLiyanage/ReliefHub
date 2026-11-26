import { NextRequest, NextResponse } from 'next/server';
import { decodeJwt } from 'jose';
import { ROUTE_ACCESS, ROLE_HOME_ROUTE, mapApiRole } from '@/lib/roles';
import type { UserRole } from '@/types';

if (process.env.NODE_ENV !== 'production') {
  process.env.NODE_TLS_REJECT_UNAUTHORIZED = '0';
}

const API_URL = process.env.API_URL || 'http://localhost:5100';

const PUBLIC_PATHS = ['/', '/login', '/register', '/forgot-password'];

export async function middleware(req: NextRequest) {
  const { pathname } = req.nextUrl;

  // Skip static assets, Next internals, and API routes
  if (
    pathname.startsWith('/_next') ||
    pathname.startsWith('/api') ||
    pathname.includes('.') ||
    pathname === '/favicon.ico'
  ) {
    return NextResponse.next();
  }

  let accessToken = req.cookies.get('access_token')?.value;
  const refreshToken = req.cookies.get('refresh_token')?.value;
  let userRole = req.cookies.get('user_role')?.value as UserRole | undefined;

  let refreshedTokens: { accessToken: string; refreshToken: string; role?: UserRole } | null = null;

  // Function to extract role and expiration from JWT
  const parseToken = (token: string) => {
    try {
      const payload = decodeJwt(token);
      const rawRole =
        (payload.role as string) ||
        (payload['http://schemas.microsoft.com/ws/2008/06/identity/claims/role'] as string) ||
        '';
      const role = (mapApiRole(rawRole) || rawRole.toLowerCase()) as UserRole;
      const isExpired = payload.exp ? payload.exp < Math.floor(Date.now() / 1000) + 15 : false;
      return { role, isExpired, valid: true };
    } catch {
      return { role: null, isExpired: true, valid: false };
    }
  };

  let tokenInfo = accessToken ? parseToken(accessToken) : { role: null, isExpired: true, valid: false };

  // If access token is expired or invalid, try to refresh with refresh_token
  if ((!tokenInfo.valid || tokenInfo.isExpired) && refreshToken) {
    try {
      const refreshRes = await fetch(`${API_URL}/api/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken }),
      });

      if (refreshRes.ok) {
        const data = await refreshRes.json();
        accessToken = data.accessToken;
        const newInfo = parseToken(data.accessToken);
        const mappedRole = (mapApiRole(data.user?.role || '') || newInfo.role || 'citizen') as UserRole;

        tokenInfo = {
          role: mappedRole,
          isExpired: false,
          valid: true,
        };

        refreshedTokens = {
          accessToken: data.accessToken,
          refreshToken: data.refreshToken,
          role: mappedRole,
        };
        userRole = mappedRole;
      }
    } catch {
      // Refresh failed
    }
  }

  const isAuthenticated = tokenInfo.valid && !tokenInfo.isExpired;
  const currentRole = tokenInfo.role || userRole;

  // Handle public pages when authenticated
  if (PUBLIC_PATHS.includes(pathname)) {
    if (isAuthenticated && currentRole && (pathname === '/login' || pathname === '/register')) {
      const home = ROLE_HOME_ROUTE[currentRole] || '/dashboard';
      const redirectRes = NextResponse.redirect(new URL(home, req.url));
      applyCookies(redirectRes, refreshedTokens);
      return redirectRes;
    }

    const nextRes = NextResponse.next();
    applyCookies(nextRes, refreshedTokens);
    return nextRes;
  }

  // Check matching protected route
  const matchedRoute = Object.keys(ROUTE_ACCESS).find(
    (route) => pathname === route || pathname.startsWith(`${route}/`)
  );

  // If this is a protected route
  if (matchedRoute) {
    if (!isAuthenticated || !currentRole) {
      const loginUrl = new URL('/login', req.url);
      loginUrl.searchParams.set('redirect', pathname);
      const res = NextResponse.redirect(loginUrl);
      if (!refreshToken) {
        res.cookies.delete('access_token');
        res.cookies.delete('refresh_token');
        res.cookies.delete('user_role');
      }
      return res;
    }

    const allowedRoles = ROUTE_ACCESS[matchedRoute];
    if (allowedRoles && !allowedRoles.includes(currentRole)) {
      // User is authenticated but does not have permission for this route
      const home = ROLE_HOME_ROUTE[currentRole] || '/citizen';
      const redirectRes = NextResponse.redirect(new URL(home, req.url));
      applyCookies(redirectRes, refreshedTokens);
      return redirectRes;
    }
  }

  const response = NextResponse.next();
  applyCookies(response, refreshedTokens);
  return response;
}

function applyCookies(
  res: NextResponse,
  tokens: { accessToken: string; refreshToken: string; role?: UserRole } | null
) {
  if (!tokens) return;
  const isProd = process.env.NODE_ENV === 'production';
  res.cookies.set('access_token', tokens.accessToken, {
    httpOnly: true,
    secure: isProd,
    sameSite: 'lax',
    path: '/',
    maxAge: 60 * 60 * 24,
  });
  res.cookies.set('refresh_token', tokens.refreshToken, {
    httpOnly: true,
    secure: isProd,
    sameSite: 'lax',
    path: '/',
    maxAge: 60 * 60 * 24 * 7,
  });
  if (tokens.role) {
    res.cookies.set('user_role', tokens.role, {
      httpOnly: false,
      secure: isProd,
      sameSite: 'lax',
      path: '/',
      maxAge: 60 * 60 * 24 * 7,
    });
  }
}

export const config = {
  matcher: ['/((?!_next/static|_next/image|favicon.ico|images|videos|brand).*)'],
};
