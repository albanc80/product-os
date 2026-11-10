import { Objective } from '../core/models';
import type { OkrStatus } from '../core/models';

type Severity = 'success' | 'info' | 'warn' | 'danger' | 'secondary' | 'contrast';

export const okrStatusLabels: Record<OkrStatus, string> = {
  NotStarted: 'Not started',
  Planned: 'Planned',
  InProgress: 'In progress',
  OnTrack: 'On track',
  AtRisk: 'At risk',
  Done: 'Done'
};

/** Map an OKR status to a PrimeNG Tag severity. */
export function okrSeverity(status: OkrStatus): Severity {
  switch (status) {
    case 'Done':
      return 'success';
    case 'OnTrack':
    case 'InProgress':
      return 'info';
    case 'AtRisk':
      return 'danger';
    case 'Planned':
      return 'secondary';
    case 'NotStarted':
    default:
      return 'secondary';
  }
}

function num(value: string | null | undefined): number | null {
  if (value == null) return null;
  const match = String(value).replace(/,/g, '').match(/-?\d+(\.\d+)?/);
  if (!match) return null;
  const n = Number(match[0]);
  return Number.isFinite(n) ? n : null;
}

/**
 * Best-effort numeric progress for a Key Result: (current-baseline)/(target-baseline).
 * Returns null when the values aren't numeric.
 */
export function keyResultProgress(kr: {
  baseline?: string | null;
  target?: string | null;
  current?: string | null;
  status: OkrStatus;
}): number | null {
  if (kr.status === 'Done') return 100;
  const baseline = num(kr.baseline) ?? 0;
  const target = num(kr.target);
  const current = num(kr.current);
  if (target == null || current == null) return null;
  if (target === baseline) return current >= target ? 100 : 0;
  const pct = ((current - baseline) / (target - baseline)) * 100;
  return Math.max(0, Math.min(100, Math.round(pct)));
}

/** Average of the measurable key results; falls back to status when nothing is numeric. */
export function okrProgress(objective: Objective): number {
  const measured = objective.keyResults
    .map((kr) => keyResultProgress(kr))
    .filter((p): p is number => p != null);
  if (measured.length) {
    return Math.round(measured.reduce((a, b) => a + b, 0) / measured.length);
  }
  if (objective.status === 'Done') return 100;
  const done = objective.keyResults.filter((kr) => kr.status === 'Done').length;
  return objective.keyResults.length
    ? Math.round((done / objective.keyResults.length) * 100)
    : 0;
}
