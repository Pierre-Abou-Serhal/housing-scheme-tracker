import { useInfiniteQuery, useQuery } from '@tanstack/react-query';
import { getDeletedScheme, getSchemeHistory, listDeletedSchemes, listUserActivity, type Page } from '../services/auditService';
import { schemeKeys } from './useSchemes';

const auditKeys = {
  deletedSchemes: ['audit', 'deleted-schemes'] as const,
  deletedScheme: (id: string) => ['audit', 'deleted-schemes', id] as const,
  users: ['audit', 'users'] as const,
};

/** Asks for the next page while there is one. */
function nextPage<T>(last: Page<T>): number | undefined {
  return last.page < last.totalPages ? last.page + 1 : undefined;
}

/** A scheme's history, newest first, one page of 25 at a time (FSD §5.5). */
export function useSchemeHistory(schemeId: string) {
  return useInfiniteQuery({
    queryKey: schemeKeys.history(schemeId),
    queryFn: ({ pageParam }) => getSchemeHistory(schemeId, pageParam),
    initialPageParam: 1,
    getNextPageParam: nextPage,
  });
}

export function useDeletedSchemes() {
  return useInfiniteQuery({
    queryKey: auditKeys.deletedSchemes,
    queryFn: ({ pageParam }) => listDeletedSchemes(pageParam),
    initialPageParam: 1,
    getNextPageParam: nextPage,
  });
}

export function useDeletedScheme(schemeId: string) {
  return useQuery({ queryKey: auditKeys.deletedScheme(schemeId), queryFn: () => getDeletedScheme(schemeId), retry: false });
}

export function useUserActivity() {
  return useInfiniteQuery({
    queryKey: auditKeys.users,
    queryFn: ({ pageParam }) => listUserActivity(pageParam),
    initialPageParam: 1,
    getNextPageParam: nextPage,
  });
}
