'use client';

import React from 'react';
import { AlertTriangle, RefreshCw, Inbox } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Skeleton } from '@/components/ui/skeleton';

interface QueryStateProps {
  isLoading?: boolean;
  error?: Error | null;
  onRetry?: () => void;
  isEmpty?: boolean;
  emptyTitle?: string;
  emptyMessage?: string;
  skeletonCount?: number;
  skeletonHeight?: string;
  children: React.ReactNode;
}

export function QueryState({
  isLoading,
  error,
  onRetry,
  isEmpty,
  emptyTitle = 'No data available',
  emptyMessage = 'There are no records matching your current criteria.',
  skeletonCount = 3,
  skeletonHeight = 'h-24',
  children,
}: QueryStateProps) {
  if (isLoading) {
    return (
      <div className="space-y-3 w-full py-2">
        {Array.from({ length: skeletonCount }).map((_, i) => (
          <Skeleton key={i} className={`w-full ${skeletonHeight} rounded-xl bg-muted/60 animate-pulse`} />
        ))}
      </div>
    );
  }

  if (error) {
    return (
      <div className="flex flex-col items-center justify-center p-8 text-center rounded-xl border border-destructive/20 bg-destructive/5 my-4">
        <AlertTriangle className="size-8 text-destructive mb-3" />
        <h3 className="text-sm font-semibold text-foreground">Failed to load data</h3>
        <p className="text-xs text-muted-foreground mt-1 max-w-md">
          {error.message || 'An error occurred while fetching information from the server.'}
        </p>
        {onRetry && (
          <Button
            variant="outline"
            size="sm"
            onClick={onRetry}
            className="mt-4 gap-1.5 text-xs border-destructive/30 hover:bg-destructive/10"
          >
            <RefreshCw className="size-3.5" />
            Retry
          </Button>
        )}
      </div>
    );
  }

  if (isEmpty) {
    return (
      <div className="flex flex-col items-center justify-center p-12 text-center rounded-xl border border-dashed border-border bg-card/50 my-4">
        <div className="size-12 rounded-full bg-muted/50 flex items-center justify-center mb-3 text-muted-foreground">
          <Inbox className="size-6" />
        </div>
        <h3 className="text-sm font-semibold text-foreground">{emptyTitle}</h3>
        <p className="text-xs text-muted-foreground mt-1 max-w-sm">{emptyMessage}</p>
      </div>
    );
  }

  return <>{children}</>;
}
