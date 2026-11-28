import { useQuery } from '@tanstack/react-query';
import { Alert, Box, Card, CardContent, Chip, Skeleton, Stack, Typography } from '@mui/material';
import { getReadiness } from '../services/healthService';

/**
 * Placeholder for the Dashboard (FSD §5.3).
 *
 * In local development it shows whether the frontend can reach the API, and the API can reach
 * MongoDB. It is hidden in production builds: Caddy blocks /health/* for public visitors
 * (TSD §2.1), so the card would always report "Not connected" there.
 */
export default function DashboardPage() {
  return (
    <Stack spacing={3}>
      <Typography variant="h1">Dashboard</Typography>
      {import.meta.env.DEV && <SystemStatusCard />}
    </Stack>
  );
}

/** Development-only connectivity check. */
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
