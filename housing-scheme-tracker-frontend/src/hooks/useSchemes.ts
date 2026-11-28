import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { createScheme, getScheme, listSchemes, type Scheme, type SchemeDetailsInput } from '../services/schemeService';
import type { SchemeStatus } from '../utils/schemeStatus';

export const schemeKeys = {
  all: ['schemes'] as const,
  list: (statuses: SchemeStatus[], page: number) => ['schemes', 'list', statuses.join(','), page] as const,
  detail: (id: string) => ['schemes', 'detail', id] as const,
};

/** One page of the pipeline with its totals. The previous page stays visible while the next loads. */
export function useSchemeList(statuses: SchemeStatus[], page: number) {
  return useQuery({
    queryKey: schemeKeys.list(statuses, page),
    queryFn: () => listSchemes(statuses, page),
    placeholderData: keepPreviousData,
  });
}

export function useScheme(id: string) {
  return useQuery({ queryKey: schemeKeys.detail(id), queryFn: () => getScheme(id), retry: false });
}

/** Creates a scheme; the pipeline is refreshed afterwards. */
export function useCreateScheme() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (input: SchemeDetailsInput) => createScheme(input),
    onSuccess: (scheme: Scheme) => {
      queryClient.setQueryData(schemeKeys.detail(scheme.id), scheme);
      return queryClient.invalidateQueries({ queryKey: schemeKeys.all });
    },
  });
}
