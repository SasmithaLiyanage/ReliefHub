'use client';

import { createContext, useContext, useState, useCallback, useEffect, type ReactNode } from 'react';
import { User, UserRole } from '@/types';
import { ROLE_CONFIGS, hasPermission, hasNavAccess } from './roles';
import { endSession, loginWithPassword, readStoredUser, registerAccount } from './session';

// Demo users for each role
export const DEMO_USERS: Record<UserRole, User> = {
  citizen: {
    id: 'user-citizen-001',
    email: 'kumara@example.lk',
    name: 'Kumara Perera',
    role: 'citizen',
    phone: '+94 77 123 4567',
    isActive: true,
    createdAt: '2026-09-01T08:00:00Z',
  },
  emergency_coordinator: {
    id: 'user-ec-001',
    email: 'nishantha@ndmc.gov.lk',
    name: 'Nishantha Silva',
    role: 'emergency_coordinator',
    organisation: 'National Disaster Management Centre',
    organisationId: 'org-001',
    isActive: true,
    createdAt: '2026-01-15T08:00:00Z',
  },
  case_manager: {
    id: 'user-cm-001',
    email: 'dilani@redcross.lk',
    name: 'Dilani Fernando',
    role: 'case_manager',
    organisation: 'Sri Lanka Red Cross',
    organisationId: 'org-002',
    isActive: true,
    createdAt: '2026-02-20T08:00:00Z',
  },
  resource_manager: {
    id: 'user-rm-001',
    email: 'rajitha@logistics.gov.lk',
    name: 'Rajitha Bandara',
    role: 'resource_manager',
    organisation: 'National Disaster Management Centre',
    organisationId: 'org-001',
    isActive: true,
    createdAt: '2026-03-10T08:00:00Z',
  },
  shelter_admin: {
    id: 'user-sa-001',
    email: 'chaminda@shelters.lk',
    name: 'Chaminda Jayawardena',
    role: 'shelter_admin',
    organisation: 'Municipal Council - Colombo',
    organisationId: 'org-003',
    isActive: true,
    createdAt: '2026-04-05T08:00:00Z',
  },
  volunteer_coordinator: {
    id: 'user-vc-001',
    email: 'sathya@volunteer.lk',
    name: 'Sathya Rajakaruna',
    role: 'volunteer_coordinator',
    organisation: 'Sri Lanka Red Cross',
    organisationId: 'org-002',
    isActive: true,
    createdAt: '2026-05-12T08:00:00Z',
  },
  donor_officer: {
    id: 'user-do-001',
    email: 'priya@funding.lk',
    name: 'Priya Wickramasinghe',
    role: 'donor_officer',
    organisation: 'National Disaster Management Centre',
    organisationId: 'org-001',
    isActive: true,
    createdAt: '2026-06-01T08:00:00Z',
  },
  partner_officer: {
    id: 'user-po-001',
    email: 'anura@unicef.org',
    name: 'Anura Dissanayake',
    role: 'partner_officer',
    organisation: 'UNICEF Sri Lanka',
    organisationId: 'org-004',
    isActive: true,
    createdAt: '2026-07-15T08:00:00Z',
  },
  system_admin: {
    id: 'user-admin-001',
    email: 'admin@reliefhub.lk',
    name: 'System Administrator',
    role: 'system_admin',
    organisation: 'ReliefHub',
    isActive: true,
    createdAt: '2026-01-01T00:00:00Z',
  },
};

interface AuthContextType {
  user: User | null;
  isAuthenticated: boolean;
  /** Demo sign-in: switches to a sample user for the given role (no backend call). */
  login: (role: UserRole) => void;
  /** Real sign-in against `POST /api/auth/login`. Throws `AuthError` on failure. */
  signIn: (email: string, password: string, options?: { remember?: boolean }) => Promise<User>;
  /** Real sign-up against `POST /api/auth/register` (Citizen account). Throws `AuthError` on failure. */
  signUp: (fullName: string, email: string, password: string) => Promise<User>;
  logout: () => void;
  switchRole: (role: UserRole) => void;
  can: (permission: string) => boolean;
  canAccessNav: (navItem: string) => boolean;
}

const AuthContext = createContext<AuthContextType | undefined>(undefined);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null);

  // Restore a real session saved by `signIn`, and verify/hydrate against httpOnly session cookies via /api/auth/me.
  useEffect(() => {
    let cancelled = false;
    const stored = readStoredUser();
    if (stored) {
      if (!stored.name) {
        stored.name = stored.email ? stored.email.split('@')[0] : 'User';
      }
      // eslint-disable-next-line react-hooks/set-state-in-effect -- syncing from browser storage once on mount
      setUser(stored);
    }

    fetch('/api/auth/me', { credentials: 'include' })
      .then(async (res) => {
        if (res.status === 401) {
          if (!cancelled && stored) {
            for (const s of [window.localStorage, window.sessionStorage]) {
              s.removeItem('auth_user');
              s.removeItem('auth_token');
              s.removeItem('auth_refresh_token');
              s.removeItem('auth_expires_at');
            }
            window.dispatchEvent(new Event('storage'));
            setUser(null);
          }
          return null;
        }
        if (!res.ok) return null;
        const data = (await res.json()) as { user?: User };
        return data.user ?? null;
      })
      .then((me) => {
        if (cancelled || !me) return;
        if (!me.name) {
          me.name = me.email ? me.email.split('@')[0] : 'User';
        }
        try {
          window.localStorage.setItem('auth_user', JSON.stringify(me));
          window.dispatchEvent(new Event('storage'));
        } catch {
          /* ignore storage errors */
        }
        setUser(me);
      })
      .catch(() => {
        /* unauthenticated or offline */
      });

    return () => {
      cancelled = true;
    };
  }, []);

  const login = useCallback((role: UserRole) => {
    // Entering a demo workspace ends any real session so it isn't restored on reload.
    if (readStoredUser()) void endSession();
    setUser(DEMO_USERS[role]);
  }, []);

  const signIn = useCallback(async (email: string, password: string, options?: { remember?: boolean }) => {
    const signedIn = await loginWithPassword(email, password, options?.remember ?? false);
    setUser(signedIn);
    return signedIn;
  }, []);

  const signUp = useCallback(async (fullName: string, email: string, password: string) => {
    const created = await registerAccount(fullName, email, password);
    setUser(created);
    return created;
  }, []);

  const logout = useCallback(async () => {
    setUser(null);
    try {
      await endSession();
    } catch {
      // ignore
    }
    if (typeof window !== 'undefined') {
      window.location.href = '/login';
    }
  }, []);

  const switchRole = useCallback((role: UserRole) => {
    setUser(DEMO_USERS[role]);
  }, []);

  const can = useCallback(
    (permission: string) => {
      if (!user) return false;
      return hasPermission(user.role, permission);
    },
    [user]
  );

  const canAccessNav = useCallback(
    (navItem: string) => {
      if (!user) return false;
      return hasNavAccess(user.role, navItem);
    },
    [user]
  );

  return (
    <AuthContext value={{
      user,
      isAuthenticated: !!user,
      login,
      signIn,
      signUp,
      logout,
      switchRole,
      can,
      canAccessNav,
    }}>
      {children}
    </AuthContext>
  );
}

export function useAuth() {
  const context = useContext(AuthContext);
  if (context === undefined) {
    throw new Error('useAuth must be used within an AuthProvider');
  }
  return context;
}

export { ROLE_CONFIGS, hasPermission, hasNavAccess };
