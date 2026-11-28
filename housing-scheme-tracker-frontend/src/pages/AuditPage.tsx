import { Link as RouterLink, useSearchParams } from 'react-router';
import {
  Alert,
  Box,
  Button,
  Card,
  CardActionArea,
  CardContent,
  Link,
  Paper,
  Skeleton,
  Stack,
  Tab,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  Tabs,
  Typography,
  useMediaQuery,
  useTheme,
} from '@mui/material';
import RequireRole from '../components/shared/RequireRole';
import { useDeletedSchemes, useUserActivity } from '../hooks/useAudit';
import { surface } from '../theme';
import { actionLabels, describeEvent } from '../utils/auditText';
import { formatDateTime } from '../utils/formatDate';

type AuditTab = 'deleted-schemes' | 'users';

/** Audit (FSD S-08): deleted schemes and user activity, for Admins. The open tab is kept in the page address. */
export default function AuditPage() {
  return (
    <RequireRole roles={['ADMIN']}>
      <Audit />
    </RequireRole>
  );
}

function Audit() {
  const [searchParams, setSearchParams] = useSearchParams();
  const tab: AuditTab = searchParams.get('tab') === 'users' ? 'users' : 'deleted-schemes';

  return (
    <Stack spacing={3}>
      <Typography variant="h1">Audit</Typography>
      <Box sx={{ borderBottom: 1, borderColor: 'divider' }}>
        <Tabs
          value={tab}
          onChange={(_, next: AuditTab) => setSearchParams(next === 'users' ? { tab: 'users' } : {}, { replace: true })}
          aria-label="Audit sections"
          variant="scrollable"
          allowScrollButtonsMobile
        >
          <Tab label="Deleted schemes" value="deleted-schemes" id="audit-tab-deleted" aria-controls="audit-panel-deleted" />
          <Tab label="User activity" value="users" id="audit-tab-users" aria-controls="audit-panel-users" />
        </Tabs>
      </Box>
      {tab === 'deleted-schemes' ? (
        <Box role="tabpanel" id="audit-panel-deleted" aria-labelledby="audit-tab-deleted">
          <DeletedSchemes />
        </Box>
      ) : (
        <Box role="tabpanel" id="audit-panel-users" aria-labelledby="audit-tab-users">
          <UserActivity />
        </Box>
      )}
    </Stack>
  );
}

function LoadMore({ show, loading, onClick }: { show: boolean; loading: boolean; onClick: () => void }) {
  return show ? (
    <Box>
      <Button variant="outlined" color="secondary" onClick={onClick} disabled={loading}>
        {loading ? 'Loading…' : 'Load more'}
      </Button>
    </Box>
  ) : null;
}

function DeletedSchemes() {
  const theme = useTheme();
  const narrow = useMediaQuery(theme.breakpoints.down('md'));
  const deleted = useDeletedSchemes();

  if (deleted.isPending) {
    return <Skeleton variant="rounded" height={200} />;
  }
  if (deleted.isError) {
    return <Alert severity="error">The deleted schemes could not be loaded. Please try again.</Alert>;
  }

  const rows = deleted.data.pages.flatMap((page) => page.items);
  if (rows.length === 0) {
    return <Typography color="text.secondary">No schemes have been deleted.</Typography>;
  }

  const to = (schemeId: string) => `/audit/deleted-schemes/${schemeId}`;

  return (
    <Stack spacing={2}>
      {narrow ? (
        <Stack spacing={1.5}>
          {rows.map((row) => (
            <Card key={row.schemeId}>
              <CardActionArea component={RouterLink} to={to(row.schemeId)}>
                <CardContent>
                  <Typography variant="h3" component="p" sx={{ overflowWrap: 'anywhere' }}>
                    {row.name}
                  </Typography>
                  <Typography variant="body2" color="text.secondary">
                    Deleted {formatDateTime(row.deletedAt)} by {row.deletedBy.name}
                  </Typography>
                </CardContent>
              </CardActionArea>
            </Card>
          ))}
        </Stack>
      ) : (
        <TableContainer component={Paper} variant="outlined">
          <Table aria-label="Deleted schemes">
            <TableHead sx={{ bgcolor: surface }}>
              <TableRow>
                <TableCell>Name</TableCell>
                <TableCell>Deleted on</TableCell>
                <TableCell>Deleted by</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {rows.map((row) => (
                <TableRow key={row.schemeId} hover>
                  <TableCell>
                    <Link component={RouterLink} to={to(row.schemeId)}>
                      {row.name}
                    </Link>
                  </TableCell>
                  <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatDateTime(row.deletedAt)}</TableCell>
                  <TableCell>{row.deletedBy.name}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </TableContainer>
      )}
      <LoadMore show={deleted.hasNextPage} loading={deleted.isFetchingNextPage} onClick={() => void deleted.fetchNextPage()} />
    </Stack>
  );
}

function UserActivity() {
  const theme = useTheme();
  const narrow = useMediaQuery(theme.breakpoints.down('md'));
  const activity = useUserActivity();

  if (activity.isPending) {
    return <Skeleton variant="rounded" height={200} />;
  }
  if (activity.isError) {
    return <Alert severity="error">The user activity could not be loaded. Please try again.</Alert>;
  }

  const events = activity.data.pages.flatMap((page) => page.items);
  if (events.length === 0) {
    return <Typography color="text.secondary">No user activity has been recorded yet.</Typography>;
  }

  return (
    <Stack spacing={2}>
      {narrow ? (
        <Stack spacing={1.5}>
          {events.map((event) => (
            <Card key={event.id}>
              <CardContent>
                <Typography variant="body2" color="text.secondary">
                  {formatDateTime(event.occurredAt)} · {event.actor.name}
                </Typography>
                <Typography variant="h3" component="p" sx={{ overflowWrap: 'anywhere' }}>
                  {actionLabels[event.action]}: {event.entityLabel}
                </Typography>
                <Typography variant="body2">{describeEvent(event).join('. ')}</Typography>
              </CardContent>
            </Card>
          ))}
        </Stack>
      ) : (
        <TableContainer component={Paper} variant="outlined">
          <Table aria-label="User activity">
            <TableHead sx={{ bgcolor: surface }}>
              <TableRow>
                <TableCell>Date and time</TableCell>
                <TableCell>Admin</TableCell>
                <TableCell>Action</TableCell>
                <TableCell>User affected</TableCell>
                <TableCell>Change</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {events.map((event) => (
                <TableRow key={event.id} hover>
                  <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatDateTime(event.occurredAt)}</TableCell>
                  <TableCell>{event.actor.name}</TableCell>
                  <TableCell>{actionLabels[event.action]}</TableCell>
                  <TableCell>{event.entityLabel}</TableCell>
                  <TableCell>{describeEvent(event).join('. ')}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </TableContainer>
      )}
      <LoadMore show={activity.hasNextPage} loading={activity.isFetchingNextPage} onClick={() => void activity.fetchNextPage()} />
    </Stack>
  );
}
