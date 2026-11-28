import { useState } from 'react';
import {
  Box,
  Button,
  Collapse,
  Paper,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  Typography,
} from '@mui/material';
import ExpandMoreOutlined from '@mui/icons-material/ExpandMoreOutlined';
import ExpandLessOutlined from '@mui/icons-material/ExpandLessOutlined';
import type { SchemeList, TenureTotal } from '../../services/schemeService';
import { surface } from '../../theme';
import { formatMoney } from '../../utils/formatMoney';
import { formatHomes, formatPercent } from '../../utils/formatNumbers';
import { tenureLabels, tenures, type Tenure } from '../../utils/schemeMetrics';
import { statusLabels } from '../../utils/schemeStatus';

const numeric = { fontVariantNumeric: 'tabular-nums', whiteSpace: 'nowrap' } as const;

/**
 * The totals panel (FSD §5.4, BRD FR-4.6, FR-5.9, FR-5.10): figures for every scheme matching the
 * filter, not just the current page, with an expandable breakdown by status and tenure.
 */
export default function PipelineTotals({ summary }: { summary: SchemeList['summary'] }) {
  const [open, setOpen] = useState(false);
  const { totals } = summary;

  return (
    <Box sx={{ bgcolor: surface, border: 1, borderColor: 'divider', borderRadius: 1, p: 2 }}>
      <Box
        component="dl"
        sx={{ m: 0, display: 'grid', gridTemplateColumns: { xs: '1fr 1fr', md: 'repeat(6, auto)' }, gap: 2, alignItems: 'end' }}
      >
        <Figure label="Schemes" value={formatHomes(summary.schemeCount)} />
        <Figure label="Total homes" value={formatHomes(totals.totalHomes)} />
        <Figure label="Total GDV" value={formatMoney(totals.totalGdv)} />
        <Figure label="Affordable homes" value={formatHomes(totals.affordableHomes)} />
        <Figure label="Affordable (homes)" value={formatPercent(totals.affordablePercentHomes)} />
        <Figure label="Affordable (value)" value={formatPercent(totals.affordablePercentValue)} />
      </Box>

      <Button
        size="small"
        color="secondary"
        onClick={() => setOpen((value) => !value)}
        endIcon={open ? <ExpandLessOutlined /> : <ExpandMoreOutlined />}
        aria-expanded={open}
        aria-controls="pipeline-breakdown"
        sx={{ mt: 1.5, px: 0 }}
      >
        Breakdown
      </Button>

      <Collapse in={open} id="pipeline-breakdown">
        <TableContainer component={Paper} variant="outlined" sx={{ mt: 1 }}>
          <Table size="small" aria-label="Homes and GDV by status and tenure">
            <TableHead>
              <TableRow>
                <TableCell>Status</TableCell>
                {tenures.map((tenure) => (
                  <TableCell key={tenure} align="right">
                    {tenureLabels[tenure]}
                  </TableCell>
                ))}
                <TableCell align="right">Total</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {summary.byStatus.map((row) => (
                <TableRow key={row.status}>
                  <TableCell component="th" scope="row" sx={{ whiteSpace: 'nowrap' }}>
                    {statusLabels[row.status]} ({row.schemeCount})
                  </TableCell>
                  {tenures.map((tenure) => (
                    <Cell key={tenure} total={row.byTenure[tenure]} />
                  ))}
                  <Cell total={{ homes: row.totalHomes, gdv: row.totalGdv }} bold />
                </TableRow>
              ))}
              <TableRow>
                <TableCell component="th" scope="row" sx={{ fontWeight: 600 }}>
                  Total ({summary.schemeCount})
                </TableCell>
                {tenures.map((tenure: Tenure) => (
                  <Cell key={tenure} total={totals.byTenure[tenure]} bold />
                ))}
                <Cell total={{ homes: totals.totalHomes, gdv: totals.totalGdv }} bold />
              </TableRow>
            </TableBody>
          </Table>
        </TableContainer>
      </Collapse>
    </Box>
  );
}

function Figure({ label, value }: { label: string; value: string }) {
  return (
    <Box>
      <Typography component="dt" variant="caption" color="text.secondary">
        {label}
      </Typography>
      <Typography component="dd" variant="h3" sx={{ m: 0, ...numeric }}>
        {value}
      </Typography>
    </Box>
  );
}

function Cell({ total, bold = false }: { total: TenureTotal; bold?: boolean }) {
  return (
    <TableCell align="right" sx={{ ...numeric, fontWeight: bold ? 600 : 400 }}>
      {formatHomes(total.homes)} homes
      <Typography component="span" variant="body2" color="text.secondary" sx={{ display: 'block' }}>
        {formatMoney(total.gdv)}
      </Typography>
    </TableCell>
  );
}
