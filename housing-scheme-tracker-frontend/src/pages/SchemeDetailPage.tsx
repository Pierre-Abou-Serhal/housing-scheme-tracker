import { useState } from 'react';
import { Link as RouterLink, useParams } from 'react-router';
import {
  Alert,
  Box,
  Breadcrumbs,
  Button,
  Card,
  CardContent,
  Link,
  Paper,
  Skeleton,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  Typography,
} from '@mui/material';
import DeleteOutlined from '@mui/icons-material/DeleteOutlined';
import EditOutlined from '@mui/icons-material/EditOutlined';
import SwapHorizOutlined from '@mui/icons-material/SwapHorizOutlined';
import ChangeStatusDialog from '../components/schemes/ChangeStatusDialog';
import DeleteSchemeDialog from '../components/schemes/DeleteSchemeDialog';
import StatusBadge from '../components/shared/StatusBadge';
import { hasRole, useSession } from '../hooks/useSession';
import { useScheme } from '../hooks/useSchemes';
import { ApiError } from '../services/apiClient';
import type { Scheme } from '../services/schemeService';
import { surface } from '../theme';
import { formatDateTime } from '../utils/formatDate';
import { formatMoney } from '../utils/formatMoney';
import { formatHomes, formatPercent } from '../utils/formatNumbers';
import { tenureLabels, tenures } from '../utils/schemeMetrics';

const numeric = { fontVariantNumeric: 'tabular-nums', whiteSpace: 'nowrap' } as const;

/**
 * Scheme detail (FSD S-05): actions by role (Edit, Change status, Delete), the tenure mix and key
 * figures. The History tab arrives with a later feature.
 */
export default function SchemeDetailPage() {
  const { id = '' } = useParams();
  const scheme = useScheme(id);
  const { data: session } = useSession();
  const canEdit = hasRole(session, 'ADMIN', 'EDITOR');
  const canDelete = hasRole(session, 'ADMIN');
  const [dialog, setDialog] = useState<'status' | 'delete' | null>(null);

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

      <Stack spacing={2}>
        <Typography variant="h2">Tenure mix</Typography>
        <TenureTable scheme={data} />
      </Stack>

      <Stack spacing={2}>
        <Typography variant="h2">Key figures</Typography>
        <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr 1fr', md: 'repeat(3, 1fr)' }, gap: 2 }}>
          <KeyFigure label="Total homes" value={formatHomes(data.metrics.totalHomes)} />
          <KeyFigure label="Total GDV" value={formatMoney(data.metrics.totalGdv)} />
          <KeyFigure label="Affordable homes" value={formatHomes(data.metrics.affordableHomes)} />
          <KeyFigure label="Affordable housing (homes)" value={formatPercent(data.metrics.affordablePercentHomes)} />
          <KeyFigure label="Affordable housing (value)" value={formatPercent(data.metrics.affordablePercentValue)} />
          <KeyFigure label="Blended average value per home" value={formatMoney(data.metrics.blendedAverageValue)} />
        </Box>
      </Stack>

      {canEdit && <ChangeStatusDialog scheme={data} open={dialog === 'status'} onClose={() => setDialog(null)} />}
      {canDelete && <DeleteSchemeDialog scheme={data} open={dialog === 'delete'} onClose={() => setDialog(null)} />}
    </Stack>
  );
}

function TenureTable({ scheme }: { scheme: Scheme }) {
  const anyHomes = scheme.metrics.totalHomes > 0;
  return (
    <TableContainer component={Paper} variant="outlined">
      <Table size="small" aria-label="Tenure mix">
        <TableHead sx={{ bgcolor: surface }}>
          <TableRow>
            <TableCell>Tenure</TableCell>
            <TableCell align="right">Homes</TableCell>
            <TableCell align="right">Average value</TableCell>
            <TableCell align="right">GDV</TableCell>
            <TableCell align="right">Share of homes</TableCell>
            <TableCell align="right">Share of GDV</TableCell>
          </TableRow>
        </TableHead>
        <TableBody>
          {tenures.map((tenure) => {
            const line = scheme.tenures[tenure];
            return (
              <TableRow key={tenure}>
                <TableCell component="th" scope="row">
                  {tenureLabels[tenure]}
                </TableCell>
                <TableCell align="right" sx={numeric}>{formatHomes(line.homes)}</TableCell>
                <TableCell align="right" sx={numeric}>{line.homes > 0 ? formatMoney(line.averageValue) : '–'}</TableCell>
                <TableCell align="right" sx={numeric}>{formatMoney(line.gdv)}</TableCell>
                <TableCell align="right" sx={numeric}>{formatPercent(line.shareOfHomes)}</TableCell>
                <TableCell align="right" sx={numeric}>{formatPercent(line.shareOfGdv)}</TableCell>
              </TableRow>
            );
          })}
          <TableRow sx={{ '& > *': { fontWeight: 600 } }}>
            <TableCell component="th" scope="row">Total</TableCell>
            <TableCell align="right" sx={numeric}>{formatHomes(scheme.metrics.totalHomes)}</TableCell>
            <TableCell align="right" sx={numeric}>{formatMoney(scheme.metrics.blendedAverageValue)}</TableCell>
            <TableCell align="right" sx={numeric}>{formatMoney(scheme.metrics.totalGdv)}</TableCell>
            <TableCell align="right" sx={numeric}>{anyHomes ? '100.0%' : '–'}</TableCell>
            <TableCell align="right" sx={numeric}>{Number(scheme.metrics.totalGdv) > 0 ? '100.0%' : '–'}</TableCell>
          </TableRow>
        </TableBody>
      </Table>
    </TableContainer>
  );
}

function KeyFigure({ label, value }: { label: string; value: string }) {
  return (
    <Card>
      <CardContent sx={{ p: 3 }}>
        <Typography variant="body2" color="text.secondary">
          {label}
        </Typography>
        <Typography variant="h2" component="p" sx={{ fontVariantNumeric: 'tabular-nums' }}>
          {value}
        </Typography>
      </CardContent>
    </Card>
  );
}
