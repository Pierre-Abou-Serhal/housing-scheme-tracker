import { Box, Card, CardContent, Paper, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from '@mui/material';
import type { Metrics, TenureFigures } from '../../services/schemeService';
import { surface } from '../../theme';
import { formatMoney } from '../../utils/formatMoney';
import { formatHomes, formatPercent } from '../../utils/formatNumbers';
import { tenureLabels, tenures, type Tenure } from '../../utils/schemeMetrics';

const numeric = { fontVariantNumeric: 'tabular-nums', whiteSpace: 'nowrap' } as const;

/** The tenure mix table of a scheme (FSD S-05): each tenure's homes, value and shares, with a total row. */
export function TenureTable({ tenures: lines, metrics }: { tenures: Record<Tenure, TenureFigures>; metrics: Metrics }) {
  const anyHomes = metrics.totalHomes > 0;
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
            const line = lines[tenure];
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
            <TableCell align="right" sx={numeric}>{formatHomes(metrics.totalHomes)}</TableCell>
            <TableCell align="right" sx={numeric}>{formatMoney(metrics.blendedAverageValue)}</TableCell>
            <TableCell align="right" sx={numeric}>{formatMoney(metrics.totalGdv)}</TableCell>
            <TableCell align="right" sx={numeric}>{anyHomes ? '100.0%' : '–'}</TableCell>
            <TableCell align="right" sx={numeric}>{Number(metrics.totalGdv) > 0 ? '100.0%' : '–'}</TableCell>
          </TableRow>
        </TableBody>
      </Table>
    </TableContainer>
  );
}

/** The six key figures of a scheme (FSD S-05). */
export function KeyFigures({ metrics }: { metrics: Metrics }) {
  return (
    <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr 1fr', md: 'repeat(3, 1fr)' }, gap: 2 }}>
      <KeyFigure label="Total homes" value={formatHomes(metrics.totalHomes)} />
      <KeyFigure label="Total GDV" value={formatMoney(metrics.totalGdv)} />
      <KeyFigure label="Affordable homes" value={formatHomes(metrics.affordableHomes)} />
      <KeyFigure label="Affordable housing (homes)" value={formatPercent(metrics.affordablePercentHomes)} />
      <KeyFigure label="Affordable housing (value)" value={formatPercent(metrics.affordablePercentValue)} />
      <KeyFigure label="Blended average value per home" value={formatMoney(metrics.blendedAverageValue)} />
    </Box>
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
