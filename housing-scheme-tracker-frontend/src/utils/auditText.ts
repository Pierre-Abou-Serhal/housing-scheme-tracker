import type { AuditAction, AuditChange, AuditEvent } from '../services/auditService';
import { roleLabels, type Role } from '../services/authService';
import { formatMoney } from './formatMoney';
import { formatHomes } from './formatNumbers';
import { tenureLabels, tenures, type Tenure } from './schemeMetrics';
import { isStatus, statusLabels } from './schemeStatus';

// Plain-English wording for audit events (FSD §5.5, §5.10), for example
// "Changed status from Planning to Appraisal" or "Updated Market sale homes from 50 to 55".

/** Short names for the Action column of Audit → User activity. */
export const actionLabels: Record<AuditAction, string> = {
  SCHEME_CREATED: 'Scheme created',
  SCHEME_UPDATED: 'Scheme updated',
  STATUS_CHANGED: 'Status changed',
  SCHEME_DELETED: 'Scheme deleted',
  USER_ADDED: 'User added',
  ROLE_CHANGED: 'Role changed',
  USER_REMOVED: 'User removed',
  USER_RESTORED: 'User restored',
  PASSWORD_RESET: 'Password reset',
};

const fieldLabels: Record<string, string> = {
  name: 'Name',
  addressLine1: 'Address line 1',
  addressLine2: 'Address line 2',
  town: 'Town',
  postcode: 'Postcode',
  status: 'Status',
  role: 'Role',
  email: 'Email',
  state: 'State',
};

function isTenure(value: string): value is Tenure {
  return (tenures as string[]).includes(value);
}

/** "Market sale homes", "Social rent average value", "Postcode", … */
export function fieldLabel(field: string): string {
  const [group, tenure, part] = field.split('.');
  if (group === 'tenures' && tenure && isTenure(tenure)) {
    return `${tenureLabels[tenure]} ${part === 'averageValue' ? 'average value' : 'homes'}`;
  }
  return fieldLabels[field] ?? field;
}

function isRole(value: string): value is Role {
  return value in roleLabels;
}

/** A stored value as people read it: money in pounds, statuses and roles by name. */
export function formatValue(field: string, value: string | null): string {
  if (value === null || value === '') {
    return '–';
  }
  if (field.endsWith('.averageValue')) {
    return formatMoney(value);
  }
  if (field.endsWith('.homes')) {
    return formatHomes(Number(value));
  }
  if (field === 'status' && isStatus(value)) {
    return statusLabels[value];
  }
  if (field === 'role' && isRole(value)) {
    return roleLabels[value];
  }
  return value;
}

/** One line per changed field of a scheme edit. */
function describeChange({ field, oldValue, newValue }: AuditChange): string {
  const label = fieldLabel(field);
  if (oldValue === null || oldValue === '') {
    return `Set ${label} to ${formatValue(field, newValue)}`;
  }
  if (newValue === null || newValue === '') {
    return `Cleared ${label} (was ${formatValue(field, oldValue)})`;
  }
  return `Updated ${label} from ${formatValue(field, oldValue)} to ${formatValue(field, newValue)}`;
}

function changeOf(event: AuditEvent, field: string): AuditChange | undefined {
  return event.changes.find((change) => change.field === field);
}

/** What happened, in one or more short sentences. */
export function describeEvent(event: AuditEvent): string[] {
  switch (event.action) {
    case 'SCHEME_CREATED':
      return ['Created the scheme'];
    case 'SCHEME_UPDATED':
      return event.changes.length > 0 ? event.changes.map(describeChange) : ['Updated the scheme'];
    case 'STATUS_CHANGED': {
      const status = changeOf(event, 'status');
      return status
        ? [`Changed status from ${formatValue('status', status.oldValue)} to ${formatValue('status', status.newValue)}`]
        : ['Changed the status'];
    }
    case 'SCHEME_DELETED':
      return ['Deleted the scheme'];
    case 'USER_ADDED': {
      const role = changeOf(event, 'role');
      return [role ? `Added as ${formatValue('role', role.newValue)}` : 'Added the user'];
    }
    case 'ROLE_CHANGED': {
      const role = changeOf(event, 'role');
      return role
        ? [`Changed role from ${formatValue('role', role.oldValue)} to ${formatValue('role', role.newValue)}`]
        : ['Changed the role'];
    }
    case 'USER_REMOVED':
      return ['Removed the user'];
    case 'USER_RESTORED':
      return ['Restored the user'];
    case 'PASSWORD_RESET':
      return ['Reset the password'];
    default:
      return [event.action];
  }
}
