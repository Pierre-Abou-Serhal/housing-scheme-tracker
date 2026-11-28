/**
 * Thin wrapper over fetch for calls to the API on the same origin (TSD §2.3).
 * - Sends the CSRF token on every change (POST, PUT, PATCH, DELETE) (TSD §5.4).
 * - Every result and error carries the X-Trace-Id of the response (FSD §10.1.1).
 * - A 401 from any call other than sign-in means the session ended: listeners are told, so the app can
 *   send the user to the sign-in page (FSD M-04).
 * It will be replaced by the openapi-fetch client once the API has endpoints to generate types from.
 */

export const TRACE_ID_HEADER = 'X-Trace-Id';
export const CSRF_HEADER = 'X-CSRF-Token';
export const SESSION_ENDED_EVENT = 'hst:session-ended';
export const PASSWORD_CHANGE_REQUIRED_EVENT = 'hst:password-change-required';

export interface ApiResult<T> {
  data: T;
  status: number;
  traceId: string | null;
}

export interface ApiFieldError {
  field: string;
  rule: string;
  message: string;
}

interface ApiErrorBody {
  error?: { code?: string; message?: string; traceId?: string; fields?: ApiFieldError[] | null };
}

export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly traceId: string | null;
  readonly fields: ApiFieldError[];

  constructor(status: number, code: string, message: string, traceId: string | null, fields: ApiFieldError[] = []) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
    this.traceId = traceId;
    this.fields = fields;
  }

  /** The message for one field, if the API reported it. */
  fieldMessage(field: string): string | undefined {
    return this.fields.find((error) => error.field === field)?.message;
  }
}

/** The CSRF token from sign-in or /auth/me, kept in memory only. */
let csrfToken: string | null = null;

export function setCsrfToken(token: string | null): void {
  csrfToken = token;
}

/** The last trace identifier received, so unexpected errors can show a reference (FSD M-19). */
let lastTraceId: string | null = null;

export function getLastTraceId(): string | null {
  return lastTraceId;
}

const SAFE_METHODS = new Set(['GET', 'HEAD', 'OPTIONS']);

export async function apiFetch<T>(path: string, init?: RequestInit): Promise<ApiResult<T>> {
  const method = (init?.method ?? 'GET').toUpperCase();
  const headers = new Headers(init?.headers);
  headers.set('Accept', 'application/json');
  if (init?.body !== undefined && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }
  if (!SAFE_METHODS.has(method) && csrfToken) {
    headers.set(CSRF_HEADER, csrfToken);
  }

  let response: Response;
  try {
    response = await fetch(path, { credentials: 'same-origin', ...init, method, headers });
  } catch {
    throw new ApiError(0, 'NETWORK_ERROR', 'The server could not be reached.', null);
  }

  const traceId = response.headers.get(TRACE_ID_HEADER);
  lastTraceId = traceId;

  const isJson = response.headers.get('Content-Type')?.includes('application/json') ?? false;
  const body: unknown = isJson ? await response.json() : null;

  if (!response.ok) {
    const error = (body as ApiErrorBody | null)?.error;
    const apiError = new ApiError(
      response.status,
      error?.code ?? 'INTERNAL_ERROR',
      error?.message ?? 'Something went wrong. Please try again.',
      error?.traceId ?? traceId,
      error?.fields ?? [],
    );

    if (apiError.code === 'UNAUTHENTICATED' && !path.endsWith('/auth/me')) {
      window.dispatchEvent(new Event(SESSION_ENDED_EVENT));
    }
    if (apiError.code === 'PASSWORD_CHANGE_REQUIRED') {
      window.dispatchEvent(new Event(PASSWORD_CHANGE_REQUIRED_EVENT));
    }

    throw apiError;
  }

  return { data: body as T, status: response.status, traceId };
}
