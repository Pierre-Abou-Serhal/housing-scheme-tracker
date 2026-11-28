import { useState } from 'react';
import {
  Alert,
  Box,
  Button,
  Card,
  CardContent,
  Chip,
  FormControlLabel,
  IconButton,
  Menu,
  MenuItem,
  Paper,
  Skeleton,
  Stack,
  Switch,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  Typography,
  useMediaQuery,
  useTheme,
} from '@mui/material';
import MoreVertOutlined from '@mui/icons-material/MoreVertOutlined';
import PersonAddOutlined from '@mui/icons-material/PersonAddOutlined';
import RequireRole from '../components/shared/RequireRole';
import AddUserDialog from '../components/users/AddUserDialog';
import ChangeRoleDialog from '../components/users/ChangeRoleDialog';
import RemoveUserDialog from '../components/users/RemoveUserDialog';
import ResetPasswordDialog from '../components/users/ResetPasswordDialog';
import RestoreUserDialog from '../components/users/RestoreUserDialog';
import { useSession } from '../hooks/useSession';
import { useUsers } from '../hooks/useUsers';
import { roleLabels } from '../services/authService';
import type { User } from '../services/userService';
import { surface } from '../theme';
import { formatDate } from '../utils/formatDate';

type Action = 'role' | 'reset' | 'remove' | 'restore';

/** Users (FSD S-07): Admins add users, change roles, reset passwords, and remove or restore users. */
export default function UsersPage() {
  return (
    <RequireRole roles={['ADMIN']}>
      <Users />
    </RequireRole>
  );
}

function Users() {
  const theme = useTheme();
  const narrow = useMediaQuery(theme.breakpoints.down('md'));
  const { data: session } = useSession();
  const [showRemoved, setShowRemoved] = useState(false);
  const users = useUsers(showRemoved);

  const [adding, setAdding] = useState(false);
  const [menu, setMenu] = useState<{ anchor: HTMLElement; user: User } | null>(null);
  const [action, setAction] = useState<{ kind: Action; user: User } | null>(null);

  function open(kind: Action) {
    if (menu) {
      setAction({ kind, user: menu.user });
      setMenu(null);
    }
  }

  const actionsButton = (user: User) => (
    <IconButton aria-label={`Actions for ${user.name}`} onClick={(event) => setMenu({ anchor: event.currentTarget, user })}>
      <MoreVertOutlined />
    </IconButton>
  );

  const stateChip = (user: User) =>
    user.state === 'REMOVED' ? <Chip size="small" label="Removed" variant="outlined" /> : <Chip size="small" label="Active" color="success" variant="outlined" />;

  const youLabel = (user: User) => (user.id === session?.user.id ? ' (you)' : '');

  return (
    <Stack spacing={3}>
      <Stack direction="row" alignItems="center" justifyContent="space-between" flexWrap="wrap" useFlexGap spacing={2}>
        <Typography variant="h1">Users</Typography>
        <Button variant="contained" startIcon={<PersonAddOutlined />} onClick={() => setAdding(true)}>
          Add user
        </Button>
      </Stack>

      <FormControlLabel
        control={<Switch checked={showRemoved} onChange={(event) => setShowRemoved(event.target.checked)} />}
        label="Show removed users"
      />

      {users.isError && <Alert severity="error">The users could not be loaded. Please try again.</Alert>}

      {users.isPending ? (
        <Skeleton variant="rounded" height={200} />
      ) : narrow ? (
        <Stack spacing={1.5}>
          {users.data?.map((user) => (
            <Card key={user.id}>
              <CardContent sx={{ display: 'flex', alignItems: 'flex-start', justifyContent: 'space-between', gap: 1 }}>
                <Box sx={{ minWidth: 0 }}>
                  <Typography variant="h3" component="p">
                    {user.name}
                    {youLabel(user)}
                  </Typography>
                  <Typography variant="body2" color="text.secondary" sx={{ overflowWrap: 'anywhere' }}>
                    {user.email}
                  </Typography>
                  <Stack direction="row" spacing={1} sx={{ mt: 1 }}>
                    <Chip size="small" label={roleLabels[user.role]} />
                    {stateChip(user)}
                  </Stack>
                </Box>
                {actionsButton(user)}
              </CardContent>
            </Card>
          ))}
        </Stack>
      ) : (
        <TableContainer component={Paper} variant="outlined">
          <Table aria-label="Users">
            <TableHead sx={{ bgcolor: surface }}>
              <TableRow>
                <TableCell>Name</TableCell>
                <TableCell>Email</TableCell>
                <TableCell>Role</TableCell>
                <TableCell>State</TableCell>
                <TableCell>Date added</TableCell>
                <TableCell align="right">
                  {/* Read by screen readers only. Sizes in px: in MUI's sx, width: 1 would mean 100%. */}
                  <Box
                    component="span"
                    sx={{ position: 'absolute', width: '1px', height: '1px', overflow: 'hidden', clip: 'rect(0 0 0 0)', whiteSpace: 'nowrap' }}
                  >
                    Actions
                  </Box>
                </TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {users.data?.map((user) => (
                <TableRow key={user.id} hover>
                  <TableCell>
                    {user.name}
                    {youLabel(user)}
                  </TableCell>
                  <TableCell>{user.email}</TableCell>
                  <TableCell>{roleLabels[user.role]}</TableCell>
                  <TableCell>{stateChip(user)}</TableCell>
                  <TableCell>{formatDate(user.createdAt)}</TableCell>
                  <TableCell align="right">{actionsButton(user)}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </TableContainer>
      )}

      <Menu anchorEl={menu?.anchor} open={!!menu} onClose={() => setMenu(null)}>
        {menu?.user.state === 'REMOVED'
          ? [<MenuItem key="restore" onClick={() => open('restore')}>Restore</MenuItem>]
          : [
              <MenuItem key="role" onClick={() => open('role')}>Change role</MenuItem>,
              <MenuItem key="reset" onClick={() => open('reset')}>Reset password</MenuItem>,
              <MenuItem key="remove" onClick={() => open('remove')} sx={{ color: 'error.main' }}>
                Remove
              </MenuItem>,
            ]}
      </Menu>

      <AddUserDialog open={adding} onClose={() => setAdding(false)} />
      {action?.kind === 'role' && <ChangeRoleDialog key={action.user.id} user={action.user} open onClose={() => setAction(null)} />}
      {action?.kind === 'reset' && <ResetPasswordDialog user={action.user} open onClose={() => setAction(null)} />}
      {action?.kind === 'remove' && <RemoveUserDialog user={action.user} open onClose={() => setAction(null)} />}
      {action?.kind === 'restore' && <RestoreUserDialog user={action.user} open onClose={() => setAction(null)} />}
    </Stack>
  );
}
