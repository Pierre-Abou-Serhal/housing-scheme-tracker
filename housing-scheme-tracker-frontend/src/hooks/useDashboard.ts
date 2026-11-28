import { useQuery } from '@tanstack/react-query';
import { getDashboard } from '../services/dashboardService';

/** Dashboard figures. Shares the "schemes" key prefix, so any scheme change refreshes it. */
export function useDashboard() {
  return useQuery({ queryKey: ['schemes', 'dashboard'], queryFn: getDashboard });
}
