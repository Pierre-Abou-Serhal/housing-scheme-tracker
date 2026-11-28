import { useState } from 'react';
import { Link as RouterLink, useParams, useSearchParams } from 'react-router';
import { Alert, Box, Breadcrumbs, Button, Link, Skeleton, Stack, Tab, Tabs, Typography } from '@mui/material';
import DeleteOutlined from '@mui/icons-material/DeleteOutlined';
import EditOutlined from '@mui/icons-material/EditOutlined';
import SwapHorizOutlined from '@mui/icons-material/SwapHorizOutlined';
import ChangeStatusDialog from '../components/schemes/ChangeStatusDialog';
import DeleteSchemeDialog from '../components/schemes/DeleteSchemeDialog';
import { KeyFigures, TenureTable } from '../components/schemes/SchemeFigures';
import SchemeHistoryTab from '../components/schemes/SchemeHistoryTab';
import StatusBadge from '../components/shared/StatusBadge';
import { hasRole, useSession } from '../hooks/useSession';
import { useScheme } from '../hooks/useSchemes';
import { ApiError } from '../services/apiClient';
import { formatDateTime } from '../utils/formatDate';

/**
 * Scheme detail (FSD S-05): actions by role (Edit, Change status, Delete), then two tabs: the tenure
 * mix and key figures, and the History. The open tab is kept in the page address (?tab=history).
 */
export default function SchemeDetailPage() {
  const { id = '' } = useParams();
  const scheme = useScheme(id);
  const { data: session } = useSession();
  const canEdit = hasRole(session, 'ADMIN', 'EDITOR');
  const canDelete = hasRole(session, 'ADMIN');
  const [dialog, setDialog] = useState<'status' | 'delete' | null>(null);
  const [searchParams, setSearchParams] = useSearchParams();
  const tab = searchParams.get('tab') === 'history' ? 'history' : 'details';

  function showTab(next: 'details' | 'history') {
    setSearchParams(next === 'history' ? { tab: 'history' } : {}, { replace: true });
  }

  const breadcrumbs = (
    <Breadcrumbs aria-label="Breadcrumb">
      <Link component={RouterLink} to="/schemes" color="inherit">
        Pipeline
      </Link>
      <Typography color="text.primary">{scheme.data?.name ?? 'Scheme'}</Typography>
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
    const notFound = scheme.error instanceof ApiError && (scheme.error.status === 404 || scheme.error.code === 'BAD_REQUEST');
    return (
      <Stack spacing={2}>
        {breadcrumbs}
        <Alert severity={notFound ? 'info' : 'error'}>
          {notFound ? 'This scheme could not be found.' : 'The scheme could not be loaded. Please try again.'}
        </Alert>
        <Link component={RouterLink} to="/schemes">
          Back to the Pipeline
        </Link>
      </Stack>
    );
  }

  const data = scheme.data;
  const address = [data.addressLine1, data.addressLine2, data.town, data.postcode].filter(Boolean).join(', ');

  return (
    <Stack spacing={3}>
      {breadcrumbs}

      <Stack spacing={1}>
        <Stack direction="row" spacing={2} alignItems="center" flexWrap="wrap" useFlexGap>
          <Typography variant="h1">{data.name}</Typography>
          <StatusBadge status={data.status} onHoldFrom={data.onHoldFromStatus} />
          <Box sx={{ flexGrow: 1 }} />
          <Stack direction="row" spacing={1} flexWrap="wrap" useFlexGap>
            {canEdit && (
              <Button variant="outlined" color="secondary" startIcon={<EditOutlined />} component={RouterLink} to={`/schemes/${data.id}/edit`}>
                Edit
              </Button>
            )}
            {canEdit && data.allowedTransitions.length > 0 && (
              <Button variant="contained" startIcon={<SwapHorizOutlined />} onClick={() => setDialog('status')}>
                Change status
              </Button>
            )}
            {canDelete && (
              <Button variant="outlined" color="error" startIcon={<DeleteOutlined />} onClick={() => setDialog('delete')}>
                Delete
              </Button>
            )}
          </Stack>
        </Stack>
        <Typography variant="body1">{address}</Typography>
        <Typography variant="body2" color="text.secondary">
          Last updated {formatDateTime(data.updatedAt)} by {data.updatedBy.name}
        </Typography>
      </Stack>

      <Box sx={{ borderBottom: 1, borderColor: 'divider' }}>
        <Tabs value={tab} onChange={(_, next: 'details' | 'history') => showTab(next)} aria-label="Scheme sections">
          <Tab label="Details" value="details" id="scheme-tab-details" aria-controls="scheme-panel-details" />
          <Tab label="History" value="history" id="scheme-tab-history" aria-controls="scheme-panel-history" />
        </Tabs>
      </Box>

      {tab === 'details' ? (
        <Stack spacing={3} role="tabpanel" id="scheme-panel-details" aria-labelledby="scheme-tab-details">
          <Stack spacing={2}>
            <Typography variant="h2">Tenure mix</Typography>
            <TenureTable tenures={data.tenures} metrics={data.metrics} />
          </Stack>

          <Stack spacing={2}>
            <Typography variant="h2">Key figures</Typography>
            <KeyFigures metrics={data.metrics} />
          </Stack>
        </Stack>
      ) : (
        <Box role="tabpanel" id="scheme-panel-history" aria-labelledby="scheme-tab-history">
          <SchemeHistoryTab schemeId={data.id} />
        </Box>
      )}

      {canEdit && <ChangeStatusDialog scheme={data} open={dialog === 'status'} onClose={() => setDialog(null)} />}
      {canDelete && <DeleteSchemeDialog scheme={data} open={dialog === 'delete'} onClose={() => setDialog(null)} />}
    </Stack>
  );
}
