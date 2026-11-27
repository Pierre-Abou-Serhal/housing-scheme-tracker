import { Outlet } from 'react-router';
import { AppBar, Box, Container, Toolbar, Typography } from '@mui/material';
import { brandGradient } from '../../theme';

/**
 * Global layout for signed-in pages (FSD §2.3, UI Style Guide §4): a white top bar with the
 * product name and the brand gradient strip along its bottom edge.
 */
export default function AppLayout() {
  return (
    <Box sx={{ minHeight: '100vh', bgcolor: 'background.default' }}>
      <AppBar position="static" color="inherit" elevation={0}>
        <Toolbar sx={{ minHeight: 64 }}>
          <Typography component="span" variant="h3" color="text.primary">
            Housing Scheme Tracker
          </Typography>
        </Toolbar>
        <Box aria-hidden sx={{ height: 3, backgroundImage: brandGradient }} />
      </AppBar>
      <Container component="main" maxWidth={false} sx={{ maxWidth: 1280, py: 4, px: { xs: 2, md: 4 } }}>
        <Outlet />
      </Container>
    </Box>
  );
}
