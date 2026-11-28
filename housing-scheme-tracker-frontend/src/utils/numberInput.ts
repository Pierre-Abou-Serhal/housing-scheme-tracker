// Formatting of number fields while the user types (UI Style Guide §5): thousands separators are added as
// they go, for example 150000 → 150,000, and the cursor stays next to the same digit. Only the look
// changes: the parsers already ignore commas, "£" and spaces, and validation still reports anything that
// is not a valid number.

const separators = /[£,\s]/g;
const plainNumber = /^\d*(\.\d*)?$/;

/** Digits and the decimal point: the characters that carry the value. */
function isSignificant(char: string): boolean {
  return (char >= '0' && char <= '9') || char === '.';
}

function significantBefore(value: string, position: number): number {
  let count = 0;
  for (let index = 0; index < position && index < value.length; index++) {
    if (isSignificant(value[index] ?? '')) count++;
  }
  return count;
}

/** The position in `value` just after its `count`-th significant character. */
function positionAfter(value: string, count: number): number {
  if (count <= 0) return 0;
  let seen = 0;
  for (let index = 0; index < value.length; index++) {
    if (isSignificant(value[index] ?? '') && ++seen === count) return index + 1;
  }
  return value.length;
}

/**
 * Adds thousands separators to a plain number such as "1500000.5" → "1,500,000.5". The decimal part is
 * kept as typed. Text that is not a plain, positive number (letters, a minus sign, two points) is returned
 * unchanged, so the user still sees what they typed and validation can explain the problem.
 */
export function groupDigits(value: string): string {
  const cleaned = value.replace(separators, '');
  if (!plainNumber.test(cleaned)) {
    return value;
  }
  const [whole = '', fraction] = cleaned.split('.');
  const grouped = whole.replace(/\B(?=(\d{3})+(?!\d))/g, ',');
  return fraction === undefined ? grouped : `${grouped}.${fraction}`;
}

/**
 * Formats a number field after a change and works out where the cursor goes.
 * - `raw` and `caret` are the field's text and cursor position after the browser applied the key press.
 * - `previous` is the text before it, and `inputType` the kind of change (InputEvent.inputType).
 * Deleting only a separator (Backspace just after a comma, or Delete just before one) removes the digit
 * next to it instead, so the key never seems to do nothing.
 */
export function formatTypedNumber(
  raw: string,
  caret: number,
  previous: string,
  inputType?: string,
): { value: string; caret: number } {
  let text = raw;
  let cursor = caret;

  const onlySeparatorDeleted =
    raw.length < previous.length && raw.replace(separators, '') === previous.replace(separators, '');
  if (onlySeparatorDeleted && inputType === 'deleteContentBackward' && cursor > 0) {
    text = text.slice(0, cursor - 1) + text.slice(cursor);
    cursor -= 1;
  } else if (onlySeparatorDeleted && inputType === 'deleteContentForward' && cursor < text.length) {
    text = text.slice(0, cursor) + text.slice(cursor + 1);
  }

  const value = groupDigits(text);
  if (value === text && !text.match(separators)) {
    return { value, caret: cursor };
  }
  if (!plainNumber.test(text.replace(separators, ''))) {
    return { value: text, caret: cursor };
  }

  return { value, caret: positionAfter(value, significantBefore(text, cursor)) };
}
