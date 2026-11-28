import { describe, expect, it } from 'vitest';
import type { AuditAction, AuditChange, AuditEvent } from '../services/auditService';
import { describeEvent, fieldLabel } from './auditText';

function event(action: AuditAction, changes: AuditChange[] = []): AuditEvent {
  return {
    id: '1',
    occurredAt: '2026-11-27T10:15:00Z',
    actor: { id: '2', name: 'Sam Patel' },
    entityType: action.startsWith('SCHEME') || action === 'STATUS_CHANGED' ? 'SCHEME' : 'USER',
    entityId: '3',
    entityLabel: 'Wharf Road',
    action,
    changes,
    comment: null,
  };
}

describe('describeEvent', () => {
  it('uses the FSD wording for status changes and edits', () => {
    expect(describeEvent(event('STATUS_CHANGED', [{ field: 'status', oldValue: 'PLANNING', newValue: 'APPRAISAL' }]))).toEqual([
      'Changed status from Planning to Appraisal',
    ]);
    expect(describeEvent(event('SCHEME_UPDATED', [{ field: 'tenures.marketSale.homes', oldValue: '50', newValue: '55' }]))).toEqual([
      'Updated Market sale homes from 50 to 55',
    ]);
    expect(describeEvent(event('SCHEME_CREATED', [{ field: 'name', oldValue: null, newValue: 'Wharf Road' }]))).toEqual([
      'Created the scheme',
    ]);
  });

  it('shows money in pounds and one line per changed field', () => {
    expect(
      describeEvent(
        event('SCHEME_UPDATED', [
          { field: 'tenures.socialRent.averageValue', oldValue: '150000.00', newValue: '155000.00' },
          { field: 'addressLine2', oldValue: null, newValue: 'Unit 4' },
          { field: 'town', oldValue: 'Leeds', newValue: null },
        ]),
      ),
    ).toEqual([
      'Updated Social rent average value from £150,000 to £155,000',
      'Set Address line 2 to Unit 4',
      'Cleared Town (was Leeds)',
    ]);
  });

  it('describes user actions without ever mentioning a password value', () => {
    expect(describeEvent(event('ROLE_CHANGED', [{ field: 'role', oldValue: 'VIEWER', newValue: 'EDITOR' }]))).toEqual([
      'Changed role from Viewer to Editor',
    ]);
    expect(describeEvent(event('USER_ADDED', [{ field: 'role', oldValue: null, newValue: 'ADMIN' }]))).toEqual(['Added as Admin']);
    expect(describeEvent(event('PASSWORD_RESET'))).toEqual(['Reset the password']);
  });
});

describe('fieldLabel', () => {
  it('names tenure fields and plain fields', () => {
    expect(fieldLabel('tenures.sharedOwnership.averageValue')).toBe('Shared ownership average value');
    expect(fieldLabel('postcode')).toBe('Postcode');
  });
});
