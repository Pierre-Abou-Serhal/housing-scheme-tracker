import { Link as RouterLink, useNavigate } from 'react-router';
import { Breadcrumbs, Link, Stack, Typography } from '@mui/material';
import SchemeForm from '../components/schemes/SchemeForm';
import { emptySchemeForm } from '../components/schemes/schemeSchema';
import { useNotify } from '../components/shared/Notifications';
import { useCreateScheme } from '../hooks/useSchemes';
import { messages } from '../utils/messages';

/** New scheme (FSD S-06, §6.2). Editing an existing scheme arrives with the next feature. */
export default function SchemeFormPage() {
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
