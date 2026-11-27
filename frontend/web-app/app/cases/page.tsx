'use client';

import { useState, useMemo } from 'react';
import { useQuery } from '@tanstack/react-query';
import { getAssistanceRequests } from '@/lib/api';
import { AppShell } from '@/components/layout/app-shell';
import {
  AssistanceRequest, Priority, RequestCategory, RequestStatus
} from '@/types';
import {
  PriorityBadge, StatusBadge, CategoryIcon, ConfidenceRing
} from '@/components/shared/badges';
import {
  LayoutGrid, List, Search, Filter, Flame, Users, MapPin,
  Sparkles, CheckCircle2, AlertTriangle, ArrowRight, Eye, Phone,
  X, Check, GitMerge, FileText
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import {
  Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription
} from '@/components/ui/dialog';
import { toast } from 'sonner';

export default function CasesPage() {
  const [viewMode, setViewMode] = useState<'kanban' | 'table'>('kanban');
  const [search, setSearch] = useState('');
  const [priorityFilter, setPriorityFilter] = useState<string>('all');
  const [categoryFilter, setCategoryFilter] = useState<string>('all');
  const [selectedCase, setSelectedCase] = useState<AssistanceRequest | null>(null);

  const { data: requests = [], isLoading } = useQuery({
    queryKey: ['assistanceRequests'],
    queryFn: () => getAssistanceRequests(),
  });

  // Local state to support live status changes in demo
  const [cases, setCases] = useState<AssistanceRequest[] | null>(null);
  const currentCases = cases || requests;

  const filteredCases = useMemo(() => {
    return currentCases.filter((c) => {
      if (search) {
        const q = search.toLowerCase();
        const matchesName = c.citizenName.toLowerCase().includes(q);
        const matchesId = c.id.toLowerCase().includes(q);
        const matchesDesc = c.description.toLowerCase().includes(q);
        if (!matchesName && !matchesId && !matchesDesc) return false;
      }
      if (priorityFilter !== 'all' && c.priority !== priorityFilter) return false;
      if (categoryFilter !== 'all' && c.category !== categoryFilter) return false;
      return true;
    });
  }, [currentCases, search, priorityFilter, categoryFilter]);

  // Kanban column definitions
  const columns: { id: string; label: string; statuses: RequestStatus[]; color: string }[] = [
    { id: 'intake', label: 'Intake / Submitted', statuses: ['submitted'], color: 'border-blue-500' },
    { id: 'review', label: 'Under Review', statuses: ['under_review'], color: 'border-amber-500' },
    { id: 'approved', label: 'Verified & Approved', statuses: ['verified', 'approved'], color: 'border-emerald-500' },
    { id: 'dispatched', label: 'Allocated & En Route', statuses: ['allocated', 'dispatched'], color: 'border-purple-500' },
    { id: 'delivered', label: 'Delivered / Resolved', statuses: ['delivered', 'closed'], color: 'border-slate-500' },
  ];

  const handleUpdateStatus = (id: string, newStatus: RequestStatus) => {
    const updated = currentCases.map((c) =>
      c.id === id ? { ...c, status: newStatus } : c
    );
    setCases(updated);
    if (selectedCase && selectedCase.id === id) {
      setSelectedCase({ ...selectedCase, status: newStatus });
    }
    toast.success(`Case ${id} status updated to ${newStatus.replace('_', ' ').toUpperCase()}`);
  };

  return (
    <AppShell>
      <div className="flex h-full flex-col p-4 sm:p-6 space-y-4">
        {/* ── Top Bar ── */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 border-b border-border pb-4">
          <div>
            <h1 className="font-heading text-xl sm:text-2xl font-extrabold text-foreground flex items-center gap-2">
              <span>Case Management</span>
              <span className="rounded-full bg-primary/10 px-2.5 py-0.5 text-xs font-semibold text-primary">
                {filteredCases.length} Cases
              </span>
            </h1>
            <p className="text-xs text-muted-foreground mt-0.5">
              Triage, verify, and track individual humanitarian assistance requests
            </p>
          </div>

          <div className="flex items-center gap-2">
            {/* View Switcher */}
            <div className="flex rounded-lg border border-border bg-[var(--surface)] p-1 text-xs">
              <button
                onClick={() => setViewMode('kanban')}
                className={`flex items-center gap-1.5 rounded-md px-2.5 py-1 font-medium transition-colors ${
                  viewMode === 'kanban' ? 'bg-card text-foreground shadow-xs font-semibold' : 'text-muted-foreground'
                }`}
              >
                <LayoutGrid className="size-3.5" />
                <span>Kanban</span>
              </button>
              <button
                onClick={() => setViewMode('table')}
                className={`flex items-center gap-1.5 rounded-md px-2.5 py-1 font-medium transition-colors ${
                  viewMode === 'table' ? 'bg-card text-foreground shadow-xs font-semibold' : 'text-muted-foreground'
                }`}
              >
                <List className="size-3.5" />
                <span>Table</span>
              </button>
            </div>
          </div>
        </div>

        {/* ── Filters Bar ── */}
        <div className="flex flex-wrap items-center gap-2.5">
          <div className="relative w-full sm:w-64">
            <Search className="pointer-events-none absolute left-2.5 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
            <Input
              placeholder="Filter by citizen or ID..."
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              className="h-8 pl-8 text-xs bg-card"
            />
          </div>

          <select
            value={priorityFilter}
            onChange={(e) => setPriorityFilter(e.target.value)}
            className="h-8 rounded-lg border border-border bg-card px-2.5 text-xs text-foreground"
          >
            <option value="all">All Priorities</option>
            <option value="critical">Critical</option>
            <option value="high">High</option>
            <option value="medium">Medium</option>
            <option value="low">Low</option>
          </select>

          <select
            value={categoryFilter}
            onChange={(e) => setCategoryFilter(e.target.value)}
            className="h-8 rounded-lg border border-border bg-card px-2.5 text-xs text-foreground"
          >
            <option value="all">All Categories</option>
            <option value="food">Food</option>
            <option value="water">Water</option>
            <option value="shelter">Shelter</option>
            <option value="medical">Medical</option>
            <option value="clothing">Clothing</option>
            <option value="transport">Rescue Transport</option>
          </select>
        </div>

        {/* ── KANBAN VIEW ── */}
        {viewMode === 'kanban' && (
          <div className="flex-1 overflow-x-auto custom-scrollbar">
            <div className="flex gap-4 min-w-[1200px] h-full pb-4 items-start">
              {columns.map((col) => {
                const colCases = filteredCases.filter((c) =>
                  col.statuses.includes(c.status)
                );

                return (
                  <div
                    key={col.id}
                    className="flex-1 flex flex-col rounded-2xl border border-border bg-[var(--surface)] p-3 max-h-[calc(100vh-210px)]"
                  >
                    {/* Column Header */}
                    <div className={`flex items-center justify-between border-b-2 ${col.color} pb-2 mb-3`}>
                      <span className="font-heading font-bold text-xs text-foreground uppercase tracking-wider">
                        {col.label}
                      </span>
                      <span className="rounded-full bg-card px-2 py-0.5 text-xs font-mono font-semibold text-muted-foreground">
                        {colCases.length}
                      </span>
                    </div>

                    {/* Column Cards */}
                    <div className="flex-1 overflow-y-auto space-y-2.5 custom-scrollbar pr-1">
                      {colCases.map((c) => (
                        <div
                          key={c.id}
                          onClick={() => setSelectedCase(c)}
                          className="cursor-pointer rounded-xl border border-border bg-card p-3 shadow-xs hover:border-[var(--brand-orange)] hover:shadow-md transition-all space-y-2"
                        >
                          <div className="flex items-center justify-between">
                            <PriorityBadge priority={c.priority} size="sm" />
                            <span className="font-mono text-[10px] text-muted-foreground font-semibold">
                              {c.id}
                            </span>
                          </div>

                          <h4 className="font-bold text-xs text-foreground line-clamp-1">
                            {c.citizenName}
                          </h4>

                          <p className="text-[11px] text-muted-foreground line-clamp-2 leading-relaxed">
                            {c.description}
                          </p>

                          <div className="flex items-center justify-between pt-1 border-t border-border/60 text-[10px] text-muted-foreground">
                            <CategoryIcon category={c.category} showLabel />
                            <div className="flex items-center gap-1 text-slate-400">
                              <MapPin className="size-3" />
                              <span>{c.location.district}</span>
                            </div>
                          </div>
                        </div>
                      ))}

                      {colCases.length === 0 && (
                        <div className="p-6 text-center text-xs text-muted-foreground border border-dashed border-border rounded-xl">
                          No cases in this stage
                        </div>
                      )}
                    </div>
                  </div>
                );
              })}
            </div>
          </div>
        )}

        {/* ── TABLE VIEW ── */}
        {viewMode === 'table' && (
          <div className="flex-1 rounded-2xl border border-border bg-card overflow-hidden flex flex-col shadow-sm">
            <div className="flex-1 overflow-auto custom-scrollbar">
              <table className="w-full text-left text-xs">
                <thead className="bg-[var(--surface)] border-b border-border text-muted-foreground font-semibold sticky top-0">
                  <tr>
                    <th className="py-3 px-4">Case ID</th>
                    <th className="py-3 px-4">Citizen</th>
                    <th className="py-3 px-4">Priority</th>
                    <th className="py-3 px-4">Category</th>
                    <th className="py-3 px-4">Status</th>
                    <th className="py-3 px-4">District</th>
                    <th className="py-3 px-4">AI Score</th>
                    <th className="py-3 px-4 text-right">Actions</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-border/60">
                  {filteredCases.map((c) => (
                    <tr
                      key={c.id}
                      onClick={() => setSelectedCase(c)}
                      className="cursor-pointer hover:bg-[var(--surface)] transition-colors"
                    >
                      <td className="py-3 px-4 font-mono font-semibold text-primary">{c.id}</td>
                      <td className="py-3 px-4 font-bold text-foreground">{c.citizenName}</td>
                      <td className="py-3 px-4"><PriorityBadge priority={c.priority} size="sm" /></td>
                      <td className="py-3 px-4"><CategoryIcon category={c.category} showLabel /></td>
                      <td className="py-3 px-4"><StatusBadge status={c.status} size="sm" /></td>
                      <td className="py-3 px-4 text-muted-foreground">{c.location.district}</td>
                      <td className="py-3 px-4 font-mono font-bold text-violet-600 dark:text-violet-400">
                        {c.aiRecommendation?.confidence || c.urgencyScore}%
                      </td>
                      <td className="py-3 px-4 text-right">
                        <Button
                          variant="ghost"
                          size="xs"
                          onClick={(e) => {
                            e.stopPropagation();
                            setSelectedCase(c);
                          }}
                        >
                          <Eye className="size-3.5 mr-1" /> View
                        </Button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}

        {/* ── Case Inspection Dialog ── */}
        {selectedCase && (
          <Dialog open={!!selectedCase} onOpenChange={() => setSelectedCase(null)}>
            <DialogContent className="max-w-2xl max-h-[85vh] overflow-y-auto custom-scrollbar">
              <DialogHeader>
                <div className="flex items-center gap-2 mb-1">
                  <PriorityBadge priority={selectedCase.priority} />
                  <span className="font-mono text-xs font-bold text-muted-foreground">
                    {selectedCase.id}
                  </span>
                </div>
                <DialogTitle className="text-xl font-heading font-bold text-foreground">
                  {selectedCase.citizenName}
                </DialogTitle>
                <DialogDescription className="text-xs text-muted-foreground">
                  Submitted {new Date(selectedCase.createdAt).toLocaleString()} | Location: {selectedCase.location.address || selectedCase.location.district}
                </DialogDescription>
              </DialogHeader>

              <div className="space-y-4 pt-2 text-xs">
                {/* Description */}
                <div className="rounded-xl bg-[var(--surface)] p-3 border border-border">
                  <p className="font-semibold text-muted-foreground mb-1">Incident Description</p>
                  <p className="text-foreground leading-relaxed">{selectedCase.description}</p>
                </div>

                {/* AI Rationale Box */}
                <div className="rounded-xl border border-violet-500/30 bg-violet-500/5 p-3.5 space-y-2">
                  <div className="flex items-center justify-between">
                    <span className="flex items-center gap-1.5 font-bold text-violet-700 dark:text-violet-300">
                      <Sparkles className="size-4 text-violet-500" />
                      AI Automated Analysis
                    </span>
                    <span className="font-mono font-bold text-violet-600 dark:text-violet-400">
                      Confidence: {selectedCase.aiRecommendation?.confidence || 90}%
                    </span>
                  </div>
                  <div className="space-y-1 text-muted-foreground">
                    {selectedCase.aiRecommendation?.rationale.map((r, idx) => (
                      <p key={idx}>• {r}</p>
                    )) || <p>Prioritized based on household vulnerability and flood danger metrics.</p>}
                  </div>
                </div>

                {/* Workflow Transitions */}
                <div className="pt-2 border-t border-border space-y-2">
                  <p className="font-semibold text-muted-foreground uppercase tracking-wider text-[11px]">
                    Workflow Status Update
                  </p>
                  <div className="flex flex-wrap gap-2">
                    <Button
                      size="sm"
                      variant="outline"
                      onClick={() => handleUpdateStatus(selectedCase.id, 'under_review')}
                    >
                      Mark Under Review
                    </Button>
                    <Button
                      size="sm"
                      variant="outline"
                      onClick={() => handleUpdateStatus(selectedCase.id, 'approved')}
                      className="text-emerald-600 hover:text-emerald-700"
                    >
                      Approve Request
                    </Button>
                    <Button
                      size="sm"
                      variant="outline"
                      onClick={() => handleUpdateStatus(selectedCase.id, 'allocated')}
                      className="text-purple-600 hover:text-purple-700"
                    >
                      Allocate Depot Stock
                    </Button>
                    <Button
                      size="sm"
                      variant="outline"
                      onClick={() => handleUpdateStatus(selectedCase.id, 'dispatched')}
                      className="text-orange-600 hover:text-orange-700"
                    >
                      Dispatch Field Team
                    </Button>
                    <Button
                      size="sm"
                      className="brand-gradient text-white ml-auto"
                      onClick={() => handleUpdateStatus(selectedCase.id, 'delivered')}
                    >
                      <CheckCircle2 className="size-4 mr-1.5" />
                      Mark Delivered & Close
                    </Button>
                  </div>
                </div>
              </div>
            </DialogContent>
          </Dialog>
        )}
      </div>
    </AppShell>
  );
}
