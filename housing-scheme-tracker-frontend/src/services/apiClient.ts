/**
 * Thin wrapper over fetch for calls to the API on the same origin (TSD §2.3).
 * Every result and error carries the X-Trace-Id of the response (FSD §10.1.1).
 * It will be replaced by the openapi-fetch client once the API has endpoints to generate from.
 */

export const TRACE_ID_HEADER = 'X-Trace-Id';

export interface ApiResult<T> {
  data: T;
  status: number;
  traceId: string | null;
}

interface ApiErrorBody {
  error?: { code?: string; message?: string; traceId?: string };
}

export class ApiError extends Error {
  readonly status: number;
  readonly code: string;
  readonly traceId: string | null;

  constructor(status: number, code: string, message: string, traceId: string | null) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.code = code;
    this.traceId = traceId;
  }
}

/** The last trace identifier received, so unexpected errors can show a reference (FSD M-19). */
let lastTraceId: string | null = null;

export function getLastTraceId(): string | null {
  return lastTraceId;
}

export async function apiFetch<T>(path: string, init?: RequestInit): Promise<ApiResult<T>> {
  let response: Response;
  try {
    response = await fetch(path, {
      credentials: 'same-origin',
      ...init,
      headers: { Accept: 'application/json', ...init?.headers },
    });
  } catch {
    throw new ApiError(0, 'NETWORK_ERROR', 'The server could not be reached.', null);
  }

  const traceId = response.headers.get(TRACE_ID_HEADER);
  lastTraceId = traceId;

  const isJson = response.headers.get('Content-Type')?.includes('application/json') ?? false;
  const body: unknown = isJson ? await response.json() : null;

  if (!response.ok) {
    const error = (body as ApiErrorBody | null)?.error;
    throw new ApiError(
      response.status,
      error?.code ?? 'INTERNAL_ERROR',
      error?.message ?? 'Something went wrong. Please try again.',
      error?.traceId ?? traceId,
    );
  }

  return { data: body as T, status: response.status, traceId };
}
