import { Bar, BarChart, CartesianGrid, Legend, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { Paper, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography, useTheme } from '@mui/material';
import { surface, tenureColours } from '../../theme';
import { formatCompactMoney, type StatusChartRow } from '../../utils/dashboardData';
import { formatMoney } from '../../utils/formatMoney';
import { formatHomes } from '../../utils/formatNumbers';
import { tenureLabels, tenures } from '../../utils/schemeMetrics';
import type { SchemeStatus } from '../../utils/schemeStatus';

interface StatusChartProps {
  rows: StatusChartRow[];
  measure: 'homes' | 'gdv';
  /** Clicking a status opens the Pipeline filtered to it (BRD FR-6.5). */
  onSelectStatus: (status: SchemeStatus) => void;
}

const numeric = { fontVariantNumeric: 'tabular-nums', whiteSpace: 'nowrap' } as const;

/**
 * "Homes by status" or "GDV by status" (FSD §5.3): one bar per status, split into the four tenures in
 * their fixed colours, separated by a 2px white gap (UI Style Guide §2.5).
 */
export function StatusChart({ rows, measure, onSelectStatus }: StatusChartProps) {
  const theme = useTheme();
  const format = (value: number) => (measure === 'homes' ? formatHomes(value) : formatMoney(value));
  const what = measure === 'homes' ? 'Homes' : 'GDV';

  return (
    <div
      role="img"
      aria-label={`${what} by status, split by tenure. ${rows.map((row) => `${row.label}: ${format(row.total)}`).join('; ')}.`}
      style={{ width: '100%', height: 300 }}
    >
      <ResponsiveContainer>
        <BarChart data={rows} margin={{ top: 8, right: 8, bottom: 0, left: measure === 'gdv' ? 8 : 0 }}>
          <CartesianGrid vertical={false} stroke={theme.palette.divider} />
          <XAxis dataKey="label" tick={{ fontSize: 12, fill: theme.palette.text.secondary }} tickLine={false} axisLine={false} />
          <YAxis
            tick={{ fontSize: 12, fill: theme.palette.text.secondary }}
            tickLine={false}
            axisLine={false}
            allowDecimals={false}
            tickFormatter={(value: number) => (measure === 'homes' ? formatHomes(value) : formatCompactMoney(value))}
            width={measure === 'gdv' ? 64 : 48}
          />
          <Tooltip
            cursor={{ fill: surface }}
            formatter={(value, name) => [format(Number(value)), String(name)]}
            labelFormatter={(label, payload) => {
              const row = payload?.[0]?.payload as StatusChartRow | undefined;
              return row ? `${label} · ${format(row.total)} · ${row.schemeCount} scheme${row.schemeCount === 1 ? '' : 's'}` : String(label);
            }}
          />
          {/* Tenure order, and readable navy text: colour alone never carries the meaning (UI Style Guide §2.5). */}
          <Legend
            wrapperStyle={{ fontSize: 12 }}
            itemSorter={(item) => tenures.indexOf(item.dataKey as (typeof tenures)[number])}
            formatter={(value: string) => <span style={{ color: theme.palette.text.primary }}>{value}</span>}
          />
          {tenures.map((tenure) => (
            <Bar
              key={tenure}
              dataKey={tenure}
              name={tenureLabels[tenure]}
              stackId="tenure"
              fill={tenureColours[tenure]}
              stroke={theme.palette.background.paper}
              strokeWidth={2}
              cursor="pointer"
              onClick={(data: { payload?: StatusChartRow }) => data.payload && onSelectStatus(data.payload.status)}
            />
          ))}
        </BarChart>
      </ResponsiveContainer>
    </div>
  );
}

/** The same figures as a table (BRD FR-6.6). */
export function StatusTable({ rows, measure }: Omit<StatusChartProps, 'onSelectStatus'>) {
  const format = (value: number) => (measure === 'homes' ? formatHomes(value) : formatMoney(value));

  return (
    <TableContainer component={Paper} variant="outlined">
      <Table size="small" aria-label={measure === 'homes' ? 'Homes by status and tenure' : 'GDV by status and tenure'}>
        <TableHead sx={{ bgcolor: surface }}>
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
          {rows.map((row) => (
            <TableRow key={row.status}>
              <TableCell component="th" scope="row">
                {row.label}{' '}
                <Typography component="span" variant="body2" color="text.secondary">
                  ({row.schemeCount})
                </Typography>
              </TableCell>
              {tenures.map((tenure) => (
                <TableCell key={tenure} align="right" sx={numeric}>
                  {format(row[tenure])}
                </TableCell>
              ))}
              <TableCell align="right" sx={{ ...numeric, fontWeight: 600 }}>
                {format(row.total)}
              </TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </TableContainer>
  );
}
