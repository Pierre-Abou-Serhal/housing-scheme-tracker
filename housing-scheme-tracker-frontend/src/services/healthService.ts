import { TRACE_ID_HEADER } from './apiClient';

export interface HealthReport {
  status: 'Healthy' | 'Degraded' | 'Unhealthy';
  checks: Record<string, string>;
}

export interface ReadinessResult {
  /** The API answered at all. */
  apiReachable: boolean;
  /** The API's readiness report, when it answered with one. */
  report: HealthReport | null;
  traceId: string | null;
}

/**
 * Asks the API whether it and its database are ready (TSD §6.4).
 * `/health/ready` answers 503 with a report when MongoDB is down, so that is not an error here.
 */
export async function getReadiness(): Promise<ReadinessResult> {
  try {
    const response = await fetch('/health/ready', { headers: { Accept: 'application/json' } });
    const isJson = response.headers.get('Content-Type')?.includes('application/json') ?? false;
    return {
      apiReachable: isJson,
      report: isJson ? ((await response.json()) as HealthReport) : null,
      traceId: response.headers.get(TRACE_ID_HEADER),
    };
  } catch {
    return { apiReachable: false, report: null, traceId: null };
  }
}
