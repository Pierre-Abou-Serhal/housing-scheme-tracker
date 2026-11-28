import { useState } from 'react';
import { NavLink, Outlet, Link as RouterLink, useNavigate } from 'react-router';
import {
  AppBar,
  Box,
  Button,
  Container,
  Divider,
  IconButton,
  ListItemText,
  Menu,
  MenuItem,
  Toolbar,
  Typography,
  useMediaQuery,
  useTheme,
} from '@mui/material';
import AccountCircleOutlined from '@mui/icons-material/AccountCircleOutlined';
import MenuOutlined from '@mui/icons-material/MenuOutlined';
import Logo from '../shared/Logo';
import { brandGradient } from '../../theme';
import { hasRole, useSession, useSetSession } from '../../hooks/useSession';
import { roleLabels, signOut, type Role } from '../../services/authService';

interface NavItem {
  label: string;
  to: string;
  /** Roles that see the item; all roles when left out (FSD §2.3, §9). */
  roles?: Role[];
}

/**
 * Navigation (FSD §2.3). Audit (Admin only) is added when its page is built. Items a role may not use are hidden, not just disabled.
 */
const navItems: NavItem[] = [
  { label: 'Dashboard', to: '/' },
  { label: 'Pipeline', to: '/schemes' },
  { label: 'Users', to: '/users', roles: ['ADMIN'] },
  { label: 'Audit', to: '/audit', roles: ['ADMIN'] },
];

/**
 * Global layout for signed-in pages (FSD §2.3, UI Style Guide §4): a white top bar with the product
 * name, navigation, organisation name and user menu, and the brand gradient strip along its bottom edge.
 */
export default function AppLayout() {
  const theme = useTheme();
  const narrow = useMediaQuery(theme.breakpoints.down('md'));
  const navigate = useNavigate();
  const { data: session } = useSession();
  const setSession = useSetSession();

  const [userMenu, setUserMenu] = useState<HTMLElement | null>(null);
  const [navMenu, setNavMenu] = useState<HTMLElement | null>(null);

  const visibleItems = navItems.filter((item) => !item.roles || hasRole(session, ...item.roles));

  async function onSignOut() {
    setUserMenu(null);
    await signOut().catch(() => undefined);
    setSession(null);
    navigate('/sign-in', { replace: true });
  }

  return (
    <Box sx={{ minHeight: '100vh', bgcolor: 'background.default' }}>
      <AppBar position="static" color="inherit" elevation={0}>
        <Toolbar sx={{ minHeight: 64, gap: { xs: 1, md: 3 } }}>
          {narrow && visibleItems.length > 1 && (
            <IconButton aria-label="Open navigation" onClick={(event) => setNavMenu(event.currentTarget)} edge="start">
              <MenuOutlined />
            </IconButton>
          )}

          <Box
            component={RouterLink}
            to="/"
            aria-label="Housing Scheme Tracker, Dashboard"
            sx={{ display: 'flex', alignItems: 'center', gap: 1.5, minWidth: 0, color: 'text.primary', textDecoration: 'none' }}
          >
            <Logo height={narrow ? 22 : 26} title={null} />
            <Typography component="span" variant="h3" noWrap sx={{ fontSize: { xs: 16, sm: 18 }, minWidth: 0 }}>
              Housing Scheme Tracker
            </Typography>
          </Box>

          {!narrow && (
            <Box component="nav" aria-label="Main" sx={{ display: 'flex', gap: 1 }}>
              {visibleItems.map((item) => (
                <Button
                  key={item.to}
                  component={NavLink}
                  to={item.to}
                  end={item.to === '/'}
                  color="secondary"
                  sx={{
                    borderRadius: 0,
                    borderBottom: 2,
                    borderColor: 'transparent',
                    '&.active': { color: 'primary.main', borderColor: 'primary.main' },
                  }}
                >
                  {item.label}
                </Button>
              ))}
            </Box>
          )}

          <Box sx={{ flexGrow: 1 }} />

          {session && (
            <>
              {!narrow && (
                <Typography variant="body2" color="text.secondary" noWrap>
                  {session.organisation.name}
                </Typography>
              )}
              {narrow ? (
                <IconButton
                  aria-label={`Account menu for ${session.user.name}`}
                  onClick={(event) => setUserMenu(event.currentTarget)}
                  aria-haspopup="menu"
                  aria-controls={userMenu ? 'user-menu' : undefined}
                  edge="end"
                >
                  <AccountCircleOutlined />
                </IconButton>
              ) : (
                <Button
                  color="secondary"
                  startIcon={<AccountCircleOutlined />}
                  onClick={(event) => setUserMenu(event.currentTarget)}
                  aria-haspopup="menu"
                  aria-controls={userMenu ? 'user-menu' : undefined}
                >
                  {session.user.name}
                </Button>
              )}
              <Menu id="user-menu" anchorEl={userMenu} open={!!userMenu} onClose={() => setUserMenu(null)}>
                <MenuItem disabled sx={{ '&.Mui-disabled': { opacity: 1 } }}>
                  <ListItemText
                    primary={session.user.name}
                    secondary={`${roleLabels[session.user.role]} · ${session.organisation.name}`}
                  />
                </MenuItem>
                <Divider />
                <MenuItem component={NavLink} to="/profile" onClick={() => setUserMenu(null)}>
                  My profile
                </MenuItem>
                <MenuItem onClick={onSignOut}>Sign out</MenuItem>
              </Menu>
            </>
          )}
        </Toolbar>
        <Box aria-hidden sx={{ height: 3, backgroundImage: brandGradient }} />
      </AppBar>

      <Menu anchorEl={navMenu} open={!!navMenu} onClose={() => setNavMenu(null)}>
        {visibleItems.map((item) => (
          <MenuItem key={item.to} component={NavLink} to={item.to} end={item.to === '/'} onClick={() => setNavMenu(null)}>
            {item.label}
          </MenuItem>
        ))}
      </Menu>

      <Container component="main" maxWidth={false} sx={{ maxWidth: 1280, py: 4, px: { xs: 2, md: 4 } }}>
        <Outlet />
      </Container>
    </Box>
  );
}
