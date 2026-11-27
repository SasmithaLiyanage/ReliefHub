import { NextRequest, NextResponse } from 'next/server';

if (process.env.NODE_ENV !== 'production') {
  process.env.NODE_TLS_REJECT_UNAUTHORIZED = '0';
}

const API_URL = process.env.API_URL || 'http://localhost:5100';

type TokenPair = { accessToken: string; refreshToken: string };
const inFlightRefreshes = new Map<string, Promise<TokenPair | null>>();
const recentRefreshes = new Map<string, { tokens: TokenPair; expiresAt: number }>();

async function refreshTokensOnce(refreshToken: string): Promise<TokenPair | null> {
  const cached = recentRefreshes.get(refreshToken);
  if (cached && cached.expiresAt > Date.now()) {
    return cached.tokens;
  }

  const existing = inFlightRefreshes.get(refreshToken);
  if (existing) {
    return existing;
  }

  const promise = (async () => {
    try {
      const refreshRes = await fetch(`${API_URL}/api/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken }),
      });
      if (!refreshRes.ok) return null;
      const data = (await refreshRes.json()) as TokenPair;
      if (!data?.accessToken) return null;
      recentRefreshes.set(refreshToken, { tokens: data, expiresAt: Date.now() + 5000 });
      return data;
    } catch {
      return null;
    } finally {
      inFlightRefreshes.delete(refreshToken);
    }
  })();

  inFlightRefreshes.set(refreshToken, promise);
  return promise;
}

async function handleProxy(req: NextRequest, paramsPromise: Promise<{ path: string[] }>) {
  try {
    const { path } = await paramsPromise;
    const pathStr = path.join('/');
    const search = req.nextUrl.search;
    const targetUrl = `${API_URL}/api/${pathStr}${search}`;

    const accessToken = req.cookies.get('access_token')?.value;
    const refreshToken = req.cookies.get('refresh_token')?.value;

    const headers = new Headers();
    if (accessToken) {
      headers.set('Authorization', `Bearer ${accessToken}`);
    }

    const contentType = req.headers.get('content-type');
    if (contentType) {
      headers.set('Content-Type', contentType);
    }

    const idempotencyKey = req.headers.get('idempotency-key');
    if (idempotencyKey) {
      headers.set('Idempotency-Key', idempotencyKey);
    }

    const accept = req.headers.get('accept');
    if (accept) {
      headers.set('Accept', accept);
    }

    let body: ArrayBuffer | undefined = undefined;
    if (req.method !== 'GET' && req.method !== 'HEAD') {
      body = await req.arrayBuffer();
    }

    let res = await fetch(targetUrl, {
      method: req.method,
      headers,
      body,
    });

    let newTokens: { accessToken: string; refreshToken: string } | null = null;

    // On 401, attempt refresh and retry once
    if (res.status === 401 && refreshToken) {
      newTokens = await refreshTokensOnce(refreshToken);
      if (newTokens?.accessToken) {
        headers.set('Authorization', `Bearer ${newTokens.accessToken}`);
        res = await fetch(targetUrl, {
          method: req.method,
          headers,
          body,
        });
      }
    }

    // Construct response back to client
    // 204/205/304 must not carry a body (the Response constructor throws), e.g. DELETE and mark-read endpoints.
    const noBody = res.status === 204 || res.status === 205 || res.status === 304;
    const responseData = noBody ? null : await res.arrayBuffer();
    const clientResponse = new NextResponse(responseData, {
      status: res.status,
      statusText: res.statusText,
    });

    const resContentType = res.headers.get('content-type');
    if (resContentType) {
      clientResponse.headers.set('Content-Type', resContentType);
    }
    const totalCount = res.headers.get('x-total-count');
    if (totalCount) {
      clientResponse.headers.set('X-Total-Count', totalCount);
    }

    // If tokens were refreshed, update cookies
    if (newTokens) {
      const isProd = process.env.NODE_ENV === 'production';
      clientResponse.cookies.set('access_token', newTokens.accessToken, {
        httpOnly: true,
        secure: isProd,
        sameSite: 'lax',
        path: '/',
        maxAge: 60 * 60 * 24,
      });
      clientResponse.cookies.set('refresh_token', newTokens.refreshToken, {
        httpOnly: true,
        secure: isProd,
        sameSite: 'lax',
        path: '/',
        maxAge: 60 * 60 * 24 * 7,
      });
    }

    return clientResponse;
  } catch (err: unknown) {
    const errorMsg = err instanceof Error ? err.message : String(err);
    console.error(`[Proxy error] Failed connecting to backend: ${errorMsg}`);
    return NextResponse.json(
      { detail: `Backend unreachable (${API_URL}). Please verify dotnet run is active.` },
      { status: 502 }
    );
  }
}

export async function GET(req: NextRequest, props: { params: Promise<{ path: string[] }> }) {
  return handleProxy(req, props.params);
}

export async function POST(req: NextRequest, props: { params: Promise<{ path: string[] }> }) {
  return handleProxy(req, props.params);
}

export async function PUT(req: NextRequest, props: { params: Promise<{ path: string[] }> }) {
  return handleProxy(req, props.params);
}

export async function DELETE(req: NextRequest, props: { params: Promise<{ path: string[] }> }) {
  return handleProxy(req, props.params);
}

export async function PATCH(req: NextRequest, props: { params: Promise<{ path: string[] }> }) {
  return handleProxy(req, props.params);
}
