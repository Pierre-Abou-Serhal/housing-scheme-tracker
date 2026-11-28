import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  changeStatus,
  createScheme,
  deleteScheme,
  getScheme,
  listSchemes,
  updateScheme,
  type Scheme,
  type SchemeDetailsInput,
} from '../services/schemeService';
import { viewToApiQuery, type PipelineView } from '../utils/pipelineView';
import type { SchemeStatus } from '../utils/schemeStatus';

export const schemeKeys = {
  all: ['schemes'] as const,
  list: (view: PipelineView) => ['schemes', 'list', viewToApiQuery(view).toString()] as const,
  detail: (id: string) => ['schemes', 'detail', id] as const,
  history: (id: string) => ['schemes', 'history', id] as const,
};

/** One page of the pipeline with its totals. The previous page stays visible while the next loads. */
export function useSchemeList(view: PipelineView) {
  return useQuery({
    queryKey: schemeKeys.list(view),
    queryFn: () => listSchemes(view),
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

/** Saves edits to a scheme; the cached scheme and the pipeline are refreshed. */
export function useUpdateScheme(id: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ input, version }: { input: SchemeDetailsInput; version: number }) => updateScheme(id, input, version),
    onSuccess: (scheme: Scheme) => {
      queryClient.setQueryData(schemeKeys.detail(scheme.id), scheme);
      void queryClient.invalidateQueries({ queryKey: schemeKeys.history(scheme.id) });
      return queryClient.invalidateQueries({ queryKey: [...schemeKeys.all, 'list'] });
    },
  });
}

export function useChangeStatus(id: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: ({ toStatus, comment, version }: { toStatus: SchemeStatus; comment: string; version: number }) =>
      changeStatus(id, toStatus, comment, version),
    onSuccess: (scheme: Scheme) => {
      queryClient.setQueryData(schemeKeys.detail(scheme.id), scheme);
      void queryClient.invalidateQueries({ queryKey: schemeKeys.history(scheme.id) });
      return queryClient.invalidateQueries({ queryKey: [...schemeKeys.all, 'list'] });
    },
  });
}

export function useDeleteScheme(id: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (version: number) => deleteScheme(id, version),
    onSuccess: () => {
      queryClient.removeQueries({ queryKey: schemeKeys.detail(id) });
      queryClient.removeQueries({ queryKey: schemeKeys.history(id) });
      void queryClient.invalidateQueries({ queryKey: ['audit'] });
      return queryClient.invalidateQueries({ queryKey: [...schemeKeys.all, 'list'] });
    },
  });
}
