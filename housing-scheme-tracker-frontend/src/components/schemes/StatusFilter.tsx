import { Checkbox, FormControl, InputLabel, ListItemText, MenuItem, OutlinedInput, Select } from '@mui/material';
import { allStatuses, statusLabels, type SchemeStatus } from '../../utils/schemeStatus';

/** Multi-select of the six statuses (FSD §5.4). */
export default function StatusFilter({ value, onChange }: { value: SchemeStatus[]; onChange: (statuses: SchemeStatus[]) => void }) {
  return (
    <FormControl size="small" sx={{ minWidth: 240 }}>
      <InputLabel id="status-filter-label">Status</InputLabel>
      <Select
        labelId="status-filter-label"
        multiple
        value={value}
        onChange={(event) => {
          const selected = typeof event.target.value === 'string' ? event.target.value.split(',') : event.target.value;
          onChange(allStatuses.filter((status) => selected.includes(status)));
        }}
        input={<OutlinedInput label="Status" />}
        renderValue={(selected) => selected.map((status) => statusLabels[status]).join(', ')}
      >
        {allStatuses.map((status) => (
          <MenuItem key={status} value={status}>
            <Checkbox checked={value.includes(status)} size="small" />
            <ListItemText primary={statusLabels[status]} />
          </MenuItem>
        ))}
      </Select>
    </FormControl>
  );
}
