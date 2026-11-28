import { useCallback, useState } from 'react';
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
  TableSortLabel,
  Typography,
  useMediaQuery,
  useTheme,
} from '@mui/material';
import AddOutlined from '@mui/icons-material/AddOutlined';
import FileDownloadOutlined from '@mui/icons-material/FileDownloadOutlined';
import PipelineToolbar from '../components/schemes/PipelineToolbar';
import PipelineTotals from '../components/schemes/PipelineTotals';
import { useNotify } from '../components/shared/Notifications';
import StatusBadge from '../components/shared/StatusBadge';
import { hasRole, useSession } from '../hooks/useSession';
import { useSchemeList } from '../hooks/useSchemes';
import { exportPipeline, type SchemeSummary } from '../services/schemeService';
import { surface } from '../theme';
import { formatDate } from '../utils/formatDate';
import { formatMoney } from '../utils/formatMoney';
import { formatHomes, formatPercent } from '../utils/formatNumbers';
import { errorMessage } from '../utils/messages';
import { isFiltered, nextSort, viewFromParams, viewToParams, type PipelineView, type SchemeSort } from '../utils/pipelineView';
import type { SchemeStatus } from '../utils/schemeStatus';

const numeric = { fontVariantNumeric: 'tabular-nums', whiteSpace: 'nowrap' } as const;

function location(scheme: SchemeSummary): string {
  return scheme.town ? `${scheme.town}, ${scheme.postcode}` : scheme.postcode;
}

function affordable(scheme: SchemeSummary): string {
  return `${formatHomes(scheme.metrics.affordableHomes)} (${formatPercent(scheme.metrics.affordablePercentHomes)})`;
}

/**
 * Pipeline (FSD S-04): the organisation's schemes, searched, filtered by status and sorted, with totals for
 * every matching scheme, and a CSV export of exactly that list. The search, filter, sort and page are kept
 * in the page address, so a view can be bookmarked or shared and the browser Back button works.
 */
export default function PipelinePage() {
  const theme = useTheme();
  const narrow = useMediaQuery(theme.breakpoints.down('md'));
  const navigate = useNavigate();
  const notify = useNotify();
  const [searchParams, setSearchParams] = useSearchParams();
  const { data: session } = useSession();
  const canCreate = hasRole(session, 'ADMIN', 'EDITOR');
  const [exporting, setExporting] = useState(false);

  const view = viewFromParams(searchParams);
  const list = useSchemeList(view);

  /** Changes the view. Changing the search, filter or sort goes back to page 1 (FSD §5.4). */
  const update = useCallback(
    (change: Partial<PipelineView>, replace = false) => {
      setSearchParams(
        (current) => {
          const before = viewFromParams(current);
          const page = change.page ?? 1;
          return viewToParams({ ...before, ...change, page });
        },
        { replace },
      );
    },
    [setSearchParams],
  );

  // Starting or clearing a search adds a history entry; refining one replaces it, so Back skips each
  // half-typed search but still returns to the list as it was before searching.
  const searching = view.q !== '';
  const onSearch = useCallback((q: string) => update({ q }, searching && q !== ''), [update, searching]);
  const setFilter = (statuses: SchemeStatus[]) => update({ statuses });
  const setPage = (page: number) => update({ page });
  const sortBy = (column: SchemeSort) => update(nextSort(view, column));
  const reset = () => update({ q: '', statuses: [] });

  async function onExport() {
    setExporting(true);
    try {
      await exportPipeline(view);
    } catch (caught) {
      notify(errorMessage(caught), 'error');
    } finally {
      setExporting(false);
    }
  }

  const header = (column: SchemeSort, label: string, align: 'left' | 'right' = 'left') => (
    <TableCell align={align} sortDirection={view.sort === column ? view.order : false}>
      <TableSortLabel
        active={view.sort === column}
        direction={view.sort === column ? view.order : column === 'name' || column === 'status' ? 'asc' : 'desc'}
        onClick={() => sortBy(column)}
      >
        {label}
      </TableSortLabel>
    </TableCell>
  );

  const newScheme = canCreate && (
    <Button variant="contained" startIcon={<AddOutlined />} component={RouterLink} to="/schemes/new">
      New scheme
    </Button>
  );

  return (
    <Stack spacing={3}>
      <Stack direction="row" alignItems="center" justifyContent="space-between" flexWrap="wrap" useFlexGap spacing={2}>
        <Typography variant="h1">Pipeline</Typography>
        <Stack direction="row" spacing={1} flexWrap="wrap" useFlexGap>
          <Button
            variant="outlined"
            color="secondary"
            startIcon={<FileDownloadOutlined />}
            onClick={() => void onExport()}
            disabled={exporting}
          >
            {exporting ? 'Exporting…' : 'Export CSV'}
          </Button>
          {newScheme}
        </Stack>
      </Stack>

      <PipelineToolbar
        view={view}
        onSearch={onSearch}
        onFilter={setFilter}
        onSort={(sort, order) => update({ sort, order })}
        onReset={reset}
      />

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
            <EmptyState filtered={isFiltered(view)} onReset={reset} action={newScheme} />
          ) : narrow ? (
            <Stack spacing={1.5}>
              {list.data.items.map((scheme) => (
                <Card key={scheme.id}>
                  <CardActionArea onClick={() => navigate(`/schemes/${scheme.id}`)}>
                    <CardContent>
                      <Stack direction="row" justifyContent="space-between" spacing={1} alignItems="flex-start">
                        <Typography variant="h3" component="p" sx={{ overflowWrap: 'anywhere' }}>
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
                    {header('name', 'Name')}
                    <TableCell>Location</TableCell>
                    {header('status', 'Status')}
                    {header('totalHomes', 'Total homes', 'right')}
                    {header('affordablePercentHomes', 'Affordable', 'right')}
                    {header('totalGdv', 'Total GDV', 'right')}
                    {header('updatedAt', 'Last updated')}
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
