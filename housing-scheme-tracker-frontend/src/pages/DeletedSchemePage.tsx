import { useState } from 'react';
import { Link as RouterLink, useParams } from 'react-router';
import { Alert, Breadcrumbs, Chip, Link, Skeleton, Stack, Typography } from '@mui/material';
import { KeyFigures, TenureTable } from '../components/schemes/SchemeFigures';
import { HistoryEntries } from '../components/schemes/SchemeHistoryTab';
import RequireRole from '../components/shared/RequireRole';
import StatusBadge from '../components/shared/StatusBadge';
import { useDeletedScheme } from '../hooks/useAudit';
import { ApiError } from '../services/apiClient';
import { historyPageSize } from '../services/auditService';
import { formatDateTime } from '../utils/formatDate';

/**
 * A deleted scheme under Audit (FSD S-08): its last recorded details and its full history, as on the
 * scheme's History tab. Admins only.
 */
export default function DeletedSchemePage() {
  return (
    <RequireRole roles={['ADMIN']}>
      <DeletedScheme />
    </RequireRole>
  );
}

function DeletedScheme() {
  const { id = '' } = useParams();
  const scheme = useDeletedScheme(id);
  const [shown, setShown] = useState(historyPageSize);

  const breadcrumbs = (
    <Breadcrumbs aria-label="Breadcrumb">
      <Link component={RouterLink} to="/audit" color="inherit">
        Audit
      </Link>
      <Typography color="text.primary">{scheme.data?.lastKnown.name ?? 'Deleted scheme'}</Typography>
    </Breadcrumbs>
  );

  if (scheme.isPending) {
    return (
      <Stack spacing={2}>
        {breadcrumbs}
        <Skeleton variant="text" width="40%" height={48} />
        <Skeleton variant="rounded" height={240} />
      </Stack>
    );
  }

  if (scheme.isError) {
    const notFound = scheme.error instanceof ApiError && scheme.error.status === 404;
    return (
      <Stack spacing={2}>
        {breadcrumbs}
        <Alert severity={notFound ? 'info' : 'error'}>
          {notFound ? 'This scheme could not be found.' : 'The scheme could not be loaded. Please try again.'}
        </Alert>
        <Link component={RouterLink} to="/audit">
          Back to Audit
        </Link>
      </Stack>
    );
  }

  const { lastKnown, history } = scheme.data;
  const address = [lastKnown.addressLine1, lastKnown.addressLine2, lastKnown.town, lastKnown.postcode].filter(Boolean).join(', ');

  return (
    <Stack spacing={3}>
      {breadcrumbs}

      <Stack spacing={1}>
        <Stack direction="row" spacing={2} alignItems="center" flexWrap="wrap" useFlexGap>
          <Typography variant="h1" sx={{ overflowWrap: 'anywhere' }}>
            {lastKnown.name}
          </Typography>
          <Chip label="Deleted" color="error" variant="outlined" size="small" />
          {lastKnown.status && <StatusBadge status={lastKnown.status} />}
        </Stack>
        {address && <Typography variant="body1">{address}</Typography>}
        <Typography variant="body2" color="text.secondary">
          Deleted {formatDateTime(scheme.data.deletedAt)} by {scheme.data.deletedBy.name}
        </Typography>
      </Stack>

      <Alert severity="info">These are the scheme's details as they were when it was deleted.</Alert>

      <Stack spacing={2}>
        <Typography variant="h2">Tenure mix</Typography>
        <TenureTable tenures={lastKnown.tenures} metrics={lastKnown.metrics} />
      </Stack>

      <Stack spacing={2}>
        <Typography variant="h2">Key figures</Typography>
        <KeyFigures metrics={lastKnown.metrics} />
      </Stack>

      <Stack spacing={2}>
        <Typography variant="h2">History</Typography>
        <HistoryEntries
          events={history.slice(0, shown)}
          hasMore={history.length > shown}
          onLoadMore={() => setShown((count) => count + historyPageSize)}
        />
      </Stack>
    </Stack>
  );
}
