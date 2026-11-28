import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import type { Role } from '../services/authService';
import { addUser, changeRole, listUsers, removeUser, resetPassword, restoreUser } from '../services/userService';

const usersKey = ['users'] as const;

export function useUsers(includeRemoved: boolean) {
  return useQuery({ queryKey: [...usersKey, includeRemoved], queryFn: () => listUsers(includeRemoved) });
}

/** Wraps a user action so the list refreshes afterwards. */
function useUserMutation<TArgs, TResult>(action: (args: TArgs) => Promise<TResult>) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: action,
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['audit'] });
      return queryClient.invalidateQueries({ queryKey: usersKey });
    },
  });
}

export const useAddUser = () =>
  useUserMutation(({ name, email, role }: { name: string; email: string; role: Role }) => addUser(name, email, role));

export const useChangeRole = () => useUserMutation(({ id, role }: { id: string; role: Role }) => changeRole(id, role));

export const useRemoveUser = () => useUserMutation((id: string) => removeUser(id));

export const useResetPassword = () => useUserMutation((id: string) => resetPassword(id));

export const useRestoreUser = () => useUserMutation((id: string) => restoreUser(id));
