'use client';

import { createContext, useContext, useState, useCallback, useEffect, type ReactNode } from 'react';
import type { User, UserRole } from '@/types';
import { ROLE_CONFIGS, hasPermission, hasNavAccess, DEMO_CREDENTIALS } from './roles';
import { endSession, loginWithPassword, readStoredUser, fetchCurrentUser } from './session';

interface AuthContextType {
  user: User | null;
  isAuthenticated: boolean;
  isLoading: boolean;
  /** Real sign-in against `/api/auth/login`. Throws `AuthError` on failure. */
  signIn: (email: string, password: string, options?: { remember?: boolean }) => Promise<User>;
  logout: () => void;
  switchRole: (role: UserRole) => Promise<User>;
  can: (permission: string) => boolean;
  canAccessNav: (navItem: string) => boolean;
}

const AuthContext = createContext<AuthContextType | undefined>(undefined);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(() => readStoredUser());
  const [isLoading, setIsLoading] = useState(true);

  // Sync session on mount from /api/auth/me
  useEffect(() => {
    let mounted = true;

    fetchCurrentUser()
      .then((curr) => {
        if (mounted) {
          setUser(curr);
          setIsLoading(false);
        }
      })
      .catch(() => {
        if (mounted) {
          setIsLoading(false);
        }
      });

    return () => {
      mounted = false;
    };
  }, []);

  const signIn = useCallback(async (email: string, password: string, options?: { remember?: boolean }) => {
    const signedIn = await loginWithPassword(email, password, options?.remember ?? true);
    setUser(signedIn);
    return signedIn;
  }, []);

  const logout = useCallback(() => {
    setUser(null);
    void endSession();
    if (typeof window !== 'undefined') {
      window.location.href = '/login';
    }
  }, []);

  const switchRole = useCallback(
    async (role: UserRole) => {
      const creds = DEMO_CREDENTIALS[role];
      if (!creds) throw new Error(`Unknown role: ${role}`);
      const signedIn = await signIn(creds.email, creds.password);
      return signedIn;
    },
    [signIn]
  );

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
    <AuthContext.Provider
      value={{
        user,
        isAuthenticated: !!user,
        isLoading,
        signIn,
        logout,
        switchRole,
        can,
        canAccessNav,
      }}
    >
      {children}
    </AuthContext.Provider>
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
