import { useEffect, useState } from 'react';
import {
  FormControl,
  IconButton,
  InputAdornment,
  InputLabel,
  Link,
  MenuItem,
  Select,
  Stack,
  TextField,
  Tooltip,
} from '@mui/material';
import ArrowDownwardOutlined from '@mui/icons-material/ArrowDownwardOutlined';
import ArrowUpwardOutlined from '@mui/icons-material/ArrowUpwardOutlined';
import SearchOutlined from '@mui/icons-material/SearchOutlined';
import StatusFilter from './StatusFilter';
import { isFiltered, sortLabels, type PipelineView, type SchemeSort } from '../../utils/pipelineView';
import type { SchemeStatus } from '../../utils/schemeStatus';

/** How long after the last key press the search is run (FSD §5.4). */
export const SEARCH_DELAY_MS = 300;

/**
 * The Pipeline toolbar (FSD §5.4): search, status filter, sort and order, and Reset filters when the
 * search or filter are not the default.
 */
export default function PipelineToolbar({
  view,
  onSearch,
  onFilter,
  onSort,
  onReset,
}: {
  view: PipelineView;
  onSearch: (q: string) => void;
  onFilter: (statuses: SchemeStatus[]) => void;
  onSort: (sort: SchemeSort, order: PipelineView['order']) => void;
  onReset: () => void;
}) {
  const ascending = view.order === 'asc';

  return (
    <Stack direction="row" spacing={2} alignItems="center" flexWrap="wrap" useFlexGap>
      <SearchField value={view.q} onSearch={onSearch} />
      <StatusFilter value={view.statuses} onChange={onFilter} />
      <Stack direction="row" spacing={0.5} alignItems="center">
        <FormControl size="small" sx={{ minWidth: 200 }}>
          <InputLabel id="sort-label">Sort by</InputLabel>
          <Select
            labelId="sort-label"
            label="Sort by"
            value={view.sort}
            onChange={(event) => onSort(event.target.value as SchemeSort, view.order)}
          >
            {(Object.keys(sortLabels) as SchemeSort[]).map((sort) => (
              <MenuItem key={sort} value={sort}>
                {sortLabels[sort]}
              </MenuItem>
            ))}
          </Select>
        </FormControl>
        <Tooltip title={ascending ? 'Ascending' : 'Descending'}>
          <IconButton
            aria-label={ascending ? 'Sorted ascending. Sort descending' : 'Sorted descending. Sort ascending'}
            onClick={() => onSort(view.sort, ascending ? 'desc' : 'asc')}
          >
            {ascending ? <ArrowUpwardOutlined /> : <ArrowDownwardOutlined />}
          </IconButton>
        </Tooltip>
      </Stack>
      {isFiltered(view) && (
        <Link component="button" variant="body2" onClick={onReset}>
          Reset filters
        </Link>
      )}
    </Stack>
  );
}

/**
 * The search box. It updates the list {@link SEARCH_DELAY_MS} after the user stops typing, and follows the
 * page address when it changes some other way (Back, Reset filters).
 */
function SearchField({ value, onSearch }: { value: string; onSearch: (q: string) => void }) {
  const [text, setText] = useState(value);
  const [shown, setShown] = useState(value);

  // The address changed without typing here: show its search. Trailing spaces being typed are kept.
  if (value !== shown) {
    setShown(value);
    if (text.trim() !== value) {
      setText(value);
    }
  }

  useEffect(() => {
    if (text.trim() === value) {
      return undefined;
    }
    const timer = setTimeout(() => onSearch(text.trim()), SEARCH_DELAY_MS);
    return () => clearTimeout(timer);
  }, [text, value, onSearch]);

  return (
    <TextField
      size="small"
      type="search"
      label="Search"
      placeholder="Name, address or postcode"
      value={text}
      onChange={(event) => setText(event.target.value)}
      sx={{ minWidth: { xs: '100%', sm: 280 } }}
      slotProps={{
        htmlInput: { maxLength: 200 },
        input: {
          startAdornment: (
            <InputAdornment position="start">
              <SearchOutlined fontSize="small" />
            </InputAdornment>
          ),
        },
      }}
    />
  );
}
