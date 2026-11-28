import { describe, expect, it } from 'vitest';
import { emptySchemeForm, liveTenureLine, normalisePostcode, parseMoney, schemeSchema, toSchemeInput, type SchemeFormValues } from './schemeSchema';

function valid(overrides: Partial<SchemeFormValues> = {}): SchemeFormValues {
  return {
    ...emptySchemeForm,
    name: 'Riverside Quarter',
    addressLine1: '12 Wharf Road',
    postcode: 'ls14ap',
    tenures: { ...emptySchemeForm.tenures, socialRent: { homes: '20', averageValue: '£150,000' } },
    ...overrides,
  };
}

function messages(values: SchemeFormValues): Record<string, string> {
  const result = schemeSchema.safeParse(values);
  return result.success ? {} : Object.fromEntries(result.error.issues.map((issue) => [issue.path.join('.'), issue.message]));
}

describe('schemeSchema', () => {
  it('accepts a valid scheme', () => {
    expect(messages(valid())).toEqual({});
  });

  it('uses the FSD messages', () => {
    expect(
      messages(
        valid({
          name: ' ',
          postcode: 'nope',
          tenures: { ...emptySchemeForm.tenures, marketSale: { homes: '10', averageValue: '' }, socialRent: { homes: '2.5', averageValue: '' } },
        }),
      ),
    ).toEqual({
      name: 'Enter a scheme name.',
      postcode: 'Enter a valid UK postcode, for example SW1A 1AA.',
      'tenures.socialRent.homes': 'Number of homes must be a whole number between 0 and 10,000.',
      'tenures.marketSale.averageValue': 'Enter an average value for Market sale.',
    });
  });

  it('limits average values to £10,000,000 and pence', () => {
    const tooBig = valid({ tenures: { ...emptySchemeForm.tenures, socialRent: { homes: '1', averageValue: '10000000.01' } } });
    const tooPrecise = valid({ tenures: { ...emptySchemeForm.tenures, socialRent: { homes: '1', averageValue: '1.005' } } });

    expect(messages(tooBig)['tenures.socialRent.averageValue']).toBe('Average value must be between £0 and £10,000,000.');
    expect(messages(tooPrecise)['tenures.socialRent.averageValue']).toBe('Average value must be between £0 and £10,000,000.');
  });

  it('accepts pence that floating point cannot represent exactly', () => {
    const pence = valid({ tenures: { ...emptySchemeForm.tenures, socialRent: { homes: '1', averageValue: '0.29' } } });

    expect(messages(pence)).toEqual({});
  });
});

describe('form helpers', () => {
  it('reads money typed with £ and commas', () => {
    expect(parseMoney('£150,000')).toBe(150000);
    expect(parseMoney('150000.50')).toBe(150000.5);
    expect(parseMoney('abc')).toBeNull();
  });

  it('normalises postcodes like the API', () => {
    expect(normalisePostcode('sw1a1aa')).toBe('SW1A 1AA');
    expect(normalisePostcode('gir 0aa')).toBe('GIR 0AA');
    expect(normalisePostcode('12345')).toBeNull();
  });

  it('builds the API request, with 0 as the value of tenures without homes', () => {
    const input = toSchemeInput(valid({ addressLine2: '  ', town: ' Leeds ' }));

    expect(input.postcode).toBe('LS1 4AP');
    expect(input.addressLine2).toBeNull();
    expect(input.town).toBe('Leeds');
    expect(input.tenures.socialRent).toEqual({ homes: 20, averageValue: '150000' });
    expect(input.tenures.marketSale).toEqual({ homes: 0, averageValue: '0' });
  });
});

describe('liveTenureLine', () => {
  it('reads formatted figures, counting empty fields as 0', () => {
    expect(liveTenureLine('1,250', '£150,000.50')).toEqual({ homes: 1250, averageValue: 150000.5 });
    expect(liveTenureLine('', '')).toEqual({ homes: 0, averageValue: 0 });
    expect(liveTenureLine('20', '')).toEqual({ homes: 20, averageValue: 0 });
  });

  it('leaves out figures outside the FSD limits, so the live totals never show them', () => {
    expect(liveTenureLine('555,555,555', '2,000,000')).toBeNull();
    expect(liveTenureLine('1.5', '100')).toBeNull();
    expect(liveTenureLine('10', '10,000,001')).toBeNull();
    expect(liveTenureLine('10', '100.123')).toBeNull();
    expect(liveTenureLine('10', 'abc')).toBeNull();
  });
});
