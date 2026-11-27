'use client';

import { useAuth, ROLE_CONFIGS } from '@/lib/auth';
import { UserRole } from '@/types';
import { Button } from '@/components/ui/button';
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select';
import { Shield } from 'lucide-react';

/**
 * Dev-only role switcher to preview every role's UI.
 */
export function RoleSwitcher() {
  const { user, switchRole } = useAuth();

  // RoleSwitcher is visible only to system_admin in development
  if (!user || user.role !== 'system_admin' || process.env.NODE_ENV === 'production') {
    return null;
  }

  return (
    <div className="flex items-center gap-2">
      <Shield className="size-4 text-muted-foreground" />
      <Select
        value={user.role}
        onValueChange={async (v) => {
          try {
            await switchRole(v as UserRole);
          } catch {
            // ignore
          }
        }}
      >
        <SelectTrigger className="h-8 w-[200px] text-xs">
          <SelectValue />
        </SelectTrigger>
        <SelectContent>
          {Object.values(ROLE_CONFIGS).map((config) => (
            <SelectItem key={config.role} value={config.role} className="text-xs">
              <span className="flex items-center gap-2">
                <span
                  className="size-2 rounded-full"
                  style={{ backgroundColor: config.color }}
                />
                {config.label}
              </span>
            </SelectItem>
          ))}
        </SelectContent>
      </Select>
    </div>
  );
}
