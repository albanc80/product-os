import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  ChangeEvent,
  GapItem,
  ImportReport,
  Link,
  Objective,
  PagedResult,
  Person,
  RegisterDescriptor,
  RegisterRecord,
  SearchHit,
  AssistantAnswer,
  AssistantConfig,
  AssistantConfigUpdate,
  AssistantConnectionTest,
  AssistantModelCatalog,
  AssistantStatus,
  LintFinding,
  Workspace,
  CreateWorkspaceRequest,
  UpdateWorkspaceRequest,
  CreatePersonRequest,
  UpdatePersonRequest,
  KeyResult,
  KeyResultRequest
} from './models';

export interface RegisterListOptions {
  skip?: number;
  take?: number;
  sort?: string;
  desc?: boolean;
  q?: string;
  includeDeleted?: boolean;
}

/** Thin typed wrapper over the ProductOS REST API. All paths are proxied to the .NET API. */
@Injectable({ providedIn: 'root' })
export class Api {
  private readonly http = inject(HttpClient);
  private readonly base = '/api';

  // ---- Registers (generic pipeline) ----
  registers(): Observable<RegisterDescriptor[]> {
    return this.http.get<RegisterDescriptor[]>(`${this.base}/registers`);
  }

  metadata(slug: string): Observable<RegisterDescriptor> {
    return this.http.get<RegisterDescriptor>(`${this.base}/registers/${slug}/metadata`);
  }

  list(slug: string, opts: RegisterListOptions = {}): Observable<PagedResult<RegisterRecord>> {
    let params = new HttpParams()
      .set('skip', String(opts.skip ?? 0))
      .set('take', String(opts.take ?? 25))
      .set('desc', String(opts.desc ?? true));
    if (opts.sort) params = params.set('sort', opts.sort);
    if (opts.q) params = params.set('q', opts.q);
    if (opts.includeDeleted) params = params.set('includeDeleted', 'true');
    return this.http.get<PagedResult<RegisterRecord>>(`${this.base}/registers/${slug}`, { params });
  }

  record(slug: string, id: string): Observable<RegisterRecord> {
    return this.http.get<RegisterRecord>(`${this.base}/registers/${slug}/${id}`);
  }

  create(slug: string, body: Record<string, unknown>): Observable<RegisterRecord> {
    return this.http.post<RegisterRecord>(`${this.base}/registers/${slug}`, body);
  }

  update(slug: string, id: string, body: Record<string, unknown>): Observable<RegisterRecord> {
    return this.http.put<RegisterRecord>(`${this.base}/registers/${slug}/${id}`, body);
  }

  remove(slug: string, id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/registers/${slug}/${id}`);
  }

  // ---- Gap report (§5.4) ----
  gaps(): Observable<GapItem[]> {
    return this.http.get<GapItem[]>(`${this.base}/gaps`);
  }

  gapsFor(slug: string): Observable<GapItem[]> {
    return this.http.get<GapItem[]>(`${this.base}/gaps/${slug}`);
  }

  // ---- OKRs (§4.2) ----
  okrs(): Observable<Objective[]> {
    return this.http.get<Objective[]>(`${this.base}/okrs`);
  }

  createKeyResult(objectiveId: string, body: KeyResultRequest): Observable<KeyResult> {
    return this.http.post<KeyResult>(`${this.base}/okrs/objectives/${objectiveId}/key-results`, body);
  }

  updateKeyResult(id: string, body: KeyResultRequest): Observable<KeyResult> {
    return this.http.put<KeyResult>(`${this.base}/okrs/key-results/${id}`, body);
  }

  deleteKeyResult(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/okrs/key-results/${id}`);
  }

  // ---- People directory (§5.1) ----
  people(includeInactive = false): Observable<Person[]> {
    const params = new HttpParams().set('includeInactive', String(includeInactive));
    return this.http.get<Person[]>(`${this.base}/people`, { params });
  }

  createPerson(body: CreatePersonRequest): Observable<Person> {
    return this.http.post<Person>(`${this.base}/people`, body);
  }

  updatePerson(id: string, body: UpdatePersonRequest): Observable<Person> {
    return this.http.put<Person>(`${this.base}/people/${id}`, body);
  }

  deletePerson(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/people/${id}`);
  }

  // ---- Cross-register search (§5.3) ----
  search(q: string, max = 50): Observable<SearchHit[]> {
    const params = new HttpParams().set('q', q).set('max', String(max));
    return this.http.get<SearchHit[]>(`${this.base}/search`, { params });
  }

  // ---- Audit trail (§5.7) ----
  history(entityType: string, entityId: string): Observable<ChangeEvent[]> {
    return this.http.get<ChangeEvent[]>(`${this.base}/history/${entityType}/${entityId}`);
  }

  // ---- Relationship graph (§5.2) ----
  links(entityType: string, entityId: string): Observable<Link[]> {
    return this.http.get<Link[]>(`${this.base}/links/${entityType}/${entityId}`);
  }

  // ---- Workspaces (top-level product containers) ----
  /** Active workspaces; pass `includeDeleted` to also list soft-deleted ones (restore UI). */
  workspaces(includeDeleted = false): Observable<Workspace[]> {
    const params = new HttpParams().set('includeDeleted', String(includeDeleted));
    return this.http.get<Workspace[]>(`${this.base}/workspaces`, { params });
  }

  workspace(id: string): Observable<Workspace> {
    return this.http.get<Workspace>(`${this.base}/workspaces/${id}`);
  }

  createWorkspace(body: CreateWorkspaceRequest): Observable<Workspace> {
    return this.http.post<Workspace>(`${this.base}/workspaces`, body);
  }

  updateWorkspace(id: string, body: UpdateWorkspaceRequest): Observable<Workspace> {
    return this.http.put<Workspace>(`${this.base}/workspaces/${id}`, body);
  }

  /** Soft-delete (owner or Admin). Restorable within 30 days, then auto-purged. */
  deleteWorkspace(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/workspaces/${id}`);
  }

  restoreWorkspace(id: string): Observable<void> {
    return this.http.post<void>(`${this.base}/workspaces/${id}/restore`, {});
  }

  /** Hard-delete a workspace and all its scoped data immediately (Admin only). */
  purgeWorkspace(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/workspaces/${id}/purge`);
  }

  // ---- Workbook import (§9, admin) ----
  importWorkbook(file: File): Observable<ImportReport> {
    const form = new FormData();
    form.append('file', file, file.name);
    return this.http.post<ImportReport>(`${this.base}/import/workbook`, form);
  }

  // ---- AI assistant (§5, grounded + read-only) ----
  /** Reports whether a live model is wired; drives graceful degradation in the UI. */
  assistantStatus(): Observable<AssistantStatus> {
    return this.http.get<AssistantStatus>(`${this.base}/assistant/status`);
  }

  /**
   * Grounded Q&A over the Product OS corpus (§5.5 feature #1).
   * Optional per-request overrides let the Settings screen tune answer style/length; omitted
   * fields fall through to the server-side defaults (backward compatible).
   */
  assistantAsk(
    question: string,
    overrides?: { temperature?: number; maxOutputTokens?: number }
  ): Observable<AssistantAnswer> {
    return this.http.post<AssistantAnswer>(`${this.base}/assistant/ask`, {
      question,
      temperature: overrides?.temperature,
      maxOutputTokens: overrides?.maxOutputTokens
    });
  }

  /** Offline, rule-based consistency findings (§5.5 feature #4). Needs no AI. */
  assistantLint(): Observable<LintFinding[]> {
    return this.http.get<LintFinding[]>(`${this.base}/assistant/lint`);
  }

  // ---- AI assistant connection settings (Admin-only, Settings screen) ----
  /** Current local connection settings; the API key is reported only as `apiKeySet`. */
  assistantConfig(): Observable<AssistantConfig> {
    return this.http.get<AssistantConfig>(`${this.base}/assistant/config`);
  }

  /** Persists connection settings to the local .env file (takes effect on API restart). */
  saveAssistantConfig(update: AssistantConfigUpdate): Observable<AssistantConfig> {
    return this.http.put<AssistantConfig>(`${this.base}/assistant/config`, update);
  }

  testAssistantConnection(update: AssistantConfigUpdate): Observable<AssistantConnectionTest> {
    return this.http.post<AssistantConnectionTest>(`${this.base}/assistant/config/test`, update);
  }

  assistantModels(update: AssistantConfigUpdate): Observable<AssistantModelCatalog> {
    return this.http.post<AssistantModelCatalog>(`${this.base}/assistant/config/models`, update);
  }
}
