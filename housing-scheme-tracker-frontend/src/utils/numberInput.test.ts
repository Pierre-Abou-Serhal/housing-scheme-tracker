import { describe, expect, it } from 'vitest';
import { formatTypedNumber, groupDigits } from './numberInput';

describe('groupDigits', () => {
  it('adds thousands separators and keeps decimals as typed', () => {
    expect(groupDigits('150000')).toBe('150,000');
    expect(groupDigits('1500000.5')).toBe('1,500,000.5');
    expect(groupDigits('£1,2345,6.')).toBe('123,456.');
    expect(groupDigits('999')).toBe('999');
    expect(groupDigits('')).toBe('');
  });

  it('leaves text that is not a plain number for validation to explain', () => {
    expect(groupDigits('12a')).toBe('12a');
    expect(groupDigits('-5000')).toBe('-5000');
    expect(groupDigits('1.2.3')).toBe('1.2.3');
  });
});

/** Types into a field: `before|after` marks the cursor. */
function type(withCursor: string, previous: string, inputType = 'insertText') {
  const caret = withCursor.indexOf('|');
  const result = formatTypedNumber(withCursor.replace('|', ''), caret, previous, inputType);
  return result.value.slice(0, result.caret) + '|' + result.value.slice(result.caret);
}

describe('formatTypedNumber', () => {
  it('formats as the user types and keeps the cursor after the same digit', () => {
    expect(type('1000|', '100')).toBe('1,000|');
    expect(type('15|,000', '1,000')).toBe('15|,000');
    expect(type('5|1,000', '1,000')).toBe('5|1,000');
  });

  it('removes the digit before a comma when Backspace deletes only the comma', () => {
    expect(type('150|000', '150,000', 'deleteContentBackward')).toBe('15|,000');
    expect(type('1|500,000', '1,500,000', 'deleteContentBackward')).toBe('|500,000');
  });

  it('removes the digit after a comma when Delete deletes only the comma', () => {
    expect(type('150|000', '150,000', 'deleteContentForward')).toBe('15,0|00');
  });

  it('re-groups after a digit is deleted', () => {
    expect(type('1,0|0,000', '1,000,000', 'deleteContentBackward')).toBe('10|0,000');
    expect(type('|,500', '1,500', 'deleteContentBackward')).toBe('|500');
  });

  it('leaves text that is not a number as typed', () => {
    expect(type('12a|', '12')).toBe('12a|');
  });
});
