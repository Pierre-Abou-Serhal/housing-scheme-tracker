import { Alert, Box, Button, Divider, Paper, Skeleton, Stack, Typography } from '@mui/material';
import { useSchemeHistory } from '../../hooks/useAudit';
import type { AuditEvent } from '../../services/auditService';
import { describeEvent } from '../../utils/auditText';
import { formatDateTime } from '../../utils/formatDate';

/** The History tab of a scheme (FSD S-05): newest first, 25 at a time with Load more. */
export default function SchemeHistoryTab({ schemeId }: { schemeId: string }) {
  const history = useSchemeHistory(schemeId);

  if (history.isPending) {
    return <Skeleton variant="rounded" height={200} />;
  }
  if (history.isError) {
    return <Alert severity="error">The history could not be loaded. Please try again.</Alert>;
  }

  return (
    <HistoryEntries
      events={history.data.pages.flatMap((page) => page.items)}
      hasMore={history.hasNextPage}
      loadingMore={history.isFetchingNextPage}
      onLoadMore={() => void history.fetchNextPage()}
    />
  );
}

/**
 * A list of audit events: when and who, a plain-English summary, and the comment if there is one
 * (FSD §5.5). Used on the History tab and for a deleted scheme under Audit.
 */
export function HistoryEntries({
  events,
  hasMore,
  loadingMore = false,
  onLoadMore,
}: {
  events: AuditEvent[];
  hasMore: boolean;
  loadingMore?: boolean;
  onLoadMore: () => void;
}) {
  if (events.length === 0) {
    return <Typography color="text.secondary">No history has been recorded yet.</Typography>;
  }

  return (
    <Stack spacing={2}>
      <Paper variant="outlined" component="ol" sx={{ listStyle: 'none', m: 0, p: 0 }} aria-label="History">
        {events.map((event, index) => (
          <Box component="li" key={event.id}>
            {index > 0 && <Divider />}
            <Box sx={{ px: { xs: 2, sm: 3 }, py: 2 }}>
              <Typography variant="body2" color="text.secondary">
                {formatDateTime(event.occurredAt)} · {event.actor.name}
              </Typography>
              {describeEvent(event).map((line) => (
                <Typography key={line} variant="body1" sx={{ overflowWrap: 'anywhere' }}>
                  {line}
                </Typography>
              ))}
              {event.comment && (
                <Typography
                  variant="body2"
                  sx={{ mt: 1, pl: 1.5, borderLeft: 3, borderColor: 'divider', fontStyle: 'italic', overflowWrap: 'anywhere' }}
                >
                  “{event.comment}”
                </Typography>
              )}
            </Box>
          </Box>
        ))}
      </Paper>
      {hasMore && (
        <Box>
          <Button variant="outlined" color="secondary" onClick={onLoadMore} disabled={loadingMore}>
            {loadingMore ? 'Loading…' : 'Load more'}
          </Button>
        </Box>
      )}
    </Stack>
  );
}
