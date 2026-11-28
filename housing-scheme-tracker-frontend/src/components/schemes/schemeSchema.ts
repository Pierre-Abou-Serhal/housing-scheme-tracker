import { z } from 'zod';
import type { Scheme, SchemeDetailsInput } from '../../services/schemeService';
import { groupDigits } from '../../utils/numberInput';
import { tenureLabels, tenures, type Tenure } from '../../utils/schemeMetrics';

// The scheme form's rules, mirroring FSD §4.1 with the same messages. The API checks them again.

const POSTCODE = /^[A-Z]{1,2}[0-9][A-Z0-9]?[0-9][A-Z]{2}$/;
const MAX_HOMES = 10_000;
const MAX_AVERAGE_VALUE = 10_000_000;

/** Money as typed: "£150,000", "150000" or "150000.50". Returns null when it is not a number. */
export function parseMoney(value: string): number | null {
  const cleaned = value.replace(/[£,\s]/g, '');
  return cleaned === '' || !/^-?\d+(\.\d+)?$/.test(cleaned) ? null : Number(cleaned);
}

/** At most 2 decimal places, checked on the typed digits (floating point cannot be trusted for this). */
function hasAtMostPence(value: string): boolean {
  const cleaned = value.replace(/[£,\s]/g, '');
  const point = cleaned.indexOf('.');
  return point === -1 || cleaned.length - point - 1 <= 2;
}

/**
 * The homes and average value of one tenure line for the live totals, or null when either is not valid
 * (FSD §4.1), so a mistyped figure never shows a huge GDV while the user is still typing. Empty fields
 * count as 0.
 */
export function liveTenureLine(homesText: string, valueText: string): { homes: number; averageValue: number } | null {
  const homes = parseHomes(homesText) ?? 0;
  if (!Number.isInteger(homes) || homes < 0 || homes > MAX_HOMES) {
    return null;
  }
  if (homes === 0 || valueText.trim() === '') {
    return { homes, averageValue: 0 };
  }
  const value = parseMoney(valueText);
  if (value === null || value < 0 || value > MAX_AVERAGE_VALUE || !hasAtMostPence(valueText)) {
    return null;
  }
  return { homes, averageValue: value };
}

/** Homes as typed. Returns null when empty, NaN when not a number. */
export function parseHomes(value: string): number | null {
  const cleaned = value.replace(/[,\s]/g, '');
  return cleaned === '' ? null : /^-?\d+(\.\d+)?$/.test(cleaned) ? Number(cleaned) : Number.NaN;
}

/** Postcode in standard form (SW1A 1AA), or null when it is not a valid UK postcode format (V-08). */
export function normalisePostcode(value: string): string | null {
  const compact = value.replace(/\s+/g, '').toUpperCase();
  if (compact !== 'GIR0AA' && !POSTCODE.test(compact)) {
    return null;
  }
  return `${compact.slice(0, -3)} ${compact.slice(-3)}`;
}

const tenureLine = z.object({ homes: z.string(), averageValue: z.string() });

export const schemeSchema = z
  .object({
    name: z.string().trim().min(1, 'Enter a scheme name.').max(150, 'Scheme name must be 150 characters or fewer.'),
    addressLine1: z
      .string()
      .trim()
      .min(1, 'Enter the first line of the site address.')
      .max(100, 'Address lines must be 100 characters or fewer.'),
    addressLine2: z.string().trim().max(100, 'Address lines must be 100 characters or fewer.'),
    town: z.string().trim().max(60, 'Town must be 60 characters or fewer.'),
    postcode: z
      .string()
      .trim()
      .min(1, 'Enter a postcode.')
      .refine((value) => value === '' || normalisePostcode(value) !== null, 'Enter a valid UK postcode, for example SW1A 1AA.'),
    tenures: z.object({
      socialRent: tenureLine,
      affordableRent: tenureLine,
      sharedOwnership: tenureLine,
      marketSale: tenureLine,
    }),
  })
  .superRefine((values, context) => {
    for (const tenure of tenures) {
      const homes = parseHomes(values.tenures[tenure].homes) ?? 0;
      if (!Number.isInteger(homes) || homes < 0 || homes > MAX_HOMES) {
        context.addIssue({
          code: 'custom',
          path: ['tenures', tenure, 'homes'],
          message: 'Number of homes must be a whole number between 0 and 10,000.',
        });
        continue;
      }
      if (homes === 0) {
        continue;
      }

      const value = parseMoney(values.tenures[tenure].averageValue);
      if (value === null || value === 0) {
        context.addIssue({
          code: 'custom',
          path: ['tenures', tenure, 'averageValue'],
          message: `Enter an average value for ${tenureLabels[tenure]}.`,
        });
      } else if (value < 0 || value > MAX_AVERAGE_VALUE || !hasAtMostPence(values.tenures[tenure].averageValue)) {
        context.addIssue({
          code: 'custom',
          path: ['tenures', tenure, 'averageValue'],
          message: 'Average value must be between £0 and £10,000,000.',
        });
      }
    }
  });

export type SchemeFormValues = z.infer<typeof schemeSchema>;

export const emptySchemeForm: SchemeFormValues = {
  name: '',
  addressLine1: '',
  addressLine2: '',
  town: '',
  postcode: '',
  tenures: {
    socialRent: { homes: '0', averageValue: '' },
    affordableRent: { homes: '0', averageValue: '' },
    sharedOwnership: { homes: '0', averageValue: '' },
    marketSale: { homes: '0', averageValue: '' },
  },
};

/** The API request for valid form values. */
export function toSchemeInput(values: SchemeFormValues): SchemeDetailsInput {
  const lines = {} as SchemeDetailsInput['tenures'];
  for (const tenure of tenures as Tenure[]) {
    const homes = parseHomes(values.tenures[tenure].homes) ?? 0;
    const value = parseMoney(values.tenures[tenure].averageValue);
    lines[tenure] = { homes, averageValue: homes > 0 && value !== null ? String(value) : '0' };
  }

  return {
    name: values.name.trim(),
    addressLine1: values.addressLine1.trim(),
    addressLine2: values.addressLine2.trim() || null,
    town: values.town.trim() || null,
    postcode: normalisePostcode(values.postcode) ?? values.postcode.trim(),
    tenures: lines,
  };
}

/**
 * Form values for editing an existing scheme, with thousands separators as the fields show them while
 * typing. Average values are blank where a tenure has no homes.
 */
export function toFormValues(scheme: Scheme): SchemeFormValues {
  const lines = {} as SchemeFormValues['tenures'];
  for (const tenure of tenures as Tenure[]) {
    const line = scheme.tenures[tenure];
    const average = Number(line.averageValue);
    lines[tenure] = {
      homes: groupDigits(String(line.homes)),
      averageValue: line.homes > 0 ? groupDigits(Number.isInteger(average) ? String(average) : average.toFixed(2)) : '',
    };
  }

  return {
    name: scheme.name,
    addressLine1: scheme.addressLine1,
    addressLine2: scheme.addressLine2 ?? '',
    town: scheme.town ?? '',
    postcode: scheme.postcode,
    tenures: lines,
  };
}
