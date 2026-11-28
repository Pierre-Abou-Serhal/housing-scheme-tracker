import { Link as RouterLink, useNavigate } from 'react-router';
import { useQuery } from '@tanstack/react-query';
import { Alert, Box, Button, Card, CardContent, Chip, Skeleton, Stack, Typography } from '@mui/material';
import AddOutlined from '@mui/icons-material/AddOutlined';
import ChartCard from '../components/shared/ChartCard';
import { StatusChart, StatusTable } from '../components/shared/StatusChart';
import { TenureMixChart, TenureMixTable } from '../components/shared/TenureMixChart';
import { useDashboard } from '../hooks/useDashboard';
import { hasRole, useSession } from '../hooks/useSession';
import { getReadiness } from '../services/healthService';
import { statusChartRows, tenureMixRows } from '../utils/dashboardData';
import { formatMoney } from '../utils/formatMoney';
import { formatHomes, formatPercent } from '../utils/formatNumbers';
import type { SchemeStatus } from '../utils/schemeStatus';

/**
 * Dashboard (FSD S-03, §5.3): headline figures for active schemes, homes and GDV by status (every status
 * except Dropped) split by tenure, and the tenure mix. Clicking a status opens the Pipeline filtered to it.
 * In local development it also shows the API and database connection status.
 */
export default function DashboardPage() {
  const navigate = useNavigate();
  const dashboard = useDashboard();
  const { data: session } = useSession();
  const canCreate = hasRole(session, 'ADMIN', 'EDITOR');

  const openStatus = (status: SchemeStatus) => navigate(`/schemes?status=${status}`);
  const data = dashboard.data;
  const noSchemes = data !== undefined && data.byStatus.every((row) => row.schemeCount === 0);

  return (
    <Stack spacing={3}>
      <Typography variant="h1">Dashboard</Typography>

      {dashboard.isError && <Alert severity="error">The dashboard could not be loaded. Please try again.</Alert>}

      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr 1fr', md: 'repeat(4, 1fr)' }, gap: 2 }}>
        <Tile label="Active schemes" value={data && formatHomes(data.headline.activeSchemes)} />
        <Tile label="Total homes" value={data && formatHomes(data.headline.totalHomes)} />
        <Tile label="Total GDV" value={data && formatMoney(data.headline.totalGdv)} />
        <Tile
          label="Affordable housing"
          value={data && formatPercent(data.headline.affordablePercentHomes)}
          detail={data && `${formatPercent(data.headline.affordablePercentValue)} by value`}
        />
      </Box>

      {dashboard.isPending ? (
        <Skeleton variant="rounded" height={360} />
      ) : noSchemes ? (
        <Card>
          <CardContent sx={{ py: 6, textAlign: 'center' }}>
            <Typography variant="body1" color="text.secondary" gutterBottom>
              No schemes yet
            </Typography>
            {canCreate && (
              <Button variant="contained" startIcon={<AddOutlined />} component={RouterLink} to="/schemes/new" sx={{ mt: 1 }}>
                New scheme
              </Button>
            )}
          </CardContent>
        </Card>
      ) : data ? (
        <>
          <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: '1fr 1fr' }, gap: 2 }}>
            <ChartCard
              title="Homes by status"
              description="Click a status to see its schemes."
              chart={<StatusChart rows={statusChartRows(data.byStatus, 'homes')} measure="homes" onSelectStatus={openStatus} />}
              table={<StatusTable rows={statusChartRows(data.byStatus, 'homes')} measure="homes" />}
            />
            <ChartCard
              title="GDV by status"
              description="Click a status to see its schemes."
              chart={<StatusChart rows={statusChartRows(data.byStatus, 'gdv')} measure="gdv" onSelectStatus={openStatus} />}
              table={<StatusTable rows={statusChartRows(data.byStatus, 'gdv')} measure="gdv" />}
            />
          </Box>
          <ChartCard
            title="Tenure mix"
            description="Share of homes in active schemes."
            chart={<TenureMixChart rows={tenureMixRows(data.tenureMix)} />}
            table={<TenureMixTable rows={tenureMixRows(data.tenureMix)} />}
          />
        </>
      ) : null}

      {import.meta.env.DEV && <SystemStatusCard />}
    </Stack>
  );
}

/** A headline figure (UI Style Guide §5): label in secondary text, figure in navy. */
function Tile({ label, value, detail }: { label: string; value: string | undefined; detail?: string }) {
  return (
    <Card>
      <CardContent sx={{ p: { xs: 2, md: 3 } }}>
        <Typography variant="body2" color="text.secondary">
          {label}
        </Typography>
        {value === undefined ? (
          <Skeleton width="60%" height={40} />
        ) : (
          <Typography
            variant="h1"
            component="p"
            sx={{ fontVariantNumeric: 'tabular-nums', fontSize: { xs: 20, sm: 24, md: 28 }, overflowWrap: 'anywhere' }}
          >
            {value}
          </Typography>
        )}
        {detail && (
          <Typography variant="body2" color="text.secondary">
            {detail}
          </Typography>
        )}
      </CardContent>
    </Card>
  );
}

/**
 * Development-only connectivity check. Hidden in production builds: Caddy blocks /health/* for public
 * visitors (TSD §2.1), so it would always report "Not connected" there.
 */
function SystemStatusCard() {
  const readiness = useQuery({ queryKey: ['readiness'], queryFn: getReadiness, refetchInterval: 15_000 });

  return (
    <>
      <Card sx={{ maxWidth: 560 }}>
        <CardContent sx={{ p: 3 }}>
          <Typography variant="h3" component="h2" gutterBottom>
            System status
          </Typography>
          <Typography variant="body2" color="text.secondary" sx={{ mb: 2 }}>
            Shown in local development only.
          </Typography>

          {readiness.isPending ? (
            <Stack spacing={1}>
              <Skeleton width="60%" />
              <Skeleton width="50%" />
            </Stack>
          ) : (
            <Stack spacing={1.5}>
              <StatusRow label="API" ok={readiness.data?.apiReachable ?? false} />
              <StatusRow
                label="Database"
                ok={readiness.data?.report?.checks['mongo'] === 'Healthy'}
                unknown={!readiness.data?.apiReachable}
              />
              {readiness.data?.traceId && (
                <Typography variant="caption" color="text.secondary">
                  Reference: {readiness.data.traceId}
                </Typography>
              )}
            </Stack>
          )}
        </CardContent>
      </Card>

      {readiness.data && !readiness.data.apiReachable && (
        <Alert severity="error" sx={{ maxWidth: 560 }}>
          The API could not be reached. Check that it is running.
        </Alert>
      )}
    </>
  );
}

function StatusRow({ label, ok, unknown = false }: { label: string; ok: boolean; unknown?: boolean }) {
  const text = unknown ? 'Unknown' : ok ? 'Connected' : 'Not connected';
  const colour = unknown ? 'default' : ok ? 'success' : 'error';

  return (
    <Box sx={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between' }}>
      <Typography variant="body1">{label}</Typography>
      <Chip label={text} color={colour} size="small" variant={ok ? 'filled' : 'outlined'} />
    </Box>
  );
}
