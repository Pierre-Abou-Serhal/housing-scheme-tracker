import { useState, type ReactNode } from 'react';
import { Box, Card, CardContent, FormControlLabel, Stack, Switch, Typography } from '@mui/material';

/**
 * A chart with a "Show as table" switch (FSD §5.3, BRD FR-6.6), so the same figures can always be read
 * without relying on colour or a pointer.
 */
export default function ChartCard({
  title,
  description,
  chart,
  table,
}: {
  title: string;
  description?: string;
  chart: ReactNode;
  table: ReactNode;
}) {
  const [asTable, setAsTable] = useState(false);

  return (
    <Card>
      <CardContent sx={{ p: 3 }}>
        <Stack direction="row" justifyContent="space-between" alignItems="flex-start" spacing={2} sx={{ mb: 2 }}>
          <Box>
            <Typography variant="h3" component="h2">
              {title}
            </Typography>
            {description && (
              <Typography variant="body2" color="text.secondary">
                {description}
              </Typography>
            )}
          </Box>
          <FormControlLabel
            control={<Switch size="small" checked={asTable} onChange={(event) => setAsTable(event.target.checked)} />}
            label={<Typography variant="body2">Show as table</Typography>}
            sx={{ mr: 0, whiteSpace: 'nowrap' }}
          />
        </Stack>
        {asTable ? table : chart}
      </CardContent>
    </Card>
  );
}
