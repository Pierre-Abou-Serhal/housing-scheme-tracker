import { Link as RouterLink, useParams } from 'react-router';
import {
  Alert,
  Box,
  Breadcrumbs,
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
import StatusBadge from '../components/shared/StatusBadge';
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
 * Scheme detail (FSD S-05), Overview: tenure mix and key figures. Edit, status changes, delete and the
 * History tab arrive with later features.
 */
export default function SchemeDetailPage() {
  const { id = '' } = useParams();
  const scheme = useScheme(id);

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
