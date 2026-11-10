import { FieldDescriptor, RegisterDescriptor, RegisterRecord } from '../core/models';

const GUID_RE = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;
const LABELISH = /(name|title|component|domain|customer|objective|decision|summary|criterion|lesson|item|principle|stakeholder)/i;

export function isGuid(value: unknown): value is string {
  return typeof value === 'string' && GUID_RE.test(value);
}

/** Fields that are internal plumbing — hidden from generic grids/forms. */
export const HIDDEN_FIELDS = new Set([
  'id',
  'workspaceId',
  'isDeleted',
  'createdBy',
  'createdAt',
  'updatedBy',
  'updatedAt'
]);

export function visibleFields(descriptor: RegisterDescriptor | undefined): FieldDescriptor[] {
  if (!descriptor) return [];
  return descriptor.fields.filter((f) => !HIDDEN_FIELDS.has(camel(f.name)));
}

/** camelCase a PascalCase field name to match the JSON payload keys. */
export function camel(name: string): string {
  if (!name) return name;
  return name.charAt(0).toLowerCase() + name.slice(1);
}

/** Pick the most human-friendly field to use as a record's title. */
export function labelField(descriptor: RegisterDescriptor | undefined): string | undefined {
  const fields = visibleFields(descriptor).filter((f) => f.clrType === 'String');
  const preferred = fields.find((f) => LABELISH.test(f.name));
  return camel((preferred ?? fields[0])?.name ?? '');
}

export function recordLabel(
  record: RegisterRecord,
  descriptor: RegisterDescriptor | undefined
): string {
  const key = labelField(descriptor);
  const value = key ? record[key] : undefined;
  if (typeof value === 'string' && value.trim()) return value;
  return typeof record['id'] === 'string' ? (record['id'] as string).slice(0, 8) : '(untitled)';
}

/** Render any JSON value as display text for grids/detail views. */
export function displayValue(value: unknown): string {
  if (value === null || value === undefined || value === '') return '—';
  if (typeof value === 'boolean') return value ? 'Yes' : 'No';
  if (Array.isArray(value)) return value.map(displayValue).join(', ');
  if (typeof value === 'object') return JSON.stringify(value);
  const s = String(value);
  // ISO date → local short date
  if (/^\d{4}-\d{2}-\d{2}T/.test(s)) {
    const d = new Date(s);
    if (!Number.isNaN(d.getTime())) return d.toLocaleString();
  }
  return s;
}
