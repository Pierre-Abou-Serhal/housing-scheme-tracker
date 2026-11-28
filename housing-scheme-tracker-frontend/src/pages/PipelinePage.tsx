import { Link as RouterLink, useNavigate, useSearchParams } from 'react-router';
import {
  Alert,
  Box,
  Button,
  Card,
  CardActionArea,
  CardContent,
  Link,
  Pagination,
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
  useMediaQuery,
  useTheme,
} from '@mui/material';
import AddOutlined from '@mui/icons-material/AddOutlined';
import PipelineTotals from '../components/schemes/PipelineTotals';
import StatusFilter from '../components/schemes/StatusFilter';
import StatusBadge from '../components/shared/StatusBadge';
import { hasRole, useSession } from '../hooks/useSession';
import { useSchemeList } from '../hooks/useSchemes';
import type { SchemeSummary } from '../services/schemeService';
import { surface } from '../theme';
import { formatDate } from '../utils/formatDate';
import { formatMoney } from '../utils/formatMoney';
import { formatHomes, formatPercent } from '../utils/formatNumbers';
import { isDefaultFilter, statusesFromQuery, type SchemeStatus } from '../utils/schemeStatus';

const numeric = { fontVariantNumeric: 'tabular-nums', whiteSpace: 'nowrap' } as const;

function location(scheme: SchemeSummary): string {
  return scheme.town ? `${scheme.town}, ${scheme.postcode}` : scheme.postcode;
}

function affordable(scheme: SchemeSummary): string {
  return `${formatHomes(scheme.metrics.affordableHomes)} (${formatPercent(scheme.metrics.affordablePercentHomes)})`;
}

/**
 * Pipeline (FSD S-04): the organisation's schemes filtered by status, with totals for every matching
 * scheme. The filter and page are kept in the page address, so a view can be bookmarked or shared.
 * Search, sorting and CSV export arrive with a later feature.
 */
export default function PipelinePage() {
  const theme = useTheme();
  const narrow = useMediaQuery(theme.breakpoints.down('md'));
  const navigate = useNavigate();
  const [searchParams, setSearchParams] = useSearchParams();
  const { data: session } = useSession();
  const canCreate = hasRole(session, 'ADMIN', 'EDITOR');

  const statuses = statusesFromQuery(searchParams.getAll('status'));
  const page = Math.max(1, Number(searchParams.get('page')) || 1);
  const list = useSchemeList(statuses, page);

  function setFilter(next: SchemeStatus[]) {
    const params = new URLSearchParams();
    if (next.length > 0 && !isDefaultFilter(next)) {
      next.forEach((status) => params.append('status', status));
    }
    setSearchParams(params);
  }

  function setPage(next: number) {
    const params = new URLSearchParams(searchParams);
    if (next > 1) {
      params.set('page', String(next));
    } else {
      params.delete('page');
    }
    setSearchParams(params);
  }

  const newScheme = canCreate && (
    <Button variant="contained" startIcon={<AddOutlined />} component={RouterLink} to="/schemes/new">
      New scheme
    </Button>
  );

  return (
    <Stack spacing={3}>
      <Stack direction="row" alignItems="center" justifyContent="space-between" flexWrap="wrap" useFlexGap spacing={2}>
        <Typography variant="h1">Pipeline</Typography>
        {newScheme}
      </Stack>

      <Stack direction="row" spacing={2} alignItems="center" flexWrap="wrap" useFlexGap>
        <StatusFilter value={statuses} onChange={setFilter} />
        {!isDefaultFilter(statuses) && (
          <Link component="button" variant="body2" onClick={() => setFilter([])}>
            Reset filters
          </Link>
        )}
      </Stack>

      {list.isError && <Alert severity="error">The pipeline could not be loaded. Please try again.</Alert>}

      {list.isPending ? (
        <Stack spacing={2}>
          <Skeleton variant="rounded" height={88} />
          <Skeleton variant="rounded" height={240} />
        </Stack>
      ) : list.data ? (
        <>
          <PipelineTotals summary={list.data.summary} />

          {list.data.items.length === 0 ? (
            <EmptyState filtered={!isDefaultFilter(statuses) || list.data.summary.schemeCount > 0} onReset={() => setFilter([])} action={newScheme} />
          ) : narrow ? (
            <Stack spacing={1.5}>
              {list.data.items.map((scheme) => (
                <Card key={scheme.id}>
                  <CardActionArea onClick={() => navigate(`/schemes/${scheme.id}`)}>
                    <CardContent>
                      <Stack direction="row" justifyContent="space-between" spacing={1} alignItems="flex-start">
                        <Typography variant="h3" component="p">
                          {scheme.name}
                        </Typography>
                        <StatusBadge status={scheme.status} onHoldFrom={scheme.onHoldFromStatus} />
                      </Stack>
                      <Typography variant="body2" color="text.secondary">
                        {location(scheme)}
                      </Typography>
                      <Typography variant="body2" sx={{ mt: 1, fontVariantNumeric: 'tabular-nums' }}>
                        {formatHomes(scheme.metrics.totalHomes)} homes · {affordable(scheme)} affordable ·{' '}
                        {formatMoney(scheme.metrics.totalGdv)}
                      </Typography>
                    </CardContent>
                  </CardActionArea>
                </Card>
              ))}
            </Stack>
          ) : (
            <TableContainer component={Paper} variant="outlined">
              <Table aria-label="Schemes">
                <TableHead sx={{ bgcolor: surface }}>
                  <TableRow>
                    <TableCell>Name</TableCell>
                    <TableCell>Location</TableCell>
                    <TableCell>Status</TableCell>
                    <TableCell align="right">Total homes</TableCell>
                    <TableCell align="right">Affordable</TableCell>
                    <TableCell align="right">Total GDV</TableCell>
                    <TableCell>Last updated</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {list.data.items.map((scheme) => (
                    <TableRow key={scheme.id} hover>
                      <TableCell>
                        <Link component={RouterLink} to={`/schemes/${scheme.id}`}>
                          {scheme.name}
                        </Link>
                      </TableCell>
                      <TableCell>{location(scheme)}</TableCell>
                      <TableCell>
                        <StatusBadge status={scheme.status} onHoldFrom={scheme.onHoldFromStatus} />
                      </TableCell>
                      <TableCell align="right" sx={numeric}>{formatHomes(scheme.metrics.totalHomes)}</TableCell>
                      <TableCell align="right" sx={numeric}>{affordable(scheme)}</TableCell>
                      <TableCell align="right" sx={numeric}>{formatMoney(scheme.metrics.totalGdv)}</TableCell>
                      <TableCell sx={{ whiteSpace: 'nowrap' }}>{formatDate(scheme.updatedAt)}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </TableContainer>
          )}

          {list.data.totalPages > 1 && (
            <Box sx={{ display: 'flex', justifyContent: 'center' }}>
              <Pagination
                count={list.data.totalPages}
                page={list.data.page}
                onChange={(_, next) => setPage(next)}
                color="primary"
                shape="rounded"
              />
            </Box>
          )}
        </>
      ) : null}
    </Stack>
  );
}

function EmptyState({ filtered, onReset, action }: { filtered: boolean; onReset: () => void; action: React.ReactNode }) {
  return (
    <Stack spacing={2} alignItems="center" sx={{ py: 6, textAlign: 'center' }}>
      <Typography variant="body1" color="text.secondary">
        {filtered ? 'No schemes match your search or filters.' : 'No schemes yet.'}
      </Typography>
      {filtered ? (
        <Button variant="outlined" color="secondary" onClick={onReset}>
          Reset filters
        </Button>
      ) : (
        action
      )}
    </Stack>
  );
}
