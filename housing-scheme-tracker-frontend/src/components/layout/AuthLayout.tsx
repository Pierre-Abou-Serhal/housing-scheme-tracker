import type { ReactNode } from 'react';
import { Box, Typography } from '@mui/material';
import Logo from '../shared/Logo';
import { brandGradient } from '../../theme';

/**
 * Layout of the sign-in and forced password-change pages (FSD S-01, S-02): the brand gradient panel
 * on the left, the white form on the right (UI Style Guide §2.4). On phones the panel becomes a strip.
 */
export default function AuthLayout({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Box sx={{ minHeight: '100vh', display: 'flex', flexDirection: { xs: 'column', md: 'row' }, bgcolor: 'background.default' }}>
      <Box
        aria-hidden
        sx={{
          backgroundImage: brandGradient,
          flex: { md: '0 0 40%' },
          minHeight: { xs: 8, md: 'auto' },
        }}
      />
      <Box sx={{ flex: 1, display: 'flex', alignItems: 'center', justifyContent: 'center', p: { xs: 2, md: 6 } }}>
        <Box component="main" sx={{ width: '100%', maxWidth: 420 }}>
          <Box sx={{ display: 'flex', alignItems: 'center', gap: 1.5, mb: 4 }}>
            <Logo height={32} title={null} />
            <Typography variant="h3" component="p" color="text.primary">
              Housing Scheme Tracker
            </Typography>
          </Box>
          <Typography variant="h1" sx={{ mb: 3 }}>
            {title}
          </Typography>
          {children}
        </Box>
      </Box>
    </Box>
  );
}
