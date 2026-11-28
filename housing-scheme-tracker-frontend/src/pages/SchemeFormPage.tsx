import { Link as RouterLink, useNavigate, useParams } from 'react-router';
import { Alert, Breadcrumbs, Link, Skeleton, Stack, Typography } from '@mui/material';
import SchemeForm from '../components/schemes/SchemeForm';
import { emptySchemeForm, toFormValues } from '../components/schemes/schemeSchema';
import { useNotify } from '../components/shared/Notifications';
import { useCreateScheme, useScheme, useUpdateScheme } from '../hooks/useSchemes';
import { messages } from '../utils/messages';

/** New scheme or Edit scheme (FSD S-06, §6.2), depending on whether the address has a scheme id. */
export default function SchemeFormPage() {
  const { id } = useParams();
  return id ? <EditScheme id={id} /> : <NewScheme />;
}

function NewScheme() {
  const navigate = useNavigate();
  const notify = useNotify();
  const createScheme = useCreateScheme();

  return (
    <Stack spacing={3}>
      <Breadcrumbs aria-label="Breadcrumb">
        <Link component={RouterLink} to="/schemes" color="inherit">
          Pipeline
        </Link>
        <Typography color="text.primary">New scheme</Typography>
      </Breadcrumbs>
      <Typography variant="h1">New scheme</Typography>

      <SchemeForm
        defaultValues={emptySchemeForm}
        submitLabel="Create scheme"
        onSubmit={async (input) => {
          const scheme = await createScheme.mutateAsync(input);
          notify(messages.M08_schemeCreated);
          navigate(`/schemes/${scheme.id}`, { replace: true });
        }}
        onCancel={() => navigate('/schemes')}
      />
    </Stack>
  );
}

function EditScheme({ id }: { id: string }) {
  const navigate = useNavigate();
  const notify = useNotify();
  const scheme = useScheme(id);
  const updateScheme = useUpdateScheme(id);

  const breadcrumbs = (
    <Breadcrumbs aria-label="Breadcrumb">
      <Link component={RouterLink} to="/schemes" color="inherit">
        Pipeline
      </Link>
      <Link component={RouterLink} to={`/schemes/${id}`} color="inherit">
        {scheme.data?.name ?? 'Scheme'}
      </Link>
      <Typography color="text.primary">Edit</Typography>
    </Breadcrumbs>
  );

  if (scheme.isPending) {
    return (
      <Stack spacing={2}>
        {breadcrumbs}
        <Skeleton variant="rounded" height={480} sx={{ maxWidth: 720 }} />
      </Stack>
    );
  }

  if (scheme.isError) {
    return (
      <Stack spacing={2}>
        {breadcrumbs}
        <Alert severity="info">This scheme could not be found.</Alert>
        <Link component={RouterLink} to="/schemes">
          Back to the Pipeline
        </Link>
      </Stack>
    );
  }

  const current = scheme.data;

  return (
    <Stack spacing={3}>
      {breadcrumbs}
      <Typography variant="h1">Edit {current.name}</Typography>

      {/* A new version (after Reload) gives a fresh form with the latest values. */}
      <SchemeForm
        key={current.version}
        defaultValues={toFormValues(current)}
        submitLabel="Save changes"
        onSubmit={async (input) => {
          await updateScheme.mutateAsync({ input, version: current.version });
          notify(messages.M09_changesSaved);
          navigate(`/schemes/${id}`, { replace: true });
        }}
        onCancel={() => navigate(`/schemes/${id}`)}
        onReload={() => void scheme.refetch()}
      />
    </Stack>
  );
}
