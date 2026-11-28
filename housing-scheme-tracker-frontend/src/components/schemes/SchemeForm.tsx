import { useEffect, useMemo, useRef, useState } from 'react';
import { Controller, useForm, useWatch, type FieldPath } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import {
  Alert,
  Box,
  Button,
  InputAdornment,
  Link,
  Paper,
  Stack,
  Table,
  TableBody,
  TableCell,
  TableContainer,
  TableHead,
  TableRow,
  TextField,
  Typography,
} from '@mui/material';
import { ApiError } from '../../services/apiClient';
import ConflictAlert from '../shared/ConflictAlert';
import UnsavedChangesGuard from '../shared/UnsavedChangesGuard';
import type { SchemeDetailsInput } from '../../services/schemeService';
import { surface } from '../../theme';
import { formatMoney } from '../../utils/formatMoney';
import { formatHomes, formatPercent } from '../../utils/formatNumbers';
import { messages } from '../../utils/messages';
import { calculateTotals, tenureLabels, tenures, type Tenure, type TenureLineInput } from '../../utils/schemeMetrics';
import { parseHomes, parseMoney, schemeSchema, toSchemeInput, type SchemeFormValues } from './schemeSchema';

interface SchemeFormProps {
  defaultValues: SchemeFormValues;
  submitLabel: string;
  onSubmit: (input: SchemeDetailsInput) => Promise<void>;
  onCancel: () => void;
  /** Discards the unsaved changes and loads the latest version, after a conflicting edit (FSD §4.5). */
  onReload?: () => void;
}

/** Field ids, so the error summary can link to each field. */
function fieldId(path: string): string {
  return `scheme-${path.replace(/\./g, '-')}`;
}

/**
 * New / Edit scheme form (FSD S-06): name, site address and tenure mix, with live totals. The status
 * is not on this form. Errors are shown next to each field and summarised at the top (FSD §5.6).
 */
export default function SchemeForm({ defaultValues, submitLabel, onSubmit, onCancel, onReload }: SchemeFormProps) {
  const { control, handleSubmit, setError, setValue, formState } = useForm<SchemeFormValues>({
    resolver: zodResolver(schemeSchema),
    defaultValues,
    mode: 'onTouched',
  });
  const [serverError, setServerError] = useState<string | null>(null);
  const [showSummary, setShowSummary] = useState(false);
  /** Set (to the trace reference, which may be null) when someone else saved first (FSD §4.5). */
  const [conflict, setConflict] = useState<string | null | undefined>(undefined);

  // Messages sit at the top of the form, but saving happens at the bottom: bring them into view.
  const messagesRef = useRef<HTMLDivElement>(null);
  useEffect(() => {
    if (conflict !== undefined || serverError || showSummary) {
      messagesRef.current?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    }
  }, [conflict, serverError, showSummary]);

  const watchedTenures = useWatch({ control, name: 'tenures' });

  // With no homes, a tenure's average value is cleared and disabled (FSD §5.6).
  useEffect(() => {
    for (const tenure of tenures) {
      if ((parseHomes(watchedTenures[tenure].homes) ?? 0) === 0 && watchedTenures[tenure].averageValue !== '') {
        setValue(`tenures.${tenure}.averageValue`, '');
      }
    }
  }, [watchedTenures, setValue]);

  const live = useMemo(() => {
    const lines = {} as Record<Tenure, TenureLineInput>;
    for (const tenure of tenures) {
      const homes = parseHomes(watchedTenures[tenure].homes);
      const value = parseMoney(watchedTenures[tenure].averageValue);
      lines[tenure] = {
        homes: homes !== null && Number.isInteger(homes) && homes >= 0 ? homes : 0,
        averageValue: value !== null && value >= 0 ? String(value) : '0',
      };
    }
    return calculateTotals(lines);
  }, [watchedTenures]);

  // Ask before leaving with unsaved changes (BRD FR-2.6); not while saving, which navigates away itself.
  const unsaved = formState.isDirty && !formState.isSubmitting && !formState.isSubmitSuccessful;

  const submit = handleSubmit(
    async (values) => {
      setServerError(null);
      setShowSummary(false);
      setConflict(undefined);
      try {
        await onSubmit(toSchemeInput(values));
      } catch (caught) {
        if (caught instanceof ApiError && caught.code === 'VERSION_CONFLICT') {
          setConflict(caught.traceId);
        } else if (caught instanceof ApiError && caught.fields.length > 0) {
          for (const field of caught.fields) {
            setError(field.field as FieldPath<SchemeFormValues>, { type: 'server', message: field.message });
          }
          setShowSummary(true);
        } else if (caught instanceof ApiError && caught.status !== 0 && caught.code !== 'INTERNAL_ERROR') {
          setServerError(caught.message);
        } else {
          const reference = caught instanceof ApiError && caught.traceId ? ` ${caught.traceId}.` : '.';
          setServerError(`${messages.M19_unexpected}${reference}`);
        }
      }
    },
    () => setShowSummary(true),
  );

  const summary = collectErrors(formState.errors);

  return (
    <Box component="form" noValidate onSubmit={submit} sx={{ maxWidth: 720 }}>
      <UnsavedChangesGuard when={unsaved && conflict === undefined} />
      <Stack spacing={4} ref={messagesRef} sx={{ scrollMarginTop: 96 }}>
        {conflict !== undefined && onReload && <ConflictAlert traceId={conflict} onReload={onReload} />}
        {showSummary && summary.length > 0 && (
          <Alert severity="error" role="alert">
            <Typography variant="body2" sx={{ fontWeight: 600, mb: 0.5 }}>
              Fix the following before saving:
            </Typography>
            <Box component="ul" sx={{ m: 0, pl: 2.5 }}>
              {summary.map(({ path, message }) => (
                <li key={path}>
                  <Link href={`#${fieldId(path)}`} color="inherit">
                    {message}
                  </Link>
                </li>
              ))}
            </Box>
          </Alert>
        )}
        {serverError && (
          <Alert severity="error" role="alert">
            {serverError}
          </Alert>
        )}

        <Stack spacing={2}>
          <Typography variant="h2">Scheme</Typography>
          <TextInput control={control} name="name" label="Name" required />
        </Stack>

        <Stack spacing={2}>
          <Typography variant="h2">Site address</Typography>
          <TextInput control={control} name="addressLine1" label="Address line 1" required />
          <TextInput control={control} name="addressLine2" label="Address line 2" />
          <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
            <TextInput control={control} name="town" label="Town" />
            <TextInput control={control} name="postcode" label="Postcode" required />
          </Stack>
        </Stack>

        <Stack spacing={2}>
          <Typography variant="h2">Tenure mix</Typography>
          <TableContainer component={Paper} variant="outlined">
            <Table size="small" aria-label="Tenure mix">
              <TableHead sx={{ bgcolor: surface }}>
                <TableRow>
                  <TableCell>Tenure</TableCell>
                  <TableCell>Number of homes</TableCell>
                  <TableCell>Average value</TableCell>
                  <TableCell align="right">GDV</TableCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {tenures.map((tenure) => {
                  const noHomes = (parseHomes(watchedTenures[tenure].homes) ?? 0) === 0;
                  return (
                    <TableRow key={tenure}>
                      <TableCell component="th" scope="row" sx={{ whiteSpace: 'nowrap' }}>
                        {tenureLabels[tenure]}
                      </TableCell>
                      <TableCell sx={{ minWidth: 120 }}>
                        <TextInput
                          control={control}
                          name={`tenures.${tenure}.homes`}
                          label={`${tenureLabels[tenure]} homes`}
                          hiddenLabel
                          numeric
                        />
                      </TableCell>
                      <TableCell sx={{ minWidth: 170 }}>
                        <TextInput
                          control={control}
                          name={`tenures.${tenure}.averageValue`}
                          label={`${tenureLabels[tenure]} average value`}
                          hiddenLabel
                          numeric
                          money
                          disabled={noHomes}
                        />
                      </TableCell>
                      <TableCell align="right" sx={{ fontVariantNumeric: 'tabular-nums', whiteSpace: 'nowrap' }}>
                        {formatMoney(live.gdv[tenure])}
                      </TableCell>
                    </TableRow>
                  );
                })}
              </TableBody>
            </Table>
          </TableContainer>

          <Box
            aria-live="polite"
            sx={{
              display: 'grid',
              gridTemplateColumns: { xs: '1fr 1fr', sm: 'repeat(4, 1fr)' },
              gap: 2,
              p: 2,
              bgcolor: surface,
              border: 1,
              borderColor: 'divider',
              borderRadius: 1,
            }}
          >
            <Figure label="Total homes" value={formatHomes(live.totalHomes)} />
            <Figure label="Total GDV" value={formatMoney(live.totalGdv)} />
            <Figure label="Affordable (homes)" value={formatPercent(live.affordablePercentHomes)} />
            <Figure label="Affordable (value)" value={formatPercent(live.affordablePercentValue)} />
          </Box>
        </Stack>

        <Stack direction="row" spacing={2} justifyContent="flex-end">
          <Button variant="outlined" color="secondary" onClick={onCancel}>
            Cancel
          </Button>
          <Button type="submit" variant="contained" disabled={formState.isSubmitting}>
            {formState.isSubmitting ? 'Saving…' : submitLabel}
          </Button>
        </Stack>
      </Stack>
    </Box>
  );
}

function Figure({ label, value }: { label: string; value: string }) {
  return (
    <Box>
      <Typography variant="caption" color="text.secondary" component="p">
        {label}
      </Typography>
      <Typography variant="h3" component="p" sx={{ fontVariantNumeric: 'tabular-nums' }}>
        {value}
      </Typography>
    </Box>
  );
}

interface TextInputProps {
  control: ReturnType<typeof useForm<SchemeFormValues>>['control'];
  name: FieldPath<SchemeFormValues>;
  label: string;
  required?: boolean;
  hiddenLabel?: boolean;
  numeric?: boolean;
  money?: boolean;
  disabled?: boolean;
}

function TextInput({ control, name, label, required, hiddenLabel, numeric, money, disabled }: TextInputProps) {
  return (
    <Controller
      control={control}
      name={name}
      render={({ field, fieldState }) => (
        <TextField
          {...field}
          value={field.value as string}
          id={fieldId(name)}
          label={hiddenLabel ? undefined : label}
          required={required}
          disabled={disabled}
          fullWidth
          size={hiddenLabel ? 'small' : 'medium'}
          error={!!fieldState.error}
          helperText={fieldState.error?.message}
          slotProps={{
            htmlInput: {
              'aria-label': hiddenLabel ? label : undefined,
              inputMode: numeric ? (money ? 'decimal' : 'numeric') : undefined,
              style: numeric ? { textAlign: 'right', fontVariantNumeric: 'tabular-nums' } : undefined,
            },
            input: money ? { startAdornment: <InputAdornment position="start">£</InputAdornment> } : undefined,
          }}
        />
      )}
    />
  );
}

/** Every error message with its field path, in form order. */
function collectErrors(errors: object, prefix = ''): { path: string; message: string }[] {
  const result: { path: string; message: string }[] = [];
  for (const [key, value] of Object.entries(errors)) {
    const path = prefix ? `${prefix}.${key}` : key;
    if (value && typeof value === 'object' && 'message' in value && typeof value.message === 'string') {
      result.push({ path, message: value.message });
    } else if (value && typeof value === 'object') {
      result.push(...collectErrors(value, path));
    }
  }
  return result;
}
