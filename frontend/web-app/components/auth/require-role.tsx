'use client';

import { useAuth } from '@/lib/auth';
import { UserRole } from '@/types';
import { type ReactNode } from 'react';

interface RequireRoleProps {
  roles: UserRole[];
  children: ReactNode;
  fallback?: ReactNode;
}

/**
 * Role-based guard component.
 * Renders children only if the current user has one of the allowed roles.
 */
export function RequireRole({ roles, children, fallback }: RequireRoleProps) {
  const { user } = useAuth();

  if (!user || !roles.includes(user.role)) {
    return fallback ?? null;
  }

  return <>{children}</>;
}

interface RequirePermissionProps {
  permission: string;
  children: ReactNode;
  fallback?: ReactNode;
}

/**
 * Permission-based guard component.
 */
export function RequirePermission({ permission, children, fallback }: RequirePermissionProps) {
  const { can } = useAuth();

  if (!can(permission)) {
    return fallback ?? null;
  }

  return <>{children}</>;
}
