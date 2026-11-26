// ============================================================
// ReliefHub — Central API Client
// Wraps fetch to /api/proxy/* with typed errors, idempotency support,
// and automatic 401 refresh retry -> login redirect.
// ============================================================

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  errors?: Record<string, string[]>;
}

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    public readonly statusText: string,
    public readonly problem?: ProblemDetails,
    public readonly data?: unknown
  ) {
    const msg =
      problem?.detail ||
      problem?.title ||
      (problem?.errors ? Object.values(problem.errors).flat().join(', ') : null) ||
      `Request failed with status ${status}: ${statusText}`;
    super(msg);
    this.name = 'ApiError';
  }

  get isNotFound(): boolean {
    return this.status === 404;
  }

  get isUnauthorized(): boolean {
    return this.status === 401;
  }

  get isForbidden(): boolean {
    return this.status === 403;
  }

  get isConflict(): boolean {
    return this.status === 409;
  }
}

export interface ApiClientOptions extends RequestInit {
  idempotencyKey?: string;
  skipAuthRefresh?: boolean;
}

let isRefreshing = false;
let refreshSubscribers: Array<(token: string | null) => void> = [];

function subscribeTokenRefresh(cb: (token: string | null) => void) {
  refreshSubscribers.push(cb);
}

function onRefreshed(token: string | null) {
  refreshSubscribers.forEach((cb) => cb(token));
  refreshSubscribers = [];
}

async function tryRefreshToken(): Promise<boolean> {
  if (isRefreshing) {
    return new Promise((resolve) => {
      subscribeTokenRefresh((token) => {
        resolve(!!token);
      });
    });
  }

  isRefreshing = true;

  try {
    const res = await fetch('/api/auth/refresh', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
    });

    if (res.ok) {
      onRefreshed('success');
      isRefreshing = false;
      return true;
    } else {
      onRefreshed(null);
      isRefreshing = false;
      return false;
    }
  } catch {
    onRefreshed(null);
    isRefreshing = false;
    return false;
  }
}

export async function apiClient<T>(
  endpoint: string,
  options: ApiClientOptions = {}
): Promise<T> {
  const url = endpoint.startsWith('http')
    ? endpoint
    : endpoint.startsWith('/api/proxy')
    ? endpoint
    : `/api/proxy${endpoint.startsWith('/') ? '' : '/'}${endpoint}`;

  const headers = new Headers(options.headers || {});

  if (!headers.has('Content-Type') && !(options.body instanceof FormData)) {
    headers.set('Content-Type', 'application/json');
  }

  if (options.idempotencyKey && !headers.has('Idempotency-Key')) {
    headers.set('Idempotency-Key', options.idempotencyKey);
  }

  const config: RequestInit = {
    ...options,
    headers,
    credentials: options.credentials || 'include',
  };

  let response: Response;
  try {
    response = await fetch(url, config);
  } catch (err: unknown) {
    const msg = err instanceof Error ? err.message : 'Network error';
    throw new ApiError(0, 'Network Error', { detail: msg });
  }

  // Handle 401: try refreshing token once, then retry
  if (response.status === 401 && !options.skipAuthRefresh) {
    const refreshed = await tryRefreshToken();
    if (refreshed) {
      const retryConfig: RequestInit = {
        ...options,
        headers,
        credentials: 'include',
      };
      try {
        response = await fetch(url, retryConfig);
      } catch (err: unknown) {
        const msg = err instanceof Error ? err.message : 'Network error on retry';
        throw new ApiError(0, 'Network Error', { detail: msg });
      }
    } else {
      if (typeof window !== 'undefined') {
        const currentPath = window.location.pathname;
        if (!currentPath.startsWith('/login') && currentPath !== '/') {
          window.location.href = `/login?redirect=${encodeURIComponent(currentPath)}`;
        }
      }
    }
  }

  if (!response.ok) {
    let problem: ProblemDetails | undefined;
    let data: unknown;
    try {
      data = await response.json();
      problem = data as ProblemDetails;
    } catch {
      // Not JSON
    }
    throw new ApiError(response.status, response.statusText, problem, data);
  }

  if (response.status === 204 || response.headers.get('content-length') === '0') {
    return undefined as unknown as T;
  }

  const contentType = response.headers.get('content-type') || '';
  if (contentType.includes('application/json')) {
    return (await response.json()) as T;
  }

  if (contentType.includes('text/csv') || contentType.includes('text/plain')) {
    return (await response.text()) as unknown as T;
  }

  return (await response.blob()) as unknown as T;
}
