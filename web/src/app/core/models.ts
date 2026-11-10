/**
 * TypeScript mirror of the ProductOS API contract (camelCase JSON).
 * Kept deliberately close to the C# models in ProductOs.Application.Models and
 * ProductOs.Domain.Entities so the config-driven UI can trust field names.
 */

export type GapKind = 'MissingRequired' | 'OpenMarker';

export type OkrStatus =
  | 'NotStarted'
  | 'OnTrack'
  | 'AtRisk'
  | 'Done'
  | 'Planned'
  | 'InProgress';

/** Field metadata that drives the generic grid + detail form. */
export interface FieldDescriptor {
  name: string;
  clrType: string;
  isRequired: boolean;
  isGap: boolean;
  gapHint?: string | null;
  isOwnerRef: boolean;
  enumValues?: string[] | null;
}

/** A register (one per workbook tab / module) — the SPA nav + grid source. */
export interface RegisterDescriptor {
  slug: string;
  displayName: string;
  layer: number;
  module: string;
  /** CLR entity type name (e.g. "Component") — used to address the history/links endpoints. */
  entityType: string;
  fields: FieldDescriptor[];
}

export interface PagedResult<T> {
  items: T[];
  total: number;
  skip: number;
  take: number;
}

/** An arbitrary register record. Always carries BaseEntity fields. */
export interface RegisterRecord {
  id: string;
  createdBy?: string | null;
  createdAt?: string;
  updatedBy?: string | null;
  updatedAt?: string | null;
  isDeleted?: boolean;
  [key: string]: unknown;
}

/** One open item in the Gap Report (§5.4) — successor to the workbook's [assign] tags. */
export interface GapItem {
  registerSlug: string;
  registerName: string;
  layer: number;
  entityId: string;
  entityLabel: string;
  field: string;
  kind: GapKind;
  hint?: string | null;
  marker?: string | null;
}

export interface SearchHit {
  registerSlug: string;
  registerName: string;
  layer: number;
  entityId: string;
  title: string;
  snippet?: string | null;
}

export interface Person {
  id: string;
  entraObjectId?: string | null;
  displayName: string;
  email?: string | null;
  title?: string | null;
  managerId?: string | null;
  suggestedArea?: string | null;
  isActive: boolean;
  createdAt?: string;
  updatedAt?: string | null;
}

export interface KeyResult {
  id: string;
  objectiveId: string;
  description: string;
  baseline?: string | null;
  target?: string | null;
  current?: string | null;
  unit?: string | null;
  linkedOutcome?: string | null;
  ownerId?: string | null;
  status: OkrStatus;
}

export interface Objective {
  id: string;
  title: string;
  description?: string | null;
  timeframe?: string | null;
  ownerId?: string | null;
  status: OkrStatus;
  keyResults: KeyResult[];
}

export interface ChangeEvent {
  id: string;
  entityType: string;
  entityId: string;
  action: string;
  changesJson?: string | null;
  changedBy?: string | null;
  changedAt: string;
}

/** A typed edge in the relationship graph (§5.2). */
export interface Link {
  id: string;
  fromType: string;
  fromId: string;
  toType: string;
  toId: string;
  type: string;
  note?: string | null;
}

/** One parsed change inside ChangeEvent.changesJson. */
export interface FieldChange {
  field: string;
  from?: unknown;
  to?: unknown;
}

export interface RegisterImportResult {
  sheet: string;
  register: string;
  inserted: number;
  updated: number;
  skipped: number;
}

export interface ImportReport {
  startedAt: string;
  completedAt: string;
  registers: RegisterImportResult[];
  unresolvedOwners: string[];
  warnings: string[];
  peopleCreated: number;
  totalInserted: number;
  totalUpdated: number;
  totalSkipped: number;
}

/** Severity of a consistency-linter finding (§5.5 feature #4). Mirrors the C# LintSeverity enum. */
export type LintSeverity = 'Info' | 'Warning' | 'Error';

/** Whether the AI assistant is wired to a live model — drives the Insights banner (§5). */
export interface AssistantStatus {
  configured: boolean;
  provider: string;
  model?: string | null;
  message: string;
}

/**
 * Admin-only view of the assistant's local connection settings (Settings screen). The API key is
 * write-only — the server reports only whether one is set (`apiKeySet`), never the raw value.
 */
export interface AssistantConfig {
  provider: string;
  endpoint?: string | null;
  deployment?: string | null;
  apiKeySet: boolean;
  temperature: number;
  maxOutputTokens: number;
  appliesOnRestart: boolean;
  managedExternally: boolean;
  providers: AssistantProvider[];
}

export interface AssistantProvider {
  id: string;
  label: string;
  defaultEndpoint: string | null;
  editableEndpoint: boolean;
  keyMode: 'none' | 'optional' | 'required' | 'azure';
  supportsTemperature: boolean;
}

/**
 * Update payload for the assistant connection form. A blank/omitted `apiKey` keeps the existing
 * secret; set `clearApiKey` to remove it. Temperature/maxOutputTokens are clamped server-side.
 */
export interface AssistantConfigUpdate {
  provider?: string;
  endpoint?: string | null;
  deployment?: string | null;
  apiKey?: string | null;
  clearApiKey?: boolean;
  temperature?: number;
  maxOutputTokens?: number;
}

export interface AssistantConnectionTest {
  connected: boolean;
  message: string;
}

export interface AssistantModelCatalog {
  models: { id: string; name?: string | null }[];
  truncated: boolean;
}

/** A grounded source the assistant used, surfaced so a human can verify the answer. */
export interface AssistantCitation {
  kind: string;
  label: string;
  reference: string;
}

/** The assistant's grounded, read-only answer (§5.5 feature #1). */
export interface AssistantAnswer {
  answer: string;
  citations: AssistantCitation[];
  grounded: boolean;
}

/** One cross-entity inconsistency from the offline linter (§5.5 feature #4). */
export interface LintFinding {
  rule: string;
  severity: LintSeverity;
  registerSlug: string;
  registerName: string;
  entityId: string;
  entityLabel: string;
  message: string;
  hint?: string | null;
}

/**
 * A workspace — the top-level container a product manager switches between to manage a distinct
 * product/portfolio. Mirrors WorkspaceDto. Scoped register data is isolated per workspace on the
 * server; the SPA sends the active id via the `X-Workspace-Id` header.
 */
export interface Workspace {
  id: string;
  name: string;
  key?: string | null;
  description?: string | null;
  color?: string | null;
  status: string;
  ownerUserId?: string | null;
  ownerName?: string | null;
  isDeleted: boolean;
  deletedAt?: string | null;
  /** Days left in the 30-day retention window before a soft-deleted workspace is purged. */
  daysUntilPurge?: number | null;
  createdAt: string;
  createdBy?: string | null;
  updatedAt?: string | null;
  updatedBy?: string | null;
}

/** Create payload for a workspace. */
export interface CreateWorkspaceRequest {
  name: string;
  key?: string | null;
  description?: string | null;
  color?: string | null;
}

/** Update payload for a workspace. `status` is optional (e.g. Active/Archived). */
export interface UpdateWorkspaceRequest {
  name: string;
  key?: string | null;
  description?: string | null;
  color?: string | null;
  status?: string | null;
}

/** Create payload for a person in the owner directory (§5.1). */
export interface CreatePersonRequest {
  displayName: string;
  email?: string | null;
  title?: string | null;
  suggestedArea?: string | null;
  managerId?: string | null;
}

/** Update payload for a person in the owner directory (§5.1). */
export interface UpdatePersonRequest {
  displayName: string;
  email?: string | null;
  title?: string | null;
  suggestedArea?: string | null;
  managerId?: string | null;
  isActive: boolean;
}

/** Create/update payload for a key result under an objective (§4.2). */
export interface KeyResultRequest {
  description: string;
  baseline?: string | null;
  target?: string | null;
  current?: string | null;
  unit?: string | null;
  linkedOutcome?: string | null;
  ownerId?: string | null;
  status: OkrStatus;
}

/** The four layers of the Product OS (spec §3). Layer 0 groups cross-cutting registers. */
export const LAYER_NAMES: Record<number, string> = {
  0: 'Cross-cutting',
  1: 'Strategic Foundation',
  2: 'Discovery',
  3: 'Delivery & Alignment',
  4: 'Cadence & Governance'
};

export function layerName(layer: number): string {
  return LAYER_NAMES[layer] ?? `Layer ${layer}`;
}
