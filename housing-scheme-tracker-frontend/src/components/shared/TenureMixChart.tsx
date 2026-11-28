import { Bar, BarChart, Cell, LabelList, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { Paper, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, useTheme } from '@mui/material';
import { surface, tenureColours } from '../../theme';
import type { TenureMixRow } from '../../utils/dashboardData';
import { formatHomes, formatPercent } from '../../utils/formatNumbers';

const numeric = { fontVariantNumeric: 'tabular-nums', whiteSpace: 'nowrap' } as const;

/** Tenure mix (FSD §5.3, BRD FR-6.4): each tenure's share of the homes in active schemes. */
export function TenureMixChart({ rows }: { rows: TenureMixRow[] }) {
  const theme = useTheme();
  const data = rows.map((row) => ({ ...row, value: row.share ?? 0 }));

  return (
    <div
      role="img"
      aria-label={`Tenure mix of active schemes. ${rows.map((row) => `${row.label}: ${formatPercent(row.share)}`).join('; ')}.`}
      style={{ width: '100%', height: 220 }}
    >
      <ResponsiveContainer>
        <BarChart data={data} layout="vertical" margin={{ top: 0, right: 56, bottom: 0, left: 8 }}>
          <XAxis type="number" domain={[0, 100]} hide />
          <YAxis
            type="category"
            dataKey="label"
            width={128}
            tick={{ fontSize: 12, fill: theme.palette.text.primary }}
            tickLine={false}
            axisLine={false}
          />
          <Tooltip
            cursor={{ fill: surface }}
            formatter={(_, __, item) => {
              const row = item.payload as TenureMixRow;
              return [`${formatPercent(row.share)} (${formatHomes(row.homes)} homes)`, 'Share of homes'];
            }}
          />
          <Bar dataKey="value" radius={[0, 4, 4, 0]} barSize={24}>
            {data.map((row) => (
              <Cell key={row.tenure} fill={tenureColours[row.tenure]} />
            ))}
            <LabelList
              dataKey="share"
              position="right"
              formatter={(value) => formatPercent(value as number | null)}
              style={{ fontSize: 12, fill: theme.palette.text.primary }}
            />
          </Bar>
        </BarChart>
      </ResponsiveContainer>
    </div>
  );
}

/** The same figures as a table (BRD FR-6.6). */
export function TenureMixTable({ rows }: { rows: TenureMixRow[] }) {
  return (
    <TableContainer component={Paper} variant="outlined">
      <Table size="small" aria-label="Tenure mix of active schemes">
        <TableHead sx={{ bgcolor: surface }}>
          <TableRow>
            <TableCell>Tenure</TableCell>
            <TableCell align="right">Homes</TableCell>
            <TableCell align="right">Share of homes</TableCell>
          </TableRow>
        </TableHead>
        <TableBody>
          {rows.map((row) => (
            <TableRow key={row.tenure}>
              <TableCell component="th" scope="row">
                {row.label}
              </TableCell>
              <TableCell align="right" sx={numeric}>
                {formatHomes(row.homes)}
              </TableCell>
              <TableCell align="right" sx={numeric}>
                {formatPercent(row.share)}
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </TableContainer>
  );
}
