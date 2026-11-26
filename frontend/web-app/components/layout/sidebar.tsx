'use client';

import Link from 'next/link';
import { usePathname } from 'next/navigation';
import { useAuth, NAV_ITEMS } from '@/lib/auth';
import { cn } from '@/lib/utils';
import {
  LayoutDashboard, Users, ClipboardList, Package, Home, UserCheck,
  Heart, MessageSquare, Building2, ShieldCheck, BarChart3, Settings,
  ChevronLeft, ChevronRight, LogOut, UserCircle,
} from 'lucide-react';
import { useState, useEffect } from 'react';
import { Button } from '@/components/ui/button';
import { Tooltip, TooltipContent, TooltipProvider, TooltipTrigger } from '@/components/ui/tooltip';

const navConfig = [
  { id: NAV_ITEMS.DASHBOARD, label: 'Command Center', icon: LayoutDashboard, href: '/dashboard' },
  { id: NAV_ITEMS.CITIZEN_PORTAL, label: 'Citizen Portal', icon: UserCircle, href: '/citizen' },
  { id: NAV_ITEMS.CASES, label: 'Cases', icon: ClipboardList, href: '/cases' },
  { id: NAV_ITEMS.RESOURCES, label: 'Resources', icon: Package, href: '/resources' },
  { id: NAV_ITEMS.SHELTERS, label: 'Shelters', icon: Home, href: '/shelters' },
  { id: NAV_ITEMS.VOLUNTEERS, label: 'Volunteers', icon: UserCheck, href: '/volunteers' },
  { id: NAV_ITEMS.DONORS, label: 'Donors', icon: Heart, href: '/donors' },
  { id: NAV_ITEMS.COMMUNICATIONS, label: 'Communications', icon: MessageSquare, href: '/communications' },
  { id: NAV_ITEMS.PARTNERS, label: 'Partners', icon: Building2, href: '/partners' },
  { id: NAV_ITEMS.AI_GOVERNANCE, label: 'AI Governance', icon: ShieldCheck, href: '/ai-governance' },
  { id: NAV_ITEMS.ANALYTICS, label: 'Analytics', icon: BarChart3, href: '/analytics' },
  { id: NAV_ITEMS.ADMIN, label: 'Admin', icon: Settings, href: '/admin' },
];

export function Sidebar() {
  const { user, canAccessNav, logout } = useAuth();
  const pathname = usePathname();
  const [collapsed, setCollapsed] = useState(false);
  const [mounted, setMounted] = useState(false);

  useEffect(() => {
    setMounted(true);
  }, []);

  const visibleNav = mounted ? navConfig.filter((item) => canAccessNav(item.id)) : navConfig;

  return (
    <TooltipProvider delay={0}>
      <aside
        className={cn(
          'flex h-screen flex-col border-r border-border bg-white transition-all duration-300 dark:bg-[var(--card)]',
          collapsed ? 'w-[68px]' : 'w-[240px]'
        )}
      >
        {/* Logo */}
        <div className={cn(
          'flex h-16 items-center border-b border-border px-4',
          collapsed ? 'justify-center' : 'gap-3'
        )}>
          <div className="flex size-9 items-center justify-center rounded-lg bg-white">
            <img
              src="/brand/Reliefhub_without_bg.png"
              alt="ReliefHub"
              className="h-8 w-auto"
              onError={(e) => {
                // Fallback if logo not found
                (e.target as HTMLImageElement).style.display = 'none';
              }}
            />
          </div>
          {!collapsed && (
            <span className="text-lg font-bold font-heading text-[var(--navy)]">
              ReliefHub
            </span>
          )}
        </div>

        {/* Navigation */}
        <nav className="flex-1 overflow-y-auto p-3 custom-scrollbar">
          <ul className="space-y-1">
            {visibleNav.map((item) => {
              const isActive = pathname === item.href || pathname.startsWith(item.href + '/');
              const Icon = item.icon;

              const link = (
                <Link
                  key={item.id}
                  href={item.href}
                  className={cn(
                    'flex items-center gap-3 rounded-lg px-3 py-2.5 text-sm font-medium transition-colors',
                    isActive
                      ? 'brand-gradient text-white shadow-sm'
                      : 'text-muted-foreground hover:bg-[var(--surface)] hover:text-foreground',
                    collapsed && 'justify-center px-2'
                  )}
                >
                  <Icon className="size-5 shrink-0" />
                  {!collapsed && <span>{item.label}</span>}
                </Link>
              );

              if (collapsed) {
                return (
                  <li key={item.id}>
                    <Tooltip>
                      <TooltipTrigger render={link} />
                      <TooltipContent side="right" className="text-xs">
                        {item.label}
                      </TooltipContent>
                    </Tooltip>
                  </li>
                );
              }

              return <li key={item.id}>{link}</li>;
            })}
          </ul>
        </nav>

        {/* User section */}
        <div className="border-t border-border p-3">
          {!collapsed && user && (
            <div className="mb-2 rounded-lg bg-[var(--surface)] p-2.5">
              <p className="text-xs font-semibold text-foreground truncate">{user.name || user.email || 'User'}</p>
              <p className="text-[10px] text-muted-foreground truncate">{user.organisation || user.role}</p>
            </div>
          )}
          <div className="flex items-center justify-between">
            <Button
              variant="ghost"
              size="icon-sm"
              onClick={() => setCollapsed(!collapsed)}
              aria-label={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
            >
              {collapsed ? <ChevronRight className="size-4" /> : <ChevronLeft className="size-4" />}
            </Button>
            {!collapsed && (
              <Button variant="ghost" size="icon-sm" onClick={logout} aria-label="Sign out">
                <LogOut className="size-4" />
              </Button>
            )}
          </div>
        </div>
      </aside>
    </TooltipProvider>
  );
}
